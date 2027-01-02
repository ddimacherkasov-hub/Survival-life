using System.Collections.Generic;
using UnityEngine;

namespace SurvivalLife.Visual
{
    /// <summary>
    /// Клинок, который выходит из ножен через устье и уходит в него же. Всё, что ещё внутри, не торчит сквозь стенку:
    /// вершины дальше устья прижаты к сечению клинка у самого устья. Рукоять и гарда не меняются.
    /// Ножны и клинок стоят в одних осях: ноль на рукояти, +y — к острию.
    /// </summary>
    internal sealed class SheathedBlade
    {
        private const float Step = .04f;    // шаг, с которым известна середина клинка: он изогнут
        private const float Guard = .022f;  // гарда чуть заходит за край устья, её не трогать
        private const float Inside = .012f; // сечение прячется чуть глубже края устья

        private readonly Mesh mesh;
        private readonly Vector3[] whole, now;
        private readonly int[] blade;       // вершины дальше гарды
        private readonly float[] middle;    // z середины клинка через каждый Step от устья
        private readonly float mouth, tip;
        private float shown = -1f;

        /// <summary>Длина клинка от устья до острия, метров.</summary>
        public float Length => tip - mouth;

        public SheathedBlade(Transform model, Transform sheath)
        {
            var filter = model.GetComponent<MeshFilter>();
            mesh = Object.Instantiate(filter.sharedMesh);
            filter.sharedMesh = mesh;
            mouth = sheath.GetComponent<MeshFilter>().sharedMesh.bounds.min.y;
            tip = mesh.bounds.max.y;
            whole = mesh.vertices;
            now = mesh.vertices;
            var far = new List<int>();
            for (int i = 0; i < whole.Length; i++)
            {
                if (whole[i].y > mouth + Guard) far.Add(i);
            }
            blade = far.ToArray();
            middle = new float[Mathf.CeilToInt(Length / Step) + 1];
            for (int k = 1; k < middle.Length; k++)
            {
                float low = float.PositiveInfinity, high = float.NegativeInfinity, y = mouth + k * Step;
                foreach (int i in blade)
                {
                    if (Mathf.Abs(whole[i].y - y) > Step) continue;
                    low = Mathf.Min(low, whole[i].z);
                    high = Mathf.Max(high, whole[i].z);
                }
                middle[k] = low <= high ? (low + high) * .5f : middle[k - 1];
            }
            // У самой гарды середину не измерить: рядом сама гарда
            middle[0] = middle[1] = middle[2];
        }

        private float Middle(float y)
        {
            float k = Mathf.Clamp((y - mouth) / Step, 0f, middle.Length - 1.001f);
            return Mathf.Lerp(middle[(int)k], middle[(int)k + 1], k - (int)k);
        }

        /// <summary>Точка посередине клинка, которая вышла на <paramref name="length"/> метров от устья, в осях модели.</summary>
        public Vector3 At(float length) => new Vector3(0f, mouth + length, Middle(mouth + length));

        /// <summary>Показать столько клинка, считая от гарды; остальное в ножнах.</summary>
        public void Show(float length)
        {
            length = Mathf.Clamp(length, 0f, Length);
            if (Mathf.Abs(length - shown) < .0001f) return;
            shown = length;
            float edge = length >= Length ? float.PositiveInfinity : mouth + length + Inside, centre = Middle(edge);
            foreach (int i in blade)
            {
                Vector3 p = whole[i];
                if (p.y > edge) p = new Vector3(p.x, edge, p.z - Middle(p.y) + centre);
                now[i] = p;
            }
            mesh.SetVertices(now);
        }

        public void Dispose() => Object.Destroy(mesh);
    }
}
