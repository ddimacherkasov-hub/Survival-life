using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Модели Военного сектора: Art/Models/Props/Military (Military_LOD0/1.fbx, раскраска Military.png). Твёрдые части — здесь,
    /// расставляют их MilitaryLocation.cs (поверхность) и MilitaryUnder.cs (подземелье).
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string MilTruck = "MilTruck/TacTruck", MilApc = "MilApc/Apc", MilNet = "MilNet/CamoNet";
        private const string Ml = "Military/", MilitaryFolder = PropsFolder + Ml;

        [MenuItem("Survival Life/Models/Build Military Props")]
        public static void BuildMilitaryProps()
        {
            foreach (string kit in new[] { "Military", "MilTruck", "MilApc", "MilNet" })
                BuildPropKit(kit);
            MilNetMaterial();
            // Щит щитоносца берёт в руку сам боец (Enemies/RiotShield.cs)
            var shield = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(MilitaryFolder + "RiotShield.prefab"));
            PrefabUtility.UnpackPrefabInstance(shield, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (Transform t in shield.GetComponentsInChildren<Transform>())
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
            PrefabUtility.SaveAsPrefabAsset(shield, "Assets/_Project/Resources/RiotShield.prefab");
            Object.DestroyImmediate(shield);
        }

        /// <summary>Сеть с дырками: материал как у сетки-рабицы (вырез по прозрачности, видна с двух сторон).</summary>
        private static void MilNetMaterial()
        {
            const string folder = PropsFolder + "MilNet/";
            var importer = (TextureImporter)AssetImporter.GetAtPath(folder + "MilNet.png");
            if (!importer.alphaIsTransparency || !importer.mipMapsPreserveCoverage)
            {
                importer.alphaIsTransparency = true;
                importer.mipMapsPreserveCoverage = true;
                importer.alphaTestReferenceValue = 0.5f;
                importer.SaveAndReimport();
            }
            var net = AssetDatabase.LoadAssetAtPath<Material>(folder + "M_MilNet.mat");
            Texture sheet = net.GetTexture("_BaseMap");
            net.shader = AssetDatabase.LoadAssetAtPath<Material>(PropsFolder + "ChainFence/M_ChainLink.mat").shader;
            net.CopyPropertiesFromMaterial(AssetDatabase.LoadAssetAtPath<Material>(PropsFolder + "ChainFence/M_ChainLink.mat"));
            net.SetTexture("_BaseMap", sheet);
            EditorUtility.SetDirty(net);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Твёрдые части (как в WorksSolid): null — коробка по модели, пусто — без коллайдера.</summary>
        private static (float x, float y, float sx, float sy, float height)[] MilitarySolid(string id)
        {
            switch (id)
            {
                case "SevenChain": case "SevenRing": case "SevenDoor": case "SevenChunk": case "RiotShield": return new (float, float, float, float, float)[0];
                case "MlDoor":
                case "HgGate":
                case "BkDoor":
                case "RunLight":
                case "Crater":
                case "Mine":
                case "LightHead":
                case "LightHeadX": return new (float, float, float, float, float)[0];
                case "LiftTop": return new[] { (0f, 2.1f, 4.6f, 0.4f, 4f), (-2.1f, 0f, 0.4f, 4.4f, 4f), (2.1f, 0f, 0.4f, 4.4f, 4f) };
                case "VentHead": return new[] { (0f, 1.35f, 3f, 0.3f, 1.3f), (-1.35f, 0f, 0.3f, 3f, 1.3f), (1.35f, 0f, 0.3f, 3f, 1.3f), (0f, -1.35f, 3f, 0.3f, 1f) };
                case "HangarRib": return new[] { (-7.4f, 0f, 1.2f, 1f, 3f), (7.4f, 0f, 1.2f, 1f, 3f) };
                case "HangarSkin": return new[] { (-7.1f, 0f, 0.9f, 5f, 3f), (7.4f, 0f, 0.5f, 5f, 2f) };
                case "LightTower": return new[] { (0f, 0f, 2.4f, 2.4f, 4f) };
                case "ControlTower": return new[] { (0f, 0f, 4.7f, 4.7f, 6f) };
                case "JetStand": return new[] { (0f, 0f, 3.3f, 3.3f, 3f) };
                case "JetWreck": return new[] { (0f, 0f, 1.5f, 8.4f, 1.6f), (2f, 0.9f, 3f, 1.6f, 1f) };
                case "Radar": return new[] { (0f, 0f, 2.5f, 2.5f, 3f) };
                case "MineSign": return new[] { (0f, 0f, 1f, 0.2f, 1.3f) };
                case "TankA":
                case "TankB": return new[] { (0f, 0f, 1.8f, 1.8f, 3f) };
                case "Ring": return new[] { (0f, 0f, 0.8f, 0.3f, 2f) };
                case "BkSeal": return new[] { (0f, 0f, 4f, 0.8f, 3.2f) };
                case "Rubble": return new[] { (0f, 0f, 3f, 1.5f, 1f) };
                case "Chair": return new[] { (0f, 0f, 1f, 1.1f, 1.6f) };
            }
            return null;
        }
    }
}
