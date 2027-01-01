using System.Collections.Generic;
using System.Globalization;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Enemies;
using SurvivalLife.Localization;
using SurvivalLife.Quests;
using SurvivalLife.Player;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Числа и слабости для дневника. Всё считается из данных врага и по той же формуле, что урон в бою
    /// (<see cref="ZombieAI.ApplyResistances"/>), руками ничего не вписано: поменялся баланс — поменялась и запись.
    /// </summary>
    public static class DiaryText
    {
        /// <summary>Меньшую разницу в уроне в бою не заметить — в дневник она не идёт.</summary>
        private const float Notable = 0.05f;

        /// <summary>С какой брони есть смысл тратить бронебойные.</summary>
        private const float WorthPiercing = 0.15f;

        public readonly struct Row
        {
            public readonly string Label, Value;

            public Row(string key, string value)
            {
                Label = Loc.Get("ui.diary." + key);
                Value = value;
            }
        }

        // ---------- Числа ----------

        public static List<Row> Stats(DiaryEntry entry)
        {
            var rows = new List<Row>();
            ZombieData zombie = entry.zombie;
            RaiderData raider = entry.raider;
            BossDifficulty hard = zombie != null && zombie.bossDifficulty != null && zombie.bossDifficulty.enabled ? zombie.bossDifficulty : null;

            float health = zombie != null ? zombie.maxHealth * (hard != null ? hard.health : 1f) : raider.maxHealth;
            rows.Add(new Row("health", Number(health) + Levels(health, entry)));
            if (raider != null)
            {
                rows.Add(new Row("shot", raider.pellets > 1 ? raider.pellets + " × " + Number(raider.damage) : Number(raider.damage)));
                rows.Add(new Row("range", Loc.Format("ui.diary.metres", Number(raider.range))));
            }
            else if (!entry.IsBoss) // у босса ударов много, и каждый бьёт по-своему
            {
                rows.Add(new Row("damage", Number(zombie.attackDamage)));
                if (zombie.attackKind == ZombieAttackKind.Ranged)
                {
                    rows.Add(new Row("range", Loc.Format("ui.diary.metres", Number(zombie.attackRange))));
                }
            }
            float speed = zombie != null ? zombie.chaseSpeed * (hard != null ? hard.speed : 1f) : raider.runSpeed;
            rows.Add(new Row("speed", Speed(speed)));
            float armor = zombie != null ? zombie.armor : raider.armor;
            rows.Add(new Row("armor", armor > 0f ? Percent(armor) : Loc.Get("ui.diary.none")));
            if (hard != null && hard.enrageAt > 0f)
            {
                rows.Add(new Row("rage", Loc.Format("ui.diary.rage_at", Percent(hard.enrageAt))));
            }
            return rows;
        }

        /// <summary>Здоровье на открытых уровнях опасности: « II 156 · III 198».</summary>
        private static string Levels(float health, DiaryEntry entry)
        {
            GameSession session = GameSession.Instance;
            bool boss = entry.IsBoss;
            if (boss && session.Locations != null && session.Locations.GetById(entry.bossLocationId) is { oneDanger: true })
            {
                return string.Empty; // бой один, уровней у него нет
            }
            int open = 1;
            if (session.Locations != null)
            {
                foreach (LocationData location in session.Locations.Locations)
                {
                    open = location != null ? Mathf.Max(open, session.OpenDanger(location)) : open;
                }
            }
            string text = string.Empty;
            for (int level = 2; level <= open; level++)
            {
                RaidDangerLevel rules = session.DangerSettings.RulesFor(level);
                text += (level > 2 ? " · " : "   ") + RaidDangerText.Number(level) + " " + Number(health * (boss ? rules.bossHealth : rules.enemyHealth));
            }
            return text.Length > 0 ? "<size=24>" + text + "</size>" : text;
        }

        private static string Speed(float speed)
        {
            var hero = Object.FindAnyObjectByType<PlayerMovement>();
            float share = speed / (hero != null ? hero.BaseSpeed : PlayerMovement.DefaultSpeed);
            return Loc.Get("ui.diary.speed." + (share > 1.02f ? "faster" : share > 0.9f ? "same" : share > 0.55f ? "slower" : "crawl"));
        }

        // ---------- Слабости ----------

        /// <summary>Чем бить: что наносит урона больше обычного.</summary>
        public static List<string> Weak(DiaryEntry entry)
        {
            var list = new List<string>();
            float armor = entry.zombie != null ? entry.zombie.armor : entry.raider.armor;
            if (armor >= WorthPiercing)
            {
                list.Add(Loc.Get("ui.diary.piercing"));
            }
            foreach ((string key, float share) in Shares(entry))
            {
                if (share > 1f + Notable)
                {
                    list.Add(Loc.Format("ui.diary." + key, "×" + UiFormat.Tenth(share)));
                }
            }
            return list;
        }

        /// <summary>Чем бить без толку: что наносит меньше обычного или совсем не берёт.</summary>
        public static List<string> Strong(DiaryEntry entry)
        {
            var list = new List<string>();
            foreach ((string key, float share) in Shares(entry))
            {
                if (share <= 0.001f)
                {
                    list.Add(Loc.Format("ui.diary." + key, Loc.Get("ui.diary.immune")));
                }
                else if (share < 1f - Notable)
                {
                    list.Add(Loc.Format("ui.diary." + key, "−" + Percent(1f - share)));
                }
            }
            return list;
        }

        /// <summary>Во сколько раз каждый вид урона сильнее или слабее, чем по врагу без брони и слабостей.</summary>
        private static IEnumerable<(string key, float share)> Shares(DiaryEntry entry)
        {
            ZombieData data = entry.zombie;
            if (data == null) // рейдер: только бронежилет от пуль и ударов (RaiderAI.ModifyDamage)
            {
                yield return ("plain", 1f - entry.raider.armor);
                yield break;
            }
            yield return ("head", ZombieAI.ApplyResistances(data, 1f, DamageType.Physical, true, HitKind.Headshot));
            yield return ("legs", ZombieAI.ApplyResistances(data, 1f, DamageType.Physical, true, HitKind.Legshot));
            yield return ("plain", ZombieAI.ApplyResistances(data, 1f, DamageType.Physical, false, HitKind.Normal));
            yield return ("fire", ZombieAI.ApplyResistances(data, 1f, DamageType.Fire, false, HitKind.Normal));
            yield return ("acid", ZombieAI.ApplyResistances(data, 1f, DamageType.Acid, false, HitKind.Normal));
            yield return ("blast", ZombieAI.ApplyResistances(data, 1f, DamageType.Explosive, false, HitKind.Normal));
        }

        /// <summary>Удар поджигает: «8 в секунду, 2.5 с»; пусто — не поджигает.</summary>
        public static string Burn(DiaryEntry entry) => entry.zombie != null && entry.zombie.burnOnHitDps > 0f
            ? Loc.Format("ui.diary.burn", Number(entry.zombie.burnOnHitDps), UiFormat.Tenth(entry.zombie.burnOnHitDuration)) : string.Empty;

        private static string Number(float value) => Mathf.RoundToInt(value).ToString(CultureInfo.InvariantCulture);

        private static string Percent(float share) => Mathf.RoundToInt(share * 100f) + "%";
    }
}
