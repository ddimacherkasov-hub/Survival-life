using System;
using SurvivalLife.Combat;
using SurvivalLife.Items;
using SurvivalLife.Player;
using UnityEngine;

namespace SurvivalLife.Save
{
    /// <summary>
    /// Раны Вилли: сколько здоровья не хватило в конце рейда, столько не хватает и на базе. Заживают сами в реальном времени
    /// (с лазаретом быстрее — считает CampController), лечатся бинтом, аптечкой или тканью в лазарете.
    /// Числа — в HeroProgressionSettings («Раны»). Хранится в <c>CampState.heroWounds</c>.
    /// </summary>
    public partial class GameSession
    {
        // Здоровье, с которым герой выйдет в рейд. 0 — рейд начат не с базы (сцену запустили из редактора)
        private float pendingHealth;

        /// <summary>Вилли ранили, перевязали или вылечили. Когда рана затягивается сама, событие не приходит.</summary>
        public event Action HeroWoundsChanged;

        private static HeroProgressionSettings WoundSettings => HeroProgress.Instance.Settings;

        /// <summary>Полное здоровье героя с навыком «Здоровье» — как считает PlayerSkills в рейде.</summary>
        public float HeroMaxHealth =>
            (WoundSettings != null ? WoundSettings.baseHealth : 100f) + HeroProgress.Instance.Value(HeroSkills.Health);

        /// <summary>Сколько здоровья у героя сейчас. Ниже порога не бывает, даже если навык «Здоровье» сбросили.</summary>
        public float HeroHealth
        {
            get
            {
                float max = HeroMaxHealth;
                float floor = WoundSettings != null ? max * WoundSettings.woundMinHealth : 1f;
                return Mathf.Clamp(max - Camp.heroWounds, floor, max);
            }
        }

        /// <summary>Не хватает хотя бы одной единицы здоровья.</summary>
        public bool IsHeroWounded => HeroMaxHealth - HeroHealth >= 1f;

        /// <summary>Через сколько секунд рана затянется сама. timeFactor — доля обычного времени (лазарет).</summary>
        public float HeroRecoverySeconds(float timeFactor)
        {
            return WoundSettings != null
                ? (HeroMaxHealth - HeroHealth) / HeroMaxHealth * WoundSettings.woundHealHours * timeFactor * 3600f
                : 0f;
        }

        /// <summary>Досчитать, сколько зажило к моменту untilTicks. Зовёт база: в рейде рана не затягивается.</summary>
        public void RecoverHero(long untilTicks, float timeFactor)
        {
            if (Camp.heroWounds <= 0f || WoundSettings == null)
            {
                return;
            }
            long passed = untilTicks - Camp.heroWoundsUtcTicks;
            if (passed <= 0)
            {
                return;
            }
            float hours = WoundSettings.woundHealHours * timeFactor;
            float healed = hours > 0f ? HeroMaxHealth * (float)(passed / (double)TimeSpan.TicksPerHour) / hours : float.MaxValue;
            SetWounds(HeroMaxHealth - HeroHealth - healed, untilTicks);
        }

        /// <summary>Часы устройства перевели назад: рана не должна ждать, пока время догонит старую отметку.</summary>
        public void FixWoundClock(long nowTicks)
        {
            if (Camp.heroWoundsUtcTicks > nowTicks)
            {
                Camp.heroWoundsUtcTicks = nowTicks;
            }
        }

        /// <summary>Вылечить на amount здоровья. false — лечить нечего.</summary>
        public bool HealHero(float amount)
        {
            if (!IsHeroWounded || amount <= 0f)
            {
                return false;
            }
            SetWounds(HeroMaxHealth - HeroHealth - amount, Camp.heroWoundsUtcTicks);
            HeroWoundsChanged?.Invoke();
            Save();
            return true;
        }

        /// <summary>Только для пробы бункера: ранить Вилли, чтобы было кого лечить.</summary>
        public void SetProbeWounds(float wounds)
        {
            SetWounds(wounds, DateTime.UtcNow.Ticks);
            HeroWoundsChanged?.Invoke();
        }

        /// <summary>
        /// Чем перевязать на базе: самое слабое, чего хватит на всю рану, иначе самое сильное — как кнопка лечения в рейде.
        /// Ищет на складе и в рюкзаке. null — нечем.
        /// </summary>
        public ItemData HeroMedicine
        {
            get
            {
                if (database == null)
                {
                    return null;
                }
                float missing = (HeroMaxHealth - HeroHealth) / Quests.LastingGifts.Heal(1f);
                ItemData enough = null;
                ItemData strongest = null;
                foreach (ItemData item in database.Items)
                {
                    if (item == null || item.category != ItemCategory.Medical || item.healAmount <= 0f || CountOwned(item) <= 0)
                    {
                        continue;
                    }
                    if (item.healAmount >= missing && (enough == null || item.healAmount < enough.healAmount))
                    {
                        enough = item;
                    }
                    if (strongest == null || item.healAmount > strongest.healAmount)
                    {
                        strongest = item;
                    }
                }
                return enough != null ? enough : strongest;
            }
        }

        /// <summary>Перевязать Вилли: одна штука со склада, а если там нет — из рюкзака.</summary>
        public bool BandageHero()
        {
            ItemData item = HeroMedicine;
            if (!IsHeroWounded || item == null)
            {
                return false;
            }
            if (RemoveFromStash(item, 1) == 0)
            {
                ItemStack stack = carried.Find(s => s.item == item);
                stack.count--;
                if (stack.count <= 0)
                {
                    carried.Remove(stack);
                }
                CarriedChanged?.Invoke();
            }
            return HealHero(Quests.LastingGifts.Heal(item.healAmount));
        }

        // ---------- Рейд ----------

        /// <summary>
        /// Старт рейда: запомнить здоровье и сразу записать рану как после гибели. Закроют игру посреди рейда — она и останется
        /// (так же, как рюкзак в raidKeep), а <see cref="WoundAfterRaid"/> заменит её настоящей.
        /// </summary>
        private void PrepareHeroHealth()
        {
            pendingHealth = HeroHealth;
            StartRaidWatch();
            SetWounds(GetStat(StatRaids) + 1 > FreeRaids ? HeroMaxHealth : 0f, DateTime.UtcNow.Ticks);
        }

        /// <summary>Поставить герою здоровье, с которым он вышел с базы — один раз, при загрузке первой сцены рейда.</summary>
        public void ApplyHeroHealth(GameObject hero)
        {
            if (pendingHealth > 0f && hero.TryGetComponent(out Health body))
            {
                body.SetCurrent(pendingHealth);
            }
            pendingHealth = 0f;
        }

        /// <summary>Конец рейда (счётчик рейдов уже вырос): недостающее здоровье становится раной. Первые рейды ран не оставляют.</summary>
        private void WoundAfterRaid(Inventory raidPack)
        {
            pendingHealth = 0f;
            float health = raidPack != null && raidPack.TryGetComponent(out Health body) ? body.Current : 0f;
            SetWounds(GetStat(StatRaids) > FreeRaids ? HeroMaxHealth - health : 0f, DateTime.UtcNow.Ticks);
            HeroWoundsChanged?.Invoke();
        }

        private static int FreeRaids => WoundSettings != null ? WoundSettings.woundFreeRaids : int.MaxValue;

        private void SetWounds(float missing, long utcTicks)
        {
            float max = HeroMaxHealth;
            float most = WoundSettings != null ? max * (1f - WoundSettings.woundMinHealth) : 0f;
            Camp.heroWounds = Mathf.Clamp(missing, 0f, most);
            Camp.heroWoundsUtcTicks = utcTicks;
        }
    }
}
