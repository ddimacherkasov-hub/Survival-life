using SurvivalLife.Combat;
using SurvivalLife.Enemies;
using SurvivalLife.Localization;
using SurvivalLife.UI;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Мина на земле. Наступил — щелчок и доля секунды, чтобы отскочить, потом взрыв. Зомби, который гонится или идёт на шум,
    /// подрывается так же (просто бродящие обходят). Граната рядом тоже её снимает: у мины есть здоровье.
    /// Рядом с героем огонёк моргает чаще: мину видно, если смотреть под ноги.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class LandMine : MonoBehaviour
    {
        private const float CheckEvery = 0.12f;
        private const float TipDistance = 9f;

        [SerializeField] private float step = 1.05f;
        [SerializeField] private float fuse = 0.55f;
        [SerializeField] private float radius = 3.6f;
        [SerializeField] private float damage = 62f;
        [SerializeField] private float noise = 32f;
        [SerializeField] private Renderer light;
        [Tooltip("Красное пятно на земле, мигает вместе с огоньком")]
        [SerializeField] private Renderer glow;
        [SerializeField] private bool planted; // поставил сапёр: герой видел, подсказка не нужна

        private Health health;
        private Transform hero;
        private float nextCheck, blowAt = -1f;
        private bool gone;

        public bool Armed => blowAt > 0f;

        private void Awake() => health = GetComponent<Health>();
        private void OnEnable() => health.Died += Arm;
        private void OnDisable() => health.Died -= Arm;

        private void Start()
        {
            GameObject player = GameObject.FindWithTag("Player");
            hero = player != null ? player.transform : null;
            nextCheck = Time.time + Random.value * CheckEvery;
        }

        private void Arm()
        {
            if (blowAt < 0f)
            {
                blowAt = Time.time + 0.12f; // задело чужим взрывом: цепочка бежит
            }
        }

        private void Update()
        {
            if (gone)
            {
                return;
            }
            if (blowAt > 0f)
            {
                Blink(Mathf.Repeat(Time.time * 14f, 1f) < 0.6f);
                if (Time.time >= blowAt)
                {
                    gone = true;
                    Blast.At(transform.position, radius, damage, 0.3f, noise, health);
                    Destroy(gameObject);
                }
                return;
            }
            if (Time.time < nextCheck || hero == null)
            {
                return;
            }
            nextCheck = Time.time + CheckEvery;
            float away = Flat(hero.position);
            Blink(away < 26f && Mathf.Repeat(Time.time * (away < 7f ? 2.4f : 0.8f) + transform.position.x, 1f) < 0.45f);
            if (away > 45f)
            {
                return;
            }
            if (away < TipDistance && !planted)
            {
                Tip();
            }
            if (away < step)
            {
                Click();
                RaidNotice.Show(Loc.Get("ui.raid.mine_click"), 2f);
                return;
            }
            var all = Health.All;
            for (int i = 0; i < all.Count; i++)
            {
                Health h = all[i];
                if (h != null && h.IsAlive && h.Team == Team.Enemy && Flat(h.transform.position) < step * 0.9f && h.TryGetComponent(out ZombieAI zombie) && zombie.IsBusy)
                {
                    Click();
                    return;
                }
            }
        }

        private void Click()
        {
            blowAt = Time.time + fuse;
            Audio.SoundPlayer.PlayAt("switch", transform.position, 1f, 1.5f);
        }

        /// <summary>Подсказка о минах — один раз за рейд, на всё поле.</summary>
        private void Tip()
        {
            foreach (LandMine mine in FindObjectsByType<LandMine>())
            {
                mine.planted = true;
            }
            RaidNotice.Show(Loc.Get("ui.raid.mines_near"), 7f);
        }

        private float Flat(Vector3 point)
        {
            float x = point.x - transform.position.x, z = point.z - transform.position.z;
            return Mathf.Sqrt(x * x + z * z);
        }

        /// <summary>Поставил сапёр: чуть дольше щёлкает.</summary>
        public void Plant() => planted = true;

private void Blink(bool on)
        {
            light.enabled = on;
            if (glow != null)
            {
                glow.enabled = on;
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(Renderer lamp, Renderer spot)
        {
            light = lamp;
            glow = spot;
        }
#endif
    }
}
