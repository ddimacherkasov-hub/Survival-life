using System.Collections.Generic;
using System.IO;
using System.Linq;
using SurvivalLife.Enemies;
using SurvivalLife.Quests;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Survival Life → Diary → Build: собирает дневник Вилли (Resources/Diary) из данных врагов Data/Enemies и портретов
    /// Art/UI/Diary/&lt;id врага&gt;.png. Новый враг — строка в списке здесь, портрет, имя (nameKey) и текст diary.&lt;id&gt;.text.
    /// </summary>
    public static class DiaryMenu
    {
        private const string Folder = "Assets/_Project/Art/UI/Diary/";
        private const string Enemies = "Assets/_Project/Data/Enemies/";
        private const string BookPath = "Assets/_Project/Resources/" + DiaryBook.ResourcePath + ".asset";

        // Порядок на странице: от обычных к редким, в конце — люди
        private static readonly string[] Zombies =
        {
            "Z_Walker", "Z_Runner", "Z_Brute", "Z_Police", "Z_Armored", "Z_Spitter", "Z_Charred", "Z_Larva", "Z_Animator", "Z_Worker", "Z_Soldier", "Z_Drowned", "Z_Diver", "Z_Roadman", "Z_Ram", "Z_SecurityChief",
        };

        private static readonly string[] Raiders = { "R_shooter", "R_brawler", "R_sniper", "R_CompanyShooter", "R_CompanyBrawler", "R_CompanySniper", "R_CompanySapper", "R_CompanyShield", "R_CompanyOfficer" };

        private static readonly (string asset, string location)[] Bosses =
        {
            ("Z_BossBrute", "junkyard"), ("Z_BossButcher", "meat_plant"), ("Z_BossScreamer", "hospital"), ("Z_BossPyro", "oil_depot"),
            ("Z_BossMatriarch", "treatment_plant"), ("Z_BossSorvanets", "raider_camp"), ("Z_BossRingmaster", "amusement_park"),
            ("Z_BossWatchman", "industrial_zone"), ("Z_BossSeven", "military_sector"), ("Z_BossFerryman", "flooded_city"), ("Z_BossCaptain", "flooded_city"),
            ("Z_BossEight", "science_complex"),
        };

        [MenuItem("Survival Life/Diary/Build")]
        public static void Build()
        {
            var book = AssetDatabase.LoadAssetAtPath<DiaryBook>(BookPath);
            if (book == null)
            {
                book = ScriptableObject.CreateInstance<DiaryBook>();
                AssetDatabase.CreateAsset(book, BookPath);
            }
            book.page = Picture("diary_book", 2048, 2048, TextureImporterType.Default);
            Picture("diary_icon", 128, 128, TextureImporterType.Sprite);
            book.icon = AssetDatabase.LoadAssetAtPath<Sprite>(Folder + "diary_icon.png");
            book.quests = AssetDatabase.LoadAssetAtPath<QuestDatabase>("Assets/_Project/Data/Quests/QuestDatabase.asset");
            book.enemies = Zombies.Select(z => Entry(z, null)).Concat(Raiders.Select(RaiderEntry)).ToList();
            book.bosses = Bosses.Select(b => Entry(b.asset, b.location)).ToList();
            EditorUtility.SetDirty(book);
            AssetDatabase.SaveAssets();

            List<string> lost = book.Entries.Where(e => e.picture == null).Select(e => e.Id).ToList();
            Debug.Log("[Survival Life] Дневник собран: врагов " + book.enemies.Count + ", боссов " + book.bosses.Count +
                (lost.Count > 0 ? ". Нет портретов: " + string.Join(", ", lost) : string.Empty));
        }

        private static DiaryEntry Entry(string asset, string location)
        {
            var data = AssetDatabase.LoadAssetAtPath<ZombieData>(Enemies + asset + ".asset");
            return new DiaryEntry { zombie = data, bossLocationId = location, picture = Portrait(data.id), laterStat = data.id == "boss_seven" ? Raid.SevenNames.StatRead : string.Empty };
        }

        private static DiaryEntry RaiderEntry(string asset)
        {
            var data = AssetDatabase.LoadAssetAtPath<RaiderData>(Enemies + asset + ".asset");
            return new DiaryEntry { raider = data, picture = Portrait(data.id) };
        }

        private static Texture2D Portrait(string id) => Picture(id, 1024, 512, TextureImporterType.Default);

        private static Texture2D Picture(string name, int size, int phone, TextureImporterType type)
        {
            string path = Folder + name + ".png";
            if (!File.Exists(path))
            {
                return null;
            }
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            TextureImporterPlatformSettings android = importer.GetPlatformTextureSettings("Android");
            if (!android.overridden || android.maxTextureSize != phone || importer.textureType != type || importer.npotScale != TextureImporterNPOTScale.None)
            {
                importer.textureType = type;
                if (type == TextureImporterType.Sprite)
                {
                    importer.spriteImportMode = SpriteImportMode.Single;
                }
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.maxTextureSize = size;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = type == TextureImporterType.Default && phone < 2048;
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
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
