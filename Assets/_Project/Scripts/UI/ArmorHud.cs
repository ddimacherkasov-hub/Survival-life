using SurvivalLife.Items;
using SurvivalLife.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>Подпись «Броня N%» на полоске здоровья героя. Без брони — скрыта.</summary>
    public class ArmorHud : MonoBehaviour
    {
        [SerializeField] private Inventory inventory;
        [SerializeField] private Text text;

        private void OnEnable()
        {
            if (inventory != null)
            {
                inventory.Changed += Refresh;
            }
            Refresh();
        }

        private void OnDisable()
        {
            if (inventory != null)
            {
                inventory.Changed -= Refresh;
            }
        }

        private void Start() => Refresh();

        private void Refresh()
        {
            if (text == null)
            {
                return;
            }
            float armor = inventory != null ? inventory.TotalArmor : 0f;
            text.enabled = armor > 0.001f;
            text.text = Loc.Format("ui.raid.armor", Mathf.RoundToInt(armor * 100f));
        }
    }
}
