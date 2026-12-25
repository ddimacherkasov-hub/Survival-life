using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Items;
using SurvivalLife.Player;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Что герой несёт из одной локации сразу на другую: рюкзак по ячейкам, магазины, здоровье и ещё не засчитанный опыт.
    /// Живёт только между двумя сценами (<c>GameSession.Travel</c>), в сохранение не пишется: закрыли игру посреди похода —
    /// это как гибель, что остаётся, уже записано.
    /// </summary>
    public class RaidTrip
    {
        private readonly Inventory.Contents pack;
        private readonly PlayerShooter.GunState guns;
        private readonly float health;
        private readonly int xp;

        /// <summary>Всё, что в рюкзаке и на герое.</summary>
        public IEnumerable<ItemStack> Items => pack != null ? pack.All : new List<ItemStack>();

        /// <summary>Что из этого лежит в сейв-слотах.</summary>
        public IReadOnlyList<ItemStack> Safe => pack != null ? pack.Safe : new List<ItemStack>();

        public RaidTrip(GameObject hero)
        {
            if (hero.TryGetComponent(out Inventory inventory))
            {
                pack = inventory.Capture();
            }
            if (hero.TryGetComponent(out PlayerShooter shooter))
            {
                guns = shooter.CaptureGuns();
            }
            if (hero.TryGetComponent(out Health body))
            {
                health = body.Current;
            }
            if (hero.TryGetComponent(out RaidXp raidXp))
            {
                xp = raidXp.Pending;
            }
        }

        /// <summary>Отдать всё герою новой сцены. Звать после Awake и до Start: оружие и экран читают рюкзак в Start.</summary>
        public void Apply(GameObject hero)
        {
            if (pack != null && hero.TryGetComponent(out Inventory inventory))
            {
                inventory.Restore(pack);
            }
            if (guns != null && hero.TryGetComponent(out PlayerShooter shooter))
            {
                shooter.RestoreGuns(guns);
            }
            if (health > 0f && hero.TryGetComponent(out Health body))
            {
                body.SetCurrent(health);
            }
            if (hero.TryGetComponent(out RaidXp raidXp))
            {
                raidXp.Add(xp);
            }
        }
    }
}
