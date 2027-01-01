using System.Collections.Generic;
using SurvivalLife.Camp;
using SurvivalLife.Localization;
using SurvivalLife.Player;
using SurvivalLife.Quests;
using SurvivalLife.Raid;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Окно навыков героя: уровень, опыт, свободные очки, 15 навыков с кнопкой «+».
    /// Самостоятельное: строит интерфейс кодом, повесить на любой Canvas (в рейде открывается из экрана рюкзака;
    /// на базе — повесить на Canvas базы и вызвать <see cref="Open"/>). Паузу не трогает.
    /// Нужны настройки: <see cref="HeroProgress.Settings"/> (или поле settings здесь).
    /// </summary>
    public class HeroSkillsWindow : MonoBehaviour, IEscapeWindow
    {
        [SerializeField] private HeroProgressionSettings settings;
        [SerializeField] private Sprite panelSprite;
        [Tooltip("Закрывать по Esc / B на геймпаде. В рейде выключено — там закрывает экран рюкзака")]
        [SerializeField] private bool closeOnEscape = true;

        private static Color PointsColor => new Color(0.9f, 0.52f, 0.16f);
        private static Color FullColor => new Color(0.35f, 0.75f, 0.35f);

        private Font font;
        private GameObject root;
        private Text header;
        private Text xpLine;
        private Image xpFill;
        private RectTransform list;
        private readonly List<Row> rows = new List<Row>();
        private GameObject serumCard;
        private RectTransform giftList;   // подарки навсегда: вместо навыков, по кнопке
        private Button giftButton;
        private int giftCount;
        private Button resetButton;
        private Text resetNote;
        private GameObject confirm;
        private bool atHome;
        private HeroProgress progress;
        private InputAction closeAction;

        public bool IsOpen => root != null && root.activeSelf;

        /// <summary>В рейде навыки — страница рюкзака: Esc там принимает рюкзак.</summary>
        bool IEscapeWindow.IsOpen => closeOnEscape && IsOpen;

        /// <summary>Esc: сначала снять вопрос о сбросе, потом закрыть окно.</summary>
        public void Escape()
        {
            if (confirm != null)
            {
                Destroy(confirm);
                confirm = null;
            }
            else if (giftList != null && giftList.gameObject.activeSelf)
            {
                ShowGifts(false);
            }
            else
            {
                Close();
            }
        }

        private class Row
        {
            public HeroSkillDefinition Def;
            public Text Name;
            public Text Description;
            public Text Value;
            public Text Points;
            public Image Fill;
            public Button Plus;
        }

        private void Awake()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            progress = HeroProgress.Instance;
            progress.SetSettings(settings);
            atHome = FindAnyObjectByType<CampController>() != null;
            BuildUi();
            root.SetActive(false);

            closeAction = new InputAction("CloseSkills", InputActionType.Button);
            closeAction.AddBinding("<Gamepad>/buttonEast");
        }

        private void Update()
        {
            if (closeOnEscape && IsOpen && closeAction.WasPressedThisFrame())
            {
                Close();
            }
        }

        private void OnDestroy()
        {
            closeAction?.Dispose();
        }

        private void OnEnable()
        {
            if (progress != null)
            {
                progress.Changed += Refresh;
            }
            closeAction?.Enable();
        }

        private void OnDisable()
        {
            if (progress != null)
            {
                progress.Changed -= Refresh;
            }
            closeAction?.Disable();
        }

        public void Open()
        {
            root.SetActive(true);
            root.transform.SetAsLastSibling();
            RebuildRows();
            BuildGifts();
            Refresh();
        }

        public void Close()
        {
            if (giftList != null)
            {
                ShowGifts(false);
            }
            if (confirm != null)
            {
                Destroy(confirm);
            }
            root.SetActive(false);
        }

        private void RebuildRows()
        {
            HeroProgressionSettings s = progress.Settings;
            if (s == null || rows.Count == s.skills.Count)
            {
                return;
            }
            foreach (Row r in rows)
            {
                Destroy(r.Name.transform.parent.gameObject);
            }
            rows.Clear();
            for (int i = 0; i < s.skills.Count; i++)
            {
                rows.Add(CreateRow(s.skills[i], i));
            }
            UiSkin.Apply(list);
        }

        /// <summary>
        /// Подарки навсегда: очков не просят, поэтому карточки без «+». Одна очищенная R-7 лежит прямо в свободной клетке под навыками,
        /// а как только появился подарок от людей (<see cref="LastingGifts"/>) — в той клетке кнопка, и карточки открываются вместо навыков.
        /// </summary>
        private void BuildGifts()
        {
            HeroProgressionSettings s = progress.Settings;
            LastingGifts all = LastingGifts.Load();
            List<LastingGifts.Gift> owned = all != null ? all.Owned() : new List<LastingGifts.Gift>();
            int count = owned.Count + (LabStory.HasSerum ? 1 : 0);
            if (s == null || count == giftCount)
            {
                return;
            }
            giftCount = count;
            foreach (Component old in new Component[] { serumCard != null ? serumCard.transform : null, giftList, giftButton })
            {
                if (old != null)
                {
                    Destroy(old.gameObject); // на базе забрали ещё одну награду
                }
            }
            giftList = null;
            giftButton = null;
            int free = s.skills.Count;
            string serumAbout = Loc.Format("ui.skills.serum_about", Mathf.RoundToInt(s.serumLimit * 100f), Mathf.RoundToInt(s.serumDelay));
            if (owned.Count == 0)
            {
                serumCard = CreateGiftCard(list, free, free, "Row_serum", Loc.Get("ui.skills.serum"), serumAbout);
                UiSkin.Apply(list);
                return;
            }
            serumCard = CreateGiftCard(list, free, free, "Row_gifts", Loc.Format("ui.skills.gifts", count), Loc.Get("ui.skills.gifts_about"), 200f);
            Button open = CreateButton("GiftsOpen", serumCard.transform, Loc.Get("ui.skills.gifts_open"), new Color(0.45f, 0.33f, 0.16f), () => ShowGifts(true));
            open.GetComponentInChildren<Text>().fontSize = 24;
            Place((RectTransform)open.transform, 414f, -7f, 186f, 64f);
            UiSkin.Apply(list);

            giftList = new GameObject("GiftList", typeof(RectTransform)).GetComponent<RectTransform>();
            giftList.SetParent(list.parent, false);
            Place(giftList, 30f, -138f, 1240f, 672f);
            int index = 0;
            foreach (LastingGifts.Gift gift in owned)
            {
                CreateGiftCard(giftList, index++, count, "Gift_" + gift.id, Loc.Get("gift." + gift.id + ".name"),
                    Loc.Format("gift." + gift.id + ".about", Mathf.RoundToInt(gift.value * 100f), Mathf.RoundToInt(gift.value)));
            }
            if (LabStory.HasSerum)
            {
                CreateGiftCard(giftList, index, count, "Gift_serum", Loc.Get("ui.skills.serum"), serumAbout);
            }
            giftButton = CreateButton("GiftsBack", list.parent, Loc.Get("ui.skills.gifts_back"), new Color(0.45f, 0.33f, 0.16f), () => ShowGifts(false));
            Place((RectTransform)giftButton.transform, 30f, -820f, 350f, 56f);
            UiSkin.Apply(giftList);
            UiSkin.Apply(giftButton.transform);
            ShowGifts(false);
        }

        private void ShowGifts(bool on)
        {
            giftList.gameObject.SetActive(on);
            giftButton.gameObject.SetActive(on);
            list.gameObject.SetActive(!on);
            Refresh();
        }

        /// <summary>Карточка подарка; порядок — слева направо, как в списке из <paramref name="count"/> штук (для R-7 — свободная клетка под навыками).</summary>
        private GameObject CreateGiftCard(RectTransform parent, int index, int count, string cardName, string name, string text, float button = 0f)
        {
            bool under = parent == list; // клетка сразу за последним навыком: они идут столбцами
            int row = under ? (index % 2 == 1 ? (count + 1) / 2 - 1 : count / 2) : index / 2;
            Image bg = CreateImage(cardName, parent, new Color(0.30f, 0.13f, 0.12f, 0.95f));
            UiSkin.Set(bg, UiPlate.Kind.Row, 5f, false);
            Place(bg.rectTransform, index % 2 == 1 ? 626f : 0f, -row * 84f, 614f, 78f);
            Text title = CreateText("Name", bg.transform, name, 28, TextAnchor.MiddleLeft);
            title.fontStyle = FontStyle.Bold;
            title.color = new Color(1f, 0.62f, 0.55f);
            Place(title.rectTransform, 18f, -4f, 578f - button, 34f);
            Text about = CreateText("Desc", bg.transform, text, 20, TextAnchor.MiddleLeft);
            about.color = new Color(1f, 1f, 1f, 0.72f);
            Place(about.rectTransform, 18f, -38f, 578f - button, 30f);
            about.resizeTextForBestFit = true;
            about.resizeTextMinSize = 15;
            about.resizeTextMaxSize = 20;
            return bg.gameObject;
        }

        private void Refresh()
        {
            if (!IsOpen || progress == null)
            {
                return;
            }
            header.text = Loc.Format("ui.skills.header", progress.Level, progress.UnspentPoints);
            xpLine.text = progress.IsMaxLevel
                ? Loc.Get("ui.skills.max_level")
                : Loc.Format("ui.skills.xp", progress.Xp, progress.XpToNext);

            xpFill.fillAmount = progress.IsMaxLevel ? 1f : Mathf.Clamp01((float)progress.Xp / Mathf.Max(1, progress.XpToNext));

            foreach (Row row in rows)
            {
                int points = progress.GetPoints(row.Def.id);
                row.Fill.fillAmount = (float)points / Mathf.Max(1, row.Def.maxPoints);
                row.Fill.color = points >= row.Def.maxPoints ? FullColor : PointsColor;
                row.Value.text = FormatValue(row.Def, row.Def.ValueAt(points)) + "  /  " +
                                 FormatValue(row.Def, row.Def.ValueAt(row.Def.maxPoints));
                row.Points.text = points + "/" + row.Def.maxPoints;
                row.Plus.interactable = progress.CanAddPoint(row.Def.id);
            }

            bool allowed = atHome || !progress.Settings.resetOnlyAtHome;
            bool gifts = giftList != null && giftList.gameObject.activeSelf;
            resetButton.gameObject.SetActive(allowed && !gifts);
            resetNote.gameObject.SetActive(!gifts);
            resetButton.interactable = progress.SpentPoints > 0;
            resetNote.text = Loc.Get(allowed ? "ui.skills.reset_note" : "ui.skills.reset_home");
            resetNote.alignment = allowed ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
            Place(resetNote.rectTransform, allowed ? 400f : 48f, -820f, allowed ? 852f : 1204f, 56f);
        }

        private void AskReset()
        {
            confirm = MenuUi.Confirm(root.transform, Loc.Format("ui.skills.reset_confirm", progress.SpentPoints), Loc.Get("ui.skills.reset_yes"),
                Loc.Get("ui.settings.cancel"), progress.ResetSkills);
        }

        public static string FormatValue(HeroSkillDefinition def, float value)
        {
            switch (def.format)
            {
                case SkillValueFormat.Health:
                    return Loc.Format("ui.skills.value_health", Mathf.RoundToInt(value));
                case SkillValueFormat.HealthPerSecond:
                    return Loc.Format("ui.skills.value_regen", value.ToString("0.##"));
                case SkillValueFormat.Slots:
                    return "+" + Mathf.FloorToInt(value + 0.001f);
                default:
                    return (value * 100f).ToString("0.#") + "%";
            }
        }

        // ---------- Построение ----------

        private void BuildUi()
        {
            root = new GameObject("SkillsWindow", typeof(RectTransform), typeof(Image));
            root.transform.SetParent(transform, false);
            var rootRect = root.GetComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;
            root.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f);

            Image panel = CreateImage("Panel", root.transform, new Color(0.10f, 0.11f, 0.12f, 0.97f));
            RectTransform p = panel.rectTransform;
            p.anchorMin = p.anchorMax = new Vector2(0.5f, 0.5f);
            p.pivot = new Vector2(0.5f, 0.5f);
            p.sizeDelta = new Vector2(1300f, 900f);
            Transform t = panel.transform;

            panel.gameObject.AddComponent<UiWindowFit>();
            MenuUi.Title(t, Loc.Get("ui.skills.title"), 480f);
            header = CreateText("Header", t, string.Empty, 32, TextAnchor.MiddleLeft);
            header.fontStyle = FontStyle.Bold;
            header.color = new Color(1f, 0.85f, 0.4f);
            Place(header.rectTransform, 46f, -60f, 520f, 44f);
            xpLine = CreateText("Xp", t, string.Empty, 21, TextAnchor.MiddleRight);
            xpLine.color = new Color(1f, 1f, 1f, 0.75f);
            Place(xpLine.rectTransform, 500f, -70f, 690f, 34f);
            xpLine.resizeTextForBestFit = true; // длинная фраза — одной строкой, без обрезки
            xpLine.resizeTextMinSize = 14;
            xpLine.resizeTextMaxSize = 21;
            xpFill = CreateGauge("XpBar", t, 48f, -112f, 1204f, 12f, new Color(1f, 0.78f, 0.25f));

            Button close = CreateButton("Close", t, "X", new Color(0.45f, 0.15f, 0.12f), Close);
            Place((RectTransform)close.transform, 1204f, -28f, 62f, 58f);

            var listGo = new GameObject("List", typeof(RectTransform));
            listGo.transform.SetParent(t, false);
            list = listGo.GetComponent<RectTransform>();
            Place(list, 30f, -138f, 1240f, 672f);

            resetButton = CreateButton("ResetSkills", t, Loc.Get("ui.skills.reset"), MenuUi.DangerColor, AskReset);
            Place((RectTransform)resetButton.transform, 30f, -820f, 350f, 56f);
            resetNote = CreateText("ResetNote", t, string.Empty, 22, TextAnchor.MiddleLeft);
            resetNote.color = new Color(1f, 1f, 1f, 0.75f);
        }

        /// <summary>Карточка навыка: два столбца, крупная «+» под палец, полоска вложенных очков.</summary>
        private Row CreateRow(HeroSkillDefinition def, int index)
        {
            const float width = 614f;
            const float height = 78f; // восемь строк в столбце
            int perColumn = (progress.Settings.skills.Count + 1) / 2;
            Image bg = CreateImage("Row_" + def.id, list, new Color(0.20f, 0.185f, 0.16f, 0.95f));
            UiSkin.Set(bg, UiPlate.Kind.Row, 5f, false);
            Place(bg.rectTransform, index / perColumn * (width + 12f), -(index % perColumn) * (height + 6f), width, height);
            Transform t = bg.transform;

            var row = new Row { Def = def };
            row.Name = CreateText("Name", t, Loc.Get(def.nameKey), 28, TextAnchor.MiddleLeft);
            row.Name.fontStyle = FontStyle.Bold;
            Place(row.Name.rectTransform, 18f, -4f, 300f, 34f);
            row.Value = CreateText("Value", t, string.Empty, 23, TextAnchor.MiddleRight);
            row.Value.color = new Color(0.65f, 0.85f, 1f);
            Place(row.Value.rectTransform, 300f, -4f, 218f, 34f);
            row.Description = CreateText("Desc", t, Loc.Get(def.descriptionKey), 20, TextAnchor.MiddleLeft);
            row.Description.color = new Color(1f, 1f, 1f, 0.72f);
            Place(row.Description.rectTransform, 18f, -35f, 500f, 26f);
            row.Fill = CreateGauge("PointsBar", t, 22f, -64f, 408f, 8f, PointsColor);
            row.Points = CreateText("Points", t, string.Empty, 22, TextAnchor.MiddleRight);
            Place(row.Points.rectTransform, 438f, -49f, 80f, 28f); // ниже 28 строка прячется целиком
            string id = def.id;
            row.Plus = CreateButton("Plus", t, "+", new Color(0.25f, 0.55f, 0.3f), () => progress.TryAddPoint(id));
            row.Plus.GetComponentInChildren<Text>().fontSize = 44;
            Place((RectTransform)row.Plus.transform, 532f, -5f, 68f, 68f);
            return row;
        }

        /// <summary>Шкала в железной рамке. Возвращает заливку: длина — fillAmount.</summary>
        private Image CreateGauge(string gaugeName, Transform parent, float x, float y, float w, float h, Color color)
        {
            Image body = CreateImage(gaugeName, parent, Color.white);
            Place(body.rectTransform, x, y, w, h);
            UiSkin.Set(body, UiPlate.Kind.Gauge, 4f, false);
            Image fill = CreateImage("Fill", body.transform, color);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillAmount = 0f;
            Place(fill.rectTransform, 0f, 0f, w, h);
            UiSkin.Set(fill, UiPlate.Kind.Fill, 0f, false);
            return fill;
        }

        private Button CreateButton(string buttonName, Transform parent, string label, Color color,
            UnityEngine.Events.UnityAction onClick)
        {
            Image image = CreateImage(buttonName, parent, color);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.5f);
            button.colors = colors;
            button.onClick.AddListener(onClick);
            Text text = CreateText("Label", image.transform, label, 30, TextAnchor.MiddleCenter);
            text.fontStyle = FontStyle.Bold;
            RectTransform r = text.rectTransform;
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero;
            r.offsetMax = Vector2.zero;
            return button;
        }

        private Image CreateImage(string imageName, Transform parent, Color color)
        {
            var go = new GameObject(imageName, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            if (panelSprite != null)
            {
                image.sprite = panelSprite;
                image.type = Image.Type.Sliced;
            }
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private Text CreateText(string textName, Transform parent, string value, int size, TextAnchor anchor)
        {
            var go = new GameObject(textName, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.alignment = anchor;
            text.color = Color.white;
            text.text = value;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            return text;
        }

        private static void Place(RectTransform rect, float x, float y, float w, float h)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(w, h);
        }
    }
}
