using SurvivalLife.Enemies;
using SurvivalLife.Visual;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Паромщик и Капитан — боссы Затопленного города: данные, скины и весло в руке Паромщика.
    /// Модель — Art/Models/Characters/boss_ferryman.fbx и boss_captain.fbx, весло — FloodedCity/FerryOar.fbx (все Meshy).
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string FerrymanDataPath = ZombieDataFolder + "/Z_BossFerryman.asset", FerrymanHardPath = "Assets/_Project/Data/Bosses/BD_Ferryman.asset";
        private const string FerrymanSkinPath = "Assets/_Project/Data/Skins/Skin_boss_ferryman.asset", FerryOarPath = CityFolder + "FerryOar";
        private const float FerryOarLength = 3.7f;
        private const string CaptainDataPath = ZombieDataFolder + "/Z_BossCaptain.asset", CaptainHardPath = "Assets/_Project/Data/Bosses/BD_Captain.asset";
        private const string CaptainSkinPath = "Assets/_Project/Data/Skins/Skin_boss_captain.asset";

        [MenuItem("Survival Life/Models/Setup Ferryman")]
        public static void SetupFerryman()
        {
            const string folder = ModelImportRules.CharactersFolder + "/Textures/";
            foreach (var (name, size, phone) in new[] { ("boss_ferryman/boss_ferryman_baseColor.png", 2048, 1024), ("boss_ferryman/boss_ferryman_emission.png", 512, 256),
                         ("boss_captain/boss_captain_baseColor.png", 2048, 1024) })
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(folder + name);
                if (importer == null || importer.GetPlatformTextureSettings("Android").overridden)
                    continue;
                importer.maxTextureSize = size;
                foreach (string platform in new[] { "Android", "iPhone" })
                {
                    TextureImporterPlatformSettings settings = importer.GetPlatformTextureSettings(platform);
                    settings.overridden = true;
                    settings.maxTextureSize = phone;
                    settings.format = TextureImporterFormat.ASTC_6x6;
                    importer.SetPlatformTextureSettings(settings);
                }
                importer.SaveAndReimport();
            }
            GetOrCreateFerrymanData();
            GetOrCreateCaptainData();
            if (AssetDatabase.LoadAssetAtPath<CharacterSkin>(FerrymanSkinPath) == null || AssetDatabase.LoadAssetAtPath<CharacterSkin>(CaptainSkinPath) == null)
            {
                ModelsMenu.SetupSkins();
            }
            FerrymanOar();
            AssetDatabase.SaveAssets();
        }

        private static ZombieData GetOrCreateFerrymanData()
        {
            var data = AssetDatabase.LoadAssetAtPath<ZombieData>(FerrymanDataPath);
            if (data != null)
            {
                return data; // существующий не трогаем — баланс крутится в ассете
            }
            var hard = ScriptableObject.CreateInstance<BossDifficulty>();
            hard.health = 1.2f;
            hard.damage = 1.15f;
            hard.speed = 1.1f;
            hard.cooldown = 0.9f;
            hard.enrageAt = 0.5f;
            hard.lead = 0.9f;
            hard.barrageCooldown = 0f; // вместо серии у него волна и нырки
            hard.frenzyAt = 0.18f;
            hard.frenzyCooldown = 0.85f;
            AssetDatabase.CreateAsset(hard, FerrymanHardPath);

            data = ScriptableObject.CreateInstance<ZombieData>();
            data.id = BossModels.FerrymanId;
            data.devName = "Паромщик (босс)";
            data.nameKey = "enemy.boss_ferryman.name";
            data.maxHealth = 2900f;      // вместе с Капитаном — как один босс
            data.aimPriority = 1.5f;
            data.armor = 0.3f;            // мокрый брезент и канаты
            data.fireMultiplier = 0.6f;   // мокрый насквозь
            data.acidMultiplier = 0.8f;
            data.explosiveMultiplier = 1.1f;
            data.wanderSpeed = 1.4f;
            data.investigateSpeed = 2.4f;
            data.chaseSpeed = 3f;
            data.attackKind = ZombieAttackKind.Melee;
            data.attackRange = 4f;
            data.attackDamage = 30f;
            data.attackCooldown = 2f;
            data.dropChance = 1f;
            data.xpReward = 500;
            data.spawnWeight = 0f;
            data.scale = 2.05f;
            data.bodyColor = new Color(0.20f, 0.25f, 0.24f);
            data.armColor = new Color(0.72f, 0.74f, 0.78f);
            data.bloodColor = new Color(0.10f, 0.20f, 0.17f);
            data.bossDifficulty = hard;
            AssetDatabase.CreateAsset(data, FerrymanDataPath);
            AssetDatabase.SaveAssets();
            return data;
        }

        private static ZombieData GetOrCreateCaptainData()
        {
            var data = AssetDatabase.LoadAssetAtPath<ZombieData>(CaptainDataPath);
            if (data != null)
            {
                return data;
            }
            var hard = ScriptableObject.CreateInstance<BossDifficulty>();
            hard.health = 1.2f;
            hard.damage = 1.1f;
            hard.enrageAt = 0.4f;
            hard.lead = 0.8f;
            hard.barrageCooldown = 0f;
            hard.frenzyAt = 0.15f;
            hard.frenzyCooldown = 0.85f;
            AssetDatabase.CreateAsset(hard, CaptainHardPath);

            data = ScriptableObject.CreateInstance<ZombieData>();
            data.id = BossModels.CaptainId;
            data.devName = "Капитан (босс)";
            data.nameKey = "enemy.boss_captain.name";
            data.maxHealth = 2300f;
            data.aimPriority = 1.4f;
            data.armor = 0.5f;            // жир и канаты: пробивается, пока застрял в проломе
            data.fireMultiplier = 0.7f;
            data.acidMultiplier = 0.9f;
            data.explosiveMultiplier = 1f;
            data.wanderSpeed = 1.2f;
            data.investigateSpeed = 1.8f;
            data.chaseSpeed = 2.1f;
            data.attackKind = ZombieAttackKind.Melee;
            data.attackRange = 4.6f;
            data.attackDamage = 38f;
            data.attackCooldown = 2.8f;
            data.dropChance = 1f;
            data.xpReward = 400;
            data.spawnWeight = 0f;
            data.scale = 2.15f;
            data.bodyColor = new Color(0.62f, 0.68f, 0.64f);
            data.armColor = new Color(0.70f, 0.75f, 0.71f);
            data.bloodColor = new Color(0.10f, 0.20f, 0.17f);
            data.bossDifficulty = hard;
            AssetDatabase.CreateAsset(data, CaptainDataPath);
            AssetDatabase.SaveAssets();
            return data;
        }

        /// <summary>
        /// Весло в правую руку. Держит его в бою OarHold: в ходьбе как посох, в ударе обеими руками.
        /// </summary>
        private static void FerrymanOar()
        {
            var skin = AssetDatabase.LoadAssetAtPath<CharacterSkin>(FerrymanSkinPath);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(FerryOarPath + ".fbx");
            if (skin == null || skin.model == null || model == null)
            {
                Debug.LogWarning("[Survival Life] Паромщик: нет скина или весла");
                return;
            }
            var material = AssetDatabase.LoadAssetAtPath<Material>(CityFolder + "M_FerryOar.mat");
            if (material == null)
            {
                material = new Material(AssetDatabase.LoadAssetAtPath<Material>(PropsFolder + "SalvageCars/M_Ash.mat"));
                AssetDatabase.CreateAsset(material, CityFolder + "M_FerryOar.mat");
            }
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(FerryOarPath + ".png"));
            EditorUtility.SetDirty(material);

            // Корень префаба — конец древка, лопасть вверх. Древко у модели толщиной с голову: сужаем, чтобы кулак его обхватил
            var root = new GameObject("FerryOar", typeof(MeshFilter), typeof(MeshRenderer));
            var source = (GameObject)Object.Instantiate(model);
            MeshFilter shape = source.GetComponentInChildren<MeshFilter>();
            Bounds size = shape.GetComponent<Renderer>().bounds;
            Quaternion stand = size.size.z > size.size.y ? Quaternion.Euler(-90f, 0f, 0f) : Quaternion.identity;
            float scale = FerryOarLength / Mathf.Max(size.size.y, size.size.z);
            Mesh mesh = Object.Instantiate(shape.sharedMesh);
            mesh.name = "FerryOarMesh";
            var points = mesh.vertices;
            float end = float.MaxValue;
            for (int i = 0; i < points.Length; i++)
            {
                points[i] = stand * (shape.transform.TransformPoint(points[i]) - size.center) * scale;
                end = Mathf.Min(end, points[i].y);
            }
            Vector2 middle = Vector2.zero;
            int count = 0;
            foreach (Vector3 p in points)
            {
                if (p.y - end > 0.9f && p.y - end < 2f) // голое древко между обмотками
                {
                    middle += new Vector2(p.x, p.z);
                    count++;
                }
            }
            middle /= Mathf.Max(1, count);
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 p = points[i];
                float blade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2f, 2.6f, p.y - end)), thin = Mathf.Lerp(FerryShaftThin, 0.85f, blade);
                points[i] = new Vector3((p.x - middle.x) * thin, p.y - end, (p.z - middle.y * (1f - blade)) * thin);
            }
            mesh.vertices = points;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            Object.DestroyImmediate(source);
            root.GetComponent<MeshFilter>().sharedMesh = SaveFerryOarMesh(mesh);
            root.GetComponent<MeshRenderer>().sharedMaterial = material;
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, FerryOarPath + ".prefab");
            Object.DestroyImmediate(root);

            skin.attachments = new[]
            {
                new CharacterSkin.Attachment
                {
                    prefab = prefab, bone = HumanBodyBones.RightHand, scale = 1f, // как держать, решает OarHold
                },
            };
            EditorUtility.SetDirty(skin);
        }

        private static Mesh SaveFerryOarMesh(Mesh mesh)
        {
            string path = FerryOarPath + "Mesh.asset";
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            EditorUtility.CopySerialized(mesh, old);
            Object.DestroyImmediate(mesh);
            return old;
        }

        private const float FerryShaftThin = 0.45f; // древко станет 15 см толщиной
    }
}
