using System;
using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Items;

namespace SurvivalLife.Save
{
    /// <summary>
    /// Обвесы на оружии. Хранятся на вид ствола (<see cref="WeaponData.Family"/>), а не на штуку: «у моего дробовика ЛЦУ».
    /// Улучшил ствол в Мастерской — обвесы на нём остались. Обвес на стволе на складе уже не лежит.
    /// </summary>
    public partial class GameSession
    {
        private static IReadOnlyList<ItemData> NoAttachments => Array.Empty<ItemData>();

        private readonly Dictionary<string, List<ItemData>> attachments = new Dictionary<string, List<ItemData>>();

        [Serializable]
        private class SavedRank
        {
            public string gun;
            public AttachmentSlot slot;
            public int rank;
        }

        /// <summary>
        /// До версии 41 место обвеса качалось до III за такие же детали. Уровней больше нет: потраченные детали
        /// возвращаются на склад, а большой магазин III, который стоял на стволе, становится быстросъёмным.
        /// </summary>
        private void ConvertRanks(List<SavedRank> saved)
        {
            foreach (SavedRank entry in saved ?? new List<SavedRank>())
            {
                if (entry == null || string.IsNullOrEmpty(entry.gun) || entry.rank < 2)
                {
                    continue;
                }
                ItemData part = null;
                attachments.TryGetValue(entry.gun, out List<ItemData> list);
                int at = list == null ? -1 : list.FindIndex(i => i.attachSlot == entry.slot);
                if (at >= 0)
                {
                    part = list[at];
                    ItemData quick = database.GetById("att_magazine_quick");
                    if (entry.slot == AttachmentSlot.Magazine && entry.rank >= 3 && quick != null)
                    {
                        list[at] = quick;
                        continue;
                    }
                }
                part ??= database.GetById(entry.slot switch
                {
                    AttachmentSlot.Laser => "att_laser",
                    AttachmentSlot.Muzzle => "att_silencer",
                    AttachmentSlot.Grip => "att_grip",
                    _ => "att_magazine",
                });
                if (part != null)
                {
                    Merge(stash, part, entry.rank >= 3 ? 3 : 1); // II стоил одну деталь, III — ещё две
                }
            }
        }

        public event Action AttachmentsChanged;

        public IReadOnlyList<ItemData> AttachmentsOf(string family) =>
            attachments.TryGetValue(family, out List<ItemData> list) ? list : NoAttachments;

        public ItemData AttachmentIn(WeaponData gun, AttachmentSlot slot)
        {
            foreach (ItemData item in AttachmentsOf(gun.Family))
            {
                if (item.attachSlot == slot)
                {
                    return item;
                }
            }
            return null;
        }

        public static bool Fits(WeaponData gun, ItemData item) =>
            item != null && item.category == ItemCategory.Attachment && Array.IndexOf(gun.attachmentSlots, item.attachSlot) >= 0 &&
            (item.attachment.magazineKind != MagazineKind.Extended || gun.extendedMagazine > 0);

        /// <summary>Поставить свой обвес: со склада, а если там нет — из рюкзака. Прежний на этом месте возвращается на склад.</summary>
        public bool Attach(WeaponData gun, ItemData item)
        {
            if (!Fits(gun, item) || AttachmentIn(gun, item.attachSlot) == item)
            {
                return false;
            }
            if (RemoveFromStash(item, 1) == 0)
            {
                if (TakeCarried(item, 1) == 0)
                {
                    return false;
                }
                CarriedChanged?.Invoke();
            }
            PutOn(gun, item);
            return true;
        }

        /// <summary>
        /// Сделать обвес и сразу поставить: цена списывается как у всех дел лагеря (рюкзак, потом склад), сам обвес через склад
        /// не проходит, так что полный склад не мешает. Открыт ли рецепт, проверяет лагерь (CampController.TryCraftOnGun).
        /// </summary>
        public bool CraftOnGun(WeaponData gun, ItemData item, List<ItemStack> cost)
        {
            if (!Fits(gun, item) || AttachmentIn(gun, item.attachSlot) == item || !TryPayForCamp(cost))
            {
                return false;
            }
            AddStat(StatCrafted, 1, false);
            AddStat(StatCraftBatches, 1, false);
            PutOn(gun, item);
            return true;
        }

        private void PutOn(WeaponData gun, ItemData item)
        {
            ItemData old = AttachmentIn(gun, item.attachSlot);
            if (!attachments.TryGetValue(gun.Family, out List<ItemData> list))
            {
                attachments[gun.Family] = list = new List<ItemData>();
            }
            list.Remove(old);
            list.Add(item);
            if (old != null)
            {
                Merge(stash, old, 1); // мимо лимита: на переполненном складе снятая деталь не должна пропасть
                StashChanged?.Invoke();
            }
            AttachmentsChanged?.Invoke();
            Save();
        }

        /// <summary>Снять обвес на склад. false — на складе нет места.</summary>
        public bool Detach(WeaponData gun, AttachmentSlot slot)
        {
            ItemData item = AttachmentIn(gun, slot);
            if (item == null || AddToStash(item, 1) == 0)
            {
                return false;
            }
            attachments[gun.Family].Remove(item);
            AttachmentsChanged?.Invoke();
            Save();
            return true;
        }

        [Serializable]
        private class SavedAttachment
        {
            public string gun;
            public string item;
        }

        private List<SavedAttachment> WriteAttachments()
        {
            var saved = new List<SavedAttachment>();
            foreach (KeyValuePair<string, List<ItemData>> gun in attachments)
            {
                foreach (ItemData item in gun.Value)
                {
                    saved.Add(new SavedAttachment { gun = gun.Key, item = item.id });
                }
            }
            return saved;
        }

        private void ReadAttachments(List<SavedAttachment> saved)
        {
            attachments.Clear();
            foreach (SavedAttachment entry in saved ?? new List<SavedAttachment>())
            {
                ItemData item = database.GetById(entry.item);
                if (item == null || string.IsNullOrEmpty(entry.gun))
                {
                    continue;
                }
                if (!attachments.TryGetValue(entry.gun, out List<ItemData> list))
                {
                    attachments[entry.gun] = list = new List<ItemData>();
                }
                list.Add(item);
            }
        }

        /// <summary>
        /// Обвес из старого сохранения больше не подходит стволу. Увеличенный магазин на пистолете становится быстросъёмным,
        /// остальное (магазин с дробовика) снимается на склад.
        /// </summary>
        private void ReplaceUnfit()
        {
            ItemData quick = database.GetById("att_magazine_quick");
            foreach (KeyValuePair<string, List<ItemData>> gun in attachments)
            {
                WeaponData weapon = database.GetById(gun.Key)?.weapon; // семейство — id ствола первого уровня
                for (int i = gun.Value.Count - 1; weapon != null && i >= 0; i--)
                {
                    ItemData part = gun.Value[i];
                    if (Fits(weapon, part))
                    {
                        continue;
                    }
                    if (part.attachSlot == AttachmentSlot.Magazine && quick != null && Fits(weapon, quick))
                    {
                        gun.Value[i] = quick;
                        continue;
                    }
                    gun.Value.RemoveAt(i);
                    Merge(stash, part, 1);
                }
            }
        }
    }
}
