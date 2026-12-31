using System.Collections.Generic;
using SurvivalLife.Core;
using SurvivalLife.Combat;
using SurvivalLife.Items;
using SurvivalLife.Quests;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SurvivalLife.Player
{
    /// <summary>
    /// Быстрое лечение: H / кнопка North геймпада / экранная кнопка.
    /// Выбирает из рюкзака самое «экономное» лечение: наименьшее, которого хватит на недостающее здоровье,
    /// а если ничего не хватает — самое сильное.
    /// </summary>
    [RequireComponent(typeof(Health))]
    [RequireComponent(typeof(Inventory))]
    public class QuickHeal : MonoBehaviour
    {
        [SerializeField] private float cooldown = 0.6f;

        private Health health;
        private Inventory inventory;
        private InputAction healAction;
        private float nextUseTime;

        private void Awake()
        {
            health = GetComponent<Health>();
            inventory = GetComponent<Inventory>();

            healAction = new InputAction("Heal", InputActionType.Button);
            healAction.AddBinding("<Keyboard>/h");
            healAction.AddBinding("<Gamepad>/buttonNorth");
            KeyBindings.Track(healAction);
        }

        private void OnEnable() => healAction.Enable();

        private void OnDisable() => healAction.Disable();

        private void OnDestroy() => healAction.Dispose();

        private void Update()
        {
            if (healAction.WasPressedThisFrame())
            {
                TryHeal();
            }
        }

        public bool TryHeal()
        {
            if (Time.time < nextUseTime || !health.IsAlive)
            {
                return false;
            }

            float missing = health.Max - health.Current;
            if (missing <= 0.01f)
            {
                return false;
            }

            ItemData best = PickHealingItem(missing);
            if (best == null || inventory.Remove(best, 1) <= 0)
            {
                return false;
            }

            health.Heal(LastingGifts.Heal(best.healAmount));
            nextUseTime = Time.time + cooldown;
            return true;
        }

        /// <summary>Вылечиться конкретным предметом (экран рюкзака). false — здоровье полное или предмета нет.</summary>
        public bool UseItem(ItemData item)
        {
            if (item == null || item.healAmount <= 0f || !health.IsAlive || health.Max - health.Current <= 0.01f)
            {
                return false;
            }
            if (inventory.Remove(item, 1) <= 0)
            {
                return false;
            }
            health.Heal(LastingGifts.Heal(item.healAmount));
            return true;
        }

        /// <summary>Чем вылечит кнопка лечения прямо сейчас; null — нечем.</summary>
        public ItemData Best => PickHealingItem(health.Max - health.Current);

        /// <summary>Сначала из кармана; сейв-слоты — когда там лечиться уже нечем.</summary>
        private ItemData PickHealingItem(float missing)
        {
            ItemData item = PickHealingItem(inventory.Pockets, missing);
            return item != null ? item : PickHealingItem(inventory.Safe, missing);
        }

        private static ItemData PickHealingItem(IReadOnlyList<ItemStack> slots, float missing)
        {
            missing /= LastingGifts.Heal(1f); // с сумкой Марты хватит и меньшего
            ItemData smallestEnough = null;
            ItemData strongest = null;

            foreach (ItemStack slot in slots)
            {
                if (slot.IsEmpty || slot.item.category != ItemCategory.Medical || slot.item.healAmount <= 0f)
                {
                    continue;
                }

                ItemData item = slot.item;
                if (strongest == null || item.healAmount > strongest.healAmount)
                {
                    strongest = item;
                }
                if (item.healAmount >= missing &&
                    (smallestEnough == null || item.healAmount < smallestEnough.healAmount))
                {
                    smallestEnough = item;
                }
            }

            return smallestEnough != null ? smallestEnough : strongest;
        }
    }
}
