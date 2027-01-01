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
    /// Карточка обычной вещи на базе: что это, сколько есть, на что идёт и где искать. Открывает нажатие на строку
    /// в «Складе», сборах и Мастерской (<see cref="WeaponCardButton"/>); у оружия своя карточка — <see cref="WeaponCard"/>.
    /// На что идёт и где искать, считает сама из построек, рецептов и добычи; руками — только текст item.&lt;id&gt;.desc.
    /// </summary>
    public class ItemCard : MonoBehaviour, IEscapeWindow
    {
        private const int SortingOrder = 57; // как у карточки оружия: над окнами базы, под паузой
        private const int MaxNames = 5;

        private Canvas canvas;
        private Text title;
        private Text subtitle;
        private Text body;
        private Image icon;

        public bool IsOpen => canvas != null && canvas.gameObject.activeSelf;

        void IEscapeWindow.Escape() => Close();

        /// <summary>Есть ли что рассказать: у вещи есть описание или это броня.</summary>
        public static bool Has(ItemData item) =>
            item != null && !WeaponCard.Has(item) && (item.category == ItemCategory.Equipment || Loc.Russian.ContainsKey(item.descriptionKey));

        public static void Open(ItemData item)
        {
            if (!Has(item))
            {
                return;
            }
            var card = FindAnyObjectByType<ItemCard>();
            if (card == null)
            {
                card = new GameObject("ItemCard").AddComponent<ItemCard>();
            }
            card.Show(item);
        }

        public void Show(ItemData item)
        {
            if (canvas == null)
            {
                Build();
            }
            title.text = Loc.Get(item.nameKey);
            string rarity = Loc.Get("ui.rarity." + item.rarity.ToString().ToLowerInvariant());
            string color = UiFormat.RarityColor(item.rarity);
            subtitle.text = color == null ? rarity : "<color=" + color + ">" + rarity + "</color>";
            ItemIcon.Set(icon, item);
            body.text = Describe(item);
            canvas.gameObject.SetActive(true);
        }

        public void Close()
        {
            if (canvas != null)
            {
                canvas.gameObject.SetActive(false);
            }
        }

        private static string Describe(ItemData item)
        {
            GameSession session = GameSession.Instance;
            var camp = FindAnyObjectByType<CampController>();
            var lines = new List<string>
            {
                item.category == ItemCategory.Equipment
                    ? Loc.Format("ui.item.armor", Mathf.RoundToInt(item.armor * 100f))
                    : Loc.Get(item.descriptionKey),
            };
            if (item.healAmount > 0f)
            {
                lines.Add(Loc.Format("ui.raid.bag.stat.heal", Mathf.RoundToInt(Quests.LastingGifts.Heal(item.healAmount))));
            }
            lines.Add(Loc.Format("ui.item.have", session.CountInStash(item), session.CountCarried(item)));
            if (camp != null)
            {
                Add(lines, "ui.item.builds", Builds(item, camp));
                Add(lines, "ui.item.crafts", Crafts(item, camp, false));
                Add(lines, "ui.item.made", Crafts(item, camp, true));
                var expeditions = camp.GetComponent<ExpeditionController>();
                string places = item.craftOnly ? string.Empty : UiFormat.Places(item, session, expeditions != null ? expeditions.Settings : null, 3);
                Add(lines, "ui.item.where", places.Length > 0 ? new List<string> { places } : new List<string>());
            }
            return string.Join("\n\n", lines);
        }

        private static void Add(List<string> lines, string key, List<string> names)
        {
            if (names.Count == 0)
            {
                return;
            }
            string text = string.Join(", ", names.GetRange(0, Mathf.Min(MaxNames, names.Count)));
            if (names.Count > MaxNames)
            {
                text += " " + Loc.Format("ui.item.more", names.Count - MaxNames);
            }
            lines.Add(Loc.Format(key, text));
        }

        /// <summary>Постройки, на любой уровень или ветку которых уходит эта вещь.</summary>
        private static List<string> Builds(ItemData item, CampController camp)
        {
            var names = new List<string>();
            foreach (BuildingData building in camp.Buildings.Buildings)
            {
                // снятые с игры постройки (частокол) нужны только старым сохранениям
                if (building == null || building.retired)
                {
                    continue;
                }
                bool used = building.levels.Exists(level => Costs(level.cost, item)) ||
                            building.branches.Exists(branch => branch.levels.Exists(level => Costs(level.cost, item)));
                string name = Loc.Get(building.nameKey);
                if (used && !names.Contains(name))
                {
                    names.Add(name);
                }
            }
            return names;
        }

        /// <summary>Рецепты с этой вещью: made — где её делают (название постройки), иначе — что из неё выходит.</summary>
        private static List<string> Crafts(ItemData item, CampController camp, bool made)
        {
            var names = new List<string>();
            foreach (BuildingData building in camp.Buildings.Buildings)
            {
                foreach (CraftRecipe recipe in building != null ? building.recipes : new List<CraftRecipe>())
                {
                    if (recipe.output == null || (made ? recipe.output != item : !Costs(recipe.cost, item)))
                    {
                        continue;
                    }
                    string name = Loc.Get(made ? building.nameKey : recipe.output.nameKey);
                    if (!names.Contains(name))
                    {
                        names.Add(name);
                    }
                }
            }
            return names;
        }

        private static bool Costs(List<ItemStack> cost, ItemData item) => cost != null && cost.Exists(stack => stack != null && stack.item == item);

        private void Build()
        {
            canvas = MenuUi.CreateCanvas(transform, "ItemCard", SortingOrder);
            Transform root = canvas.transform;
            MenuUi.Dim(root, 0.72f).AddComponent<Button>().onClick.AddListener(Close); // мимо окна — закрыть
            Transform panel = MenuUi.Panel(root, "Panel", new Vector2(1120f, 720f)).transform;
            title = MenuUi.Title(panel, string.Empty, 760f);
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 28;
            title.resizeTextMaxSize = 50;
            title.rectTransform.sizeDelta = new Vector2(700f, 80f);

            var frame = new GameObject("IconFrame", typeof(RectTransform), typeof(Image));
            frame.transform.SetParent(panel, false);
            MenuUi.Rect(frame, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-380f, 120f), new Vector2(270f, 240f));
            var frameImage = frame.GetComponent<Image>();
            frameImage.color = new Color(0.085f, 0.075f, 0.065f, 1f);
            frameImage.raycastTarget = false;
            UiSkin.Set(frameImage, UiPlate.Kind.Groove, 4f, false);
            var picture = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            picture.transform.SetParent(frame.transform, false);
            MenuUi.Rect(picture, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(200f, 200f));
            icon = picture.GetComponent<Image>();
            icon.raycastTarget = false;
            subtitle = MenuUi.Heading(panel, "Rarity", string.Empty, 30, TextAnchor.MiddleCenter, new Vector2(-380f, -30f), new Vector2(300f, 44f));

            body = MenuUi.Label(panel, "Body", string.Empty, 30, TextAnchor.UpperLeft, new Vector2(150f, 35f), new Vector2(720f, 480f));
            body.supportRichText = true;
            body.resizeTextForBestFit = true; // длинный список и крупный текст не вылезают за окно
            body.resizeTextMinSize = 18;
            body.resizeTextMaxSize = 30;
            body.verticalOverflow = VerticalWrapMode.Truncate;
            MenuUi.Button(panel, "Close", Loc.Get("ui.common.close"), new Vector2(0f, -286f), new Vector2(360f, 88f), Close, null, 34);
        }
    }
}
