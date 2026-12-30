using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Combat;
using SurvivalLife.Enemies;
using SurvivalLife.Raid;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Кто живёт в Затопленном городе: зомби по районам, утопленники на дне (<see cref="DrownedSpot"/>), водолазы в порту, остатки роты
    /// на плотине и её катер (<see cref="PatrolBoat"/>). На крышах «Причала» никого: там мирные люди.
    /// Зовёт <c>CreateFloodedCityScene</c>.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private static ZombieZoneSpawner.Zone CityZone(string name, float x0, float z0, float x1, float z1, int population, int groupMin, int groupMax, params string[] only)
        {
            ZombieZoneSpawner.Zone zone = JunkZone(name, new Vector3((x0 + x1) * 0.5f, 0f, (z0 + z1) * 0.5f), new Vector2(x1 - x0, z1 - z0), population, groupMin, groupMax);
            zone.only = only;
            return zone;
        }

        /// <summary>Только места, где ходят с самого начала: то, что под водой до шлюза, держат утопленники на дне.</summary>
        private static ZombieZoneSpawner.Zone[] CityZones()
        {
            string[] town = { "walker", "runner", "drowned", "spitter" }, quay = { "walker", "drowned", "spitter", "brute" };
            return new[]
            {
                CityZone("QuarterSouth", -142f, -147f, 24f, -123f, 8, 2, 3, town), CityZone("QuarterNorth", -142f, -104f, 14f, -78f, 10, 2, 3, town),
                CityZone("Market", 36f, -147f, 146f, -126f, 8, 2, 3, town), CityZone("Port", 16f, -58f, 146f, -16f, 10, 2, 3, quay),
                CityZone("PortNorth", 90f, 3f, 146f, 24f, 4, 2, 2, quay), CityZone("PortDivers", 62f, -58f, 146f, -16f, 2, 1, 1, "diver"),
                CityZone("BargeDiver", 36f, -5f, 66f, 4f, 1, 1, 1, "diver"), CityZone("PierWest", -60f, 124f, -46f, 176f, 2, 1, 2, quay), CityZone("PierEast", 46f, 124f, 60f, 176f, 2, 1, 2, quay), // середину держит Паромщик
            }.Concat(TunnelZones()).ToArray();
        }

        /// <summary>Где лежат утопленники. Второй ряд — под глубокой водой: их видно, только когда шлюз её спустит.</summary>
        private static readonly (float x, float z)[] CityShallow =
        {
            (-102f, -124f), (-60f, -130f), (-66f, -112f), (-24f, -124f), (0f, -124.5f), (-118f, -103f), (-62f, -98f), (-64f, -86f), (-22f, -92f), (-100f, -80f), (-68f, -145f), (15f, -98f),
            (56f, -127f), (108f, -130f), (72f, -143f), (62f, -50f), (70f, -22f), (100f, 8f), (18f, -26f), (112f, -6f), (46f, 22f),
        };

        private static readonly (float x, float z)[] CityUnder =
        {
            (92f, -92f), (98f, -84f), (97f, -104f), (118f, -106f), (88f, -72f), (70f, -92f), (64f, -84f), (66f, 28f), (72f, 40f), (26f, 30f), (36f, 36f), (-3f, 113f), (3f, 119f),
        };

        private static readonly (string id, float x, float z, float facing)[] CityGuards =
        {
            ("company_shooter", 62f, 63f, 180f), ("company_shield", 72f, 64f, 180f), ("company_sniper", 98f, 82f, 190f),   // въезд на плотину
            ("company_shooter", 114f, 72f, 200f), ("company_sapper", 38f, 76f, 150f),                                      // последний пост
            ("company_brawler", -4f, 73f, 90f), ("company_shooter", 12f, 95f, 180f),                                       // машинный зал и дорога
            ("company_shooter", -108f, 66f, 180f), ("company_shooter", -60f, 88f, 120f),                                   // щитовая
        };

        /// <summary>Маршрут катера: вокруг пристани по глубокой реке, туда и обратно.</summary>
        private static readonly Vector3[] CityBoatRoute =
        {
            new Vector3(24f, 0f, 115f), new Vector3(63f, 0f, 113.5f), new Vector3(71f, 0f, 123f), new Vector3(71f, 0f, 168f), new Vector3(63f, 0f, 187f), new Vector3(42f, 0f, 205f), new Vector3(0f, 0f, 209f),
            new Vector3(-42f, 0f, 205f), new Vector3(-63f, 0f, 187f), new Vector3(-71f, 0f, 168f), new Vector3(-71f, 0f, 123f), new Vector3(-63f, 0f, 113.5f), new Vector3(-24f, 0f, 115f),
        };

        private static void CityEnemies(BossContext ctx)
        {
            CityDrowned(ctx.FindZombie("drowned"));
            CityCompany(ctx.Raiders);
            CityBoat(ctx.Raiders["company_shooter"].Data);
        }

        // ---------- Утопленники ----------

        private static void CityDrowned(ZombieAI prefab)
        {
            var root = new GameObject("Drowned").transform;
            Physics.SyncTransforms();
            int placed = 0;
            void Lay(float x, float z, float least, float most, float live)
            {
                // Занято или не та глубина — ищем рядом
                for (int i = 0; i < 60; i++)
                {
                    float a = i * 2.4f, r = Mathf.Sqrt(i) * 0.75f, px = x + Mathf.Cos(a) * r, pz = z + Mathf.Sin(a) * r, depth = pz > TunnelZ - 10f ? TunnelDepth(px, pz) : CityDepth(px, pz);
                    if (depth < least || depth > most || Physics.CheckBox(new Vector3(px, 1f, pz), new Vector3(1.2f, 0.8f, 1.2f), Quaternion.identity, 1, QueryTriggerInteraction.Ignore))
                        continue;
                    var spot = new GameObject("Drowned_" + (++placed));
                    spot.transform.SetParent(root, false);
                    spot.transform.position = new Vector3(px, 0f, pz);
                    spot.AddComponent<DrownedSpot>().SetupInEditor(prefab, WaterBubbles(spot.transform), WaterSplash(spot.transform), live);
                    return;
                }
                Debug.LogWarning($"[Survival Life] Город: утопленнику не нашлось места у ({x}; {z}).");
            }
            foreach (var (x, z) in CityShallow)
                Lay(x, z, 0.32f, 0.8f, 0.7f);
            foreach (var (x, z) in TunnelDead)
                Lay(x, TunnelZ + z, 0.32f, 0.8f, 0.7f);
            foreach (var (x, z) in CityUnder)
                Lay(x, z, 1f, 1.8f, 0.75f);
            Debug.Log("[Survival Life] Город: мест утопленников " + placed + ".");
        }

        private const float WaterTop = 0.47f; // поверхность воды над плоской землёй (_Rise в шейдере)

        private static void WaterParticles(ParticleSystem ps, Material material, int max, bool flat)
        {
            var main = ps.main;
            main.playOnAwake = false;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = flat ? ParticleSystemRenderMode.HorizontalBillboard : ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private static Material WaterRingMaterial() => EffectMaterial("M_FX_WaterRing", AssetDatabase.LoadAssetAtPath<Texture2D>(EffectsArtFolder + "/T_FX_Ring.png"));

        /// <summary>Пузыри над лежащим и круги от них.</summary>
        private static ParticleSystem WaterBubbles(Transform spot)
        {
            ParticleSystem air = ChildSystem(spot, "Bubbles");
            air.transform.localPosition = new Vector3(0f, WaterTop, 0f);
            WaterParticles(air, LoadEffectMaterial("M_FX_WaterDrop"), 14, false);
            var main = air.main;
            main.loop = true;
            main.duration = 4f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1f);
            main.startSpeed = 0.05f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.15f);
            main.startColor = new Color(0.78f, 0.90f, 0.90f, 0.6f);
            var emission = air.emission;
            emission.rateOverTime = 1.2f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0.4f, 5, 7, 0, 2f) });
            var shape = air.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.32f;
            shape.rotation = new Vector3(90f, 0f, 0f);
            Grow(air, 0.35f, 1f);

            ParticleSystem rings = ChildSystem(air.transform, "Rings");
            WaterParticles(rings, WaterRingMaterial(), 5, true);
            var ring = rings.main;
            ring.loop = true;
            ring.duration = 4f;
            ring.startLifetime = 1.7f;
            ring.startSpeed = 0f;
            ring.startSize = 2.6f;
            ring.startColor = new Color(0.80f, 0.90f, 0.90f, 0.85f);
            var beat = rings.emission;
            beat.rateOverTime = 0f;
            beat.SetBursts(new[] { new ParticleSystem.Burst(0.4f, 1, 1, 0, 2f), new ParticleSystem.Burst(0.8f, 1, 1, 0, 2f) });
            var still = rings.shape;
            still.enabled = false;
            Grow(rings, 0.15f, 1f);
            var fade = rings.colorOverLifetime;
            fade.enabled = true;
            fade.color = Fade(1f, 0.25f, 0f);
            return air;
        }

        /// <summary>Встаёт: брызги и широкий круг.</summary>
        private static ParticleSystem WaterSplash(Transform spot)
        {
            ParticleSystem drops = ChildSystem(spot, "Splash");
            drops.transform.localPosition = new Vector3(0f, WaterTop, 0f);
            WaterParticles(drops, LoadEffectMaterial("M_FX_WaterDrop"), 40, false);
            var main = drops.main;
            main.loop = false;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 4.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.15f);
            main.startColor = new Color(0.78f, 0.90f, 0.90f, 0.65f);
            main.gravityModifier = 1.4f;
            var emission = drops.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 22), new ParticleSystem.Burst(0.35f, 14) });
            AcidUp(drops, 0.45f, 32f);

            ParticleSystem rings = ChildSystem(drops.transform, "Rings");
            WaterParticles(rings, WaterRingMaterial(), 4, true);
            var ring = rings.main;
            ring.loop = false;
            ring.duration = 1f;
            ring.startLifetime = 1.3f;
            ring.startSpeed = 0f;
            ring.startSize = 4.2f;
            ring.startColor = new Color(0.82f, 0.92f, 0.92f, 0.85f);
            var beat = rings.emission;
            beat.rateOverTime = 0f;
            beat.SetBursts(new[] { new ParticleSystem.Burst(0f, 1), new ParticleSystem.Burst(0.3f, 1) });
            var still = rings.shape;
            still.enabled = false;
            Grow(rings, 0.12f, 1f);
            var fade = rings.colorOverLifetime;
            fade.enabled = true;
            fade.color = Fade(1f, 0.3f, 0f);
            return drops;
        }

        // ---------- Рота на плотине ----------

        private static void CityCompany(Dictionary<string, RaiderAI> raiders)
        {
            var root = new GameObject("CompanyGuards").transform;
            int index = 0;
            foreach (var (id, x, z, facing) in CityGuards)
            {
                if (!raiders.TryGetValue(id, out RaiderAI prefab))
                    continue;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab.gameObject, root);
                go.name = "Guard_" + (++index) + "_" + id;
                go.transform.SetPositionAndRotation(new Vector3(x, prefab.Data != null ? prefab.Data.scale : 1f, z), Quaternion.Euler(0f, facing, 0f));
            }
        }

        // ---------- Катер ----------

        private const string BoatPath = CityFolder + "PatrolBoat.fbx";
        private const float BoatLength = 7.6f, BoatDeck = 0.88f; // палуба над землёй: днище ушло под воду

        private static Material BoatMaterial()
        {
            const string path = CityFolder + "M_PatrolBoat.mat";
            var made = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (made == null)
            {
                made = new Material(AssetDatabase.LoadAssetAtPath<Material>(PropsFolder + "SalvageCars/M_Ash.mat"));
                AssetDatabase.CreateAsset(made, path);
            }
            made.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CityFolder + "PatrolBoat.png"));
            EditorUtility.SetDirty(made);
            return made;
        }

        private static void CityBoat(RaiderData shooter)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(BoatPath);
            if (model == null)
            {
                Debug.LogWarning("[Survival Life] Город: нет модели катера " + BoatPath);
                return;
            }
            var boat = new GameObject("PatrolBoat").transform;
            var hull = new GameObject("Hull").transform;
            hull.SetParent(boat, false);
            GameObject look = Object.Instantiate(model, hull);
            look.name = "PatrolBoatModel";
            Bounds Size()
            {
                Renderer[] all = look.GetComponentsInChildren<Renderer>();
                Bounds b = all[0].bounds;
                foreach (Renderer r in all)
                    b.Encapsulate(r.bounds);
                return b;
            }
            if (Size().size.x > Size().size.z)
                look.transform.rotation = Quaternion.Euler(0f, 90f, 0f) * look.transform.rotation;
            look.transform.localScale *= BoatLength / Size().size.z;
            Bounds box = Size();
            look.transform.position -= new Vector3(box.center.x, box.min.y + 0.25f, box.center.z);
            Material material = BoatMaterial();
            foreach (Renderer r in look.GetComponentsInChildren<Renderer>())
                r.sharedMaterials = Enumerable.Repeat(material, r.sharedMaterials.Length).ToArray();
            foreach (Transform t in look.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);

            // Стрелок за мешками. Попасть в него можно на обычной высоте пуль
            var man = new GameObject("Gunner");
            man.transform.SetParent(hull, false);
            man.transform.localPosition = new Vector3(0f, BoatDeck + shooter.scale, 1.15f);
            var body = man.AddComponent<CapsuleCollider>();
            body.radius = 0.6f;
            body.height = BoatDeck + 2f * shooter.scale;
            body.center = new Vector3(0f, -BoatDeck * 0.5f, 0f);
            MilHealth(man, shooter.maxHealth, Team.Enemy, shooter.aimPriority);
            man.AddComponent<HitFlash>();
            AddBloodHit(man, LoadBloodHit());
            var gunner = man.AddComponent<BoatGunner>();
            gunner.SetupInEditor(shooter, GetOrCreateUnlitMaterial("RaiderBullet", new Color(1f, 0.85f, 0.35f)));

            // Прожектор на мачте: разбить можно, попав в мачту
            var mast = new GameObject("Light");
            mast.transform.SetParent(hull, false);
            mast.transform.localPosition = new Vector3(0f, 0f, 3.03f);
            var post = mast.AddComponent<BoxCollider>();
            post.center = new Vector3(0f, 2f, 0f);
            post.size = new Vector3(0.9f, 3.8f, 0.9f);
            Vector3 top = mast.transform.position + Vector3.up * 3.95f;
            Transform head = MilLoose(mast.transform, Ml + "LightHead", top, 180f, 0.6f).transform;
            GameObject broken = MilLoose(mast.transform, Ml + "LightHeadX", top, 180f, 0.6f);
            broken.SetActive(false);
            MilHealth(mast, 60f, Team.Enemy, 0.35f);
            var beam = mast.AddComponent<Searchlight>();
            beam.SetupInEditor(head, broken, new Vector3[0]);
            BoatBeam(beam, boat);

            boat.gameObject.AddComponent<PatrolBoat>().SetupInEditor(gunner, beam, hull, BoatWake(boat), CityBoatRoute);
            boat.SetPositionAndRotation(CityBoatRoute[0], Quaternion.LookRotation(CityBoatRoute[1] - CityBoatRoute[0]));
        }

        /// <summary>Луч быстро ходит поперёк пристани: катер не успевает проехать мимо того, кто стоит у края. Точки — для правого борта, на левый их зеркалит сам прожектор.</summary>
        public static void BoatBeam(Searchlight beam, Transform boat) => beam.SetupOnBoatInEditor(boat, new[]
        {
            new Vector3(8f, 0f, 12f), new Vector3(19f, 0f, 8f),
        }, 27f, 4.2f, 9f, 6.2f);

        /// <summary>Пена за кормой: плоские пятна, расходятся и тают.</summary>
        private static ParticleSystem BoatWake(Transform boat)
        {
            ParticleSystem foam = ChildSystem(boat, "Wake");
            foam.transform.localPosition = new Vector3(0f, WaterTop + 0.02f, -3.4f);
            WaterParticles(foam, LoadEffectMaterial("M_FX_FireSmoke"), 60, true);
            var main = foam.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2f, 3.4f);
            main.startSpeed = 0.15f;
            main.startSize = new ParticleSystem.MinMaxCurve(1.6f, 2.6f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.80f, 0.88f, 0.88f, 0.42f);
            var emission = foam.emission;
            emission.rateOverTime = 0f;
            emission.rateOverDistance = 1.6f;
            var shape = foam.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.6f;
            shape.rotation = new Vector3(90f, 0f, 0f);
            Grow(foam, 0.5f, 1f);
            var fade = foam.colorOverLifetime;
            fade.enabled = true;
            fade.color = Fade(1f, 0.15f, 0f);
            return foam;
        }
    }
}
