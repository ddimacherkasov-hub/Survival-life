using UnityEditor;
using UnityEngine;
using SurvivalLife.Raid;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Лужи и газ вместо ровных дисков: масло Свалки и кровь Мясокомбината (OilSurface.shader, как на Нефтебазе, но радиус берут у своей зоны)
    /// и аммиак у земли (GasGround.shader). Вызывают DressJunkGround и DressMeatGround; материалы отдельно — меню Create Puddles And Gas.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        [MenuItem("Survival Life/Effects/Create Puddles And Gas")]
        public static void CreatePuddlesAndGas()
        {
            JunkOilMaterial();
            BloodPoolMaterial();
            GasGroundMaterial();
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Лужи масла и крови, газ у земли: материалы готовы. Сцены пересоздавать не нужно.");
        }

        private static Material JunkOilMaterial() => PuddleMaterial("M_OilSwamp.mat");

        private static Material BloodPoolMaterial()
        {
            Material blood = PuddleMaterial("M_BloodPool.mat");
            blood.SetColor("_Deep", new Color(0.20f, 0.012f, 0.012f));
            blood.SetVector("_Soak", new Vector4(0.040f, 0.008f, 0.007f, 1f));
            blood.SetColor("_Sky", new Color(0.30f, 0.25f, 0.25f));
            blood.SetFloat("_Film", 0f);
            return blood;
        }

        private static Material PuddleMaterial(string file)
        {
            Material material = ShaderMaterial(OilFolder + file, OilFolder + "OilSurface.shader");
            var pool = AssetDatabase.LoadAssetAtPath<Material>(OilFolder + "M_OilPool.mat");
            material.CopyPropertiesFromMaterial(pool);
            material.SetFloat("_Radius", -1f); // радиус даёт HazardZone
            material.SetFloat("_Fill", 0.17f); // берег ближе к краю зоны
            return material;
        }

        private static Material GasGroundMaterial()
        {
            Material gas = ShaderMaterial(EffectsArtFolder + "/M_FX_GasGround.mat", EffectsArtFolder + "/GasGround.shader");
            gas.SetTexture("_Noise", GroundTexture(OilFolder + "OilNoise.png", false, TextureWrapMode.Repeat, 256));
            return gas;
        }

        private static Material ShaderMaterial(string path, string shaderPath)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(AssetDatabase.LoadAssetAtPath<Shader>(shaderPath));
                AssetDatabase.CreateAsset(material, path);
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void DressPuddles(Transform environment, string prefix, Material material)
        {
            foreach (OilPuddle puddle in environment.GetComponentsInChildren<OilPuddle>(true))
                if (puddle.name.StartsWith(prefix))
                    SetHazardMaterial(puddle, material);
        }

        private static void SetHazardMaterial(MonoBehaviour zone, Material material)
        {
            var so = new SerializedObject(zone);
            so.FindProperty("hazardMaterial").objectReferenceValue = material;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
