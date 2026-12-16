using System.Collections.Generic;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Полоса ресурсов вверху экрана базы: значок + количество каждого ресурса и еды/воды на складе,
    /// справа — заполненность склада. Значок — <see cref="ItemData.icon"/>, пока его нет — квадрат цвета предмета.
    /// </summary>
    public class ResourceBar : MonoBehaviour
    {
        [SerializeField] private ItemDatabase items;
        [Tooltip("Какие категории предметов показывать")]
        [SerializeField] private List<ItemCategory> categories = new List<ItemCategory> { ItemCategory.Resource, ItemCategory.Food };
        [Tooltip("Неактивная ячейка-образец: дочерние Image «Icon» и Text «Count»")]
        [SerializeField] private GameObject cellTemplate;
        [SerializeField] private Text capacityText;
        [Tooltip("Полоса заполненности: ширина задаётся через anchorMax.x")]
        [SerializeField] private RectTransform capacityFill;
        [SerializeField] private Image capacityFillImage;
        [SerializeField] private Color capacityOkColor = new Color(0.45f, 0.8f, 0.4f);
        [SerializeField] private Color capacityFullColor = new Color(0.95f, 0.35f, 0.3f);

        private readonly List<(ItemData item, Text count)> cells = new List<(ItemData, Text)>();
        private GameSession session;

        private void Awake()
        {
            if (cellTemplate != null)
            {
                cellTemplate.SetActive(false);
            }
            BuildCells();
        }

        private void OnEnable()
        {
            session = GameSession.Instance;
            session.StashChanged += Refresh;
        }

        private void OnDisable()
        {
            if (session != null)
            {
                session.StashChanged -= Refresh;
            }
        }

        private void Start()
        {
            Refresh();
        }

        private void BuildCells()
        {
            if (items == null || cellTemplate == null)
            {
                return;
            }
            foreach (ItemData item in items.Items)
            {
                if (item == null || !categories.Contains(item.category))
                {
                    continue;
                }
                GameObject cell = Instantiate(cellTemplate, cellTemplate.transform.parent);
                cell.name = "Res_" + item.id;
                cell.SetActive(true);

                Image icon = cell.transform.Find("Icon")?.GetComponent<Image>();
                if (icon != null)
                {
                    icon.sprite = item.icon;
                    icon.color = item.icon != null ? Color.white : item.prototypeColor;
                }
                Text label = cell.transform.Find("Name")?.GetComponent<Text>();
                if (label != null)
                {
                    label.text = Loc.Get(item.nameKey);
                }
                Text count = cell.transform.Find("Count")?.GetComponent<Text>();
                cells.Add((item, count));
            }
        }

        private void Refresh()
        {
            GameSession current = GameSession.Instance;
            foreach ((ItemData item, Text count) in cells)
            {
                if (count != null)
                {
                    count.text = current.CountInStash(item).ToString();
                }
            }

            int capacity = current.StashCapacity;
            int total = current.StashTotal;
            if (capacityText != null)
            {
                capacityText.text = capacity > 0
                    ? Loc.Format("ui.base.stash_capacity", total, capacity)
                    : Loc.Get("ui.base.stash");
            }
            float fill = capacity > 0 ? Mathf.Clamp01(total / (float)capacity) : 0f;
            if (capacityFill != null)
            {
                capacityFill.anchorMax = new Vector2(fill, capacityFill.anchorMax.y);
            }
            if (capacityFillImage != null)
            {
                capacityFillImage.color = fill >= 0.999f ? capacityFullColor : capacityOkColor;
            }
        }

#if UNITY_EDITOR
        /// <summary>Для генератора сцены базы.</summary>
        public void SetupInEditor(ItemDatabase database, GameObject template, Text capacity, RectTransform fill,
            Image fillImage)
        {
            items = database;
            cellTemplate = template;
            capacityText = capacity;
            capacityFill = fill;
            capacityFillImage = fillImage;
        }
#endif
    }
}
