using SurvivalLife.Camp;
using SurvivalLife.Enemies;
using SurvivalLife.Raid;
using SurvivalLife.Visual;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// «Семь имён», часть «Сварщик»: камера Дойла на нижнем ярусе (третья с востока, MilitaryUnder.cs), пути обхода с фонарями и караул по
    /// тревоге; вид Дойла — модель fighter_3 в своей одежде (Textures/doyle); голова прожектора для фермы — Resources/YardLight.prefab.
    /// </summary>
    public static partial class SevenNamesMenu
    {
        private const float Under = 320f; // нижний ярус на карте сцены (MilUnderZ)
        private const string Skins = "Assets/_Project/Data/Skins/", DoyleLook = Skins + "Skin_doyle.asset", DoyleTexture = "Assets/_Project/Art/Models/Characters/Textures/doyle/doyle_baseColor.png";

        private static Vector3 Low(float x, float z) => new Vector3(x, 0f, Under + z);

        private static void BuildDoyle(Transform root, SevenNames names)
        {
            // Камера x 54..62: западная половина фасада стоит в сцене, в проёме — такая же решётка на петле
            Transform cage = Child(root, "DoyleCage", Low(58f, 48f));
            GameObject bars = PrototypeSceneBuilder.MilLoose(cage, "Military/CellA", Low(59.9f, 48f));
            bars.transform.localScale = new Vector3(0.94f, 1f, 1f);
            foreach (Collider old in bars.GetComponentsInChildren<Collider>())
            {
                Object.DestroyImmediate(old);
            }
            var solid = cage.gameObject.AddComponent<BoxCollider>();
            solid.center = new Vector3(1.85f, 1.5f, 0f);
            solid.size = new Vector3(3.8f, 3f, 0.3f);
            var hole = cage.gameObject.AddComponent<NavMeshObstacle>();
            hole.center = solid.center;
            hole.size = solid.size;
            hole.carving = true;
            HoldSpot bolt = Child(root, "DoyleBolt", Low(59.9f, 46.6f)).gameObject.AddComponent<HoldSpot>().SetupInEditor(4f, 2.2f, 3f, 11f, false, 2.9f, "ui.raid.doyle_bolt", "ui.raid.doyle_bolt_lost");
            Transform stand = Child(root, "DoyleStand", Low(59.6f, 51.6f));
            stand.rotation = Quaternion.Euler(0f, 180f, 0f);

            var ropes = AssetDatabase.LoadAssetAtPath<GameObject>(ModelImportRules.PropsFolder + "/rescue_ropes.fbx");
            GameObject bang = Object.Instantiate(ropes.transform.Find("Bang").gameObject, root);
            bang.name = "Sign";
            bang.transform.localPosition = Vector3.down * 20f; // образец: копия встаёт над Дойлом
            bang.GetComponent<Renderer>().sharedMaterial = PrototypeSceneBuilder.GetOrCreateUnlitMaterial("RescueMarker", new Color(1f, 0.85f, 0.1f));

            RaiderAI Guard(string id) => AssetDatabase.LoadAssetAtPath<RaiderAI>("Assets/_Project/Prefabs/P_Raider_" + id + ".prefab");
            var rounds = new[]
            {
                // Коридор перед лифтом и караулкой
                new SevenNames.Round { prefab = Guard("CompanyShooter"), way = new[] { Low(-12f, 22f), Low(23f, 23.5f), Low(50f, 22f), Low(23f, 20.5f) } },
                // По залу камер, мимо всех решёток
                new SevenNames.Round { prefab = Guard("CompanyBrawler"), way = new[] { Low(9f, 45f), Low(38f, 45f), Low(64f, 44f), Low(63f, 31f), Low(38f, 35f), Low(10f, 31f) } },
                // Лифт и поперечный проход
                new SevenNames.Round { prefab = Guard("CompanyShooter"), way = new[] { Low(0f, 56f), Low(0f, 30f), Low(-9f, 21f), Low(-9f, 6f), Low(9f, 6f), Low(9f, 21f), Low(0f, 30f) } },
            };
            names.SetupDoyleInEditor(cage, bolt, new Rect(54f, Under + 47f, 8f, 13f), stand, DoyleSkin(),
                bang, rounds, new Rect(-44f, Under, 114f, 60f), new[] { Guard("CompanyShooter"), Guard("CompanyBrawler"), Guard("CompanyShooter") },
                new[] { Low(-50f, 22f), Low(0f, 64f), Low(-52f, 64f), Low(53f, 66f), Low(66f, 22f) });

            GameObject head = PrototypeSceneBuilder.MilLoose(null, "Military/LightHead", Vector3.zero, 0f, 0.62f);
            var light = new GameObject(YardLight.ResourcePath);
            head.transform.SetParent(light.transform, false);
            PrefabUtility.SaveAsPrefabAsset(light, "Assets/_Project/Resources/" + YardLight.ResourcePath + ".prefab");
            Object.DestroyImmediate(light);
        }

        /// <summary>Дойл — модель бойца fighter_3, но в выцветшей форме роты: своя картинка и свой материал.</summary>
        private static CharacterSkin DoyleSkin()
        {
            var old = AssetDatabase.LoadAssetAtPath<CharacterSkin>(Skins + "Skin_fighter_3.asset");
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(DoyleTexture);
            const string path = Skins + "Materials/M_doyle.mat";
            var cloth = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (cloth == null)
            {
                AssetDatabase.CreateAsset(cloth = new Material(AssetDatabase.LoadAssetAtPath<Material>(Skins + "Materials/M_fighter_3.mat")), path);
            }
            cloth.SetTexture("_BaseMap", texture);
            EditorUtility.SetDirty(cloth);
            var skin = AssetDatabase.LoadAssetAtPath<CharacterSkin>(DoyleLook);
            if (skin == null)
            {
                AssetDatabase.CreateAsset(skin = Object.Instantiate(old), DoyleLook);
            }
            skin.materials = (CharacterSkin.MaterialOverride[])old.materials.Clone();
            for (int i = 0; i < skin.materials.Length; i++)
            {
                if (skin.materials[i].material.name == "M_fighter_3")
                {
                    skin.materials[i].material = cloth;
                }
            }
            EditorUtility.SetDirty(skin);
            return skin;
        }
    }
}
