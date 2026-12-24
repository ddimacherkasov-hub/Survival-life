using System.Collections.Generic;
using SurvivalLife.Localization;
using SurvivalLife.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Окно навыков героя: уровень, опыт, свободные очки, 14 навыков с кнопкой «+».
    /// Самостоятельное: строит интерфейс кодом, повесить на любой Canvas (в рейде открывается из экрана рюкзака;
    /// на базе — повесить на Canvas базы и вызвать <see cref="Open"/>). Паузу не трогает.
    /// Нужны настройки: <see cref="HeroProgress.Settings"/> (или поле settings здесь).
    /// </summary>
    public class HeroSkillsWindow : MonoBehaviour
    {
        [SerializeField] private HeroProgressionSettings settings;
        [SerializeField] private Sprite panelSprite;
        [Tooltip("Закрывать по Esc / B на геймпаде. В рейде выключено — там закрывает экран рюкзака")]
        [SerializeField] private bool closeOnEscape = true;

        private Font font;
        private GameObject root;
        private Text header;
        private Text xpLine;
        private RectTransform list;
        private readonly List<Row> rows = new List<Row>();
        private HeroProgress progress;
        private InputAction closeAction;

        public bool IsOpen => root != null && root.activeSelf;

        private class Row
        {
            public HeroSkillDefinition Def;
            public Text Name;
            public Text Description;
            public Text Value;
            public Text Points;
            public Button Plus;
        }

        private void Awake()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            progress = HeroProgress.Instance;
            progress.SetSettings(settings);
            BuildUi();
            root.SetActive(false);

            closeAction = new InputAction("CloseSkills", InputActionType.Button);
            closeAction.AddBinding("<Keyboard>/escape");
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
            Refresh();
        }

        public void Close()
        {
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

            foreach (Row row in rows)
            {
                int points = progress.GetPoints(row.Def.id);
                row.Value.text = FormatValue(row.Def, row.Def.ValueAt(points)) + "  /  " +
                                 FormatValue(row.Def, row.Def.ValueAt(row.Def.maxPoints));
                row.Points.text = points + "/" + row.Def.maxPoints;
                row.Plus.interactable = progress.CanAddPoint(row.Def.id);
            }
        }

        public static string FormatValue(HeroSkillDefinition def, float value)
        {
            switch (def.format)
            {
                case SkillValueFormat.Health:
                    return "+" + Mathf.RoundToInt(value) + " HP";
                case SkillValueFormat.HealthPerSecond:
                    return value.ToString("0.##") + " HP/с";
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

            Text title = CreateText("Title", t, Loc.Get("ui.skills.title"), 40, TextAnchor.MiddleLeft);
            title.fontStyle = FontStyle.Bold;
            Place(title.rectTransform, 30f, -18f, 400f, 56f);
            header = CreateText("Header", t, string.Empty, 30, TextAnchor.MiddleLeft);
            header.color = new Color(1f, 0.85f, 0.4f);
            Place(header.rectTransform, 340f, -22f, 700f, 48f);
            xpLine = CreateText("Xp", t, string.Empty, 24, TextAnchor.MiddleLeft);
            xpLine.color = new Color(1f, 1f, 1f, 0.7f);
            Place(xpLine.rectTransform, 30f, -76f, 1000f, 34f);

            Button close = CreateButton("Close", t, "X", new Color(0.45f, 0.15f, 0.12f), Close);
            Place((RectTransform)close.transform, 1210f, -16f, 70f, 60f);

            var listGo = new GameObject("List", typeof(RectTransform));
            listGo.transform.SetParent(t, false);
            list = listGo.GetComponent<RectTransform>();
            Place(list, 20f, -120f, 1260f, 770f);
        }

        private Row CreateRow(HeroSkillDefinition def, int index)
        {
            const float height = 52f;
            Image bg = CreateImage("Row_" + def.id, list, index % 2 == 0
                ? new Color(1f, 1f, 1f, 0.04f) : new Color(1f, 1f, 1f, 0.01f));
            Place(bg.rectTransform, 0f, -index * (height + 2f), 1260f, height);
            Transform t = bg.transform;

            var row = new Row { Def = def };
            row.Name = CreateText("Name", t, Loc.Get(def.nameKey), 26, TextAnchor.MiddleLeft);
            row.Name.fontStyle = FontStyle.Bold;
            Place(row.Name.rectTransform, 14f, 0f, 250f, height);
            row.Description = CreateText("Desc", t, Loc.Get(def.descriptionKey), 19, TextAnchor.MiddleLeft);
            row.Description.color = new Color(1f, 1f, 1f, 0.65f);
            Place(row.Description.rectTransform, 270f, 0f, 560f, height);
            row.Value = CreateText("Value", t, string.Empty, 22, TextAnchor.MiddleRight);
            row.Value.color = new Color(0.65f, 0.85f, 1f);
            Place(row.Value.rectTransform, 840f, 0f, 230f, height);
            row.Points = CreateText("Points", t, string.Empty, 22, TextAnchor.MiddleCenter);
            Place(row.Points.rectTransform, 1080f, 0f, 90f, height);
            string id = def.id;
            row.Plus = CreateButton("Plus", t, "+", new Color(0.25f, 0.55f, 0.3f), () => progress.TryAddPoint(id));
            Place((RectTransform)row.Plus.transform, 1185f, -4f, 60f, height - 8f);
            return row;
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
