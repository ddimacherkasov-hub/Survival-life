using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>Кирка вместо тяпки: движение одно, инструмент другой. Ставится на кость тяпки по её же размерам, поэтому подходит любой модели.</summary>
    public partial class ResidentFigure
    {
        private const float HoeLength = 1.31f; // м, по ней масштаб: у Норы модель в сантиметрах

        private Renderer pick;
        private bool picks, climbing, seated;

        /// <summary>Доля движения работы, 0–1: по ней бьют крошка и звук.</summary>
        public float WorkBeat => visual.Animator != null ? Mathf.Repeat(visual.Animator.GetCurrentAnimatorStateInfo(0).normalizedTime, 1f) : 0f;

        /// <summary>Лезет по лестнице; rung — середина любой её перекладины.</summary>
        public void Climb(bool on, Vector3 rung)
        {
            if (on)
            {
                Hands()?.Climb(rung);
            }
            else if (climbing)
            {
                hands?.Release();
            }
            climbing = on;
        }

        /// <summary>Умеет сидеть? У деда рука-варежка, он слушает эфир стоя.</summary>
        public bool Sits => Hands() != null;

        /// <summary>Сидит на табурете за столом, руки на столе.</summary>
        public void Seat(bool on)
        {
            if (on)
            {
                Hands()?.Desk();
            }
            else if (seated)
            {
                hands?.Release();
            }
            seated = on;
        }

        /// <summary>Взять кирку (начало сетки — верх рукояти, рукоять вниз) или вернуть тяпку.</summary>
        public void Pick(Mesh mesh, Material material, bool on)
        {
            if (on && pick == null && tools[(int)WorkPose.Dig] is SkinnedMeshRenderer hoe)
            {
                int grip = System.Array.FindIndex(hoe.bones, b => b.name == "Tool"); // кость, на которой висит тяпка
                Bounds size = hoe.sharedMesh.bounds;
                float scale = size.size.y / HoeLength;
                var place = Matrix4x4.TRS(new Vector3(size.center.x, size.max.y, size.min.z + 0.017f * scale), Quaternion.identity, Vector3.one * scale);
                Matrix4x4 local = hoe.sharedMesh.bindposes[grip] * place;
                var go = new GameObject("Pick", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(hoe.bones[grip], false);
                go.transform.localPosition = local.GetPosition();
                go.transform.localRotation = local.rotation;
                go.transform.localScale = local.lossyScale;
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                pick = go.GetComponent<MeshRenderer>();
                pick.sharedMaterial = material;
                pick.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                pick.enabled = false;
            }
            picks = on && pick != null;
            if (!picks && pick != null)
            {
                pick.enabled = false;
            }
        }
    }
}
