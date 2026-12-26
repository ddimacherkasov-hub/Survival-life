using System.Collections.Generic;
using SurvivalLife.Items;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Combat
{
    /// <summary>
    /// Итоговые числа ствола: оружие + обвесы + навыки героя. Единственное место, где они складываются:
    /// стрельба, пуля, звук и окно характеристик берут числа отсюда, а не из <see cref="WeaponData"/>.
    /// </summary>
    public readonly struct WeaponStats
    {
        public readonly float Damage;
        public readonly int Pellets;
        public readonly float FireRate;
        public readonly int Magazine;
        public readonly float ReloadTime;
        /// <summary>Полный угол разброса, градусы.</summary>
        public readonly float Spread;
        public readonly float Range;
        public readonly float Noise;

        /// <summary>Урон за выстрел: у дробовика — вся дробь.</summary>
        public float ShotDamage => Damage * Pellets;

        /// <summary>Точность в процентах: разброс наоборот (0° — 100%, 30° и шире — 0).</summary>
        public int Accuracy => Mathf.RoundToInt(100f * Mathf.Clamp01(1f - Spread / 30f));

        private WeaponStats(WeaponData weapon, IReadOnlyList<ItemData> attachments, float spread, float reload)
        {
            Damage = weapon.damage;
            Pellets = Mathf.Max(1, weapon.pelletsPerShot);
            FireRate = Mathf.Max(0.01f, weapon.fireRate);
            int magazine = weapon.magazineSize;
            ReloadTime = weapon.reloadTime * reload;
            Spread = weapon.spreadAngle * spread;
            Range = weapon.range;
            Noise = weapon.noiseRadius;
            for (int i = 0; attachments != null && i < attachments.Count; i++)
            {
                AttachmentMods mods = attachments[i].attachment;
                Damage *= mods.damage;
                ReloadTime *= mods.reload;
                Spread *= mods.spread;
                Range *= mods.rangeScale;
                Noise *= mods.noise;
                if (mods.magazineKind != MagazineKind.Standard)
                {
                    magazine = Mathf.Max(magazine, mods.magazineKind == MagazineKind.Quick ? weapon.quickMagazine : weapon.extendedMagazine);
                }
            }
            Magazine = Mathf.Max(1, magazine);
        }

        /// <summary>Ствол с обвесами, которые на нём сейчас, без навыков.</summary>
        public static WeaponStats Of(WeaponData weapon) => Of(weapon, 1f, 1f);

        /// <param name="spread">Множитель разброса от навыков.</param>
        /// <param name="reload">Множитель перезарядки от навыков.</param>
        public static WeaponStats Of(WeaponData weapon, float spread, float reload) =>
            new WeaponStats(weapon, GameSession.Instance.AttachmentsOf(weapon.Family), spread, reload);

        /// <summary>Каким станет ствол, если на это место поставить part (null — пустое место).</summary>
        public static WeaponStats With(WeaponData weapon, AttachmentSlot slot, ItemData part)
        {
            var parts = new List<ItemData>();
            foreach (ItemData on in GameSession.Instance.AttachmentsOf(weapon.Family))
            {
                if (on.attachSlot != slot)
                {
                    parts.Add(on);
                }
            }
            if (part != null)
            {
                parts.Add(part);
            }
            return new WeaponStats(weapon, parts, 1f, 1f);
        }
    }
}
