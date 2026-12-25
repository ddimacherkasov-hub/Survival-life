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
            item != null && item.category == ItemCategory.Attachment && Array.IndexOf(gun.attachmentSlots, item.attachSlot) >= 0;

        /// <summary>Поставить обвес со склада. Прежний на этом месте возвращается на склад.</summary>
        public bool Attach(WeaponData gun, ItemData item)
        {
            if (!Fits(gun, item) || RemoveFromStash(item, 1) == 0)
            {
                return false;
            }
            ItemData old = AttachmentIn(gun, item.attachSlot);
            if (!attachments.TryGetValue(gun.Family, out List<ItemData> list))
            {
                attachments[gun.Family] = list = new List<ItemData>();
            }
            list.Remove(old);
            list.Add(item);
            if (old != null)
            {
                AddToStash(old, 1); // место есть: только что освободили
            }
            AttachmentsChanged?.Invoke();
            Save();
            return true;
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
    }
}
