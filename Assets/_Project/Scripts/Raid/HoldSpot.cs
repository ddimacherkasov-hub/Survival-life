using System;
using SurvivalLife.Core;
using SurvivalLife.Localization;
using SurvivalLife.UI;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Место, где надо постоять: рубильник, генератор, лифт. Подошёл вплотную — над ним бежит полоска, дождался —
    /// <see cref="Done"/>. Отошёл — всё заново. Может шуметь, пока крутится (генератор зовёт зомби).
    /// Кнопки «взять» в рейде нет, поэтому всё делается так же, как с ящиками: просто стой рядом.
    /// </summary>
    public class HoldSpot : MonoBehaviour
    {
        private const float BarWidth = 1.5f, BarHeight = 0.2f;

        [SerializeField] private float seconds = 2.5f;
        [SerializeField] private float reach = 2.2f;
        [Tooltip("Дальше этого — сорвалось")]
        [SerializeField] private float leave = 3.2f;
        [Tooltip("Шум, пока крутится (0 — тихо)")]
        [SerializeField] private float noise;
        [SerializeField] private float noiseEvery = 1.5f;
        [Tooltip("Можно снова и снова (лифт). Сначала надо отойти")]
        [SerializeField] private bool again;
        [SerializeField] private float barHeight = 2.7f;
        [SerializeField] private Vector3 offset;
        [SerializeField] private string startKey = "", lostKey = "";

        private Transform hero, bar, fill, view;
        private float progress, nextNoise;
        private bool running, armed;

        /// <summary>Достоял до конца.</summary>
        public event Action Done;
        /// <summary>Можно ли сейчас. Пусто — всегда.</summary>
        public Func<bool> Allowed { get; set; }

        public bool Finished { get; private set; }
        public bool Running => running;
        public Vector3 Place => transform.TransformPoint(offset);

        private void Start()
        {
            GameObject player = GameObject.FindWithTag("Player");
            hero = player != null ? player.transform : null;
            view = Camera.main != null ? Camera.main.transform : null;
            armed = !again || hero == null || Away > leave;
        }

        /// <summary>Не срабатывать, пока герой не отойдёт (его только что привезли сюда).</summary>
        public void Disarm()
        {
            armed = false;
            Stop();
        }

        /// <summary>Оборвать и начать заново, если герой ещё рядом (взялся стрелять).</summary>
        public void Interrupt() => Stop();

        private float Away
        {
            get
            {
                Vector3 d = hero.position - Place;
                d.y = 0f;
                return d.magnitude;
            }
        }

        private void Update()
        {
            if (Finished || hero == null)
            {
                return;
            }
            float away = Away;
            if (!armed)
            {
                armed = away > leave;
                return;
            }
            if (!running)
            {
                if (away > reach || (Allowed != null && !Allowed()))
                {
                    return;
                }
                running = true;
                progress = 0f;
                nextNoise = 0f;
                Say(startKey);
            }
            if (away > leave)
            {
                Stop();
                Say(lostKey);
                return;
            }
            progress += Time.deltaTime / Mathf.Max(0.1f, seconds);
            if (noise > 0f && Time.time >= nextNoise)
            {
                nextNoise = Time.time + noiseEvery;
                NoiseEvents.Emit(transform.position, noise);
            }
            Show(Mathf.Clamp01(progress));
            if (progress < 1f)
            {
                return;
            }
            Stop();
            Finished = !again;
            armed = false;
            Done?.Invoke();
        }

        private static void Say(string key)
        {
            if (!string.IsNullOrEmpty(key))
            {
                RaidNotice.Show(Loc.Get(key));
            }
        }

        private void Stop()
        {
            running = false;
            if (bar != null)
            {
                bar.gameObject.SetActive(false);
            }
        }

        private void Show(float share)
        {
            if (bar == null)
            {
                bar = new GameObject("HoldBar").transform;
                bar.SetParent(transform, false);
                Texture2D white = Texture2D.whiteTexture;
                Sprite sprite = Sprite.Create(white, new Rect(0f, 0f, white.width, white.height), new Vector2(0f, 0.5f), white.width);
                Part("Back", sprite, new Color(0.05f, 0.05f, 0.06f, 0.85f), BarWidth + 0.1f, BarHeight + 0.1f, 0);
                fill = Part("Fill", sprite, new Color(1f, 0.78f, 0.24f), BarWidth, BarHeight, 1);
            }
            bar.gameObject.SetActive(true);
            bar.position = Place + Vector3.up * barHeight;
            if (view != null)
            {
                bar.rotation = view.rotation;
            }
            fill.localScale = new Vector3(BarWidth * share, fill.localScale.y, 1f);
        }

        private Transform Part(string title, Sprite sprite, Color color, float width, float height, int order)
        {
            var part = new GameObject(title).AddComponent<SpriteRenderer>();
            part.transform.SetParent(bar, false);
            part.transform.localPosition = new Vector3(-width * 0.5f, 0f, 0f);
            part.transform.localScale = new Vector3(width, height * sprite.pixelsPerUnit / sprite.rect.height, 1f);
            part.sprite = sprite;
            part.color = color;
            part.sortingOrder = 40 + order;
            return part.transform;
        }

#if UNITY_EDITOR
        public HoldSpot SetupInEditor(float time, float near, float far, float loud, bool repeat, float barAt, string started = "", string lost = "", Vector3 shift = default)
        {
            seconds = time;
            reach = near;
            leave = far;
            noise = loud;
            again = repeat;
            barHeight = barAt;
            startKey = started;
            lostKey = lost;
            offset = shift;
            return this;
        }
#endif
    }
}
