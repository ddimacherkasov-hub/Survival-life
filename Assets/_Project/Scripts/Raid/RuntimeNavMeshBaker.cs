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

        private NavMeshDataInstance instance;

        /// <summary>Область карты (для карты рейда).</summary>
        public Bounds Area => new Bounds(transform.position, size);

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

            NavMeshBuildSettings settings = NavMesh.GetSettingsByID(agentTypeId);
            return NavMeshBuilder.BuildNavMeshData(
                settings, sources, new Bounds(Vector3.zero, size), transform.position, Quaternion.identity);
        }

#if UNITY_EDITOR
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
