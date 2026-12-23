using UnityEngine;
using UnityEngine.Rendering;

namespace SurvivalLife.Enemies
{
    /// <summary>Летящий снаряд выглядит так же, как в руке бросавшего: вместо шарика — меш из модели (Сорванец, рейдеры).</summary>
    public static class ThrownLook
    {
        public static void Dress(GameObject thrown, Renderer inHand)
        {
            if (thrown == null || !(inHand is SkinnedMeshRenderer skinned) || skinned.sharedMesh == null)
            {
                return;
            }
            foreach (Renderer r in thrown.GetComponentsInChildren<Renderer>())
            {
                r.enabled = false;
            }
            var go = new GameObject("GrenadeModel");
            go.transform.SetParent(thrown.transform, false);
            Vector3 parent = thrown.transform.lossyScale;
            Vector3 own = skinned.transform.lossyScale;
            go.transform.localScale = new Vector3(own.x / parent.x, own.y / parent.y, own.z / parent.z);
            var mesh = new GameObject("Mesh");
            mesh.transform.SetParent(go.transform, false);
            mesh.transform.localPosition = -skinned.sharedMesh.bounds.center;
            mesh.AddComponent<MeshFilter>().sharedMesh = skinned.sharedMesh;
            var rend = mesh.AddComponent<MeshRenderer>();
            rend.sharedMaterials = skinned.sharedMaterials;
            rend.shadowCastingMode = ShadowCastingMode.On;
        }
    }
}
