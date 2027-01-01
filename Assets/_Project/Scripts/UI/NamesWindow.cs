using SurvivalLife.Audio;
using SurvivalLife.Localization;
using SurvivalLife.Quests;
using SurvivalLife.Raid;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// «Шесть строк» («Семь имён», <see cref="SevenNames"/>): слева приметы из папки приёма, справа выкопанные вещи. Нажал вещь, потом строку —
    /// легла; нажал заполненную строку — вещь вернулась. Менять можно сколько угодно, расклад сохраняется. Сколько верно, видно, когда заполнены
    /// все шесть. Седьмая строка пустая: его вещи в поле не было. Ставит и открывает его журнал заданий (<see cref="QuestWindow"/>).
    /// </summary>
    public class NamesWindow : MonoBehaviour, IEscapeWindow
    {
        private const float Width = 1720f, Height = 1000f, RowStep = 104f, RowHeight = 96f, RowWidth = 1010f, SlotWidth = 372f, CardStep = 121f, CardHeight = 112f, CardWidth = 590f;
        private static Color RowColor => new Color(0.20f, 0.185f, 0.16f, 1f);
        private static Color EmptySlot => new Color(0.11f, 0.10f, 0.09f, 1f);
        private static Color FilledSlot => new Color(0.34f, 0.27f, 0.15f, 1f);
        private static Color KnownSlot => new Color(0.22f, 0.36f, 0.18f, 1f);
        private static Color PickedColor => new Color(0.62f, 0.42f, 0.12f, 1f);

        private NamesList list;
        private Canvas canvas;
        private Image[] slots, cards, slotIcons;
        private Text[] slotNames;
        private Text state;
        private InputAction closeAction;
        private int picked = -1, closedAt = -1;

        private static GameSession Session => GameSession.Instance;
        private static bool Solved => Session.GetStat(SevenNames.StatKnown) > 0;

        public bool IsOpen => canvas != null;

        /// <summary>Открыто или закрылось только что: журнал под ним на ту же кнопку «назад» не отвечает.</summary>
        public bool IsShown => IsOpen || closedAt == Time.frameCount;

        public void Open()
        {
            if (!IsOpen)
            {
                picked = -1;
                Build();
                Refresh();
            }
        }

        void IEscapeWindow.Escape()
        {
            if (picked >= 0)
            {
                picked = -1;
                Refresh();
            }
            else
            {
                Close();
            }
        }

        private void Awake()
        {
            closeAction = new InputAction("CloseNames", InputActionType.Button, "<Gamepad>/buttonEast");
            closeAction.Enable();
            list = NamesList.Load();
        }

        private void OnDestroy() => closeAction.Dispose();

        private void Update()
        {
            if (IsOpen && closeAction.WasPressedThisFrame())
            {
                ((IEscapeWindow)this).Escape();
            }
        }

        private void Close()
        {
            Destroy(canvas.gameObject);
            canvas = null;
            closedAt = Time.frameCount;
        }

        private void Build()
        {
            int count = list.people.Length;
            canvas = MenuUi.CreateCanvas(transform, "NamesCanvas", 58);
            MenuUi.Dim(canvas.transform, 0.75f);
            Transform panel = MenuUi.Panel(canvas.transform, "NamesPanel", new Vector2(Width, Height)).transform;
            MenuUi.Title(panel, Loc.Get("ui.names.title"));
            MenuUi.Label(panel, "Note", Loc.Get("ui.names.note"), 27, TextAnchor.MiddleCenter, new Vector2(0f, 404f), new Vector2(Width - 120f, 64f), MenuUi.DimTextColor);

            slots = new Image[count + 1];
            slotIcons = new Image[count + 1];
            slotNames = new Text[count + 1];
            cards = new Image[count];
            const float left = -Width * 0.5f + 40f + RowWidth * 0.5f, right = Width * 0.5f - 40f - CardWidth * 0.5f, top = 314f;
            for (int i = 0; i <= count; i++)
            {
                int row = i;
                Button plate = Plate(panel, "Row_" + i, new Vector2(left, top - i * RowStep), new Vector2(RowWidth, RowHeight), RowColor, () => ClickRow(row));
                float text = RowWidth - SlotWidth - 40f;
                Fit(MenuUi.Label(plate.transform, "Trait", Loc.Get(NamesList.Trait(i)), 29, TextAnchor.MiddleLeft, new Vector2(-RowWidth * 0.5f + 20f + text * 0.5f, 0f), new Vector2(text, RowHeight - 10f)));
                Image slot = Picture(plate.transform, "Slot", new Vector2(RowWidth * 0.5f - 8f - SlotWidth * 0.5f, 0f), new Vector2(SlotWidth, RowHeight - 16f));
                UiSkin.Set(slot, UiPlate.Kind.Row, 6f, false);
                slots[i] = slot;
                slotIcons[i] = Picture(slot.transform, "ItemIcon", new Vector2(-SlotWidth * 0.5f + 46f, 0f), new Vector2(72f, 72f));
                slotIcons[i].preserveAspect = true;
                slotNames[i] = Fit(MenuUi.Heading(slot.transform, "Who", string.Empty, 30, TextAnchor.MiddleLeft, new Vector2(42f, 0f), new Vector2(SlotWidth - 104f, 72f)));
            }
            for (int i = 0; i < count; i++)
            {
                int thing = list.shown[i];
                Button card = Plate(panel, "Thing_" + thing, new Vector2(right, top - 4f - i * CardStep), new Vector2(CardWidth, CardHeight), RowColor, () => ClickThing(thing));
                cards[thing] = card.GetComponent<Image>();
                Image icon = Picture(card.transform, "ItemIcon", new Vector2(-CardWidth * 0.5f + 60f, 0f), new Vector2(94f, 94f));
                icon.sprite = list.people[thing].icon;
                icon.preserveAspect = true;
                Fit(MenuUi.Label(card.transform, "Text", Loc.Get(NamesList.Thing(thing)), 28, TextAnchor.MiddleLeft, new Vector2(54f, 0f), new Vector2(CardWidth - 130f, CardHeight - 12f)));
            }
            state = Fit(MenuUi.Heading(panel, "State", string.Empty, 29, TextAnchor.MiddleLeft, new Vector2(left, -442f), new Vector2(RowWidth, 76f)));
            MenuUi.Button(panel, "Close", Loc.Get("ui.common.close"), new Vector2(right, -442f), new Vector2(440f, 78f), Close, null, 34);
        }

        private static Button Plate(Transform parent, string name, Vector2 at, Vector2 size, Color color, UnityEngine.Events.UnityAction click)
        {
            Button button = MenuUi.Button(parent, name, string.Empty, at, size, click, color);
            UiSkin.Set(button.GetComponent<Image>(), UiPlate.Kind.Row, 6f, false);
            return button;
        }

        private static Image Picture(Transform parent, string name, Vector2 at, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            MenuUi.Rect(go, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), at, size);
            var image = go.GetComponent<Image>();
            image.raycastTarget = false;
            return image;
        }

        /// <summary>Длинный перевод сам станет мельче, а не вылезет за плашку.</summary>
        private static Text Fit(Text text)
        {
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 16;
            text.resizeTextMaxSize = text.fontSize;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            return text;
        }

        private void ClickThing(int thing)
        {
            if (Solved)
            {
                return;
            }
            picked = picked == thing ? -1 : thing;
            Refresh();
        }

        private void ClickRow(int row)
        {
            if (Solved || row >= list.people.Length)
            {
                return; // седьмая строка ждёт: его вещи в поле не было
            }
            if (picked < 0)
            {
                if (Session.ThingInRow(row) >= 0)
                {
                    picked = Session.ThingInRow(row); // вещь снова в руке: можно переложить
                    Session.PutThing(row, -1);
                }
            }
            else
            {
                int from = RowOf(picked), was = Session.ThingInRow(row);
                if (from >= 0)
                {
                    Session.PutThing(from, from == row ? -1 : was); // вещи меняются местами
                }
                Session.PutThing(row, picked);
                picked = -1;
                if (Right() == list.people.Length)
                {
                    Session.AddStat(SevenNames.StatKnown, 1, false);
                    SoundPlayer.Play("quest_done");
                }
                else
                {
                    SoundPlayer.Play("ui_equip");
                }
            }
            Session.Save();
            Refresh();
        }

        private int RowOf(int thing)
        {
            for (int i = 0; i < list.people.Length; i++)
            {
                if (Session.ThingInRow(i) == thing)
                {
                    return i;
                }
            }
            return -1;
        }

        private int Filled()
        {
            int filled = 0;
            for (int i = 0; i < list.people.Length; i++)
            {
                filled += Session.ThingInRow(i) >= 0 ? 1 : 0;
            }
            return filled;
        }

        private int Right()
        {
            int right = 0;
            for (int i = 0; i < list.people.Length; i++)
            {
                right += Session.ThingInRow(i) == i ? 1 : 0;
            }
            return right;
        }

        private void Refresh()
        {
            int count = list.people.Length;
            for (int i = 0; i < count; i++)
            {
                int thing = Session.ThingInRow(i);
                slots[i].color = Solved ? KnownSlot : thing >= 0 ? FilledSlot : EmptySlot;
                slotIcons[i].enabled = thing >= 0;
                slotIcons[i].sprite = thing >= 0 ? list.people[thing].icon : null;
                slotNames[i].text = thing >= 0 ? Loc.Get(NamesList.Who(thing)) : string.Empty;
                cards[i].color = picked == i ? PickedColor : RowOf(i) >= 0 ? EmptySlot : RowColor;
            }
            slots[count].color = EmptySlot;
            slotIcons[count].enabled = false;
            slotNames[count].text = Loc.Get("ui.names.unknown");
            slotNames[count].color = MenuUi.DimTextColor;
            int filled = Filled();
            state.text = Solved ? Loc.Get("ui.names.solved")
                : picked >= 0 ? Loc.Get("ui.names.pick_row")
                : filled < count ? Loc.Format("ui.names.filled", filled, count)
                : Loc.Format("ui.names.right", Right(), count);
            state.color = Solved ? new Color(0.66f, 0.86f, 0.44f) : picked >= 0 || filled == count ? MenuUi.TitleColor : MenuUi.TextColor;
        }
    }
}
