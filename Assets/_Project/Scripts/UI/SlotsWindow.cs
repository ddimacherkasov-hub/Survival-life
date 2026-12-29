using System;
using System.Collections.Generic;
using System.Text;
using SurvivalLife.Camp;
using SurvivalLife.Localization;
using SurvivalLife.Player;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Окно «Прохождения» в главном меню: три карточки (<see cref="SaveSlots"/>). Занятая — подпись, на каком этапе игра,
    /// «Продолжить», «Назвать», «Удалить» (с вопросом). Пустая — «Новая игра»: спросить подпись и начать.
    /// </summary>
    public class SlotsWindow : MonoBehaviour
    {
        private const float CardWidth = 500f;
        private const float CardHeight = 690f;
        private const float CardStep = 518f;

        private readonly List<GameObject> cards = new List<GameObject>();
        private Func<int, SlotInfo> read;
        private SeasonSettings seasons;
        private Action<int> onContinue;
        private Action<int, string> onNewGame;
        private Action onClosed;
        private Transform panel;
        private GameObject dialog; // вопрос или подпись поверх карточек

        public static SlotsWindow Open(Transform canvas, Func<int, SlotInfo> read, SeasonSettings seasons, Action<int> onContinue,
            Action<int, string> onNewGame, Action onClosed)
        {
            var go = new GameObject("SlotsWindow", typeof(RectTransform));
            go.transform.SetParent(canvas, false);
            Stretch(go);
            var window = go.AddComponent<SlotsWindow>();
            window.read = read;
            window.seasons = seasons;
            window.onContinue = onContinue;
            window.onNewGame = onNewGame;
            window.onClosed = onClosed;
            window.Build();
            return window;
        }

        /// <summary>Название прохождения: подпись игрока или «Прохождение N».</summary>
        public static string TitleOf(SlotInfo info) => string.IsNullOrEmpty(info.Title) ? DefaultTitle(info.Slot) : info.Title;

        private static string DefaultTitle(int slot) => Loc.Format("ui.slots.default_title", slot + 1);

        /// <summary>Esc: закрыть вопрос, потом окно.</summary>
        public void Back()
        {
            if (dialog != null)
            {
                Destroy(dialog);
                dialog = null;
                return;
            }
            Destroy(gameObject);
            onClosed?.Invoke();
        }

        private void Build()
        {
            MenuUi.Dim(transform, 0.55f);
            panel = MenuUi.Panel(transform, "Panel", new Vector2(1610f, 920f)).transform;
            MenuUi.Title(panel, Loc.Get("ui.slots.title"));
            MenuUi.Button(panel, "Close", Loc.Get("ui.settings.close"), new Vector2(0f, -393f), new Vector2(420f, 88f), Back);
            Refresh();
        }

        private void Refresh()
        {
            foreach (GameObject card in cards)
            {
                Destroy(card);
            }
            cards.Clear();
            for (int slot = 0; slot < SaveSlots.Count; slot++)
            {
                cards.Add(BuildCard(slot, read(slot)));
            }
        }

        private GameObject BuildCard(int slot, SlotInfo info)
        {
            var card = new GameObject("Slot_" + (slot + 1), typeof(RectTransform), typeof(Image));
            card.transform.SetParent(panel, false);
            MenuUi.Rect(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2((slot - 1) * CardStep, 22f), new Vector2(CardWidth, CardHeight));
            var back = card.GetComponent<Image>();
            back.color = new Color(0.20f, 0.185f, 0.16f, 0.9f);
            back.raycastTarget = false;
            UiSkin.Set(back, UiPlate.Kind.Row, 5f, false);
            Transform root = card.transform;
            if (info == null && SaveSlots.IsDamaged(slot))
            {
                BuildDamaged(root, slot);
                return card;
            }
            if (info == null)
            {
                MenuUi.Heading(root, "Name", DefaultTitle(slot), 38, TextAnchor.MiddleCenter, new Vector2(0f, 298f),
                    new Vector2(CardWidth - 40f, 56f), MenuUi.DimTextColor);
                MenuUi.Label(root, "Empty", Loc.Get("ui.slots.empty"), 34, TextAnchor.MiddleCenter, new Vector2(0f, 60f),
                    new Vector2(CardWidth - 60f, 160f), MenuUi.DimTextColor);
                MenuUi.Button(root, "NewGame", Loc.Get("ui.menu.new_game"), new Vector2(0f, -200f), new Vector2(456f, 96f),
                    () => AskTitle(slot, null), MenuUi.AccentColor);
                return card;
            }

            Text title = MenuUi.Heading(root, "Name", TitleOf(info), 38, TextAnchor.MiddleCenter, new Vector2(0f, 298f),
                new Vector2(CardWidth - 40f, 56f), MenuUi.TitleColor);
            title.resizeTextForBestFit = true; // длинную подпись — мельче, но в одну строку
            title.verticalOverflow = VerticalWrapMode.Truncate;
            title.resizeTextMinSize = 22;
            title.resizeTextMaxSize = 38;
            MenuUi.Label(root, "Stage", Stage(info), 27, TextAnchor.UpperLeft, new Vector2(0f, 72f), new Vector2(CardWidth - 56f, 380f));
            MenuUi.Label(root, "Played", Loc.Format("ui.slots.played", info.Played.ToString("dd.MM.yyyy HH:mm")), 24,
                TextAnchor.MiddleLeft, new Vector2(0f, -132f), new Vector2(CardWidth - 56f, 34f), MenuUi.DimTextColor);
            MenuUi.Button(root, "Continue", Loc.Get("ui.menu.continue"), new Vector2(0f, -200f), new Vector2(456f, 96f),
                () => onContinue(slot), MenuUi.AccentColor);
            MenuUi.Button(root, "Rename", Loc.Get("ui.slots.rename"), new Vector2(-117f, -294f), new Vector2(222f, 74f),
                () => AskTitle(slot, info), null, 32);
            MenuUi.Button(root, "Delete", Loc.Get("ui.slots.delete"), new Vector2(117f, -294f), new Vector2(222f, 74f),
                () => AskDelete(slot, info), MenuUi.DangerColor, 32);
            return card;
        }

        /// <summary>Лагерь не читается, ни сам файл, ни копия: сказать об этом, а не показывать пустой слот.</summary>
        private void BuildDamaged(Transform root, int slot)
        {
            int level = HeroProgress.ReadLevel(slot);
            MenuUi.Heading(root, "Name", DefaultTitle(slot), 38, TextAnchor.MiddleCenter, new Vector2(0f, 298f),
                new Vector2(CardWidth - 40f, 56f), MenuUi.TitleColor);
            MenuUi.Label(root, "Damaged", Loc.Get("ui.slots.damaged"), 34, TextAnchor.MiddleCenter, new Vector2(0f, 190f),
                new Vector2(CardWidth - 60f, 100f), new Color(1f, 0.55f, 0.4f));
            MenuUi.Label(root, "DamagedNote", Loc.Format("ui.slots.damaged_note", level), 27, TextAnchor.UpperCenter, new Vector2(0f, 0f),
                new Vector2(CardWidth - 60f, 260f));
            MenuUi.Button(root, "NewGame", Loc.Get("ui.slots.restart"), new Vector2(0f, -200f), new Vector2(456f, 96f),
                () => dialog = MenuUi.Confirm(transform, Loc.Format("ui.slots.restart_confirm", level), Loc.Get("ui.slots.restart"),
                    Loc.Get("ui.settings.cancel"), () => AskTitle(slot, null), () => dialog = null), MenuUi.AccentColor);
            MenuUi.Button(root, "Delete", Loc.Get("ui.slots.delete"), new Vector2(0f, -294f), new Vector2(222f, 74f),
                () => dialog = MenuUi.Confirm(transform, Loc.Format("ui.slots.delete_confirm", DefaultTitle(slot)), Loc.Get("ui.slots.delete"),
                    Loc.Get("ui.settings.cancel"), () =>
                    {
                        dialog = null;
                        SaveSlots.Delete(slot);
                        Refresh();
                    }, () => dialog = null), MenuUi.DangerColor, 32);
        }

        /// <summary>На каком этапе прохождение: дата на базе, герой, лагерь, цель, боссы и локации.</summary>
        private string Stage(SlotInfo info)
        {
            var text = new StringBuilder();
            int days = Mathf.Max(1, seasons.daysPerSeason);
            SeasonData season = seasons.Get((Season)(info.DayIndex / days % 4));
            text.AppendLine(Loc.Format("ui.clock.season", Loc.Get(season.nameKey), info.DayIndex % days + 1, days, info.DayIndex / (days * 4) + 1));
            text.AppendLine(Loc.Format("ui.slots.hero", info.HeroLevel));
            text.AppendLine(Loc.Format("ui.slots.camp", info.Survivors, info.Raids));
            if (info.Settlement != null)
            {
                text.AppendLine(Loc.Format("ui.slots.settlement", info.Settlement));
            }
            if (info.Goal != null)
            {
                text.AppendLine(Loc.Format("ui.slots.goal", Loc.Get(info.Goal.titleKey)));
            }
            text.AppendLine(Loc.Format("ui.slots.boss", info.LastBoss != null ? Loc.Get(info.LastBoss.bossNameKey) : Loc.Get("ui.slots.nobody")));
            text.Append(Loc.Format("ui.slots.locations", info.Passed.Count, info.KnownLocations));
            if (info.Passed.Count > 0)
            {
                text.Append("\n<size=23><color=#C2B89E>")
                    .Append(string.Join(", ", info.Passed.ConvertAll(l => Loc.Get(l.nameKey)))).Append("</color></size>");
            }
            return text.ToString();
        }

        private void AskDelete(int slot, SlotInfo info)
        {
            dialog = MenuUi.Confirm(transform, Loc.Format("ui.slots.delete_confirm", TitleOf(info)), Loc.Get("ui.slots.delete"),
                Loc.Get("ui.settings.cancel"), () =>
                {
                    dialog = null;
                    SaveSlots.Delete(slot);
                    Refresh();
                }, () => dialog = null);
        }

        /// <summary>Подписать прохождение. <paramref name="info"/> null — это новая игра, после подписи она начнётся.</summary>
        private void AskTitle(int slot, SlotInfo info)
        {
            dialog = new GameObject("TitleDialog", typeof(RectTransform));
            dialog.transform.SetParent(transform, false);
            Stretch(dialog);
            MenuUi.Dim(dialog.transform, 0.7f);
            Transform box = MenuUi.Panel(dialog.transform, "Panel", new Vector2(1040f, 470f)).transform;
            MenuUi.Title(box, Loc.Get(info == null ? "ui.menu.new_game" : "ui.slots.rename"));
            MenuUi.Label(box, "Hint", Loc.Get("ui.slots.title_hint"), 32, TextAnchor.MiddleCenter, new Vector2(0f, 108f), new Vector2(920f, 60f));
            InputField field = MenuUi.Input(box, "Title", info != null ? info.Title : string.Empty, DefaultTitle(slot),
                SaveSlots.MaxTitleLength, new Vector2(0f, 14f), new Vector2(760f, 92f));
            field.onValidateInput = (text, index, c) => SaveSlots.IsTitleChar(c) ? c : '\0';
            MenuUi.Button(box, "Yes", Loc.Get(info == null ? "ui.slots.start" : "ui.slots.save"), new Vector2(-230f, -140f),
                new Vector2(400f, 100f), () => ApplyTitle(slot, info, field.text), MenuUi.AccentColor);
            MenuUi.Button(box, "No", Loc.Get("ui.settings.cancel"), new Vector2(230f, -140f), new Vector2(400f, 100f), Back);
            field.onSubmit.AddListener(value => ApplyTitle(slot, info, value));
            if (!TouchScreenKeyboard.isSupported)
            {
                field.ActivateInputField(); // на телефоне клавиатура закрыла бы пол-экрана, хотя подпись не обязательна
            }
        }

        private void ApplyTitle(int slot, SlotInfo info, string title)
        {
            if (dialog == null)
            {
                return; // Enter и кнопка в одном кадре
            }
            Destroy(dialog);
            dialog = null;
            if (info == null)
            {
                onNewGame(slot, title);
                return;
            }
            SaveSlots.SetTitle(slot, title);
            Refresh();
        }

        private static void Stretch(GameObject go)
        {
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
