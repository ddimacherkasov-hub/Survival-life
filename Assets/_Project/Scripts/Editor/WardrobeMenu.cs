using System.Collections.Generic;
using SurvivalLife.Camp;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Survival Life → Create Wardrobes — одежда жителей (Data/Survivors/Wardrobes): у каждой из четырёх моделей свой набор
    /// нарядов по именам. Создаёт недостающее, существующее не трогает — цвета настраиваются в Inspector. Зовётся и генератором
    /// сцены базы (<see cref="SurvivorsMenu.GetOrCreateLooks"/>).
    /// Маски и вещи — Art/Models/Wear.
    /// </summary>
    public static class WardrobeMenu
    {
        private const string Folder = "Assets/_Project/Data/Survivors/Wardrobes";
        private const string WearFolder = ModelImportRules.WearFolder;
        private const string Textures = WearFolder + "/Textures/";
        private const string SkinMaterials = "Assets/_Project/Data/Skins/Materials/M_";

        /// <summary>Средняя яркость ткани на картинках (посчитана при разметке масок): от неё шейдер считает складки.</summary>
        private static Dictionary<string, Vector4> Means => new Dictionary<string, Vector4>
        {
            ["survivor_1"] = new Vector4(0.1995f, 0.1041f, 0.1149f, 0.3551f),
            ["survivor_2"] = new Vector4(0.1180f, 0.0785f, 0.0839f, 0.2713f),
            ["survivor_3"] = new Vector4(0.1442f, 0.0877f, 0.0639f, 0.0840f),
            ["survivor_4"] = new Vector4(0.1935f, 0.2872f, 0.0635f, 0.2259f),
            ["wear"] = new Vector4(0.6025f, 0.4153f, 0.2054f, 0.1293f),
        };

        private static Dictionary<string, string[]> PartNames => new Dictionary<string, string[]>
        {
            ["survivor_1"] = new[] { "Рубашка", "Штаны и куртка на поясе", "Кепка", "Длинные рукава" },
            ["survivor_2"] = new[] { "Куртка", "Джинсы", "Платок", "Футболка" },
            ["survivor_3"] = new[] { "Худи", "Штаны", "Шапка", "Обувь" },
            ["survivor_4"] = new[] { "Кофта", "Верх формы", "Волосы", "Штаны формы" },
        };

        [MenuItem("Survival Life/Create Wardrobes")]
        private static void CreateMenu()
        {
            Selection.activeObject = SurvivorsMenu.GetOrCreateLooks();
        }

        /// <summary>Одежда модели survivor_N; null — для неё нет масок.</summary>
        public static Wardrobe GetOrCreate(string model)
        {
            string path = Folder + "/Wardrobe_" + model + ".asset";
            var wardrobe = AssetDatabase.LoadAssetAtPath<Wardrobe>(path);
            if (wardrobe != null)
            {
                return wardrobe;
            }
            var plain = AssetDatabase.LoadAssetAtPath<Material>(SkinMaterials + model + ".mat");
            var mask = AssetDatabase.LoadAssetAtPath<Texture2D>(Textures + model + "_mask.png");
            if (plain == null || mask == null || !Outfits().TryGetValue(model, out Wardrobe.Outfit[] outfits))
            {
                return null;
            }
            if (!AssetDatabase.IsValidFolder(Folder))
            {
                AssetDatabase.CreateFolder("Assets/_Project/Data/Survivors", "Wardrobes");
            }
            wardrobe = ScriptableObject.CreateInstance<Wardrobe>();
            wardrobe.partNames = PartNames[model];
            wardrobe.plain = plain;
            wardrobe.cloth = ClothMaterial("M_outfit_" + model, plain, null, mask,
                AssetDatabase.LoadAssetAtPath<Texture2D>(Textures + model + "_pattern_mask.png"), Means[model]);
            wardrobe.things = AssetDatabase.LoadAssetAtPath<GameObject>(WearFolder + "/wear_" + model + ".fbx");
            wardrobe.thingsMaterial = ClothMaterial("M_wear", plain,
                AssetDatabase.LoadAssetAtPath<Texture2D>(Textures + "wear_baseColor.png"),
                AssetDatabase.LoadAssetAtPath<Texture2D>(Textures + "wear_mask.png"), null, Means["wear"]);
            wardrobe.outfits.AddRange(outfits);
            AssetDatabase.CreateAsset(wardrobe, path);
            return wardrobe;
        }

        /// <summary>Свет и тени — как у самой модели, плюс маска одежды.</summary>
        private static Material ClothMaterial(string name, Material like, Texture2D paint, Texture2D mask, Texture2D patterns, Vector4 mean)
        {
            string path = Folder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
            {
                return material;
            }
            material = new Material(like) { name = name };
            if (paint != null)
            {
                material.SetTexture("_BaseMap", paint);
            }
            material.SetTexture("_OutfitMask", mask);
            material.SetTexture("_OutfitPattern", patterns);
            material.SetVector("_OutfitMean", mean);
            material.SetFloat("_Outfit", 1f);
            material.EnableKeyword("_OUTFIT");
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static Wardrobe.Cloth Dye(int color, ClothPattern pattern = ClothPattern.None, int second = 0xFFFFFF) =>
            new Wardrobe.Cloth { dyed = true, color = Hex(color), pattern = pattern, second = Hex(second) };

        private static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        /// <summary>null — как нарисовано на модели.</summary>
        private static Wardrobe.Outfit Of(string name, params Wardrobe.Cloth[] parts)
        {
            for (int i = 0; i < parts.Length; i++)
            {
                parts[i] ??= new Wardrobe.Cloth();
            }
            return new Wardrobe.Outfit { name = name, parts = parts };
        }

        private static Wardrobe.Outfit With(this Wardrobe.Outfit outfit, string thing, int color = -1)
        {
            outfit.thing = thing;
            outfit.thingCloth = color < 0 ? new Wardrobe.Cloth() : Dye(color);
            return outfit;
        }

        /// <summary>Кто во что одет: части — по PartNames, потом вещь.</summary>
        private static Dictionary<string, Wardrobe.Outfit[]> Outfits() => new Dictionary<string, Wardrobe.Outfit[]>
        {
            ["survivor_1"] = new[]
            {
                Of("Walter", null, null, null, null),
                Of("Greg", Dye(0x8A4039, ClothPattern.Plaid, 0x2C2225), Dye(0x445267), Dye(0x2E374A), Dye(0x8A4039, ClothPattern.Plaid, 0x2C2225)),
                Of("Hank", Dye(0xBEB7AA), Dye(0x604C3B), Dye(0x863C36), null).With("Vest", 0x465547),
                Of("Roy", Dye(0xBEB7A8, ClothPattern.Stripes, 0x333E55), Dye(0x414144), Dye(0x313134), Dye(0xBEB7A8, ClothPattern.Stripes, 0x333E55)),
                Of("Earl", Dye(0xA48145), Dye(0x3C483C), Dye(0x554636), Dye(0xA48145)).With("Hat"),
                Of("Dale", Dye(0x486046, ClothPattern.Plaid, 0xBEB18C), Dye(0x836F54), Dye(0x554636), Dye(0x486046, ClothPattern.Plaid, 0xBEB18C)).With("Hat", 0x604B38),
                Of("Clyde", Dye(0x3A3A3F), Dye(0x67644D, ClothPattern.Camo, 0x3A3F2E), Dye(0xC59548), null).With("Helmet", 0xC59548),
            },
            ["survivor_2"] = new[]
            {
                Of("Annie", null, null, null, null),
                Of("Daisy", Dye(0x4E627D), Dye(0x918167), Dye(0xBA9950), Dye(0xC5BFB3)),
                Of("Carol", Dye(0x8C3C39, ClothPattern.Plaid, 0x272124), Dye(0x3A404F), Dye(0xBEB7AB), Dye(0xBEB7AB)).With("Hat"),
                Of("Molly", Dye(0x604257), Dye(0x606062), Dye(0x657D5C), Dye(0xBEB7AB)).With("Backpack", 0x616750),
                Of("Tina", Dye(0xA98449), Dye(0x3F4658), Dye(0x384560), Dye(0xBEB7AB, ClothPattern.Stripes, 0x384560)),
                Of("Rose", Dye(0xAF7774, ClothPattern.Plaid, 0xD2C1B5), Dye(0x675041), Dye(0xA46066), Dye(0xD0CABF)),
                Of("June", Dye(0x3E6764), Dye(0x9E8F76), Dye(0xC5B796), Dye(0xBE7D58)).With("Hat", 0xCCC0A4),
                Of("Sally", Dye(0x9C9892), Dye(0x5A423A), Dye(0x527291), Dye(0x527291, ClothPattern.Stripes, 0xCAC6BD)).With("Backpack", 0x8A5742),
            },
            ["survivor_3"] = new[]
            {
                Of("Eddie", null, null, null, null),
                Of("Leo", Dye(0x87878A, ClothPattern.Sleeves, 0x38425C), Dye(0x435169), Dye(0x353539), Dye(0xAFACA7)),
                Of("Nick", Dye(0x4D674C), Dye(0x938166), Dye(0xBE9B4E), null).With("Backpack", 0x8A7354),
                Of("Pete", Dye(0x91403B), Dye(0x36363B), Dye(0x7A7A7D), Dye(0xAB4C45)).With("Backpack", 0x4A5367),
                Of("Sam", Dye(0xBEB7AB, ClothPattern.Stripes, 0x496683), Dye(0x58493D), Dye(0x496683), Dye(0x58493D)),
                Of("Ted", Dye(0x38383D), Dye(0x67664F, ClothPattern.Camo, 0x3A3F2E), Dye(0xB46C3F), Dye(0x414142)),
                Of("Matt", Dye(0x63333C, ClothPattern.Sleeves, 0xC5BCA7), Dye(0x434C60), Dye(0xC5BCA7), Dye(0xB4B0A8)),
            },
            ["survivor_4"] = new[]
            {
                Of("Helen", null, null, null, null),
                Of("Jane", Dye(0xCCC8BF), Dye(0x506C91), Dye(0x674A37), Dye(0x506C91)).With("Bag", 0xB4AD99),
                Of("Zoe", Dye(0x3B445E), Dye(0x86454E), Dye(0xBEA171), Dye(0x86454E)),
                Of("Holly", Dye(0x546D53), Dye(0xCCC5B9), Dye(0x99593E), Dye(0x63594E)),
                Of("Ruth", Dye(0xAF8B4B), Dye(0x4D4D55), Dye(0xBEBCB9), Dye(0x4D4D55)),
                Of("Christie", Dye(0x914943, ClothPattern.Plaid, 0xCCBFAA), Dye(0xC5BFB4), Dye(0x44332C), Dye(0x445067)).With("Bag", 0x5A6049),
                Of("Donna", Dye(0xC5BFB4, ClothPattern.Stripes, 0x496D70), Dye(0x496D70), Dye(0x302F32), Dye(0x555458)),
                Of("Nora", Dye(0x725B79), Dye(0xA5B4AD), Dye(0x8A6D4F), Dye(0xA5B4AD)).With("Bag", 0x834840),
                Of("NoraKane", Dye(0xA85F2B), Dye(0x33404F), Dye(0x74382A), Dye(0x33404F)), // Нора Кейн: заводская роба
            },
        };
    }
}
