using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Camp;
using SurvivalLife.Enemies;
using SurvivalLife.Raid;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Вторая половина «Списка Элиаса»: кран с люлькой Гордона в порту, клетка Ирэн на плотине, насосная с письмом Бенно в тоннеле.
    /// Собирает <see cref="BuildCityList"/>.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        // Кран на свободном месте контейнерного двора, стрела к западу. Клетка у катера на виду: к северу от дороги светит прожектор
        private static readonly Vector3 CranePlace = new Vector3(115.3f, 0f, -50.4f), CraneDynamo = new Vector3(109.4f, 0f, -52.6f), CagePlace = new Vector3(-86f, 0f, 88f),
            CageKeyPlace = new Vector3(-4f, 0f, 73f), BennoPlace = new Vector3(0.6f, 0f, TunnelZ + 22.4f);
        private const float CraneScale = 0.85f, CraneYaw = 206f, CradleSize = 2.5f, CradleOut = 6.5f;

        private static void ListCrane(Transform root, CityList list)
        {
            Transform port = new GameObject("Port").transform;
            port.SetParent(root, false);
            GameObject crane = MilLoose(port, "JunkHeavy/Crane", CranePlace, 0f, CraneScale);
            crane.transform.rotation = Quaternion.Euler(0f, CraneYaw, 0f) * crane.transform.rotation;
            Solid(port, "CraneBase", CranePlace, new Vector3(4.4f, 3f, 4.4f), CraneYaw);
            Vector3 hook = CraneHook(crane);

            // Люлька: настил, перила с трёх сторон, четыре троса к крюку
            Material wood = GetOrCreateMaterial("CityCradleWood", new Color(0.60f, 0.44f, 0.27f)), paint = GetOrCreateMaterial("CityCradlePaint", new Color(0.90f, 0.62f, 0.14f)),
                steel = GetOrCreateMaterial("CityCradleRope", new Color(0.20f, 0.20f, 0.21f));
            Transform cradle = new GameObject("Cradle").transform;
            cradle.SetParent(port, false);
            cradle.SetPositionAndRotation(new Vector3(hook.x, 0.2f, hook.z), Quaternion.Euler(0f, 20f, 0f));
            const float half = CradleSize * 0.5f;
            void Part(string name, Vector3 at, Vector3 size, Material material)
            {
                GameObject box = CreateBox(name, Vector3.zero, size, material, cradle);
                Object.DestroyImmediate(box.GetComponent<Collider>());
                box.isStatic = false;
                box.transform.localPosition = at;
                box.transform.localRotation = Quaternion.identity;
            }
            for (int i = 0; i < 5; i++)
                Part("Plank", new Vector3((i - 2) * CradleSize * 0.2f, -0.05f, 0f), new Vector3(CradleSize * 0.18f, 0.1f, CradleSize), wood);
            foreach (float side in new[] { -1f, 1f })
            {
                Part("Beam", new Vector3(0f, -0.14f, side * half * 0.8f), new Vector3(CradleSize, 0.1f, 0.16f), paint);
                Part("Rail", new Vector3(side * half, 0.95f, 0f), new Vector3(0.09f, 0.09f, CradleSize), paint);
            }
            Part("Rail", new Vector3(0f, 0.95f, half), new Vector3(CradleSize, 0.09f, 0.09f), paint);
            var ropes = new List<Transform>();
            foreach (var (x, z) in new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) })
            {
                Part("Post", new Vector3(x * half, 0.48f, z * half), new Vector3(0.1f, 0.96f, 0.1f), paint);
                Transform rope = new GameObject("Rope").transform; // растягивается вверх от угла к крюку
                rope.SetParent(cradle, false);
                rope.localPosition = new Vector3(x * half, 0f, z * half);
                rope.localRotation = Quaternion.identity;
                GameObject line = CreateBox("Line", Vector3.zero, new Vector3(0.05f, 1f, 0.05f), steel, rope);
                Object.DestroyImmediate(line.GetComponent<Collider>());
                line.isStatic = false;
                line.transform.localPosition = Vector3.up * 0.5f;
                line.transform.localRotation = Quaternion.identity;
                ropes.Add(rope);
            }

            var engine = new GameObject("Winch");
            engine.transform.SetParent(port, false);
            engine.transform.position = CraneDynamo;
            Transform body = new GameObject("Body").transform;
            body.SetParent(engine.transform, false);
            MilLoose(body, Ml + "Dynamo", CraneDynamo);
            Solid(engine.transform, "Block", CraneDynamo, new Vector3(3.5f, 1.8f, 1.7f), 0f);
            HoldSpot spot = engine.AddComponent<HoldSpot>().SetupInEditor(4f, 2.6f, 3.6f, 26f, false, 3.1f, "ui.raid.gordon_engine", "ui.raid.lower_lost", new Vector3(0f, 0f, -1.4f));

            list.SetupPortInEditor(cradle, ropes.ToArray(), Mathf.Min(4.2f, hook.y - 2.4f), 0.2f, hook.y, spot, body, new Vector3(88f, 0f, -52f), Roofer("", -56f, -36f, 230f, WorkPose.Repair),
                AssetDatabase.LoadAssetAtPath<ZombieAI>("Assets/_Project/Prefabs/P_Zombie_Drowned.prefab"), AssetDatabase.LoadAssetAtPath<ZombieAI>("Assets/_Project/Prefabs/P_Zombie_Runner.prefab"),
                new[] { new Vector3(94f, 0f, -50f), new Vector3(104.6f, 0f, -26f), new Vector3(131f, 0f, -55f), new Vector3(114f, 0f, -33f), new Vector3(95f, 0f, -32f) });
        }

        /// <summary>Где тросы цепляются за стрелу: между башней и магнитом, у нижнего пояса стрелы.</summary>
        private static Vector3 CraneHook(GameObject crane)
        {
            var points = new List<Vector3>();
            foreach (MeshFilter filter in crane.GetComponentsInChildren<MeshFilter>())
                points.AddRange(filter.sharedMesh.vertices.Select(v => filter.transform.TransformPoint(v) - crane.transform.position));
            Vector3 tip = points.OrderByDescending(p => p.x * p.x + p.z * p.z).First();
            tip.y = 0f;
            Vector3 at = tip.normalized * CradleOut;
            float low = points.Where(p => (new Vector3(p.x, 0f, p.z) - at).sqrMagnitude < 1.4f).Min(p => p.y);
            return crane.transform.position + at + Vector3.up * (low + 0.15f);
        }

        private static void Solid(Transform root, string name, Vector3 at, Vector3 size, float yaw)
        {
            var block = new GameObject(name);
            block.transform.SetParent(root, false);
            block.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            var box = block.AddComponent<BoxCollider>();
            box.center = Vector3.up * size.y * 0.5f;
            box.size = size;
            var hole = block.AddComponent<NavMeshObstacle>();
            hole.center = box.center;
            hole.size = size;
            hole.carving = true;
        }

        // ---------- Клетка ----------

        private static void ListCage(Transform root, CityList list)
        {
            Transform dam = new GameObject("Dam").transform;
            dam.SetParent(root, false);
            const float half = 2f;
            Transform door = null;
            // Решётка 4 м с каждой стороны, дверь — к югу, к герою и к камере
            foreach (var (x, z, yaw) in new[] { (0f, half, 180f), (-half, 0f, 90f), (half, 0f, 270f), (0f, -half, 180f) })
            {
                Vector3 at = CagePlace + new Vector3(x, 0f, z);
                Transform side = new GameObject(z < 0f ? "Door" : "Side").transform;
                side.SetParent(dam, false);
                side.position = z < 0f ? at + Vector3.left * half : at; // дверь ходит вокруг западного края
                MilLoose(side, Ml + "CellA", at, yaw);
                Solid(side, "Bars", at, new Vector3(4f, 3f, 0.4f), yaw);
                side.localScale = new Vector3(1f, 0.62f, 1f); // ниже, чтобы Ирэн было видно сверху
                if (z < 0f)
                    door = side;
            }
            var latch = new GameObject("Latch");
            latch.transform.SetParent(dam, false);
            latch.transform.position = CagePlace + new Vector3(0f, 0f, -half - 0.4f);
            HoldSpot spot = latch.AddComponent<HoldSpot>().SetupInEditor(1.6f, 2.2f, 3.2f, 0f, false, 3.2f, "", "", new Vector3(0f, 0f, -0.8f));

            var key = new GameObject("CageKey");
            key.transform.SetParent(dam, false);
            key.transform.position = CageKeyPlace;
            var look = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(StashKeyPrefabPath), key.transform);
            look.transform.localPosition = Vector3.up * 0.4f;
            foreach (Collider solid in look.GetComponentsInChildren<Collider>())
                Object.DestroyImmediate(solid);
            GroundItemsMenu.AddHalo(key.transform);
            list.SetupDamInEditor(Mark(dam, "IrenePlace", CagePlace + new Vector3(0.7f, 0f, 0.7f), 200f), Roofer("", -70f, -48f, 150f), door, spot, key.transform, CageKeyPlace);
        }

        // ---------- Насосная ----------

        /// <summary>Свеча у письма: в тёмном тоннеле без неё его не разглядеть.</summary>
        private static void Candle(Transform parent, Vector3 at)
        {
            Material wax = GetOrCreateMaterial("CandleWax", new Color(0.86f, 0.80f, 0.66f)), flame = GetOrCreateUnlitMaterial("CandleFlame", new Color(1f, 0.78f, 0.35f));
            foreach (var (x, z, h) in new[] { (0f, 0f, 0.34f), (0.2f, 0.1f, 0.22f), (-0.08f, 0.2f, 0.16f) })
            {
                MilBulb(parent, at + new Vector3(x, h * 0.5f, z), new Vector3(0.13f, h, 0.13f), wax);
                MilBulb(parent, at + new Vector3(x, h + 0.06f, z), new Vector3(0.06f, 0.12f, 0.06f), flame);
            }
            var go = new GameObject("CandleLight");
            go.transform.SetParent(parent, false);
            go.transform.position = at + new Vector3(0.1f, 1.1f, -0.2f);
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.72f, 0.42f);
            light.range = 6f;
            light.intensity = 3f;
            light.shadows = LightShadows.None;
        }

        private static void ListPump(Transform root, CityList list)
        {
            Transform benno = new GameObject("Benno").transform;
            benno.SetParent(root, false);
            benno.position = BennoPlace;
            MilLoose(benno, "Hospital/BodyBag", BennoPlace + new Vector3(0.4f, 0f, 1.5f), 95f);
            Transform page = CityPage(benno, "Letter", BennoPlace, 0.45f).transform;
            Candle(benno, BennoPlace + new Vector3(-0.8f, 0f, 0.7f));
            list.SetupTunnelInEditor(benno, page, Mark(root, "TunnelMark", CityTunnelGate, 0f));
        }
    }
}
