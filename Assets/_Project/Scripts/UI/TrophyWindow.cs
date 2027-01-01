using System.Collections.Generic;
using System.Text;
using SurvivalLife.Camp;
using SurvivalLife.Core;
using SurvivalLife.Localization;
using SurvivalLife.Raid;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Окно «Трофеи и рекорды»: открывается в доме деда кнопкой рядом с «Выйти на улицу» или касанием стены трофеев.
    /// Две вкладки: трофеи крупно, с историей и счётом побед, и рекорды прохождения. Ставит его <see cref="TrophyRoom"/>.
    /// </summary>
    public class TrophyWindow : MonoBehaviour, IEscapeWindow
    {
        private const int Order = 45; // над окнами базы и подсказками, под затемнением и паузой
        private static Color CellColor => new Color(0.21f, 0.20f, 0.175f, 1f);
        private static Color ChosenColor => new Color(0.36f, 0.42f, 0.36f, 1f);
        private static Color SilhouetteColor => new Color(0.03f, 0.03f, 0.03f, 0.75f);
        private static Color NewColor => new Color(0.80f, 0.36f, 0.12f, 1f);

        private readonly List<Image> cells = new List<Image>();
        private readonly StringBuilder builder = new StringBuilder();
        private TrophyRoom room;
        private InputAction cancelAction;
        private Button openButton;
        private GameObject openMark;
        private Canvas canvas;
        private Transform panel;
        private GameObject page;
        private Transform detail;
        private Button trophiesTab;
        private Button recordsTab;

        public bool IsOpen => canvas != null;

        void IEscapeWindow.Escape() => Close();

        private void Awake()
        {
            room = GetComponent<TrophyRoom>();
            cancelAction = new InputAction("CloseTrophies", InputActionType.Button, "<Gamepad>/buttonEast");
        }

        private void OnEnable()
        {
            cancelAction.Enable();
            room.HouseEntered += OnHouseEntered;
            room.Touched += Open;
            room.RecordTouched += OpenRecord;
        }

        private void OnDisable()
        {
            cancelAction.Disable();
            room.HouseEntered -= OnHouseEntered;
            room.Touched -= Open;
            room.RecordTouched -= OpenRecord;
        }

        private void OnDestroy() => cancelAction.Dispose();

        private void Update()
        {
            if (IsOpen && cancelAction.WasPressedThisFrame())
            {
                Close();
            }
        }

        // ---------- Кнопка в доме ----------

        /// <summary>Вошёл в Дом — кнопка появляется вместе с «Выйти на улицу»; вышел (или началась орда) — окно закрывается.</summary>
        private void OnHouseEntered(bool inside)
        {
            if (openButton == null && inside && room.ExitButton != null)
            {
                Transform exit = room.ExitButton.transform; // ребёнок: вместе с ней уходит из-под стика телефона
                openButton = MenuUi.Button(exit, "TrophiesButton", Loc.Get("ui.trophies.title"), Vector2.zero, new Vector2(380f, 80f), Open,
                    new Color(0.24f, 0.40f, 0.36f, 1f), 34);
                var rect = (RectTransform)openButton.transform;
                rect.anchorMin = rect.anchorMax = Vector2.one; // рядом с «Расставить мебель»: ниже уже «В рейд»
                rect.pivot = Vector2.zero;
                rect.anchoredPosition = new Vector2(18f, 14f);
                openMark = Mark(rect, new Vector2(-8f, 6f), "!", 52f);
            }
            if (openButton != null)
            {
                openButton.gameObject.SetActive(inside);
                openMark.SetActive(room.Set.NewOnes.Count > 0);
            }
            if (!inside)
            {
                Close();
            }
        }

        /// <summary>Рыжая метка в правом верхнем углу.</summary>
        private static GameObject Mark(RectTransform parent, Vector2 offset, string text, float width)
        {
            var go = new GameObject("NewMark", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            MenuUi.Rect(go, Vector2.one, new Vector2(1f, 1f), offset, new Vector2(width, 44f));
            var image = go.GetComponent<Image>();
            image.color = NewColor;
            image.raycastTarget = false;
            UiSkin.Set(image, UiPlate.Kind.Button, 7f, false);
            MenuUi.Heading(go.transform, "Text", text, 26, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(width, 44f));
            return go;
        }

        // ---------- Окно ----------

        public void Open()
        {
            if (IsOpen || !room.HeroInHouse)
            {
                return;
            }
            canvas = MenuUi.CreateCanvas(transform, "TrophyWindow", Order);
            MenuUi.Dim(canvas.transform, 0.7f);
            panel = MenuUi.Panel(canvas.transform, "Panel", new Vector2(1760f, 980f)).transform;
            MenuUi.Title(panel, Loc.Get("ui.trophies.title"), 760f);
            trophiesTab = MenuUi.Button(panel, "TrophiesTab", Loc.Get("ui.trophies.tab"), new Vector2(-670f, -414f), new Vector2(360f, 96f), ShowTrophies);
            recordsTab = MenuUi.Button(panel, "RecordsTab", Loc.Get("ui.trophies.records"), new Vector2(-292f, -414f), new Vector2(360f, 96f), ShowRecords);
            MenuUi.Button(panel, "Close", Loc.Get("ui.trophies.close"), new Vector2(670f, -414f), new Vector2(360f, 96f), Close, MenuUi.AccentColor);
            ShowTrophies();
        }

        /// <summary>Журнал Элиаса и семь бирок на камине открывают свою запись.</summary>
        private void OpenRecord(string questId)
        {
            var paper = FindAnyObjectByType<QuestRecordWindow>();
            if (!IsOpen && paper != null && !paper.IsOpen)
            {
                paper.OpenRecord(questId);
            }
        }

        public void Close()
        {
            if (!IsOpen)
            {
                return;
            }
            Destroy(canvas.gameObject);
            canvas = null;
            page = null;
            detail = null;
            cells.Clear();
            if (openMark != null)
            {
                openMark.SetActive(room.Set.NewOnes.Count > 0);
            }
        }

        private void Turn(string name, bool trophies)
        {
            if (page != null)
            {
                Destroy(page);
            }
            detail = null;
            cells.Clear();
            page = Box(panel, name, Vector2.zero, new Vector2(1760f, 980f)).gameObject;
            trophiesTab.image.color = trophies ? ChosenColor : MenuUi.ButtonColor;
            recordsTab.image.color = trophies ? MenuUi.ButtonColor : ChosenColor;
        }

        private static RectTransform Box(Transform parent, string name, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return MenuUi.Rect(go, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, size);
        }

        private static Image Plate(Transform parent, string name, Vector2 position, Vector2 size, Color color)
        {
            var image = Box(parent, name, position, size).gameObject.AddComponent<Image>();
            image.color = color;
            UiSkin.Set(image, UiPlate.Kind.Button, 8f, false);
            return image;
        }

        // ---------- Трофеи ----------

        public void ShowTrophies()
        {
            Turn("Trophies", true);
            List<Trophy> list = room.Set.trophies;
            int first = 0;
            for (int i = 0; i < list.Count; i++)
            {
                Cell(list[i], i);
                if (TrophySet.IsNew(list[i].locationId) && !TrophySet.IsNew(list[first].locationId) ||
                    TrophySet.IsWon(list[i].locationId) && !TrophySet.IsWon(list[first].locationId))
                {
                    first = i; // сразу показать новый трофей, а нет новых — первый добытый
                }
            }
            // Сетка 4×2 занята трофеями, счёт — внизу, между вкладками и «Закрыть»
            MenuUi.Heading(page.transform, "Count", room.Set.WonCount + " / " + list.Count, 60, TextAnchor.MiddleRight, new Vector2(20f, -414f), new Vector2(220f, 90f), MenuUi.TitleColor);
            MenuUi.Label(page.transform, "CountLabel", Loc.Get("ui.trophies.count"), 30, TextAnchor.MiddleLeft, new Vector2(310f, -414f), new Vector2(320f, 60f), MenuUi.DimTextColor);
            Choose(first);
        }

        // До восьми трофеев — четыре в ряд, больше — пять: место под список одно и то же
        private int Columns => Mathf.Max(4, (room.Set.trophies.Count + 1) / 2); // рядов всегда два: под третий места нет
        private float CellWidth => (1104f - 14f * Columns) / Columns;

        private Vector2 CellPosition(int index) =>
            new Vector2(-846f + CellWidth * 0.5f + index % Columns * (CellWidth + 14f), 213f - index / Columns * 374f);

        private void Cell(Trophy trophy, int index)
        {
            bool won = TrophySet.IsWon(trophy.locationId);
            Image plate = Plate(page.transform, "Trophy_" + trophy.locationId, CellPosition(index), new Vector2(CellWidth, 360f), CellColor);
            var button = plate.gameObject.AddComponent<Button>();
            button.onClick.AddListener(() => Choose(index));
            Picture(plate.transform, trophy, won, new Vector2(0f, 34f), CellWidth - 24f);
            Text name = MenuUi.Label(plate.transform, "Name", won ? Loc.Get(trophy.nameKey) : BossName(trophy), 28, TextAnchor.MiddleCenter,
                new Vector2(0f, -126f), new Vector2(CellWidth - 18f, 84f), won ? MenuUi.TextColor : MenuUi.DimTextColor);
            name.resizeTextForBestFit = true;
            name.resizeTextMinSize = 20;
            name.resizeTextMaxSize = name.fontSize;
            name.verticalOverflow = VerticalWrapMode.Truncate;
            if (TrophySet.IsNew(trophy.locationId))
            {
                Mark(plate.rectTransform, new Vector2(4f, 6f), Loc.Get("ui.trophies.new"), 128f);
            }
            cells.Add(plate);
        }

        private static void Picture(Transform parent, Trophy trophy, bool won, Vector2 position, float size)
        {
            var image = Box(parent, "Picture", position, new Vector2(size, size)).gameObject.AddComponent<RawImage>();
            image.texture = trophy.picture;
            image.color = won ? Color.white : SilhouetteColor;
            image.raycastTarget = false;
        }

        public void Choose(int index)
        {
            Trophy trophy = room.Set.trophies[index];
            for (int i = 0; i < cells.Count; i++)
            {
                cells[i].color = i == index ? ChosenColor : CellColor;
            }
            if (detail != null)
            {
                Destroy(detail.gameObject);
            }
            bool won = TrophySet.IsWon(trophy.locationId);
            detail = Plate(page.transform, "Detail", new Vector2(561f, 26f), new Vector2(590f, 734f), CellColor).transform;
            Picture(detail, trophy, won, new Vector2(0f, 176f), 350f);
            Text title = MenuUi.Heading(detail, "Name", won ? Loc.Get(trophy.nameKey) : Loc.Get("ui.trophies.missing"), 44, TextAnchor.MiddleCenter,
                new Vector2(0f, -38f), new Vector2(550f, 60f), MenuUi.TitleColor);
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 28;
            title.resizeTextMaxSize = title.fontSize;
            MenuUi.Label(detail, "Boss", BossLine(trophy), 28, TextAnchor.MiddleCenter, new Vector2(0f, -88f), new Vector2(550f, 40f), MenuUi.DimTextColor);
            MenuUi.Label(detail, "Story", won ? Loc.Get(trophy.storyKey) : Loc.Get("ui.trophies.how"), 30, TextAnchor.UpperCenter,
                new Vector2(0f, -178f), new Vector2(530f, 124f));
            if (won)
            {
                MenuUi.Label(detail, "Score", Score(trophy.locationId), 28, TextAnchor.LowerCenter, new Vector2(0f, -294f), new Vector2(550f, 100f), MenuUi.TitleColor);
                TrophySet.MarkSeen(trophy.locationId);
                Transform mark = cells[index].transform.Find("NewMark");
                if (mark != null)
                {
                    Destroy(mark.gameObject);
                }
            }
        }

        private static LocationData Location(Trophy trophy) =>
            GameSession.Instance.Locations != null ? GameSession.Instance.Locations.GetById(trophy.locationId) : null;

        /// <summary>Лагерь рейдеров, пока его не нашли, не выдаём и здесь.</summary>
        private static bool IsSecret(LocationData location) => location == null || GameSession.Instance.IsLocationHidden(location);

        private static string BossName(Trophy trophy) =>
            TrophySet.IsWon(trophy.locationId) || !IsSecret(Location(trophy)) ? Loc.Get(Location(trophy).bossNameKey) : "???";

        private static string BossLine(Trophy trophy)
        {
            LocationData location = Location(trophy);
            return IsSecret(location) && !TrophySet.IsWon(trophy.locationId) ? "???" : Loc.Get(location.bossNameKey) + " · " + Loc.Get(location.nameKey);
        }

        private string Score(string locationId)
        {
            GameSession session = GameSession.Instance;
            builder.Clear();
            // В старых играх босс мог быть побеждён раньше, чем победы стали считать
            builder.Append(Loc.Format("ui.trophies.wins", Mathf.Max(1, session.BossWinsAt(locationId, 1))));
            bool levels = session.Locations == null || !(session.Locations.GetById(locationId) is { oneDanger: true });
            for (int level = 2; levels && level <= session.DangerSettings.Max; level++)
            {
                int wins = session.BossWinsAt(locationId, level);
                if (wins > 0)
                {
                    builder.Append(" · ").Append(RaidDangerText.Number(level)).Append(": ").Append(wins);
                }
            }
            int seconds = session.GetStat(GameSession.BestBossSecondsPrefix + locationId);
            if (seconds > 0)
            {
                builder.Append('\n').Append(Loc.Format("ui.trophies.fastest", Clock(seconds)));
            }
            return builder.ToString();
        }

        private static string Clock(int seconds) => seconds / 60 + ":" + (seconds % 60).ToString("00");

        // ---------- Рекорды ----------

        public void ShowRecords()
        {
            Turn("Records", false);
            GameSession s = GameSession.Instance;
            Transform best = Column("ui.records.best", -431f);
            Row(best, 0, "ui.records.raid_kills", Number(s.GetStat(GameSession.BestRaidKills)));
            Row(best, 1, "ui.records.night_kills", Number(s.GetStat(GameSession.BestNightKills)));
            Row(best, 2, "ui.records.raid_row", Number(s.BestRaidsInRow));
            Row(best, 3, "ui.records.clean_raids", Number(s.GetStat(GameSession.StatCleanRaids)));
            int time = s.FastestBoss(out LocationData fastest);
            Row(best, 4, "ui.records.boss_time", time > 0 ? Clock(time) : Number(0), fastest != null ? Loc.Get(fastest.bossNameKey) : null);
            int danger = s.HighestDangerWon(out LocationData hardest);
            Row(best, 5, "ui.records.danger", danger > 0 ? RaidDangerText.Number(danger) : Number(0), hardest != null ? Loc.Get(hardest.nameKey) : null);

            Transform total = Column("ui.records.total", 431f);
            Row(total, 0, "ui.records.kills", Number(s.GetStat(RaidStats.Kills)));
            Row(total, 1, "ui.records.head", Number(s.GetStat(RaidStats.HeadKills)));
            Row(total, 2, "ui.records.melee", Number(s.GetStat(RaidStats.BatKills)));
            Row(total, 3, "ui.records.raiders", Number(s.GetStat(RaidStats.RaiderKills)));
            Row(total, 4, "ui.records.bosses", Number(Mathf.Max(s.GetStat(RaidStats.BossKills), room.Set.WonCount)));
            int raids = s.GetStat(GameSession.StatRaids);
            Row(total, 5, "ui.records.raids", raids > 0 ? s.GetStat(GameSession.StatRaidsSurvived) + " / " + raids : Number(0));
            Row(total, 6, "ui.records.nights", Number(s.GetStat(GameSession.StatAttacksRepelled)));
            Row(total, 7, "ui.records.rescued", Number(s.GetStat(GameSession.StatRescued)));
            Row(total, 8, "ui.records.crates", Number(s.GetStat(RaidStats.Crates)));
        }

        private static string Number(int value) => value > 0 ? value.ToString() : "—";

        private Transform Column(string titleKey, float x)
        {
            Transform column = Plate(page.transform, titleKey, new Vector2(x, 26f), new Vector2(848f, 734f), CellColor).transform;
            MenuUi.Heading(column, "Title", Loc.Get(titleKey), 38, TextAnchor.MiddleCenter, new Vector2(0f, 322f), new Vector2(800f, 60f), MenuUi.TitleColor);
            return column;
        }

        /// <summary>Строка: что — слева, сколько — справа; note — мелко под названием (где или кто).</summary>
        private static void Row(Transform column, int index, string key, string value, string note = null)
        {
            var row = Box(column, key, new Vector2(0f, 252f - index * 72f), new Vector2(790f, 68f));
            var line = Box(row, "Line", new Vector2(0f, -35f), new Vector2(790f, 2f)).gameObject.AddComponent<Image>();
            line.color = new Color(1f, 0.95f, 0.8f, 0.12f);
            line.raycastTarget = false;
            string label = Loc.Get(key) + (note != null ? "\n<size=22><color=#C2B89E>" + note + "</color></size>" : string.Empty);
            MenuUi.Label(row, "Label", label, 30, TextAnchor.MiddleLeft, new Vector2(-105f, 0f), new Vector2(580f, 68f));
            MenuUi.Heading(row, "Value", value, 40, TextAnchor.MiddleRight, new Vector2(285f, 0f), new Vector2(220f, 68f), MenuUi.TitleColor);
        }
    }
}
