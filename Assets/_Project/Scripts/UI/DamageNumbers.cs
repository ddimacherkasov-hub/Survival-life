using System.Collections.Generic;
using SurvivalLife.Combat;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Всплывающие цифры урона над врагами. Попадания по одной цели за короткое время
    /// (дробь дробовика, очередь) складываются в одно число.
    /// Вешается на Canvas (Screen Space Overlay).
    /// </summary>
    public class DamageNumbers : MonoBehaviour
    {
        [SerializeField] private Font font;
        [SerializeField] private int fontSize = 36;
        [SerializeField] private float lifetime = 0.7f;
        [Tooltip("Насколько всплывает вверх (в пикселях референсного разрешения)")]
        [SerializeField] private float rise = 70f;
        [Tooltip("Попадания чаще этого складываются в одно число")]
        [SerializeField] private float mergeWindow = 0.15f;
        [SerializeField] private Color normalColor = new Color(1f, 0.95f, 0.6f);
        [SerializeField] private Color bigColor = new Color(1f, 0.55f, 0.2f);
        [Tooltip("Урон от этого значения — крупнее и оранжевым")]
        [SerializeField] private float bigDamage = 60f;
        [SerializeField] private Color headshotColor = new Color(1f, 0.25f, 0.25f);
        [SerializeField] private Color legshotColor = new Color(0.55f, 0.8f, 1f);
        [SerializeField] private Color bleedColor = new Color(1f, 0.32f, 0.28f);
        [SerializeField] private Color critColor = new Color(1f, 0.85f, 0.1f);

        private class Entry
        {
            public Text Text;
            public RectTransform Rect;
            public Health Target;
            public Vector3 WorldPosition;
            public float Amount;
            public float StartTime;
            public float LastHitTime;
            public HitKind Kind;
        }

        private readonly List<Entry> active = new List<Entry>();
        private readonly Stack<Entry> pool = new Stack<Entry>();
        private readonly HashSet<Health> subscribed = new HashSet<Health>();
        private RectTransform canvasRect;
        private Camera cam;

        private void Awake()
        {
            canvasRect = GetComponent<RectTransform>();
        }

        private void Update()
        {
            SubscribeNewTargets();
            Animate();
        }

        private void SubscribeNewTargets()
        {
            var all = Health.All;
            for (int i = 0; i < all.Count; i++)
            {
                Health health = all[i];
                if (health == null || health.Team != Team.Enemy || subscribed.Contains(health))
                {
                    continue;
                }
                subscribed.Add(health);
                health.DamagedDetailed += (amount, kind) => OnDamaged(health, amount, kind);
            }
            subscribed.RemoveWhere(h => h == null);
        }

        private void OnDamaged(Health target, float amount, HitKind kind)
        {
            if (this == null || target == null || !SurvivalLife.Core.GameSettings.DamageNumbers)
            {
                return;
            }

            Vector3 head = HeadPosition(target);

            foreach (Entry e in active)
            {
                if (e.Target == target && Time.time - e.LastHitTime <= mergeWindow)
                {
                    e.Amount += amount;
                    e.LastHitTime = Time.time;
                    e.Kind = Stronger(e.Kind, kind);
                    e.WorldPosition = head;
                    e.StartTime = Time.time; // «подпрыгивает» заново
                    UpdateText(e);
                    return;
                }
            }

            Entry entry = pool.Count > 0 ? pool.Pop() : CreateEntry();
            entry.Target = target;
            entry.Amount = amount;
            entry.Kind = kind;
            entry.WorldPosition = head + new Vector3(Random.Range(-0.3f, 0.3f), 0f, Random.Range(-0.3f, 0.3f));
            entry.StartTime = Time.time;
            entry.LastHitTime = Time.time;
            entry.Text.gameObject.SetActive(true);
            UpdateText(entry);
            active.Add(entry);
        }

        private void UpdateText(Entry e)
        {
            bool head = e.Kind == HitKind.Headshot;
            bool crit = e.Kind == HitKind.Critical;
            e.Text.text = Mathf.RoundToInt(e.Amount) + (head ? "!" : crit ? "!!" : string.Empty);
            bool big = head || crit || e.Amount >= bigDamage;
            e.Text.fontSize = big ? Mathf.RoundToInt(fontSize * 1.35f) : fontSize;
            e.Text.color = head ? headshotColor
                : crit ? critColor
                : e.Kind == HitKind.Legshot ? legshotColor
                : e.Kind == HitKind.Bleed ? bleedColor
                : big ? bigColor : normalColor;
        }

        private void Animate()
        {
            if (cam == null)
            {
                cam = Camera.main;
                if (cam == null)
                {
                    return;
                }
            }

            for (int i = active.Count - 1; i >= 0; i--)
            {
                Entry e = active[i];
                float t = (Time.time - e.StartTime) / lifetime;
                if (t >= 1f)
                {
                    e.Text.gameObject.SetActive(false);
                    e.Target = null;
                    active.RemoveAt(i);
                    pool.Push(e);
                    continue;
                }

                Vector3 screen = cam.WorldToScreenPoint(e.WorldPosition);
                if (screen.z < 0f ||
                    !RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out Vector2 local))
                {
                    e.Text.enabled = false;
                    continue;
                }

                e.Text.enabled = true;
                // Быстро вверх, потом медленнее
                float up = rise * (1f - (1f - t) * (1f - t));
                e.Rect.anchoredPosition = local + new Vector2(0f, up);

                // Короткий «пульс» в начале и затухание в конце
                float pop = t < 0.15f ? Mathf.Lerp(1.4f, 1f, t / 0.15f) : 1f;
                e.Rect.localScale = Vector3.one * pop;
                Color c = e.Text.color;
                c.a = t < 0.6f ? 1f : Mathf.Lerp(1f, 0f, (t - 0.6f) / 0.4f);
                e.Text.color = c;
            }
        }

        private Entry CreateEntry()
        {
            var go = new GameObject("DamageNumber", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(transform, false);
            var rect = go.GetComponent<RectTransform>();
            // Позицию считаем в координатах Canvas от центра
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(200f, 60f);

            var text = go.GetComponent<Text>();
            text.font = font;
            text.alignment = TextAnchor.MiddleCenter;
            text.fontStyle = FontStyle.Bold;
            text.raycastTarget = false;
            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.8f);
            outline.effectDistance = new Vector2(2f, -2f);

            return new Entry { Text = text, Rect = rect };
        }

        private static HitKind Stronger(HitKind a, HitKind b)
        {
            if (a == HitKind.Headshot || b == HitKind.Headshot)
            {
                return HitKind.Headshot;
            }
            if (a == HitKind.Critical || b == HitKind.Critical)
            {
                return HitKind.Critical;
            }
            if (a == HitKind.Bleed && b == HitKind.Bleed)
            {
                return HitKind.Bleed;
            }
            return a == HitKind.Legshot || b == HitKind.Legshot ? HitKind.Legshot : HitKind.Normal;
        }

        private static Vector3 HeadPosition(Health target)
        {
            var col = target.GetComponentInChildren<Collider>();
            if (col != null && col.enabled)
            {
                Bounds b = col.bounds;
                return new Vector3(b.center.x, b.max.y + 0.2f, b.center.z);
            }
            return target.transform.position + Vector3.up * 1.5f;
        }
    }
}
