using System.Collections.Generic;
using SurvivalLife.Camp;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Полоса ресурсов вверху экрана базы: значок + количество каждого ресурса; у еды и воды — не количество,
    /// (и сколько ещё в рюкзаке: «34 +8»), а на сколько их хватит выжившим («16 ч», «3 д»). Справа — заполненность общего склада (ящики еды, воды, патронов — в окне склада).
    /// Значок — <see cref="ItemData.icon"/>, пока его нет — квадрат цвета предмета.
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
        [SerializeField] private Color supplyLowColor = new Color(1f, 0.55f, 0.35f);
        [Tooltip("Раз в столько секунд обновлять «на сколько хватит» (выжившие едят по времени)")]
        [SerializeField] private float supplyRefreshSeconds = 20f;

        private readonly List<(ItemData item, Text count, Text label)> cells = new List<(ItemData, Text, Text)>();
        private GameSession session;
        private SurvivorController survivors;
        private float nextRefresh;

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
            session.CarriedChanged += Refresh;
            session.SurvivorsChanged += Refresh;
        }

        private void OnDisable()
        {
            if (session != null)
            {
                session.StashChanged -= Refresh;
                session.CarriedChanged -= Refresh;
                session.SurvivorsChanged -= Refresh;
            }
        }

        private void Start()
        {
            survivors = FindAnyObjectByType<SurvivorController>();
            Refresh();
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextRefresh)
            {
                Refresh();
            }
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
                    ItemIcon.Set(icon, item);
                }
                Text label = cell.transform.Find("Name")?.GetComponent<Text>();
                if (label != null)
                {
                    label.text = Loc.Get(item.nameKey);
                }
                Text count = cell.transform.Find("Count")?.GetComponent<Text>();
                cells.Add((item, count, label));
            }
        }

        private void Refresh()
        {
            nextRefresh = Time.unscaledTime + supplyRefreshSeconds;
            GameSession current = GameSession.Instance;
            SurvivorSettings settings = survivors != null ? survivors.Settings : null;
            float heatingHours = survivors != null ? survivors.HeatingHours() : -1f;
            foreach ((ItemData item, Text count, Text label) in cells)
            {
                if (count == null)
                {
                    continue;
                }
                // Дрова осенью и зимой: в подписи — на сколько хватит обогрева
                if (label != null && survivors != null && item == survivors.HeatingFuel)
                {
                    label.text = heatingHours >= 0f
                        ? Loc.Format("ui.base.heating_label", Loc.Get(item.nameKey), UiFormat.SupplyTime(heatingHours))
                        : Loc.Get(item.nameKey);
                    label.color = heatingHours >= 0f && settings != null && heatingHours < settings.mealIntervalHours * 2f
                        ? supplyLowColor
                        : Color.white;
                }
                count.color = Color.white;
                // Еда и вода: на сколько хватит выжившим (нет выживших — просто количество)
                int perMeal = settings == null ? 0 : item == settings.food ? settings.foodPerMeal : item == settings.water ? settings.waterPerMeal : 0;
                float hours = perMeal > 0 ? survivors.SupplyHours(item, perMeal) : -1f;
                if (hours >= 0f)
                {
                    count.text = UiFormat.SupplyTime(hours);
                    if (hours < settings.mealIntervalHours * 2f)
                    {
                        count.color = supplyLowColor;
                    }
                }
                else
                {
                    // «34 +8»: восемь ещё в рюкзаке героя, стройка и крафт берут и их
                    int inPack = current.CountForCamp(item) - current.CountInStash(item);
                    count.text = current.CountInStash(item) + (inPack > 0 ? " <color=#9fd48a>+" + inPack + "</color>" : string.Empty);
                }
            }

            int capacity = current.StashCapacity;
            int total = current.StashUsed;
            if (capacityText != null)
            {
                string text = capacity > 0
                    ? Loc.Format("ui.base.stash_capacity", total, capacity)
                    : Loc.Get("ui.base.stash");
                capacityText.text = text;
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
