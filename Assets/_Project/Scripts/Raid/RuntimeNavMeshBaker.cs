using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// NavMesh (карта проходимости для зомби). Если генератор сцены запёк его заранее (<see cref="prebaked"/>) —
    /// просто подключает (быстрая загрузка больших карт), иначе строит при старте по коллайдерам в области.
    /// Не требует пакета AI Navigation. Герой, зомби и двигающиеся преграды (NavMeshObstacle — ворота) в карту не попадают.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class RuntimeNavMeshBaker : MonoBehaviour
    {
        [Tooltip("Размер области (центр — позиция этого объекта)")]
        [SerializeField] private Vector3 size = new Vector3(64f, 10f, 64f);
        [Tooltip("0 = Humanoid (стандартный тип агента)")]
        [SerializeField] private int agentTypeId = 0;
        [Tooltip("Запечён генератором сцены (пусто — строить при старте)")]
        [SerializeField] private NavMeshData prebaked;
        [Tooltip("Что показывать на карте рейда. Пусто — всю область; у локации с подземельем — только верх")]
        [SerializeField] private Bounds surface;

        private NavMeshDataInstance instance;

        /// <summary>Область карты (для карты рейда).</summary>
        public Bounds Area => surface.size.x > 0f ? surface : new Bounds(transform.position, size);

        private void Awake()
        {
            if (prebaked != null)
            {
                instance = NavMesh.AddNavMeshData(prebaked);
                return;
            }
            Bake();
        }

        public void Bake()
        {
            NavMeshData data = BuildData();
            if (instance.valid)
            {
                instance.Remove();
            }
            instance = NavMesh.AddNavMeshData(data);
        }

        /// <summary>Собрать NavMesh по текущей сцене (зовёт и генератор — запечь заранее).</summary>
        public NavMeshData BuildData()
        {
            var sources = new List<NavMeshBuildSource>();
            var markups = new List<NavMeshBuildMarkup>();
            var worldBounds = new Bounds(transform.position, size);

            // Кислотные бассейны и т. п. — «не для ходьбы» (зомби обходят)
            foreach (NavMeshNoWalk noWalk in FindObjectsByType<NavMeshNoWalk>())
            {
                markups.Add(new NavMeshBuildMarkup
                {
                    root = noWalk.transform, overrideArea = true, area = 1, applyToChildren = true,
                });
            }

            NavMeshBuilder.CollectSources(worldBounds, ~(1 << QuarantineCurtain.Layer), NavMeshCollectGeometry.PhysicsColliders, 0, markups, sources);

            // Не делаем «дыр» под героем и зомби; ворота (NavMeshObstacle) вырезают себя сами и открываются
            sources.RemoveAll(s => s.component != null &&
                                   (s.component is CharacterController ||
                                    s.component.GetComponentInParent<NavMeshAgent>() != null ||
                                    s.component.GetComponentInParent<NavMeshObstacle>() != null));

            NavMeshData data = Build(sources);
            // Крыши машин, автобусов, ящиков и построек тоже «пол»: зомби появлялись наверху. Убираем всё, куда с земли не зайти
            for (int pass = 0; pass < 3; pass++)
            {
                int roofs = BlockRoofs(data, sources);
                if (roofs == 0)
                {
                    break;
                }
                data = Build(sources);
            }
            return data;
        }

        private NavMeshData Build(List<NavMeshBuildSource> sources) => NavMeshBuilder.BuildNavMeshData(
            NavMesh.GetSettingsByID(agentTypeId), sources, new Bounds(Vector3.zero, size), transform.position, Quaternion.identity);

        private const float RoofHeight = 0.45f; // ниже — пол, порог, насыпь

        /// <summary>
        /// Находит на карте проходимости площадки выше <see cref="RoofHeight"/>, до которых от героя не дойти, и добавляет в
        /// <paramref name="sources"/> коробки «не для ходьбы». Возвращает, сколько площадок закрыто.
        /// </summary>
        private int BlockRoofs(NavMeshData data, List<NavMeshBuildSource> sources)
        {
            GameObject hero = GameObject.FindWithTag("Player");
            if (hero == null)
            {
                return 0;
            }
            NavMeshDataInstance trial = NavMesh.AddNavMeshData(data);
            int closed = 0;
            if (NavMesh.SamplePosition(hero.transform.position, out NavMeshHit start, 4f, NavMesh.AllAreas))
            {
                NavMeshTriangulation map = NavMesh.CalculateTriangulation();
                foreach (List<int> island in Islands(map))
                {
                    float low = float.MaxValue;
                    foreach (int t in island)
                    {
                        for (int k = 0; k < 3; k++)
                        {
                            low = Mathf.Min(low, map.vertices[map.indices[t * 3 + k]].y);
                        }
                    }
                    // Выше области коробки не действуют, но туда и зомби не достать
                    if (low < transform.position.y + RoofHeight || low > transform.position.y + size.y * 0.5f || Reachable(map, island, start.position))
                    {
                        continue;
                    }
                    closed++;
                    foreach (int t in island)
                    {
                        Vector3 a = map.vertices[map.indices[t * 3]];
                        var box = new Bounds(a, Vector3.zero);
                        box.Encapsulate(map.vertices[map.indices[t * 3 + 1]]);
                        box.Encapsulate(map.vertices[map.indices[t * 3 + 2]]);
                        box.Expand(new Vector3(0.7f, 0.5f, 0.7f));
                        box.max += Vector3.up * 1.2f; // камень между вершинами бывает выше треугольника
                        sources.Add(new NavMeshBuildSource
                        {
                            shape = NavMeshBuildSourceShape.ModifierBox, size = box.size, area = 1,
                            transform = Matrix4x4.Translate(box.center),
                        });
                    }
                }
            }
            trial.Remove();
            return closed;
        }

        private static bool Reachable(NavMeshTriangulation map, List<int> island, Vector3 start)
        {
            int t = island[0] * 3;
            Vector3 inside = (map.vertices[map.indices[t]] + map.vertices[map.indices[t + 1]] + map.vertices[map.indices[t + 2]]) / 3f;
            var path = new NavMeshPath();
            // Ищем с площадки: она маленькая, и поиск сразу упирается в край
            return NavMesh.CalculatePath(inside, start, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
        }

        /// <summary>Треугольники, сгруппированные по общим вершинам (на стыках плиток группа может распасться — не страшно).</summary>
        private static IEnumerable<List<int>> Islands(NavMeshTriangulation map)
        {
            int count = map.indices.Length / 3;
            var parent = new int[count];
            for (int i = 0; i < count; i++)
            {
                parent[i] = i;
            }
            int Root(int i)
            {
                while (parent[i] != i)
                {
                    i = parent[i] = parent[parent[i]];
                }
                return i;
            }
            var owner = new Dictionary<Vector3Int, int>();
            for (int t = 0; t < count; t++)
            {
                for (int k = 0; k < 3; k++)
                {
                    Vector3Int key = Vector3Int.RoundToInt(map.vertices[map.indices[t * 3 + k]] * 50f);
                    if (owner.TryGetValue(key, out int other))
                    {
                        parent[Root(t)] = Root(other);
                    }
                    else
                    {
                        owner[key] = t;
                    }
                }
            }
            var groups = new Dictionary<int, List<int>>();
            for (int t = 0; t < count; t++)
            {
                int root = Root(t);
                if (!groups.TryGetValue(root, out List<int> list))
                {
                    groups[root] = list = new List<int>();
                }
                list.Add(t);
            }
            return groups.Values;
        }

#if UNITY_EDITOR
        /// <summary>Область больше карты: подземелье лежит в стороне и на обычную карту не попадает.</summary>
        public void SetAreaInEditor(Bounds whole, Bounds map)
        {
            transform.position = whole.center;
            size = whole.size;
            surface = map;
        }

        public void SetPrebakedInEditor(NavMeshData data) => prebaked = data;
#endif

        private void OnDestroy()
        {
            if (instance.valid)
            {
                instance.Remove();
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.5f);
            Gizmos.DrawWireCube(transform.position, size);
        }
    }
}
