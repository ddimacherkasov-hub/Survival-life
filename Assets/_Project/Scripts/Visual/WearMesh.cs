using UnityEngine;

namespace SurvivalLife.Visual
{
    /// <summary>
    /// Вещь на герое из файла .slwear: сетка в позе покоя героя и имена костей, на которых она сидит.
    /// Надевает <see cref="Put"/>: кости берёт у самого героя, своего скелета у вещи нет.
    /// </summary>
    public class WearMesh : ScriptableObject
    {
        public Mesh mesh;
        public string[] bones = new string[0];

        /// <summary>Надеть на героя. <paramref name="body"/> — его сетка, по ней находятся кости. <paramref name="extra"/> — своя кость вещи.</summary>
        public SkinnedMeshRenderer Put(SkinnedMeshRenderer body, Material material, Transform extra = null)
        {
            var found = new Transform[bones.Length];
            foreach (Transform bone in body.bones)
            {
                int i = bone ? System.Array.IndexOf(bones, bone.name) : -1;
                if (i >= 0) found[i] = bone;
            }
            int own = extra ? System.Array.IndexOf(bones, extra.name) : -1;
            if (own >= 0) found[own] = extra;
            for (int i = 0; i < found.Length; i++)
            {
                if (!found[i])
                {
                    Debug.LogWarning($"{name}: у героя нет кости {bones[i]}");
                    return null;
                }
            }
            var skin = new GameObject(name).AddComponent<SkinnedMeshRenderer>();
            skin.transform.SetParent(body.transform.parent, false);
            skin.gameObject.layer = body.gameObject.layer;
            skin.sharedMesh = mesh;
            skin.bones = found;
            skin.rootBone = body.rootBone;
            skin.localBounds = body.localBounds; // рамка та же, что у тела: вещь не пропадёт раньше героя
            skin.sharedMaterial = material;
            skin.shadowCastingMode = body.shadowCastingMode;
            skin.updateWhenOffscreen = body.updateWhenOffscreen;
            return skin;
        }
    }
}
