using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Camp;
using SurvivalLife.Enemies;
using SurvivalLife.Raid;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// «Вечерний рейс» — финал «Списка Элиаса» (<see cref="CityList"/>): фонарь у причала, кран с контейнером у восточных мостков, две сети,
    /// лодка и места, откуда лезут. Собирает <see cref="BuildCityList"/>. Бой идёт на средней крыше «Причала».
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        // Контейнер висит у самого входа на крышу: в сухом городе по дну его иначе обошли бы
        private static readonly Vector3 EveningCrane = new Vector3(-37.4f, 0f, -9f), EveningDrop = new Vector3(-48.6f, 0f, -5f), EveningCrowd = new Vector3(-70.7f, 0f, 3.8f),
            EveningLantern = new Vector3(-66f, 0f, 4.7f);

        private static void ListEvening(Transform root, CityList list)
        {
            Transform evening = new GameObject("Evening").transform, crane = new GameObject("EveningCrane").transform;
            evening.SetParent(root, false);
            crane.SetParent(root, false);
            var p = new CityList.EveningParts { root = evening.gameObject, crane = crane.gameObject, roof = CityRoofs[4], deck = BoatDeck };

            // Фонарь у причала: столб, короб и стекло
            Material iron = GetOrCreateMaterial("CityCradleRope", new Color(0.20f, 0.20f, 0.21f));
            var lamp = new GameObject("PierLantern");
            lamp.transform.SetParent(evening, false);
            lamp.transform.position = EveningLantern;
            MilBulb(lamp.transform, new Vector3(0f, 0.1f, 0f), new Vector3(0.62f, 0.2f, 0.62f), iron);
            MilBulb(lamp.transform, new Vector3(0f, 1.05f, 0f), new Vector3(0.13f, 1.8f, 0.13f), iron);
            MilBulb(lamp.transform, new Vector3(0f, 1.98f, 0f), new Vector3(0.66f, 0.08f, 0.66f), iron);
            EveningLamp(lamp.transform, 2.02f, 1.25f);
            Solid(lamp.transform, "Block", EveningLantern, new Vector3(0.7f, 2.4f, 0.7f), 0f);
            p.light = EveningLight(lamp.transform, EveningLantern + new Vector3(0f, 2.55f, -0.6f), 17f, 7f);
            // Ореол гаснет вместе со светом
            Burning(ChildSystem(p.light.transform, "Halo"), "M_FX_FlareGlow", 0.5f, 8f, new Vector2(1.9f, 2.3f), new Color(1f, 0.62f, 0.22f, 0.3f), 0f, 0f, false);
            p.lantern = lamp.AddComponent<HoldSpot>().SetupInEditor(2.5f, 2.2f, 3.2f, 0f, true, 4.4f, "ui.raid.evening_light", "", new Vector3(0f, 0f, -1.3f));

            // Кто где стоит. Порядок помощников: Марта, Лукас, Гордон, Ирэн
            p.helpers = new[]
            {
                Roofer("", -69.2f, 1.2f, 190f, WorkPose.Heal), Roofer("", -73.6f, -17f, 150f), Roofer("", -53f, -1.9f, 120f), Roofer("", -63.4f, 1.5f, 70f),
            };
            p.travellers = new[] { Roofer("Tina", -71.6f, 3.6f, 200f), Roofer("Leo", -70.6f, 4.5f, 170f), Roofer("June", -69.7f, 3.5f, 160f) };
            p.ada = Roofer("", AdaPlace.x + 1.5f, AdaPlace.z - 1.8f, 205f); // рядом с её запиской, а не на ней
            p.crowd = Mark(evening, "Crowd", EveningCrowd, 0f);
            // Их вещи у бортика
            MilLoose(evening, "Quarry/Sacks", EveningCrowd + new Vector3(-2.3f, 0f, 1.1f), 100f, 0.8f);

            HoldSpot Help(string name, Vector3 at, string start) =>
                Mark(evening, name, at, 0f).gameObject.AddComponent<HoldSpot>().SetupInEditor(1.2f, 2.1f, 3f, 0f, true, 3.8f, start);
            p.heal = Help("MartaHelp", new Vector3(-69f, 0f, 0f), "ui.raid.evening_heal");
            p.drop = Help("GordonHelp", new Vector3(-53.6f, 0f, -3.4f), "ui.raid.evening_sign");
            p.flood = Help("IreneHelp", new Vector3(-63.6f, 0f, 0.2f), "ui.raid.evening_call");
            p.netSpots = new[] { Help("NetSouth", new Vector3(-68f, 0f, -17f), "ui.raid.evening_net"), Help("NetWest", new Vector3(-83f, 0f, -7f), "ui.raid.evening_net") };
            p.netWalls = new[] { EveningNet(evening, new Vector3(-68f, 0f, -20.1f), 0f), EveningNet(evening, new Vector3(-86.1f, 0f, -7f), 90f) };
            p.bridges = new[] { new Vector3(-68f, 0f, -20f), new Vector3(-86f, 0f, -7f), new Vector3(-50f, 0f, -5f) };
            p.climbs = new[]
            {
                new Vector3(-80f, 0f, -38f), new Vector3(-57.5f, 0f, -46f), new Vector3(-70f, 0f, -44f),
                new Vector3(-104f, 0f, -6f), new Vector3(-113f, 0f, -12f), new Vector3(-109f, 0f, -4f),
                new Vector3(-22f, 0f, -9f), new Vector3(-27f, 0f, -14f), new Vector3(-19f, 0f, -3f),
            };
            p.dryWay = new Vector3(-69f, 0f, -92f);

            EveningContainer(crane, p);
            EveningBoat(evening, p);
            Transform splash = Mark(evening, "Climb", Vector3.zero, 0f);
            p.splash = WaterSplash(splash);
            p.surge = AssetDatabase.LoadAssetAtPath<FerryWave>(CityFolder + "FerryWave.prefab");
            p.diver = AssetDatabase.LoadAssetAtPath<ZombieAI>("Assets/_Project/Prefabs/P_Zombie_Diver.prefab");
            p.waves = new[]
            {
                new CityList.EveningWave { walkers = 12, runners = 5, sides = new[] { 0, 2 }, every = 1.1f },
                new CityList.EveningWave { walkers = 13, runners = 7, sides = new[] { 1, 0 }, every = 0.95f },
                new CityList.EveningWave { walkers = 16, runners = 6, divers = 1, sides = new[] { 0, 1, 2 }, every = 1f },
            };
            list.SetupEveningInEditor(p);
        }

        /// <summary>Сам фонарь — та же модель, что у Паромщика: такие висят на всех лодках «Причала».</summary>
        private static void EveningLamp(Transform parent, float bottom, float height)
        {
            MeshFilter part = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/Models/Props/Trophies/trophy_flooded_city.fbx").GetComponentInChildren<MeshFilter>();
            var look = new GameObject("Lamp", typeof(MeshFilter), typeof(MeshRenderer));
            look.transform.SetParent(parent, false);
            look.transform.rotation = Quaternion.Euler(0f, 25f, 0f) * part.transform.rotation;
            look.transform.localScale = part.transform.lossyScale;
            look.GetComponent<MeshFilter>().sharedMesh = part.sharedMesh;
            look.GetComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Models/Props/Trophies/M_home_ferryman.mat");
            look.transform.localScale *= height / BoundsOf(look).size.y;
            Bounds size = BoundsOf(look);
            look.transform.position += parent.position + Vector3.up * bottom - new Vector3(size.center.x, size.min.y, size.center.z);
        }

        private static Light EveningLight(Transform parent, Vector3 at, float range, float power)
        {
            var go = new GameObject("Glow");
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.76f, 0.42f);
            light.range = range;
            light.intensity = power;
            light.shadows = LightShadows.None;
            return light;
        }

        /// <summary>Сеть Лукаса поперёк мостков: два кола, верёвки крест-накрест, поплавки по верху. Пули сквозь неё летят, ходить нельзя.</summary>
        private static GameObject EveningNet(Transform root, Vector3 at, float yaw)
        {
            Material wood = GetOrCreateMaterial("CityCradleWood", new Color(0.60f, 0.44f, 0.27f)), rope = GetOrCreateMaterial("CityNetRope", new Color(0.86f, 0.77f, 0.55f)),
                cork = GetOrCreateMaterial("CityNetFloat", new Color(0.92f, 0.42f, 0.13f));
            var net = new GameObject("LucasNet") { layer = 2 };
            net.transform.SetParent(root, false);
            const float half = 2f, tall = 1.9f;
            void Part(Vector3 a, Vector3 b, float thick, Material material)
            {
                Renderer line = MilBulb(net.transform, Vector3.zero, new Vector3(thick, (b - a).magnitude, thick), material);
                line.transform.localPosition = (a + b) * 0.5f;
                line.transform.localRotation = Quaternion.FromToRotation(Vector3.up, b - a);
            }
            foreach (float x in new[] { -half, half })
                Part(new Vector3(x, 0f, 0f), new Vector3(x, tall + 0.35f, 0f), 0.16f, wood);
            Part(new Vector3(-half, tall, 0f), new Vector3(half, tall, 0f), 0.07f, rope);
            Part(new Vector3(-half, 0.12f, 0f), new Vector3(half, 0.12f, 0f), 0.07f, rope);
            // Ромбы: нити под 45° в обе стороны, обрезаны рамкой
            for (float c = -half - tall + 0.4f; c < half; c += 0.44f)
                foreach (float way in new[] { 1f, -1f })
                {
                    float from = Mathf.Max(-half, c), to = Mathf.Min(half, c + tall - 0.12f);
                    if (to - from > 0.1f)
                        Part(new Vector3(from * way, 0.12f + from - c, 0f), new Vector3(to * way, 0.12f + to - c, 0f), 0.035f, rope);
                }
            for (int i = 0; i < 5; i++)
                MilBulb(net.transform, Vector3.zero, Vector3.one * 0.2f, cork).transform.localPosition = new Vector3(-1.6f + i * 0.8f, tall + 0.05f, 0f);
            CombineIntoOne(net, "EveningNet");
            net.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            Solid(net.transform, "Block", at, new Vector3(4.6f, 2f, 0.7f), yaw);
            foreach (Transform part in net.GetComponentsInChildren<Transform>())
                part.gameObject.layer = 2; // Ignore Raycast: стрелять сквозь сеть можно
            return net;
        }

        /// <summary>Много брусков — одна модель: кадр на телефоне легче. Материал — подмешами.</summary>
        private static void CombineIntoOne(GameObject root, string name)
        {
            string path = CityFolder + name + ".asset";
            MeshFilter[] parts = root.GetComponentsInChildren<MeshFilter>();
            var paints = parts.Select(m => m.GetComponent<Renderer>().sharedMaterial).Distinct().ToList();
            var layers = new List<CombineInstance>();
            foreach (Material paint in paints)
            {
                var layer = new Mesh();
                layer.CombineMeshes(parts.Where(m => m.GetComponent<Renderer>().sharedMaterial == paint)
                    .Select(m => new CombineInstance { mesh = m.sharedMesh, transform = root.transform.worldToLocalMatrix * m.transform.localToWorldMatrix }).ToArray(), true);
                layers.Add(new CombineInstance { mesh = layer });
            }
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool made = mesh == null;
            mesh = made ? new Mesh { name = name } : mesh;
            mesh.Clear();
            mesh.CombineMeshes(layers.ToArray(), false, false);
            mesh.RecalculateBounds();
            if (made)
                AssetDatabase.CreateAsset(mesh, path);
            EditorUtility.SetDirty(mesh);
            foreach (MeshFilter part in parts)
                Object.DestroyImmediate(part.gameObject);
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            root.AddComponent<MeshRenderer>().sharedMaterials = paints.ToArray();
        }

        /// <summary>Кран на крыше мастерской, стрела к мосткам, на тросах контейнер.</summary>
        private static void EveningContainer(Transform root, CityList.EveningParts p)
        {
            GameObject crane = MilLoose(root, "JunkHeavy/Crane", EveningCrane, 0f, CraneScale);
            Vector3 want = EveningDrop - EveningCrane;
            var points = CranePoints(crane);
            Vector3 tip = points.OrderByDescending(v => v.x * v.x + v.z * v.z).First();
            float turn = Vector3.SignedAngle(new Vector3(tip.x, 0f, tip.z), new Vector3(want.x, 0f, want.z), Vector3.up);
            crane.transform.rotation = Quaternion.Euler(0f, turn, 0f) * crane.transform.rotation;
            Solid(root, "CraneBase", EveningCrane, new Vector3(4.4f, 3f, 4.4f), turn);
            // Нижний пояс стрелы над контейнером; магнит на тросе ниже неё не считаем
            List<Vector3> jib = CranePoints(crane).Where(v => (new Vector3(v.x, 0f, v.z) - new Vector3(want.x, 0f, want.z)).sqrMagnitude < 0.8f).ToList();
            float hook = jib.Count > 0 ? jib.Min(v => v.y) + 0.15f : 7f;

            Transform box = new GameObject("Container").transform;
            box.SetParent(root, false);
            box.position = EveningDrop + Vector3.up * Mathf.Min(4.4f, hook - 2.6f);
            GameObject model = MilLoose(box, "Container40/Container40_Harbor", box.position, 0f, 0.6f);
            foreach (Collider solid in model.GetComponentsInChildren<Collider>())
                Object.DestroyImmediate(solid);
            Bounds size = BoundsOf(model);
            Material steel = GetOrCreateMaterial("CityCradleRope", new Color(0.20f, 0.20f, 0.21f));
            var ropes = new GameObject("Ropes");
            ropes.transform.SetParent(box, false);
            foreach (float z in new[] { -1f, 1f })
            {
                Vector3 low = new Vector3(EveningDrop.x, size.max.y, EveningDrop.z + z * size.extents.z * 0.7f), top = new Vector3(EveningDrop.x, hook, EveningDrop.z);
                Renderer rope = MilBulb(ropes.transform, (low + top) * 0.5f - box.position, new Vector3(0.06f, (top - low).magnitude, 0.06f), steel);
                rope.transform.rotation = Quaternion.FromToRotation(Vector3.up, top - low);
            }
            p.container = box;
            p.ropes = ropes;
            var block = new GameObject("ContainerBlock");
            block.transform.SetParent(root, false);
            Solid(block.transform, "Block", EveningDrop, new Vector3(size.size.x, 1.6f, size.size.z), 0f);
            p.block = block;
        }

        private static List<Vector3> CranePoints(GameObject crane)
        {
            var points = new List<Vector3>();
            foreach (MeshFilter filter in crane.GetComponentsInChildren<MeshFilter>())
                points.AddRange(filter.sharedMesh.vertices.Select(v => filter.transform.TransformPoint(v) - crane.transform.position));
            return points;
        }

        /// <summary>Лодка за последними: тот же корпус, что у катера роты, но светлый и без пулемёта и прожектора, с фонарём и кругом на борту.</summary>
        private static void EveningBoat(Transform root, CityList.EveningParts p)
        {
            p.boatWay = new[] { new Vector3(-16f, 0f, 34f), new Vector3(-46f, 0f, 11.5f), new Vector3(-70.6f, 0f, 8.7f) };
            Transform boat = new GameObject("PierBoat").transform;
            boat.SetParent(root, false);
            GameObject look = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(BoatPath), boat);
            look.name = "Hull";
            if (BoundsOf(look).size.x > BoundsOf(look).size.z)
                look.transform.rotation = Quaternion.Euler(0f, 90f, 0f) * look.transform.rotation;
            look.transform.localScale *= BoatLength / BoundsOf(look).size.z;
            Bounds box = BoundsOf(look);
            look.transform.position -= new Vector3(box.center.x, box.min.y + 0.25f, box.center.z);
            const string path = CityFolder + "M_PierBoat.mat";
            var paint = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (paint == null)
            {
                paint = new Material(BoatMaterial());
                AssetDatabase.CreateAsset(paint, path);
            }
            paint.SetColor("_BaseColor", new Color(1.35f, 1.7f, 1.8f));
            EditorUtility.SetDirty(paint);
            foreach (Renderer r in look.GetComponentsInChildren<Renderer>())
                r.sharedMaterials = Enumerable.Repeat(paint, r.sharedMaterials.Length).ToArray();
            EveningLight(boat, new Vector3(0f, 2.6f, 2.2f), 13f, 5f);
            BoatWake(boat);
            p.boat = boat;
        }

        // ---------- Ракетница ----------

        private static void Burning(ParticleSystem fire, string material, float life, float rate, Vector2 size, Color color, float speed, float fall, bool world)
        {
            WaterParticles(fire, LoadEffectMaterial(material), 40, false);
            var main = fire.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = world ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.startLifetime = life;
            main.startSpeed = speed;
            main.gravityModifier = fall;
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startColor = color;
            var emission = fire.emission;
            emission.rateOverTime = rate;
        }

        /// <summary>Подарок за бой: свой сброс поближе к герою, огонёк и значок. Готовые ассеты не переписывает, кроме огонька.</summary>
        private static void BuildFlareGun()
        {
            const string icon = "Assets/_Project/Art/UI/Icons/Items/flare_gun.png", look = "Assets/_Project/Prefabs/Effects/FX_Flare.prefab",
                dropPath = "Assets/_Project/Data/RaidEvents/RV_FlareDrop.asset", path = "Assets/_Project/Resources/" + FlareGunSettings.ResourcePath + ".asset";
            EventIcon(icon);
            var usual = AssetDatabase.LoadAssetAtPath<SupplyDropEvent>("Assets/_Project/Data/RaidEvents/RV_SupplyDrop.asset");
            var drop = AssetDatabase.LoadAssetAtPath<SupplyDropEvent>(dropPath);
            if (drop == null)
            {
                drop = Object.Instantiate(usual); // в список случайных событий не попадает: зовёт только ракетница
                drop.name = "RV_FlareDrop";
                drop.id = "flare_drop";
                drop.devName = "Ящик по ракете";
                drop.distance = new Vector2(9f, 16f);
                drop.crowd = 6;
                AssetDatabase.CreateAsset(drop, dropPath);
            }

            var flare = new GameObject("FX_Flare");
            var glow = new GameObject("Glow").AddComponent<Light>();
            glow.transform.SetParent(flare.transform, false);
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.26f, 0.18f);
            glow.range = 32f;
            glow.intensity = 26f;
            glow.shadows = LightShadows.None;
            ParticleSystem smoke = ChildSystem(flare.transform, "Smoke");
            WaterParticles(smoke, LoadEffectMaterial("M_FX_Smoke"), 90, false);
            var main = smoke.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 2.6f;
            main.startSpeed = 0.2f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1f);
            main.startColor = new Color(1f, 0.45f, 0.38f, 0.75f);
            var emission = smoke.emission;
            emission.rateOverTime = 9f;
            emission.rateOverDistance = 5f;
            Grow(smoke, 0.5f, 1.6f);
            var fade = smoke.colorOverLifetime;
            fade.enabled = true;
            fade.color = Fade(1f, 0.2f, 0f);
            // Ореол, мерцает. И искры вниз
            Burning(ChildSystem(flare.transform, "Halo"), "M_FX_FlareGlow", 0.25f, 14f, new Vector2(3.4f, 4.4f), new Color(1f, 0.16f, 0.1f, 0.4f), 0f, 0f, false);
            Burning(ChildSystem(flare.transform, "Core"), "M_FX_FlareGlow", 0.14f, 24f, new Vector2(1f, 1.3f), new Color(1f, 0.8f, 0.7f, 1f), 0f, 0f, false);
            Burning(ChildSystem(flare.transform, "Star"), "M_FX_Flash", 0.16f, 12f, new Vector2(1.6f, 2.4f), new Color(1f, 0.5f, 0.4f, 0.8f), 0f, 0f, false);
            Burning(ChildSystem(flare.transform, "Sparks"), "M_FX_FlareGlow", 0.7f, 26f, new Vector2(0.14f, 0.26f), new Color(1f, 0.5f, 0.3f, 1f), 1.6f, 0.8f, true);
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(flare, look);
            Object.DestroyImmediate(flare);

            var settings = AssetDatabase.LoadAssetAtPath<FlareGunSettings>(path);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<FlareGunSettings>();
                AssetDatabase.CreateAsset(settings, path);
            }
            settings.drop = drop;
            settings.height = 5f; // выше камера рейда не видит
            settings.icon = AssetDatabase.LoadAssetAtPath<Sprite>(icon);
            settings.flare = saved;
            EditorUtility.SetDirty(settings);
        }
    }
}
