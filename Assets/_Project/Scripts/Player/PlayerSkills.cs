using SurvivalLife.Combat;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Quests;
using SurvivalLife.Raid;
using SurvivalLife.Save;
using SurvivalLife.UI;
using UnityEngine;

namespace SurvivalLife.Player
{
    /// <summary>
    /// Навыки героя в рейде: читает <see cref="HeroProgress"/> и отдаёт готовые множители остальным
    /// (стрельба, броня, ходьба, обыск, лут, зомби, боссы, броски). Сам применяет здоровье,
    /// ячейки рюкзака, скорость бега и регенерацию. Вложил очко посреди рейда — действует сразу.
    /// Работает раньше остальных (Inventory, Health), чтобы настройки уже были заданы.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class PlayerSkills : MonoBehaviour
    {
        [SerializeField] private HeroProgressionSettings settings;
        [SerializeField] private Health health;
        [SerializeField] private Inventory inventory;
        [SerializeField] private PlayerMovement movement;

        private HeroProgress progress;
        private float lastDamageTime = -999f;
        private float regenBuffer;
        private bool serum;

        public HeroProgressionSettings Settings => settings;

        // ---------- Значения для других систем ----------

        public float MaxHealthBonus => Value(HeroSkills.Health);
        public float DodgeChance => Value(HeroSkills.Dodge);
        public float CritChance => Value(HeroSkills.Crit);
        /// <summary>Множитель времени перезарядки (0.6 = на 40% быстрее).</summary>
        public float ReloadTimeMultiplier => Mathf.Max(0.1f, 1f - Value(HeroSkills.Reload));
        /// <summary>Множитель разброса.</summary>
        public float SpreadMultiplier => Mathf.Max(0f, 1f - Value(HeroSkills.Accuracy));
        public float SpeedMultiplier => 1f + Value(HeroSkills.Stamina);
        public float RegenPerSecond => Value(HeroSkills.Regen);
        /// <summary>Скорость обыска (2 = вдвое быстрее).</summary>
        public float SearchSpeedMultiplier => 1f / Mathf.Max(0.1f, 1f - Value(HeroSkills.Looting));
        /// <summary>Шанс на лишний предмет из ящика / с зомби.</summary>
        public float LuckChance => Value(HeroSkills.Luck);
        public float BossDamageMultiplier => 1f + Value(HeroSkills.BossHunter);
        public int BonusSlots => Mathf.FloorToInt(Value(HeroSkills.Carry) + 0.001f) + LastingGifts.PackSlots;
        /// <summary>Множитель дальности зрения/слуха зомби (0.7 = на 30% хуже).</summary>
        public float StealthMultiplier => Mathf.Max(0.1f, 1f - Value(HeroSkills.Stealth));
        public float ThrowMultiplier => 1f + Value(HeroSkills.Throwing);
        public float Toughness => Value(HeroSkills.Toughness);
        public float MaxDamageReduction => settings != null ? settings.maxDamageReduction : 0.75f;

        private float Value(string id) => progress != null ? progress.Value(id) : 0f;

        private void Awake()
        {
            if (health == null)
            {
                health = GetComponent<Health>();
            }
            if (inventory == null)
            {
                inventory = GetComponent<Inventory>();
            }
            if (movement == null)
            {
                movement = GetComponent<PlayerMovement>();
            }

            serum = LabStory.HasSerum;
            if (movement != null)
            {
                movement.Waders = LastingGifts.Has(LastingGifts.Waders);
                movement.PuddleShare = 1f - LastingGifts.Value(LastingGifts.Waders);
            }
            progress = HeroProgress.Instance;
            progress.SetSettings(settings);
            Apply();
        }

        private void OnEnable()
        {
            if (progress != null)
            {
                progress.Changed += Apply;
            }
            if (health != null)
            {
                health.Damaged += OnDamaged;
            }
        }

        private void OnDisable()
        {
            if (progress != null)
            {
                progress.Changed -= Apply;
            }
            if (health != null)
            {
                health.Damaged -= OnDamaged;
            }
        }

        private void Apply()
        {
            if (health != null)
            {
                float baseHealth = settings != null ? settings.baseHealth : 100f;
                health.SetMaxHealth(baseHealth + MaxHealthBonus);
            }
            if (inventory != null)
            {
                inventory.SetBonusSlots(BonusSlots);
            }
            if (movement != null)
            {
                movement.SpeedMultiplier = SpeedMultiplier;
            }
        }

        private void OnDamaged(float amount)
        {
            lastDamageTime = Time.time;
            regenBuffer = 0f;
        }

        private void Update()
        {
            if (health == null || !health.IsAlive || health.Current >= health.Max)
            {
                return;
            }
            float calm = Time.time - lastDamageTime;
            float regen = calm >= (settings != null ? settings.regenDelay : 5f) ? RegenPerSecond : 0f;
            // Очищенная R-7: вне боя раны затягиваются сами, но только до половины здоровья
            bool healing = serum && settings != null && calm >= settings.serumDelay && health.Current < health.Max * settings.serumLimit;
            if (healing)
            {
                regen += settings.serumPerSecond;
            }
            if (regen <= 0f)
            {
                return;
            }

            // Лечим порциями по 1 HP, чтобы не сыпать цифрами лечения каждый кадр
            regenBuffer += regen * Time.deltaTime;
            if (regenBuffer >= 1f)
            {
                float heal = Mathf.Floor(regenBuffer);
                regenBuffer -= heal;
                health.Heal(heal);
                if (healing)
                {
                    TellSerum();
                }
            }
        }

        /// <summary>Первый раз в игре — сказать, откуда лечение.</summary>
        private static void TellSerum()
        {
            GameSession session = GameSession.Instance;
            if (session.GetStat(LabStory.StatSerumTold) == 0)
            {
                session.AddStat(LabStory.StatSerumTold);
                RaidNotice.Show(Loc.Get("ui.raid.serum_heals"), 7f);
            }
        }
    }
}
