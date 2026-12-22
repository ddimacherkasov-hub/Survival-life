using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Предложение нового вида «Окрестностей фермы». Работает только с копией сцены Raid_Prototype_Proposal: сама Raid_Prototype и её генератор
    /// не меняются. Кубики остаются невидимыми коллайдерами, всё новое — без коллайдеров, поэтому проходы, добыча и NavMesh прежние.
    /// Исходники моделей и текстур — RaidProps/Farm. Меню: Survival Life → Models → Farm Outskirts Proposal.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string FarmProposalScene = "Assets/_Project/Scenes/Raid_Prototype_Proposal.unity";
        private const string FarmFolder = "Assets/_Project/Art/Models/Props/Farm/";
        private const float FarmGroundSize = 130f; // карта 60 × 60 м и полоса вокруг, которую видит камера у ограды

        [MenuItem("Survival Life/Models/Farm Outskirts Proposal (копия сцены)")]
        public static void DressFarmProposal()
        {
            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(FarmProposalScene))
                AssetDatabase.CopyAsset(ScenePath, FarmProposalScene);
            var scene = EditorSceneManager.OpenScene(FarmProposalScene);
            Transform environment = GameObject.Find("Environment").transform;
            foreach (string old in new[] { "FarmModels", "GroundDecals" })
                if (environment.Find(old))
                    Object.DestroyImmediate(environment.Find(old).gameObject);
            var root = new GameObject("FarmModels").transform;
            root.SetParent(environment, false);

            BuildFarmGround(environment, root);
            BuildFarmBoundary(environment, root);
            BuildFarmYard(environment, root);
            BuildFarmSurroundings(root);
            BuildFarmGrass(root);
            BuildDecalMeshes(environment, PlaceFarmDecals(), FarmFolder + "FarmDecals.asset", FarmDecalMaterial());

            BuildJunkContact(environment, SetSceneLook(environment), FarmFolder + "FarmContact.asset"); // тот же свет, что на Свалке

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Survival Life] Ферма: предложение собрано, моделей " + root.childCount + ".");
        }

        private static GameObject FarmModel(Transform root, string prefab, float x, float z, float yaw, float scale = 1f)
        {
            GameObject model = PlaceJunkModel(root, prefab, FarmFolder + prefab + ".prefab", new Vector3(x, 0f, z), Vector3.back);
            model.transform.rotation = Quaternion.Euler(0f, 180f + yaw, 0f);
            model.transform.localScale = Vector3.one * scale;
            return model;
        }

        // Земля: трава и утоптанная тропа, стерня и пашня за оградой. Прежняя плоскость остаётся коллайдером.
        private static void BuildFarmGround(Transform environment, Transform root)
        {
            Material material = GroundMaterialAsset(FarmFolder + "M_FarmGround.mat", "Ground.shader");
            material.SetTexture("_Earth", GroundTexture(FarmFolder + "Grass.png", true, TextureWrapMode.Repeat, 1024));
            material.SetTexture("_Asphalt", GroundTexture(FarmFolder + "Dirt.png", true, TextureWrapMode.Repeat, 1024));
            material.SetTexture("_Splat", GroundTexture(FarmFolder + "FarmSplat.png", false, TextureWrapMode.Clamp, 1024));
            material.SetVector("_Area", new Vector4(-FarmGroundSize / 2f, -FarmGroundSize / 2f, FarmGroundSize, FarmGroundSize));
            material.SetVector("_Tile", new Vector4(8f, 9f, 0f, 0f));
            material.SetColor("_Tint", new Color(1.12f, 1.11f, 1.04f));
            material.SetColor("_Mud", new Color(0.70f, 0.64f, 0.58f));
            material.SetColor("_Oil", new Color(0.62f, 0.51f, 0.29f)); // на ферме это стерня и солома, не масло
            EditorUtility.SetDirty(material);

            HideJunkBox(JunkChild(environment, "Ground"));
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            Object.DestroyImmediate(ground.GetComponent<Collider>());
            ground.name = "FarmGround";
            ground.transform.SetParent(root, false);
            ground.transform.localScale = new Vector3(FarmGroundSize / 10f, 1f, FarmGroundSize / 10f);
            ground.GetComponent<Renderer>().sharedMaterial = material;
            ground.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ground.isStatic = true;
        }

        // Ограда 61 м: 11 секций на сторону, на юге посередине закрытые ворота (там выход)
        private static void BuildFarmBoundary(Transform environment, Transform root)
        {
            const int sections = 11;
            const float step = 61f / sections;
            string[] kinds = { "Boundary_A", "Boundary_B", "Boundary_A", "Boundary_C" };
            string[] walls = { "Wall_North", "Wall_South", "Wall_East", "Wall_West" };
            for (int w = 0; w < walls.Length; w++)
            {
                Transform wall = JunkChild(environment, walls[w]);
                HideJunkBox(wall);
                bool alongX = w < 2;
                for (int i = 0; i < sections; i++)
                {
                    float s = -30.5f + step * (i + 0.5f);
                    string kind = w == 1 && i == sections / 2 ? "BoundaryGate" : kinds[(i * 3 + w * 2 + i / 4) % kinds.Length];
                    GameObject model = FarmModel(root, kind, alongX ? s : wall.position.x, alongX ? wall.position.z : s, alongX ? 0f : 90f);
                    model.transform.localScale = new Vector3(step / 6.1f, 1f, 1f);
                }
            }
            foreach (float x in new[] { -30f, 30f })
                foreach (float z in new[] { -30f, 30f })
                    FarmModel(root, "BoundaryCorner", x, z, 0f);
        }

        private static void BuildFarmYard(Transform environment, Transform root)
        {
            foreach (string box in new[] { "Barn_Wall_A", "Barn_Wall_B", "Fence" })
                HideJunkBox(JunkChild(environment, box));
            FarmModel(root, "Barn_A", 10f, 8f, 0f);
            FarmModel(root, "Barn_B", 15f, 3f, 90f);
            FarmModel(root, "FarmFence", -12f, -6f, 0f);
        }

        // За оградой: игрок сюда не попадает, но камера это видит. С юга и запада (ближе к камере) только низкое, чтобы не закрывать бой.
        private static void BuildFarmSurroundings(Transform root)
        {
            var rng = new System.Random(2218);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            FarmModel(root, "House", -8f, 38f, 0f);
            FarmModel(root, "WindPump", 36f, 15f, 20f);
            FarmModel(root, "Tractor", 34.5f, -3f, 35f);
            FarmModel(root, "Scarecrow", 14f, 33.2f, 25f);
            FarmModel(root, "Mailbox", 3.9f, -32.2f, 0f);
            foreach (var (kind, x, z, size) in new[]
                     {
                         ("Tree_A", 1.5f, 36f, 1f), ("Tree_B", -17.5f, 34.5f, 0.95f), ("Tree_A", -25f, 37f, 1.1f), ("Tree_C", -20f, 40f, 1f), ("Tree_B", 5f, 42f, 1.1f), ("Tree_A", -31f, 34f, 0.9f),
                         ("Tree_B", 35f, 27f, 1f), ("Tree_A", 40f, 33f, 1.1f), ("Tree_C", 34.5f, -14f, 1f), ("Tree_A", 36f, -24f, 1f), ("Tree_B", 41f, -29f, 1.1f),
                     })
                FarmModel(root, kind, x, z, R(0f, 360f), size);
            foreach (var (x, z) in new[] { (33.5f, 6f), (37f, 4f), (34f, 21f), (39f, 9f), (41f, -8f), (38f, -17f), (33.5f, -9f), (43f, 20f) })
                FarmModel(root, "HayBale", x, z, R(0f, 180f));
            // Кукуруза: на севере поле, на юге два ряда вдоль ограды
            for (float x = 10.5f; x < 32f; x += 2.9f)
                for (float z = 34.5f; z < 44f; z += 1.5f)
                    FarmModel(root, "Corn", x + R(-0.1f, 0.1f), z, rng.Next(2) * 180f, R(0.92f, 1.08f));
            for (float x = -28f; x < -8f; x += 2.9f)
                for (float z = -37.5f; z < -34f; z += 1.5f)
                    FarmModel(root, "Corn", x, z, rng.Next(2) * 180f, R(0.75f, 0.9f));
            for (int i = 0; i < 26; i++)
            {
                float s = R(-30f, 30f), d = R(31.8f, 35f);
                Vector2 p = (i % 4) switch { 0 => new Vector2(s, d), 1 => new Vector2(d, s), 2 => new Vector2(-d, s), _ => new Vector2(s, -d) };
                if (Mathf.Abs(p.x) > 4f || p.y > 0f)
                    FarmModel(root, "Bush", p.x, p.y, R(0f, 360f), R(0.7f, 1.05f));
            }
        }

        // Пучки травы 20–45 см: стоят у ограды, забора и сарая и редко по двору. Через них ходят, коллайдеров нет.
        private static void BuildFarmGrass(Transform root)
        {
            var rng = new System.Random(505);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            void Clump(float x, float z) => FarmModel(root, rng.NextDouble() < 0.65 ? "GrassGreen" : "GrassDry", x, z, R(0f, 360f), R(0.8f, 1.3f));
            for (float s = -28.5f; s < 28.5f; s += R(1.1f, 2.6f))
            {
                Clump(s, R(28.6f, 29.3f));
                Clump(R(28.6f, 29.3f), s);
                Clump(R(-29.3f, -28.6f), s);
                if (Mathf.Abs(s) > 3.5f)
                    Clump(s, R(-29.3f, -28.6f));
            }
            for (int i = 0; i < 14; i++)
                Clump(R(-19f, -5f), -6f + (rng.Next(2) * 2 - 1) * R(0.35f, 0.9f));
            for (int i = 0; i < 12; i++)
                Clump(R(5f, 15.5f), R(8.5f, 9.4f));
            for (int i = 0; i < 90; i++)
            {
                float x = R(-28f, 28f), z = R(-28f, 28f);
                bool road = Mathf.Abs(x) < 3f && z < 3f, barn = x > 3f && x < 16f && z > -3f && z < 9f;
                if (!road && !barn)
                    for (int j = rng.Next(1, 4); j > 0; j--)
                        Clump(x + R(-0.6f, 0.6f), z + R(-0.6f, 0.6f));
            }
        }

        private static Material FarmDecalMaterial()
        {
            Material material = GroundMaterialAsset(FarmFolder + "M_FarmDecals.mat", "GroundDecal.shader");
            material.SetTexture("_BaseMap", GroundTexture(FarmFolder + "FarmDecals.png", true, TextureWrapMode.Clamp, 1024));
            EditorUtility.SetDirty(material);
            return material;
        }

        // Ячейки FarmDecals.png: 0–1 солома, 2–3 листья, 4–5 трава, 6–7 цветы
        private static List<GroundDecal> PlaceFarmDecals()
        {
            var rng = new System.Random(918);
            var list = new List<GroundDecal>();
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            void Add(float x, float z, float size, int cell) => list.Add(new GroundDecal
            {
                Position = new Vector2(x, z), Size = Vector2.one * size, Angle = R(0f, 360f),
                Uv = new Rect(cell % 4 * 0.25f + 0.002f, cell / 4 * 0.25f + 0.002f, 0.246f, 0.246f), Color = Color.white * R(0.88f, 1.08f) + new Color(0f, 0f, 0f, 1f),
            });
            for (int i = 0; i < 34; i++)
                Add(R(6f, 14.3f), R(-1f, 7.5f), R(1.2f, 2.4f), rng.Next(2));
            foreach (var (x, z) in new[] { (1.5f, 29f), (-17f, 28.6f), (-25f, 28.5f), (28.6f, 26f), (28.7f, -22f), (28.4f, -14f), (-8f, 28.8f) })
                for (int i = 0; i < 7; i++)
                    Add(x + R(-3f, 3f), z + R(-4f, 0.3f), R(1.2f, 2.2f), 2 + rng.Next(2));
            for (int i = 0; i < 230; i++)
            {
                float x = R(-29f, 29f), z = R(-29f, 29f);
                bool road = Mathf.Abs(x) < 2.6f && z < 3f, barn = x > 4f && x < 15f && z > -2f && z < 8f;
                if (!road && !barn)
                    Add(x, z, R(1.1f, 2.2f), rng.NextDouble() < 0.62 ? 4 + rng.Next(2) : rng.NextDouble() < 0.7 ? 6 + rng.Next(2) : 2 + rng.Next(2));
            }
            return list;
        }
    }
}
