using UnityEngine;

namespace SurvivalLife.Enemies
{
    /// <summary>Облако конфетти (прыжок Конферансье, лопнувший манекен): разноцветные кусочки разлетаются и падают.</summary>
    public class ConfettiBurst : MonoBehaviour
    {
        private const float Lifetime = 1.4f;

        private Transform[] pieces;
        private Vector3[] velocities;
        private float startTime;

        public static void Spawn(Vector3 position, int count, Material material, float power = 6f)
        {
            var go = new GameObject("Confetti");
            go.transform.position = position;
            var burst = go.AddComponent<ConfettiBurst>();
            burst.Build(count, material, power);
        }

        private void Build(int count, Material material, float power)
        {
            startTime = Time.time;
            pieces = new Transform[count];
            velocities = new Vector3[count];
            var block = new MaterialPropertyBlock();
            for (int i = 0; i < count; i++)
            {
                GameObject p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                p.name = "Piece";
                Destroy(p.GetComponent<Collider>());
                p.transform.SetParent(transform, false);
                p.transform.localScale = new Vector3(0.18f, 0.03f, 0.12f);
                p.transform.localRotation = Random.rotation;
                var rend = p.GetComponent<Renderer>();
                if (material != null)
                {
                    rend.sharedMaterial = material;
                }
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                block.SetColor("_BaseColor", Color.HSVToRGB(Random.value, 0.8f, 1f));
                rend.SetPropertyBlock(block);
                pieces[i] = p.transform;
                Vector3 dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) + 0.4f;
                velocities[i] = dir.normalized * Random.Range(power * 0.5f, power);
            }
        }

        private void Update()
        {
            float age = Time.time - startTime;
            if (age >= Lifetime)
            {
                Destroy(gameObject);
                return;
            }
            float dt = Time.deltaTime;
            for (int i = 0; i < pieces.Length; i++)
            {
                velocities[i] += Vector3.down * 9f * dt;
                velocities[i] *= 1f - 2.5f * dt; // сопротивление воздуха — кружатся
                pieces[i].localPosition += velocities[i] * dt;
                pieces[i].Rotate(300f * dt, 200f * dt, 0f, Space.Self);
            }
        }
    }
}
