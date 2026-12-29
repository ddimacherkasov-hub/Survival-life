using System.Collections.Generic;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Полоски прочности над секциями забора: видны, пока секцию бьют, и рядом с героем, если она побита. Целые секции
    /// полосок не показывают. Ставит себя сам (<see cref="FenceBreach"/>).
    /// </summary>
    public class FenceBars : MonoBehaviour
    {
        private const float Width = 1.5f, Thick = 0.16f, Height = 2.35f;
        private const float ShowAfterHit = 4f;
        private const float HeroReach = 7f;

        private class Bar
        {
            public Transform Root;
            public Transform Fill;
            public SpriteRenderer Color;
        }

        private CampController camp;
        private Camera cam;
        private Sprite white;
        private float[] seen = new float[0];
        private float[] hitAt = new float[0];
        private readonly List<Bar> bars = new List<Bar>();

        /// <summary>Сколько полосок сейчас на экране (для проверок).</summary>
        public int Visible { get; private set; }

        internal void Setup(CampController controller) => camp = controller;

        private void LateUpdate()
        {
            IReadOnlyList<FenceSection> sections = camp.FenceSections;
            if (seen.Length != sections.Count)
            {
                seen = new float[sections.Count];
                hitAt = new float[sections.Count];
                for (int i = 0; i < seen.Length; i++)
                {
                    seen[i] = camp.SectionDamage(i);
                    hitAt[i] = float.NegativeInfinity;
                }
            }
            int used = 0;
            Vector3 hero = camp.Hero != null ? camp.Hero.position : Vector3.positiveInfinity;
            for (int i = 0; i < seen.Length; i++)
            {
                float damage = camp.SectionDamage(i);
                if (damage > seen[i])
                {
                    hitAt[i] = Time.time;
                }
                seen[i] = damage;
                if (damage <= 0f || Time.time - hitAt[i] > ShowAfterHit && (sections[i].Center - hero).sqrMagnitude > HeroReach * HeroReach)
                {
                    continue;
                }
                Show(used++, sections[i], 1f - damage);
            }
            Visible = used;
            for (int i = used; i < bars.Count; i++)
            {
                bars[i].Root.gameObject.SetActive(false);
            }
        }

        private void Show(int index, FenceSection section, float left)
        {
            while (bars.Count <= index)
            {
                bars.Add(Create());
            }
            if (cam == null)
            {
                cam = Camera.main;
            }
            Bar bar = bars[index];
            bar.Root.gameObject.SetActive(true);
            bar.Root.position = section.Center + Vector3.up * Height;
            if (cam != null)
            {
                bar.Root.rotation = cam.transform.rotation;
            }
            bar.Fill.localScale = new Vector3(Mathf.Max(0.001f, Width * left), Thick, 1f);
            bar.Fill.localPosition = new Vector3(-Width * (1f - left) * 0.5f, 0f, -0.01f);
            bar.Color.color = Color.Lerp(new Color(0.9f, 0.22f, 0.13f), new Color(0.98f, 0.78f, 0.25f), left * 1.6f);
        }

        private Bar Create()
        {
            if (white == null)
            {
                Texture2D pixel = Texture2D.whiteTexture;
                white = Sprite.Create(pixel, new Rect(0f, 0f, pixel.width, pixel.height), new Vector2(0.5f, 0.5f), pixel.width);
            }
            var root = new GameObject("FenceBar");
            root.transform.SetParent(transform, false);
            Transform back = Piece(root.transform, new Color(0.09f, 0.08f, 0.07f, 0.9f), 20);
            back.localScale = new Vector3(Width + 0.1f, Thick + 0.1f, 1f);
            Transform fill = Piece(root.transform, Color.white, 21);
            return new Bar { Root = root.transform, Fill = fill, Color = fill.GetComponent<SpriteRenderer>() };
        }

        private Transform Piece(Transform parent, Color color, int order)
        {
            var go = new GameObject("Piece", typeof(SpriteRenderer));
            go.transform.SetParent(parent, false);
            var renderer = go.GetComponent<SpriteRenderer>();
            renderer.sprite = white;
            renderer.color = color;
            renderer.sortingOrder = order;
            return go.transform;
        }
    }
}
