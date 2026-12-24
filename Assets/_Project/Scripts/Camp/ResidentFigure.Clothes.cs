using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>Одежда жителя (<see cref="Wardrobe"/>): цвета ткани и вещь поверх модели.</summary>
    public partial class ResidentFigure
    {
        [NoAutoStaticsCleanup] private static readonly int OutfitPatterns = Shader.PropertyToID("_OutfitPatterns");
        [NoAutoStaticsCleanup] private static readonly int[] OutfitColors = Ids("_OutfitColor");
        [NoAutoStaticsCleanup] private static readonly int[] OutfitSeconds = Ids("_OutfitSecond");
        [NoAutoStaticsCleanup] private static readonly string[] BackThings = { "Backpack", "Bag" }; // там же висит ружьё

        private Renderer thing;
        private bool thingOnBack;
        private readonly List<Material> dyes = new List<Material>();

        private static int[] Ids(string name)
        {
            var ids = new int[Wardrobe.Parts];
            for (int i = 0; i < ids.Length; i++)
            {
                ids[i] = Shader.PropertyToID(name + i);
            }
            return ids;
        }

        /// <summary>Одеть. Звать один раз, сразу после <see cref="Attach"/>.</summary>
        public void Wear(Wardrobe wardrobe, Wardrobe.Outfit outfit)
        {
            if (wardrobe == null || outfit == null)
            {
                return;
            }
            SkinnedMeshRenderer body = null;
            foreach (SkinnedMeshRenderer part in look.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (part.sharedMaterial == wardrobe.plain)
                {
                    body = part;
                    break;
                }
            }
            if (body == null)
            {
                return;
            }
            if (wardrobe.cloth != null && System.Array.Exists(outfit.parts, p => p.dyed))
            {
                body.sharedMaterial = Dyed(wardrobe.cloth, outfit.parts);
            }
            if (!string.IsNullOrEmpty(outfit.thing) && wardrobe.things != null)
            {
                PutOn(wardrobe, outfit, body);
            }
        }

        private void PutOn(Wardrobe wardrobe, Wardrobe.Outfit outfit, SkinnedMeshRenderer body)
        {
            SkinnedMeshRenderer source = System.Array.Find(
                wardrobe.things.GetComponentsInChildren<SkinnedMeshRenderer>(true), r => r.name == outfit.thing);
            if (source == null)
            {
                return;
            }
            // Вещь двигают кости жителя: скелет в файле вещей тот же, кости находим по имени
            var skeleton = new Dictionary<string, Transform>();
            foreach (Transform bone in look.GetComponentsInChildren<Transform>(true))
            {
                skeleton[bone.name] = bone;
            }
            Transform[] bones = source.bones;
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] == null || !skeleton.TryGetValue(bones[i].name, out bones[i]))
                {
                    return; // скелет другой: лучше без вещи
                }
            }
            var worn = new GameObject(outfit.thing) { layer = body.gameObject.layer }.AddComponent<SkinnedMeshRenderer>();
            worn.transform.SetParent(body.transform.parent, false);
            worn.sharedMesh = source.sharedMesh;
            worn.bones = bones;
            // Вещь на теле — границы те же, что у тела, с запасом на поля шляпы и рюкзак
            worn.rootBone = body.rootBone;
            Bounds bounds = body.localBounds;
            bounds.Expand(0.6f);
            worn.localBounds = bounds;
            worn.shadowCastingMode = body.shadowCastingMode;
            worn.receiveShadows = body.receiveShadows;
            worn.renderingLayerMask = body.renderingLayerMask;
            Wardrobe.Cloth cloth = outfit.thingCloth;
            worn.sharedMaterial = cloth.dyed
                ? Dyed(wardrobe.thingsMaterial, new[] { cloth, cloth, cloth, cloth }) // у каждой вещи свой канал маски
                : wardrobe.thingsMaterial;
            thing = worn;
            thingOnBack = System.Array.IndexOf(BackThings, outfit.thing) >= 0;
        }

        private Material Dyed(Material source, Wardrobe.Cloth[] parts)
        {
            var material = new Material(source);
            dyes.Add(material);
            Vector4 patterns = Vector4.zero;
            for (int i = 0; i < Wardrobe.Parts && i < parts.Length; i++)
            {
                Color color = parts[i].color;
                color.a = parts[i].dyed ? 1f : 0f;
                material.SetColor(OutfitColors[i], color);
                material.SetColor(OutfitSeconds[i], parts[i].second);
                patterns[i] = (int)parts[i].pattern;
            }
            material.SetVector(OutfitPatterns, patterns);
            return material;
        }

        /// <summary>Во сне вещи сняты (прошли бы сквозь кровать), с ружьём за спиной нет рюкзака и сумки.</summary>
        private void ShowThing(bool asleep, bool armed)
        {
            if (thing != null)
            {
                thing.enabled = !asleep && !(armed && thingOnBack);
            }
        }

        private void OnDestroy()
        {
            foreach (Material dye in dyes)
            {
                Destroy(dye);
            }
        }
    }
}
