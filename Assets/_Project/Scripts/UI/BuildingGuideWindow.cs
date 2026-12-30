using System.Collections.Generic;
using SurvivalLife.Camp;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// «Зачем эта постройка»: зачем она, что с ней делать по шагам, что нужно и где это искать, что она откроет дальше.
    /// Открывается само один раз на каждый вид, когда построили первую (счётчик <c>guide_seen:&lt;id постройки&gt;</c>, ключ не менять),
    /// и по кнопке «?» (<see cref="GuideMark"/>) у построек в меню и на панели участка. Ставит себя само на базе, в сцене его нет.
    /// Тексты: <c>guide.&lt;id&gt;.why</c> и <c>guide.&lt;id&gt;.do</c>; цены, места и «открывает» — из данных построек.
    /// Так же рассказывает о людях лагеря (<see cref="People"/>, <see cref="PeopleGear"/>, <see cref="PeopleTrips"/>): тема вместо
    /// постройки, название — <c>guide.&lt;тема&gt;.title</c>, открывается только по «?» в окнах выживших, вещей и вылазок.
    /// </summary>
    public class BuildingGuideWindow : MonoBehaviour, IEscapeWindow
    {
        public const string SeenPrefix = "guide_seen:";
        public const string People = "people", PeopleGear = "people_gear", PeopleTrips = "people_trips";
        /// <summary>С этого места ведём счёт: что стояло раньше (старая игра), само уже не рассказываем.</summary>
        public const string StatBegun = "guide_begun";

        private const int Order = 63; // над обучением (45) и кнопкой паузы (60)
        private const float Width = 1240f;
        private const float Inner = Width - 130f;
        private const float CheckEvery = 0.4f;

        private readonly List<BuildingData> queue = new List<BuildingData>();
        private CampController camp;
        private NightAttackController attacks;
        private ExpeditionController expeditions;
        private GameSession session;
        private InputAction cancelAction;
        private Canvas canvas;
        private float nextCheck;

        public bool IsOpen => canvas != null;
        /// <summary>О какой постройке сейчас рассказ (null — закрыто).</summary>
        public BuildingData Current { get; private set; }
        /// <summary>Построили, но рассказ ещё ждёт, пока закроют другие окна.</summary>
        public bool Waiting => queue.Count > 0;

        void IEscapeWindow.Escape() => Close();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Begin()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (FindAnyObjectByType<CampController>() != null)
            {
                new GameObject("BuildingGuide").AddComponent<BuildingGuideWindow>();
            }
        }

        private void Awake()
        {
            cancelAction = new InputAction("CloseGuide", InputActionType.Button, "<Gamepad>/buttonEast");
            cancelAction.AddBinding("<Keyboard>/enter");
        }

        private void OnEnable() => cancelAction.Enable();

        private void OnDisable() => cancelAction.Disable();

        private void OnDestroy() => cancelAction.Dispose();

        private void Start()
        {
            session = GameSession.Instance;
            camp = FindAnyObjectByType<CampController>();
            attacks = camp.GetComponent<NightAttackController>();
            expeditions = camp.GetComponent<ExpeditionController>();
            if (session.GetStat(StatBegun) == 0)
            {
                foreach (BuildingLot lot in camp.Lots)
                {
                    if (lot != null && !lot.IsEmpty && lot.Level > 0)
                    {
                        MarkSeen(lot.Building);
                    }
                }
                session.AddStat(StatBegun, 1);
            }
        }

        private void Update()
        {
            if (IsOpen)
            {
                if (cancelAction.WasPressedThisFrame())
                {
                    Close();
                }
                return;
            }
            if (Time.unscaledTime < nextCheck)
            {
                return;
            }
            nextCheck = Time.unscaledTime + CheckEvery;
            queue.Clear();
            foreach (BuildingLot lot in camp.Lots)
            {
                if (lot != null && !lot.IsEmpty && lot.Level > 0 && !queue.Contains(lot.Building) &&
                    session.GetStat(SeenPrefix + lot.Building.id) == 0 && Has(lot.Building))
                {
                    queue.Add(lot.Building);
                }
            }
            if (queue.Count > 0 && Quiet())
            {
                Open(queue[0], true);
            }
        }

        /// <summary>Ничего важного на экране: ни боя, ни чужого окна (панель участка не в счёт — она рядом с постройкой).</summary>
        private bool Quiet()
        {
            // Отчёт о бое всплывает на полсекунды позже: рассказ не должен занять его место
            if (Time.timeScale <= 0f || attacks != null && (attacks.IsBattle || attacks.Phase == NightPhase.Prep ||
                attacks.HasReport && attacks.Report.live))
            {
                return false;
            }
            foreach (MonoBehaviour behaviour in FindObjectsByType<MonoBehaviour>())
            {
                if (behaviour is IEscapeWindow window && !(behaviour is LotInfoPanel) && window.IsOpen)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>Есть ли что рассказать.</summary>
        public static bool Has(BuildingData data) => data != null && Loc.Russian.ContainsKey(WhyKey(data));

        private static string WhyKey(BuildingData data) => "guide." + data.id + ".why";

        private void MarkSeen(BuildingData data)
        {
            if (session.GetStat(SeenPrefix + data.id) == 0)
            {
                session.AddStat(SeenPrefix + data.id, 1);
            }
        }

        /// <summary>Рассказать о постройке. justBuilt — её только что достроили.</summary>
        public void Open(BuildingData data, bool justBuilt = false)
        {
            if (!Has(data) || camp == null)
            {
                return;
            }
            Close();
            Current = data;
            queue.Remove(data);
            if (camp.CountBuildings(data) > 0)
            {
                MarkSeen(data);
            }
            // Старая игра: частоколы разобраны, забор теперь один на всех — рассказать и показать, что вернулось
            bool returned = data.id == CampController.FenceId && camp.PalisadeRefund.Count > 0;
            Build(data, data.id, Loc.Get(data.nameKey), justBuilt && data.id != CampController.FenceId,
                returned ? Loc.Format("ui.fence.refund", UiFormat.Cost(camp.PalisadeRefund, null)) : null);
            if (returned)
            {
                camp.PalisadeRefund.Clear();
            }
        }

        /// <summary>Рассказать о теме без постройки: <see cref="People"/> и другие.</summary>
        public void OpenTopic(string topic)
        {
            Close();
            Build(null, topic, Loc.Get("guide." + topic + ".title"), false);
        }

        public void Close()
        {
            if (canvas != null)
            {
                canvas.gameObject.SetActive(false);
                Destroy(canvas.gameObject);
                canvas = null;
            }
            Current = null;
        }

        // ---------- Вид ----------

        private void Build(BuildingData data, string id, string title, bool justBuilt, string news = null)
        {
            canvas = MenuUi.CreateCanvas(transform, "BuildingGuideWindow", Order);
            MenuUi.Dim(canvas.transform, 0.7f);
            GameObject panel = MenuUi.Panel(canvas.transform, "Panel", new Vector2(Width, 100f));
            panel.GetComponent<UiWindowFit>().Wide = true;
            Transform root = panel.transform;

            float y = 82f; // отступ от верха окна: под табличкой с названием
            if (justBuilt)
            {
                y = Line(root, "Built", Loc.Get("ui.guide.built"), 28, y, new Color(0.62f, 0.88f, 0.54f), TextAnchor.UpperCenter) + 6f;
            }
            if (news != null)
            {
                y = Line(root, "News", news, 28, y, new Color(0.62f, 0.88f, 0.54f)) + 14f;
            }
            y = Section(root, "ui.guide.why", y);
            y = Line(root, "Why", Loc.Get("guide." + id + ".why"), 29, y) + 18f;
            y = Section(root, "ui.guide.do", y);
            string[] steps = Loc.Get("guide." + id + ".do").Split('\n');
            for (int i = 0; i < steps.Length; i++)
            {
                y = Step(root, i + 1, steps[i], y) + 8f;
            }
            y += 10f;

            if (data != null)
            {
                string opens = Opens(data);
                if (opens.Length > 0)
                {
                    y = Line(root, "Opens", "<color=#f9c75c>" + Loc.Get("ui.guide.opens") + "</color> " + opens, 27, y) + 18f;
                }
                y = Needs(root, data, y);
            }

            const float buttonHeight = 82f;
            float height = y + 8f + buttonHeight + 34f;
            ((RectTransform)root).sizeDelta = new Vector2(Width, height);
            Button close = MenuUi.Button(root, "Close", Loc.Get("ui.tutorial.read"), Vector2.zero, new Vector2(420f, buttonHeight), Close, MenuUi.AccentColor, 38);
            Top((RectTransform)close.transform, 0f, y + 8f, new Vector2(420f, buttonHeight));
            MenuUi.Title(root, title, 760f);
        }

        private static float Section(Transform root, string key, float y)
        {
            Text text = MenuUi.Heading(root, key, Loc.Get(key), 32, TextAnchor.UpperLeft, Vector2.zero, new Vector2(Inner, 42f), MenuUi.TitleColor);
            Top(text.rectTransform, 0f, y, new Vector2(Inner, 42f));
            return y + 44f;
        }

        private static float Line(Transform root, string name, string value, int size, float y, Color? color = null, TextAnchor anchor = TextAnchor.UpperLeft)
        {
            Text text = MenuUi.Label(root, name, value, size, anchor, Vector2.zero, new Vector2(Inner, 40f), color);
            text.supportRichText = true;
            return y + Settle(text, 0f, y, Inner);
        }

        private static float Step(Transform root, int number, string value, float y)
        {
            const float badge = 42f, indent = badge + 18f;
            var go = new GameObject("Number" + number, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(root, false);
            var image = go.GetComponent<Image>();
            image.color = new Color(0.72f, 0.56f, 0.16f);
            image.raycastTarget = false;
            UiSkin.Set(image, UiPlate.Kind.Row, 5f, false);
            Top((RectTransform)go.transform, -Inner * 0.5f + badge * 0.5f, y, new Vector2(badge, badge));
            MenuUi.Heading(go.transform, "Text", number.ToString(), 28, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(badge, badge));
            Text text = MenuUi.Label(root, "Step" + number, value, 28, TextAnchor.UpperLeft, Vector2.zero, new Vector2(Inner - indent, 40f));
            float height = Settle(text, indent * 0.5f, y + 3f, Inner - indent);
            return y + Mathf.Max(badge, height + 3f);
        }

        /// <summary>Поставить текст от верха окна и вернуть его высоту.</summary>
        private static float Settle(Text text, float x, float y, float width)
        {
            Top(text.rectTransform, x, y, new Vector2(width, 40f));
            float height = Mathf.Ceil(text.preferredHeight);
            text.rectTransform.sizeDelta = new Vector2(width, height);
            return height;
        }

        private static void Top(RectTransform rect, float x, float y, Vector2 size)
        {
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = size;
        }

        /// <summary>Что строится дальше благодаря этой постройке: «Мастерская (с уровня 2), Лазарет (с уровня 2)».</summary>
        private string Opens(BuildingData data)
        {
            var names = new List<string>();
            foreach (BuildingData other in camp.Buildings.Buildings)
            {
                BuildingRequirement need = other != null ? other.requirements.Find(r => r != null && r.building == data) : null;
                if (need != null)
                {
                    names.Add(need.level > 1 ? Loc.Format("ui.guide.opens_level", Loc.Get(other.nameKey), need.level) : Loc.Get(other.nameKey));
                }
            }
            return string.Join(", ", names);
        }

        /// <summary>Что нужно на постройку (или на следующий уровень), сколько уже есть и где искать остальное.</summary>
        private float Needs(Transform root, BuildingData data, float y)
        {
            int level = 0;
            foreach (BuildingLot lot in camp.Lots)
            {
                if (lot != null && !lot.IsEmpty && lot.Building == data)
                {
                    level = Mathf.Max(level, lot.IsConstructing && lot.Level == 0 ? 1 : lot.Level);
                }
            }
            BuildingLevel next = data.GetLevel(level + 1);
            if (next == null || next.cost == null || next.cost.Count == 0)
            {
                return y;
            }
            Text title = MenuUi.Heading(root, "NeedsTitle", level == 0 ? Loc.Get("ui.guide.need") : Loc.Format("ui.guide.need_level", level + 1), 32,
                TextAnchor.UpperLeft, Vector2.zero, new Vector2(Inner, 42f), MenuUi.TitleColor);
            Top(title.rectTransform, 0f, y, new Vector2(Inner, 42f));
            y += 46f;
            foreach (ItemStack stack in next.cost)
            {
                if (stack == null || stack.IsEmpty)
                {
                    continue;
                }
                var row = new GameObject("Need_" + stack.item.id, typeof(RectTransform), typeof(Image));
                row.transform.SetParent(root, false);
                var plate = row.GetComponent<Image>();
                plate.color = new Color(0.2f, 0.19f, 0.17f, 1f);
                plate.raycastTarget = false;
                UiSkin.Set(plate, UiPlate.Kind.Row, 4f, false);
                Top((RectTransform)row.transform, 0f, y, new Vector2(Inner, 52f));
                var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                icon.transform.SetParent(row.transform, false);
                MenuUi.Rect(icon, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(42f, 42f));
                icon.GetComponent<Image>().raycastTarget = false;
                ItemIcon.Set(icon.GetComponent<Image>(), stack.item);
                int have = session.CountForCamp(stack.item);
                bool enough = have >= stack.count;
                Text count = MenuUi.Label(row.transform, "Count", Loc.Format("ui.guide.have", Loc.Get(stack.item.nameKey), have, stack.count), 26,
                    TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, enough ? new Color(0.62f, 0.88f, 0.54f) : new Color(1f, 0.62f, 0.55f));
                MenuUi.Rect(count.gameObject, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(68f, 0f), new Vector2(370f, 48f));
                Text where = MenuUi.Label(row.transform, "Where", enough ? Loc.Get("ui.guide.enough") : Where(stack.item), 24,
                    TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, enough ? MenuUi.DimTextColor : MenuUi.TextColor);
                MenuUi.Rect(where.gameObject, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(Inner - 460f, 48f));
                where.resizeTextForBestFit = true;
                where.resizeTextMinSize = 15;
                where.resizeTextMaxSize = 24;
                y += 58f;
            }
            return y + 6f;
        }

        /// <summary>Где взять: локации рейда и своя постройка, которая это даёт или делает.</summary>
        private string Where(ItemData item)
        {
            string places = UiFormat.Places(item, session, expeditions != null ? expeditions.Settings : null);
            BuildingData own = null;
            foreach (BuildingData data in camp.Buildings.Buildings)
            {
                if (data != null && own == null && (data.levels.Exists(l => l != null && l.producedItem == item) ||
                                                    data.recipes.Exists(r => r != null && r.output == item)))
                {
                    own = data;
                }
            }
            string text = places.Length > 0 ? Loc.Format("ui.guide.where", places) : string.Empty;
            if (own != null)
            {
                string made = Loc.Format("ui.guide.where_own", Loc.Get(own.nameKey));
                text = text.Length > 0 ? text + " · " + made : made;
            }
            return text.Length > 0 ? text : Loc.Get("ui.guide.where_raid");
        }
    }

    /// <summary>Круглая «?» в углу кнопки или панели: рассказать про постройку.</summary>
    public class GuideMark : MonoBehaviour
    {
        private BuildingData data;
        private Vector2 anchorMin, anchorMax, offsetMin, offsetMax; // как подпись стояла без знака

        /// <summary>
        /// Поставить, сменить или (data = null) спрятать знак. Ставится на rect один раз, дальше меняется постройка.
        /// label — подпись кнопки: пока знак виден, она отступает от него, чтобы буквы не прятались под «?».
        /// </summary>
        public static void On(RectTransform rect, BuildingData data, Vector2 corner, float size = 48f, Text label = null)
        {
            Transform old = rect.Find("GuideMark");
            GuideMark mark = old != null ? old.GetComponent<GuideMark>() : null;
            bool has = BuildingGuideWindow.Has(data);
            if (mark == null)
            {
                if (!has)
                {
                    return;
                }
                Button button = MenuUi.Button(rect, "GuideMark", "?", Vector2.zero, new Vector2(size, size), null, new Color(0.72f, 0.5f, 0.12f), Mathf.RoundToInt(size * 0.7f));
                button.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                MenuUi.Rect(button.gameObject, Vector2.one, Vector2.one, corner, new Vector2(size, size));
                mark = button.gameObject.AddComponent<GuideMark>();
                button.onClick.AddListener(mark.Tell);
                if (label != null)
                {
                    RectTransform text = label.rectTransform;
                    (mark.anchorMin, mark.anchorMax, mark.offsetMin, mark.offsetMax) = (text.anchorMin, text.anchorMax, text.offsetMin, text.offsetMax);
                }
            }
            if (label != null)
            {
                RectTransform text = label.rectTransform;
                text.anchorMin = has ? Vector2.zero : mark.anchorMin;
                text.anchorMax = has ? Vector2.one : mark.anchorMax;
                text.offsetMin = has ? new Vector2(14f, 4f) : mark.offsetMin;
                text.offsetMax = has ? new Vector2(corner.x - size - 2f, -4f) : mark.offsetMax;
            }
            mark.data = data;
            mark.gameObject.SetActive(has);
        }

        /// <summary>«?» в углу окна: рассказать о теме (<see cref="BuildingGuideWindow.OpenTopic"/>).</summary>
        public static void OnTopic(GameObject window, string topic, Vector2 corner, float size = 56f)
        {
            if (window == null || window.transform.Find("GuideMark") != null)
            {
                return;
            }
            Button button = MenuUi.Button(window.transform, "GuideMark", "?", Vector2.zero, new Vector2(size, size),
                () => FindAnyObjectByType<BuildingGuideWindow>()?.OpenTopic(topic), new Color(0.72f, 0.5f, 0.12f), Mathf.RoundToInt(size * 0.7f));
            button.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            MenuUi.Rect(button.gameObject, Vector2.one, Vector2.one, corner, new Vector2(size, size));
        }

        private void Tell() => FindAnyObjectByType<BuildingGuideWindow>()?.Open(data);
    }
}
