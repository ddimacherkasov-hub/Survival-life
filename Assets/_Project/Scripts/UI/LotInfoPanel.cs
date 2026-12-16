using SurvivalLife.Camp;
using SurvivalLife.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Плашка выбранного участка (прототип): тип участка и что на нём стоит.
    /// Скрыта, пока ничего не выбрано. Кнопки «Построить/Улучшить» появятся на шаге 3.
    /// </summary>
    public class LotInfoPanel : MonoBehaviour
    {
        [SerializeField] private CampController camp;
        [SerializeField] private GameObject root;
        [SerializeField] private Text titleText;
        [SerializeField] private Text detailsText;

        private void Awake()
        {
            if (camp == null)
            {
                camp = FindAnyObjectByType<CampController>();
            }
        }

        private void OnEnable()
        {
            if (camp != null)
            {
                camp.SelectionChanged += Show;
            }
        }

        private void OnDisable()
        {
            if (camp != null)
            {
                camp.SelectionChanged -= Show;
            }
        }

        private void Start()
        {
            Show(camp != null ? camp.Selected : null);
        }

        private void Show(BuildingLot lot)
        {
            if (root != null)
            {
                root.SetActive(lot != null);
            }
            if (lot == null)
            {
                return;
            }

            string lotName = Loc.Get(LotNameKey(lot.Size));
            if (lot.IsEmpty)
            {
                SetText(titleText, lotName);
                SetText(detailsText, Loc.Get("ui.camp.lot_empty"));
            }
            else
            {
                SetText(titleText, Loc.Get(lot.Building.nameKey));
                SetText(detailsText, Loc.Format("ui.camp.lot_built", lot.Level, lot.Building.MaxLevel, lotName));
            }
        }

        private static string LotNameKey(LotSize size)
        {
            switch (size)
            {
                case LotSize.Large: return "ui.camp.lot_large";
                case LotSize.Perimeter: return "ui.camp.lot_perimeter";
                default: return "ui.camp.lot_small";
            }
        }

        private static void SetText(Text target, string value)
        {
            if (target != null)
            {
                target.text = value;
            }
        }

#if UNITY_EDITOR
        /// <summary>Для генератора сцены базы.</summary>
        public void SetupInEditor(CampController controller, GameObject panelRoot, Text title, Text details)
        {
            camp = controller;
            root = panelRoot;
            titleText = title;
            detailsText = details;
        }
#endif
    }
}
