using SurvivalLife.Combat;
using UnityEngine;

namespace SurvivalLife.Items
{
    public enum ItemCategory
    {
        Resource,
        Ammo,
        Medical,
        Food,
        Weapon,
        Quest,
        Throwable,
        /// <summary>Надеваемое: шлем, броня, штаны, ботинки (см. equipSlot). Новые категории — только в конец (сериализуются числом).</summary>
        Equipment,
        /// <summary>Фрагмент из рейда (части оружия, бронепластины): N штук уходят в Мастерской на целую вещь.</summary>
        WeaponFragment,
        /// <summary>Обвес на оружие (см. attachSlot): со склада ставится на ствол в окне характеристик.</summary>
        Attachment,
    }

    /// <summary>Место обвеса на стволе. Новые — только в конец.</summary>
    public enum AttachmentSlot
    {
        None,
        Laser,
        Muzzle,
        Grip,
        Magazine,
    }

    /// <summary>Какой магазин ставит обвес. Сколько в нём патронов, знает сам ствол (WeaponData).</summary>
    public enum MagazineKind
    {
        Standard,
        Extended,
        Quick,
    }

    /// <summary>Что обвес меняет в стволе. Множители: 1 — не меняет.</summary>
    [System.Serializable]
    public class AttachmentMods
    {
        public float damage = 1f;
        [Tooltip("Разброс: меньше 1 — точнее")]
        public float spread = 1f;
        [Tooltip("Дальность: 1.15 — на 15% дальше")]
        public float rangeScale = 1f;
        [Tooltip("Слышимость выстрела: меньше 1 — тише")]
        public float noise = 1f;
        public MagazineKind magazineKind;
        [Tooltip("Время перезарядки: больше 1 — дольше")]
        public float reload = 1f;
    }

    /// <summary>Редкость предмета. Каждая редкость — отдельный ассет со своим id. Уровни брони — тоже: helmet_scavenger, helmet_scavenger_2, helmet_scavenger_3.</summary>
    public enum ItemRarity
    {
        Common,
        Uncommon,
        Rare,
        Epic,
        Legendary,
    }

    /// <summary>Куда надевается экипировка.</summary>
    public enum EquipmentSlot
    {
        None,
        Head,
        Body,
        Legs,
        Feet,
        /// <summary>Чем герой бьёт вместо биты: бита с гвоздями, топор, бензопила.</summary>
        Melee,
    }

    /// <summary>В какой ящик склада кладётся предмет: у еды, воды и патронов — свои ящики со своей вместимостью.</summary>
    public enum StashBox
    {
        General,
        Food,
        Water,
        Ammo,
    }

    public enum AmmoType
    {
        Standard,
        ArmorPiercing,
        Incendiary,
    }

    /// <summary>
    /// Описание одного вида предмета (дерево, патроны, аптечка...).
    /// Создаётся через Assets → Create → Survival Life → Item
    /// или меню Survival Life → Create Default Items.
    /// </summary>
    [CreateAssetMenu(fileName = "I_NewItem", menuName = "Survival Life/Item")]
    public class ItemData : ScriptableObject
    {
        [Tooltip("Уникальный id латиницей. Используется в сохранениях — после релиза не менять!")]
        public string id = "new_item";

        [Tooltip("Только для редактора и логов. В интерфейсе показываем текст по nameKey.")]
        public string devName = "Новый предмет";

        [Header("Локализация")]
        [Tooltip("Ключ названия, например item.wood.name")]
        public string nameKey = "item.new_item.name";
        [Tooltip("Ключ описания, например item.wood.desc")]
        public string descriptionKey = "item.new_item.desc";

        [Header("Свойства")]
        public ItemCategory category = ItemCategory.Resource;
        [Tooltip("Питьё (вода): на складе лежит в ящике воды, а не еды. Только для категории Food")]
        public bool drink;
        [Tooltip("Сколько штук помещается в одну ячейку рюкзака")]
        [Min(1)] public int maxStack = 20;
        [Tooltip("Редкость 0..1 — для таблиц лута (1 = часто, 0.1 = редко)")]
        [Range(0.01f, 1f)] public float lootWeight = 0.5f;
        [Tooltip("id локации, с которой предмет начинает попадаться (добыча, торговец, чёрный рынок). Пусто — сразу")]
        public string foundFromLocation;
        [Tooltip("Патроны, которые только делают сами: в добыче и подарках их нет, боссы не роняют, а магазин помнит остаток между рейдами")]
        public bool craftOnly;
        [Tooltip("Редкость: цвет названия в интерфейсе; позже — разные статы у вариантов одного предмета")]
        public ItemRarity rarity = ItemRarity.Common;

        [Header("Оружие")]
        [Tooltip("Если это оружие (категория Weapon) — его параметры. Герой может стрелять из него, пока оно в рюкзаке")]
        public WeaponData weapon;

        [Header("Обвес (для категории Attachment)")]
        public AttachmentSlot attachSlot = AttachmentSlot.None;
        [Tooltip("Модель обвеса на стволе; место — точка Att_<слот> на модели ствола")]
        public GameObject attachmentModel;
        public AttachmentMods attachment = new AttachmentMods();

        /// <summary>
        /// Сюжетная вещь (деталь радио, сыворотка, дедовы наушники): без неё не пройти дальше, поэтому места не занимает
        /// ни в рюкзаке, ни на складе и в рейд со склада не уходит.
        /// </summary>
        public bool IsStory => category == ItemCategory.Quest;

        /// <summary>Ящик склада: патроны — в ящик патронов, еда — в ящик еды, питьё — в ящик воды, остальное — общий склад.</summary>
        public StashBox Box => category == ItemCategory.Ammo ? StashBox.Ammo
            : category == ItemCategory.Food ? (drink ? StashBox.Water : StashBox.Food)
            : StashBox.General;

        [Header("Патроны (для категории Ammo)")]
        public AmmoType ammoType = AmmoType.Standard;
        [Tooltip("Множитель урона оружия этими патронами")]
        public float ammoDamageMultiplier = 1f;
        [Tooltip("Сколько ДОПОЛНИТЕЛЬНЫХ целей пробивает пуля насквозь")]
        [Min(0)] public int ammoPierce;
        [Tooltip("Поджог: урон огнём в секунду (0 — не поджигает)")]
        [Min(0)] public float ammoBurnDps;
        [Min(0)] public float ammoBurnDuration;

        public bool IsArmorPiercing => ammoType == AmmoType.ArmorPiercing;

        [Header("Экипировка (для категории Equipment)")]
        public EquipmentSlot equipSlot = EquipmentSlot.None;

        [Tooltip("Для слота «Ближний бой»: удар и вид")]
        public MeleeWeaponData melee;
        [Tooltip("Доля снижения урона 0..0.9 (0.05 = −5%); доли надетого складываются")]
        [Range(0f, 0.9f)] public float armor;
        [Tooltip("id сета (scavenger...). Бонус за полный сет — позже (данные сетов). Пусто — не из сета")]
        public string setId;

        [Header("Использование")]
        [Tooltip("Сколько здоровья лечит (для категории Medical/Food)")]
        [Min(0)] public float healAmount;

        [Header("Внешний вид")]
        [Tooltip("Иконка для интерфейса (позже — из meshy.ai / художника)")]
        public Sprite icon;
        [Tooltip("Модель предмета, лежащего на земле в рейде. Меню Survival Life → Models → Setup Ground Items. Пусто — цветной кубик")]
        public GameObject pickupModel;
        [Tooltip("Цвет заглушки, пока нет иконки и модели")]
        public Color prototypeColor = Color.white;

        private void OnValidate()
        {
            if (!string.IsNullOrEmpty(id))
            {
                id = id.Trim().ToLowerInvariant().Replace(' ', '_');
            }
        }
    }
}
