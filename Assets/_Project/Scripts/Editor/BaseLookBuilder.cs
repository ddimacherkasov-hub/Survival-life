using System.Collections.Generic;
using System.IO;
using System.Linq;
using SurvivalLife.Camp;
using SurvivalLife.Core;
using SurvivalLife.Visual;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Вид базы (Base_Prototype): земля с тропинками, кукурузные поля и деревья за оградой, модели вместо кубиков у ворот и на заставе,
    /// мягкие участки, свет Свалки с низким солнцем. Коллайдеры, участки и логика — прежние: кубики остаются невидимыми.
    /// Вызывается генератором базы последним. Исходники моделей и карты земли — RaidProps/BaseLook.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string BaseFolder = "Assets/_Project/Art/Models/Props/Base/";
        private const string ProceduralMaterials = "Assets/_Project/Art/Models/Buildings/Procedural/Materials";

        // Карта земли BaseSplat.png: юго-западный угол и размер, м
        private static readonly Rect BaseGroundArea = new Rect(-100f, -125f, 200f, 225f);

        // Поля: x, z юго-западного угла, x, z северо-восточного. Те же числа в build_base_ground.py (FIELDS) — там борозды.
        // Ближе ~8 м к ограде кукурузы нет: ночью зомби выходят из неё на открытую полосу
        private static readonly Vector4[] BaseCorn =
        {
            new Vector4(-28f, 31f, 21.5f, 62f), new Vector4(27.5f, 31f, 78f, 62f), new Vector4(30f, 1.6f, 78f, 27.5f),
            new Vector4(30f, -30f, 78f, -4.6f), new Vector4(-74f, 10.5f, -30f, 58f), new Vector4(-74f, -18f, -30f, 3.5f),
        };

        // Проплешины: трактор, пугала, ветряк, вытоптанные места (x, z, радиус)
        private static readonly Vector3[] BaseCornGaps =
        {
            new Vector3(8f, 34f, 4.2f), new Vector3(-15f, 33f, 2f), new Vector3(33f, 14f, 2f), new Vector3(-33.5f, 18f, 2.2f), new Vector3(33.5f, 2.5f, 3.2f),
            new Vector3(-9f, 40f, 2.6f), new Vector3(38f, -17f, 3f), new Vector3(-41f, -8f, 3f),
        };

        internal static void DressBase(CampController camp, DayCycle dayCycle, BaseCameraController cameraController)
        {
            Transform farm = GameObject.Find("Farm").transform;
            var root = new GameObject("BaseModels").transform;
            root.SetParent(farm, false);

            RestyleProceduralBuildings();
            BuildBaseGround(farm, root);
            DressBaseYard(farm, root);
            DressOutpost(farm);
            DressGuardPosts();
            BuildBaseSurroundings(root);
            DressLots(camp);
            PlantField[] plants = PlantBase(root, camp);
            BuildDecalMeshes(farm, PlaceBaseDecals(camp), BaseFolder + "BaseDecals.asset", FarmDecalMaterial());

            var flakes = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/Prototype/M_Proto_Particle.mat");
            // снежинки и листья — прозрачные: вырезанные по альфе обводятся чёрным, как предметы
            flakes.SetFloat("_Surface", 1f);
            flakes.SetFloat("_Blend", 0f);
            flakes.SetFloat("_AlphaClip", 0f);
            flakes.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            flakes.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            flakes.SetFloat("_ZWrite", 0f);
            flakes.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            flakes.DisableKeyword("_ALPHATEST_ON");
            flakes.SetOverrideTag("RenderType", "Transparent");
            flakes.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(flakes);

            Transform look = SetSceneLook(farm);
            look.GetComponent<Volume>().sharedProfile = BaseProfile();
            BuildBaseContact(farm, look);
            dayCycle.SetLowSunInEditor(new Color(1f, 0.97f, 0.92f));
            var baseLook = look.gameObject.AddComponent<BaseLook>();
            baseLook.SetupInEditor(dayCycle, cameraController, plants);
            baseLook.SetRoomPlantsInEditor(DressRooms(camp.GetComponent<LivingRooms>())); // дворы вокруг комнат жилья
        }

        // Плитки земли: читаются под углом камеры, поэтому анизотропия и чуть более резкие мипы
        private static Texture2D BaseTile(string file)
        {
            GroundTexture(BaseFolder + file, true, TextureWrapMode.Repeat, 1024);
            SharpenTexture(BaseFolder + file, -0.4f);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(BaseFolder + file);
        }

        private static void SharpenTexture(string path, float bias)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.anisoLevel == 4 && Mathf.Approximately(importer.mipMapBias, bias) && importer.textureCompression == TextureImporterCompression.CompressedHQ)
                return;
            importer.anisoLevel = 4;
            importer.mipMapBias = bias;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }

        // Цветокоррекция базы: контрастнее и без жёлтого сдвига Свалки
        private static VolumeProfile BaseProfile()
        {
            string path = BaseFolder + "BaseLook.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (!profile)
            {
                AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(JunkLookProfile()), path);
                profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            }
            if (profile.TryGet(out ColorAdjustments color))
            {
                color.postExposure.Override(0.55f);
                color.contrast.Override(20f);
                color.saturation.Override(6f);
                EditorUtility.SetDirty(color);
            }
            if (profile.TryGet(out ShadowsMidtonesHighlights tones))
            {
                tones.shadows.Override(new Vector4(0.93f, 0.98f, 1.09f, 0f));
                tones.highlights.Override(new Vector4(1.01f, 1f, 0.98f, 0f));
                EditorUtility.SetDirty(tones);
            }
            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static GameObject BaseModel(Transform parent, string prefab, Vector3 position, Quaternion rotation, float stretch = 1f)
        {
            GameObject model = PlaceJunkModel(parent, prefab, BaseFolder + prefab + ".prefab", Vector3.zero, Vector3.forward);
            model.transform.SetPositionAndRotation(position, rotation);
            model.transform.localScale = new Vector3(stretch, 1f, 1f);
            return model;
        }

        // Постройки, которые ещё собраны из кода, переходят на тот же свет, что новые модели, и теряют чёрную обводку. Рисунок прежний
        private static void RestyleProceduralBuildings()
        {
            Shader shader = Shader.Find("SurvivalLife/Props/ChainFence");
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { ProceduralMaterials }))
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                material.shader = shader;
                material.SetFloat("_Cull", 2f);
                material.SetFloat("_Rim", 0.04f);
                material.SetFloat("_Exposure", 1f);
                material.renderQueue = 2501;
                EditorUtility.SetDirty(material);
            }
        }

        private static void BuildBaseGround(Transform farm, Transform root)
        {
            Material material = GroundMaterialAsset(BaseFolder + "M_BaseGround.mat", "Ground.shader");
            material.SetTexture("_Earth", BaseTile("Grass.png"));
            material.SetTexture("_Asphalt", BaseTile("Dirt.png"));
            material.SetTexture("_Splat", GroundTexture(BaseFolder + "BaseSplat.png", false, TextureWrapMode.Clamp, 2048));
            material.SetVector("_Area", new Vector4(BaseGroundArea.x, BaseGroundArea.y, BaseGroundArea.width, BaseGroundArea.height));
            material.SetVector("_Tile", new Vector4(7f, 7f, 0f, 0f));
            material.SetVector("_Edge", new Vector4(0.035f, 0.85f, 0.42f, 0.09f)); // край травы — по травинкам, с тенью на грунте
            material.SetColor("_Tint", new Color(1.02f, 1.02f, 1.02f));
            material.SetColor("_Mud", new Color(0.70f, 0.64f, 0.58f));
            material.SetColor("_Oil", new Color(0.55f, 0.48f, 0.34f)); // стерня и солома
            EditorUtility.SetDirty(material);

            foreach (string box in new[] { "Ground", "GateYard", "Road", "OutpostYard" })
                HideJunkBox(JunkChild(farm, box));
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            Object.DestroyImmediate(ground.GetComponent<Collider>());
            ground.name = "BaseGround";
            ground.transform.SetParent(root, false);
            ground.transform.localPosition = new Vector3(BaseGroundArea.center.x, 0f, BaseGroundArea.center.y);
            ground.transform.localScale = new Vector3(BaseGroundArea.width / 10f, 1f, BaseGroundArea.height / 10f);
            ground.GetComponent<Renderer>().sharedMaterial = material;
            ground.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            ground.isStatic = true;
        }

        private static void DressBaseYard(Transform farm, Transform root)
        {
            foreach (string name in new[] { "Barricade_W", "Barricade_E", "Barricade_S_West", "Barricade_S_East", "OldRadioTower", "OldRadioTower_Top" })
                HideJunkBox(JunkChild(farm, name));
            foreach (var (box, model) in new[] { ("Barricade_W", "Barricade_8"), ("Barricade_E", "Barricade_8"), ("Barricade_S_West", "Barricade_7"), ("Barricade_S_East", "Barricade_7") })
            {
                Vector3 at = JunkChild(farm, box).position;
                BaseModel(root, model, new Vector3(at.x, 0f, at.z), Quaternion.LookRotation(box.Contains("_S_") ? Vector3.back : at.x < 0f ? Vector3.left : Vector3.right));
            }
            Vector3 mast = JunkChild(farm, "OldRadioTower").position;
            BaseModel(root, "RadioMast", new Vector3(mast.x, 0f, mast.z), Quaternion.Euler(0f, 180f, 0f));
        }

        // Застава: до финала истории — развалины, после — частокол. Что показывать, по-прежнему решает OutpostZone
        private static void DressOutpost(Transform farm)
        {
            Transform walls = JunkChild(farm, "Outpost_Walls"), ruins = JunkChild(farm, "Outpost_Ruins");
            foreach (Transform old in ruins.Cast<Transform>().ToList())
                Object.DestroyImmediate(old.gameObject);
            int index = 0;
            foreach (Transform box in walls.Cast<Transform>().ToList())
            {
                HideJunkBox(box);
                Vector3 at = new Vector3(box.position.x, 0f, box.position.z);
                if (box.name == "Outpost_GatePost")
                {
                    BaseModel(walls, "OutpostPost", at, Quaternion.Euler(0f, 180f, 0f));
                    continue;
                }
                if (box.name == "Outpost_GateLeaf")
                {
                    Transform boards = box.Find("Boards");
                    HideJunkBox(boards);
                    BaseModel(box, "OutpostLeaf", new Vector3(boards.position.x, 0f, boards.position.z), box.rotation);
                    continue;
                }
                bool alongX = box.localScale.x > box.localScale.z;
                float length = Mathf.Max(box.localScale.x, box.localScale.z);
                int count = Mathf.Max(1, Mathf.RoundToInt(length / 4f));
                Vector3 outward = alongX ? new Vector3(0f, 0f, at.z > -40f ? 1f : -1f) : new Vector3(Mathf.Sign(at.x), 0f, 0f);
                for (int i = 0; i < count; i++)
                {
                    float s = -length / 2f + length * (i + 0.5f) / count;
                    Vector3 p = at + (alongX ? new Vector3(s, 0f, 0f) : new Vector3(0f, 0f, s));
                    Quaternion turn = Quaternion.LookRotation(outward);
                    BaseModel(walls, "Palisade", p, turn, length / count / 4f);
                    BaseModel(ruins, index++ % 2 == 0 ? "Ruin_A" : "Ruin_B", p, index % 3 == 0 ? turn * Quaternion.Euler(0f, 180f, 0f) : turn, length / count / 4f);
                }
            }
        }

        private static void DressGuardPosts()
        {
            foreach (Transform post in GameObject.Find("GuardPosts").transform)
            {
                HideJunkBox(JunkChild(post, "Deck"));
                HideJunkBox(JunkChild(post, "Torch"));
                BaseModel(post, "GuardPost", post.position, post.rotation);
            }
        }

        // Камера смотрит с юго-запада: с юга и запада у самой ограды только низкое, высокие деревья — за полями и с дальней стороны
        private static void BuildBaseSurroundings(Transform root)
        {
            var rng = new System.Random(2212);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            FarmModel(root, "WindPump", 33.5f, 2.5f, 20f);
            FarmModel(root, "Tractor", 8f, 33.6f, 60f);
            FarmModel(root, "Scarecrow", 33f, 14f, 60f);
            FarmModel(root, "Scarecrow", -33.5f, 18f, -20f);
            FarmModel(root, "Mailbox", 3.2f, -48.2f, 90f);
            BaseModel(root, "Signpost", new Vector3(-3.4f, 0f, -49.6f), Quaternion.Euler(0f, 180f, 0f));
            foreach (var (kind, x, z, size) in new[]
                     {
                         // у ограды с дальней стороны и по углам полей
                         ("Tree_A", 25.8f, 28.6f, 0.95f), ("Tree_B", -29.5f, 29f, 1f), ("Tree_A", 28.6f, -34f, 1.05f), ("Tree_B", 23f, -38f, 0.95f), ("Tree_C", 33f, -39f, 1f), ("Tree_A", 40f, -36f, 1.1f),
                         ("Tree_B", -31f, 6.6f, 0.85f), ("Tree_A", -30f, -22f, 0.95f), ("Tree_C", -42f, -21.5f, 1f), ("Tree_A", -58f, -21f, 1.1f), ("Tree_B", -24f, -41f, 0.9f), ("Tree_A", -31f, -51f, 1.05f),
                         ("Tree_B", 30f, -47f, 1.1f), ("Tree_A", 46f, -44f, 1f), ("Tree_A", 58f, -34f, 1.1f), ("Tree_B", 66f, -42f, 1f), ("Tree_A", 20f, -57f, 1.1f), ("Tree_C", 10f, -64f, 1f),
                         ("Tree_A", -12f, -60f, 1.05f), ("Tree_B", -24f, -66f, 1.1f), ("Tree_A", -46f, -58f, 1.1f), ("Tree_B", -64f, -52f, 1f), ("Tree_A", 34f, -66f, 1f), ("Tree_B", 14f, -80f, 1.1f), ("Tree_A", -10f, -84f, 1f),
                     })
                BaseTree(root, kind, x, z, R(0f, 360f), size);
            // лесополоса за полями
            for (float x = -72f; x < 84f; x += R(5f, 8.5f))
                BaseTree(root, rng.Next(5) switch { 0 or 1 => "Tree_B", 2 => "Tree_C", _ => "Tree_A" }, x, R(65f, 71f), R(0f, 360f), R(0.95f, 1.25f));
            for (float z = -26f; z < 62f; z += R(6f, 10f))
                BaseTree(root, rng.Next(3) == 0 ? "Tree_B" : "Tree_A", -R(77f, 82f), z, R(0f, 360f), R(0.95f, 1.2f));
            foreach (var (x, z) in new[] { (-25.5f, -29f), (-30f, -34f), (-36f, -28f), (-41f, -40f), (-47f, -31f), (-53f, -44f), (-58f, -33f), (-34f, -45f), (28f, -29f) })
                FarmModel(root, "HayBale", x, z, R(0f, 180f));
        }

        // Дерево вдали проще: базу часто смотрят целиком, и все деревья сразу в кадре
        private static void BaseTree(Transform root, string kind, float x, float z, float yaw, float size)
        {
            var group = FarmModel(root, kind, x, z, yaw, size).GetComponent<LODGroup>();
            LOD[] lods = group.GetLODs();
            lods[0].screenRelativeTransitionHeight = 0.24f;
            lods[1].screenRelativeTransitionHeight = 0.10f;
            group.SetLODs(lods);
        }

        /// <summary>Набор деталей строительных лесов; нет моделей — null, леса из простых брусков.</summary>
        private static ScaffoldKit BaseScaffoldKit()
        {
            GameObject Piece(string name) => AssetDatabase.LoadAssetAtPath<GameObject>(BaseFolder + $"Scaffold_{name}.prefab");
            if (Piece("Pole") == null)
            {
                return null;
            }
            const string path = "Assets/_Project/Data/Buildings/ScaffoldKit.asset";
            var kit = AssetDatabase.LoadAssetAtPath<ScaffoldKit>(path);
            if (kit == null)
            {
                kit = ScriptableObject.CreateInstance<ScaffoldKit>();
                AssetDatabase.CreateAsset(kit, path);
            }
            kit.SetupInEditor(Piece);
            EditorUtility.SetDirty(kit);
            return kit;
        }

        private static void DressLots(CampController camp)
        {
            string path = BaseFolder + "M_LotPlate.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(AssetDatabase.LoadAssetAtPath<Shader>(BaseFolder + "LotPlate.shader"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_Dirt", BaseTile("Dirt.png"));
            EditorUtility.SetDirty(material);
            var sign = AssetDatabase.LoadAssetAtPath<GameObject>(BaseFolder + "LockSign.prefab");
            GameObject[] traps = new[] { "stakes", "wire" }.Select(id => AssetDatabase.LoadAssetAtPath<GameObject>(BaseFolder + $"Trap_{id}.prefab")).ToArray();
            ScaffoldKit scaffolds = BaseScaffoldKit();
            foreach (BuildingLot lot in camp.GetComponentsInChildren<BuildingLot>(true).Append(camp.YardLotTemplate))
            {
                if (lot.Size == LotSize.Fence)
                {
                    continue; // весь забор: площадки нет
                }
                var plate = JunkChild(lot.transform, "Plate").GetComponent<MeshRenderer>();
                plate.sharedMaterial = material;
                plate.shadowCastingMode = ShadowCastingMode.Off;
                lot.SetPrefabsInEditor(sign, traps, scaffolds);
            }
        }

        /// <summary>Места, где трава не растёт. Во дворе её убирает сама игра (BaseLook), в главном меню постройки стоят всегда — <paramref name="yard"/>.</summary>
        private static List<Rect> LotRects(CampController camp, bool yard = false)
        {
            List<Rect> lots = camp.GetComponentsInChildren<BuildingLot>(true).Where(l => l.Size != LotSize.Fence)
                .Select(l => new Rect(new Vector2(l.transform.position.x, l.transform.position.z) - l.Footprint * 0.5f, l.Footprint)).ToList();
            if (yard)
            {
                lots.AddRange(BaseSceneBuilder.LotLayout().Where(spec => YardPlan.IsYard(spec.Size)).Select(spec => spec.Rect));
            }
            return lots;
        }

        private static bool OnLot(List<Rect> lots, float x, float z, float margin) => lots.Any(l => YardPlan.Grow(l, margin).Contains(new Vector2(x, z)));

        // Трава и кусты там, где на карте земли нет тропинок и пашни
        private static PlantField[] PlantBase(Transform root, CampController camp, bool menu = false)
        {
            var map = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            map.LoadImage(File.ReadAllBytes(BaseFolder + "BaseSplat.png"));
            List<Rect> lots = LotRects(camp, menu);
            var rng = new System.Random(77);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var plants = new List<Vector4>();
            void Tuft(float x, float z, float size, bool force = false)
            {
                Color ground = map.GetPixelBilinear((x - BaseGroundArea.x) / BaseGroundArea.width, (z - BaseGroundArea.y) / BaseGroundArea.height);
                if ((force || ground.g < 0.3f && ground.b < 0.3f) && !OnLot(lots, x, z, 0.25f))
                    plants.Add(new Vector4(x, size, z, rng.NextDouble() < 0.68 ? 1f : 0f));
            }

            for (float s = -21.5f; s < 21.5f; s += R(0.5f, 1.5f))
            {
                foreach (float d in new[] { R(21.2f, 21.7f), R(22.3f, 23.2f) }) // по обе стороны ограды
                {
                    Tuft(s, d, R(0.8f, 1.3f), true);
                    Tuft(d, s, R(0.8f, 1.3f), true);
                    Tuft(-d, s, R(0.8f, 1.3f), true);
                    if (Mathf.Abs(s) > 3f)
                        Tuft(s, -d, R(0.8f, 1.3f), true);
                }
            }
            for (int i = 0; i < 420; i++) // двор и полоса до полей — островками
            {
                float x = R(-31f, 31f), z = R(-49f, 31f), size = R(0.75f, 1.35f);
                for (int j = rng.Next(2, 6); j > 0; j--)
                    Tuft(x + R(-0.8f, 0.8f), z + R(-0.8f, 0.8f), size * R(0.7f, 1.1f));
            }
            for (int i = 0; i < 260; i++)
                Tuft(R(-70f, 70f), R(-90f, -46f), R(1f, 1.6f));
            for (int i = 0, edge = 0; i < 9000 && edge < 700; i++) // пучки вдоль края тропинок: трава свисает на грунт
            {
                float x = R(-26f, 26f), z = R(-46f, 28f), g = map.GetPixelBilinear((x - BaseGroundArea.x) / BaseGroundArea.width, (z - BaseGroundArea.y) / BaseGroundArea.height).g;
                if (g < 0.30f || g > 0.52f || OnLot(lots, x, z, 0.1f))
                    continue;
                plants.Add(new Vector4(x, R(0.45f, 0.85f), z, 1f));
                edge++;
            }
            foreach (var (x, z, size) in new[]
                     {
                         (-24.6f, 25f, 1f), (-23.8f, 16f, 0.8f), (-24.2f, -9f, 0.9f), (-25f, -20f, 1f), (-14f, 24.2f, 0.9f), (3f, 24.4f, 1.1f), (14f, 24f, 0.9f), (24f, 19f, 1f), (24.4f, 7f, 0.9f), (24f, -12f, 1.1f), (25f, -23f, 1f),
                         (12f, -24.4f, 0.8f), (17f, -26f, 1f), (-13f, -24.6f, 0.9f), (-17f, -28f, 1f), (15.8f, -33f, 0.9f), (-16.5f, -38f, 1f), (16.5f, -43f, 1.1f), (-15.5f, -47.5f, 0.9f), (8f, -48f, 0.9f), (-9f, -49f, 1f),
                         (29.4f, 28.8f, 1.1f), (29f, -3.6f, 0.9f), (-29.4f, 9.2f, 1f), (-29f, -19.8f, 1.1f), (24.6f, 30.4f, 0.9f), (20.6f, 12.6f, 0.7f), (-20.4f, 13.2f, 0.7f), (-20.2f, -13f, 0.75f), (20.4f, -20.4f, 0.8f), (20.4f, 20.2f, 0.8f), (-15f, -20.2f, 0.7f),
                         (31f, -31.6f, 1.1f), (44f, -32f, 1.2f), (-27.5f, -49f, 1.1f), (-50f, -50f, 1.2f), (22f, -50f, 1.1f), (36f, -58f, 1.2f),
                     })
                plants.Add(new Vector4(x, size, z, 2f));
            Object.DestroyImmediate(map);

            Material material = JunkLookMaterial("M_JunkPlants.mat", "SurvivalLife/Props/ChainFence");
            PlantField Field(string name)
            {
                var field = new GameObject(name, typeof(PlantField)).GetComponent<PlantField>();
                field.transform.SetParent(root, false);
                return field;
            }

            PlantField grass = Field("Plants"), corn = Field("Corn");
            grass.Setup(material, plants.ToArray());
            corn.Setup(material, new Vector4[0]);
            corn.SetupCorn(BaseCorn, BaseCornGaps);
            return new[] { grass, corn };
        }

        // Ячейки FarmDecals.png: 0–1 солома, 2–3 листья, 4–5 трава, 6–7 цветы
        private static List<GroundDecal> PlaceBaseDecals(CampController camp)
        {
            List<Rect> lots = LotRects(camp);
            var rng = new System.Random(919);
            var list = new List<GroundDecal>();
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            void Add(float x, float z, float size, int cell) => list.Add(new GroundDecal
            {
                Position = new Vector2(x, z), Size = Vector2.one * size, Angle = R(0f, 360f),
                Uv = new Rect(cell % 4 * 0.25f + 0.002f, cell / 4 * 0.25f + 0.002f, 0.246f, 0.246f), Color = Color.white * R(0.88f, 1.08f) + new Color(0f, 0f, 0f, 1f),
            });
            for (int i = 0; i < 20; i++) // солома у склада
                Add(R(1f, 8f), R(3.6f, 6f), R(1f, 1.9f), rng.Next(2));
            for (int i = 0; i < 60; i++)
                Add(R(-60f, -24f), R(-47f, -25f), R(1.6f, 2.8f), rng.Next(2));
            foreach (var (x, z) in new[] { (25.8f, 28.6f), (-29.5f, 29f), (28.6f, -34f), (23f, -38f), (-31f, 6.6f), (-30f, -22f), (-24f, -41f) })
                for (int i = 0; i < 9; i++)
                    Add(x + R(-3f, 3f), z + R(-3f, 3f), R(1.2f, 2.2f), 2 + rng.Next(2));
            for (int i = 0; i < 620; i++)
            {
                float x = R(-31f, 31f), z = R(-50f, 31f), path = Mathf.Abs(x);
                if (path > 2.4f && !OnLot(lots, x, z, 0.7f))
                    Add(x, z, R(1.1f, 2.2f), rng.NextDouble() < 0.6 ? 4 + rng.Next(2) : rng.NextDouble() < 0.72 ? 6 + rng.Next(2) : 2 + rng.Next(2));
            }
            return list;
        }

        // Мягкая тень на земле у ограды, баррикад и предметов: прямоугольники одной сеткой
        private static void BuildBaseContact(Transform farm, Transform look)
        {
            var v = new List<Vector3>();
            var colors = new List<Color32>();
            var t = new List<int>();
            void Patch(Vector3 centre, float x, float z, float edge, byte dark)
            {
                float[] px = { -x - edge, -x, x, x + edge }, pz = { -z - edge, -z, z, z + edge };
                int start = v.Count;
                for (int i = 0; i < 16; i++)
                {
                    bool inside = (i % 4 == 1 || i % 4 == 2) && (i / 4 == 1 || i / 4 == 2);
                    v.Add(new Vector3(centre.x + px[i % 4], 0.012f, centre.z + pz[i / 4]));
                    colors.Add(new Color32(20, 16, 24, inside ? dark : (byte)0));
                }
                for (int i = 0; i < 9; i++)
                {
                    int a = start + i / 3 * 4 + i % 3;
                    if (i == 0 || i == 8 || i == 4 || i % 2 == 1) t.AddRange(new[] { a, a + 4, a + 5, a, a + 5, a + 1 });
                    else t.AddRange(new[] { a, a + 4, a + 1, a + 1, a + 4, a + 5 });
                }
            }

            Physics.SyncTransforms();
            foreach (string name in new[] { "Fence_N", "Fence_W", "Fence_E", "Fence_S_West", "Fence_S_East", "Barricade_W", "Barricade_E", "Barricade_S_West", "Barricade_S_East", "OldRadioTower" })
            {
                Bounds b = JunkChild(farm, name).GetComponent<Collider>().bounds;
                Patch(b.center, b.extents.x, b.extents.z, 0.55f, 150);
            }
            foreach (Transform model in farm.Find("BaseModels"))
            {
                float r = model.name switch { "Tractor_Model" => 0.9f, "HayBale_Model" => 0.5f, "WindPump_Model" => 0.8f, _ => model.name.StartsWith("Tree_") ? 0.2f : 0f };
                if (r > 0f)
                    Patch(model.position, r, r, r + 0.3f, 140);
            }

            string path = BaseFolder + "BaseContact.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!mesh)
                AssetDatabase.CreateAsset(mesh = new Mesh { name = "BaseContact" }, path);
            mesh.Clear();
            mesh.SetVertices(v);
            mesh.SetColors(colors);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            var go = new GameObject("Contact", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(look, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = JunkLookMaterial("M_JunkContact.mat", "SurvivalLife/ContactShade");
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
    }
}
