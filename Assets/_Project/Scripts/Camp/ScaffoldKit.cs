using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Строительные леса из готовых деталей (столб, настил, раскос, лестница, брус, земля): <see cref="Build"/> расставляет
    /// их по размеру участка и высоте постройки и склеивает в одну сетку — на экране это один объект, а не сотня брусков.
    /// Детали — Art/Models/Props/Base/Scaffold_*.prefab; пролёт 2 м, ярус 1,2 м, середина детали — в нуле.
    /// </summary>
    [CreateAssetMenu(menuName = "Survival Life/Scaffold Kit", fileName = "ScaffoldKit")]
    public class ScaffoldKit : ScriptableObject
    {
        private const float BayLength = 2f;
        private const float TierHeight = 1.2f;

        [SerializeField] private GameObject pole;
        [SerializeField] private GameObject deck;
        [Tooltip("Настил с досками, ведром и молотком — изредка вместо обычного")]
        [SerializeField] private GameObject deckLoaded;
        [SerializeField] private GameObject brace;
        [SerializeField] private GameObject ladder;
        [Tooltip("Брус по краю котлована — только у новой стройки")]
        [SerializeField] private GameObject beam;
        [SerializeField] private GameObject soil;

        /// <summary>Леса вокруг середины parent. half — половины сторон, top — высота, tiers — ярусы, pit — ещё и котлован.</summary>
        public GameObject Build(Transform parent, Vector2 half, float top, int tiers, Vector2 pit, out Mesh mesh)
        {
            var parts = new List<CombineInstance>();
            float tier = top / (tiers + 0.3f);
            float tall = tier / TierHeight;
            for (int side = 0; side < 4; side++)
            {
                // Сторона: её середина, направление вдоль неё и поворот деталей
                Quaternion turn = Quaternion.Euler(0f, side * 90f, 0f);
                bool alongX = side % 2 == 0;
                float length = (alongX ? half.x : half.y) * 2f;
                float away = alongX ? half.y : half.x;
                int bays = Mathf.Max(1, Mathf.RoundToInt(length / BayLength));
                float bay = length / bays;
                for (int i = 0; i < bays; i++)
                {
                    float x = -length * 0.5f + bay * (i + 0.5f);
                    for (int t = 0; t < tiers; t++)
                    {
                        int roll = (side * 5 + i * 3 + t * 7) % 11; // «случайность», одинаковая при каждом показе
                        Add(parts, pole, turn, new Vector3(x - bay * 0.5f, t * tier, away), new Vector3(1f, tall, 1f), (t + i) * 90f);
                        Add(parts, roll == 3 && bay > 1.5f ? deckLoaded : deck, turn, new Vector3(x, (t + 1) * tier, away),
                            new Vector3(bay / BayLength, 1f, 1f), roll % 2 * 180f);
                        if ((i + t) % 2 == 0)
                        {
                            Add(parts, brace, turn, new Vector3(x, t * tier, away + 0.1f), new Vector3(bay / BayLength, tall, 1f), t % 2 * 180f);
                        }
                    }
                }
            }
            // Лестница — со стороны камеры, у края
            for (int t = 0; t < tiers; t++)
            {
                Add(parts, ladder, Quaternion.identity, new Vector3(-half.x + 0.55f, t * tier, -half.y - 0.22f), new Vector3(1f, tall, 1f), 180f);
            }
            if (pit.x > 0f)
            {
                AddPit(parts, pit);
            }

            mesh = new Mesh { name = "Scaffold", indexFormat = IndexFormat.UInt32 };
            mesh.CombineMeshes(parts.ToArray(), true, true);
            var root = new GameObject("Scaffold", typeof(MeshFilter), typeof(MeshRenderer));
            root.transform.SetParent(parent, false);
            root.GetComponent<MeshFilter>().sharedMesh = mesh;
            root.GetComponent<MeshRenderer>().sharedMaterial = pole.GetComponentInChildren<MeshRenderer>().sharedMaterial;
            return root;
        }

        /// <summary>Котлован: вскопанная земля и брусья по краю. pit — половины сторон.</summary>
        private void AddPit(List<CombineInstance> parts, Vector2 pit)
        {
            int nx = Mathf.Max(1, Mathf.RoundToInt(pit.x));
            int nz = Mathf.Max(1, Mathf.RoundToInt(pit.y));
            var tile = new Vector3(pit.x / nx, 1f, pit.y / nz);
            for (int i = 0; i < nx * nz; i++)
            {
                var place = new Vector3(-pit.x + tile.x * (2 * (i % nx) + 1), 0f, -pit.y + tile.z * (2 * (i / nx) + 1));
                Add(parts, soil, Quaternion.identity, place, tile, i % 2 * 180f);
            }
            for (int side = 0; side < 4; side++)
            {
                bool alongX = side % 2 == 0;
                float length = alongX ? pit.x : pit.y;
                int count = Mathf.Max(1, Mathf.RoundToInt(length));
                for (int i = 0; i < count; i++)
                {
                    float x = length * ((2 * i + 1f) / count - 1f);
                    Add(parts, beam, Quaternion.Euler(0f, side * 90f, 0f), new Vector3(x, 0f, alongX ? pit.y : pit.x),
                        new Vector3(length / count, 1f, 1f), i % 2 * 180f);
                }
            }
        }

        /// <summary>Деталь: поворот вокруг своей оси, затем растяжение, место на стороне и поворот стороны.</summary>
        private static void Add(List<CombineInstance> parts, GameObject piece, Quaternion side, Vector3 place, Vector3 size, float spin)
        {
            var filter = piece.GetComponentInChildren<MeshFilter>();
            Matrix4x4 own = piece.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            parts.Add(new CombineInstance
            {
                mesh = filter.sharedMesh,
                transform = Matrix4x4.Rotate(side) * Matrix4x4.TRS(place, Quaternion.identity, size)
                    * Matrix4x4.Rotate(Quaternion.Euler(0f, spin, 0f)) * own
            });
        }

#if UNITY_EDITOR
        public void SetupInEditor(System.Func<string, GameObject> piece)
        {
            pole = piece("Pole");
            deck = piece("Deck");
            deckLoaded = piece("DeckB");
            brace = piece("Brace");
            ladder = piece("Ladder");
            beam = piece("Beam");
            soil = piece("Soil");
        }
#endif
    }
}
