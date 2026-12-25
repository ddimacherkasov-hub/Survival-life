using System;
using System.Collections.Generic;
using SurvivalLife.Core;
using SurvivalLife.Localization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Окно настроек (из главного меню и из паузы): вкладки «Графика / Звук / Управление / Игра».
    /// Каждая строка — «название  ‹ значение ›». Всё сразу применяется и сохраняется (<see cref="GameSettings"/>).
    /// «Сбросить прогресс» — только из главного меню (<c>onResetProgress</c> не null).
    /// </summary>
    public class SettingsWindow : MonoBehaviour
    {
        private const float RowWidth = 1270f;
        private const float RowStep = 80f;
        private const float FirstRowY = 222f;

        private static string[] Tabs => new[] { "ui.settings.tab.graphics", "ui.settings.tab.audio", "ui.settings.tab.controls", "ui.settings.tab.game" };

        private readonly List<Action> refreshers = new List<Action>();
        private readonly List<Button> tabButtons = new List<Button>();
        private Transform body;
        private Action onClosed;
        private Action onResetProgress;
        private int tab;
        private InputAction closeAction;
        private GameObject confirm;
        private KeysWindow keys;
        private TouchLayoutEditor layout;
        private List<Vector2Int> resolutions;
        private string builtLanguage;
        private GameObject dim;
        private GameObject panelRoot;

        public bool IsOpen => this != null && gameObject.activeSelf;

        /// <summary>Открыть окно поверх холста <paramref name="canvas"/>.</summary>
        public static SettingsWindow Open(Transform canvas, Action onClosed, Action onResetProgress = null)
        {
            var go = new GameObject("SettingsWindow", typeof(RectTransform));
            go.transform.SetParent(canvas, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var window = go.AddComponent<SettingsWindow>();
            window.onClosed = onClosed;
            window.onResetProgress = onResetProgress;
            window.Build();
            return window;
        }

        private void Build()
        {
            BuildPanel(0);
            closeAction = new InputAction("CloseSettings", InputActionType.Button);
            closeAction.AddBinding("<Gamepad>/buttonEast");
            closeAction.Enable();
            GameSettings.Changed += Refresh;
        }

        /// <summary>Окно целиком (тексты — на текущем языке). Сменили язык — строим заново на той же вкладке.</summary>
        private void BuildPanel(int startTab)
        {
            builtLanguage = GameSettings.Language;
            tabButtons.Clear();
            refreshers.Clear();
            dim = MenuUi.Dim(transform, 0.55f);
            GameObject panel = MenuUi.Panel(transform, "Panel", new Vector2(1400f, 900f));
            panelRoot = panel;
            MenuUi.Title(panel.transform, Loc.Get("ui.settings.title"));
            for (int i = 0; i < Tabs.Length; i++)
            {
                int index = i;
                tabButtons.Add(MenuUi.Button(panel.transform, "Tab_" + i, Loc.Get(Tabs[i]),
                    new Vector2(-480f + i * 320f, 325f), new Vector2(306f, 82f), () => ShowTab(index), null, 34));
            }
            var bodyGo = new GameObject("Body", typeof(RectTransform));
            bodyGo.transform.SetParent(panel.transform, false);
            body = bodyGo.transform;
            MenuUi.Button(panel.transform, "Close", Loc.Get("ui.settings.close"), new Vector2(0f, -368f),
                new Vector2(440f, 92f), Close, MenuUi.AccentColor);
            ShowTab(startTab);
        }

        private void OnDestroy()
        {
            GameSettings.Changed -= Refresh;
            closeAction?.Disable();
            closeAction?.Dispose();
        }

        private void Update()
        {
            // unscaled: окно работает и на паузе (timeScale = 0)
            if (closeAction != null && closeAction.WasPressedThisFrame())
            {
                Back();
            }
        }

        /// <summary>Esc / B: снять вопрос, закрыть окно клавиш, закрыть настройки — по одному шагу за нажатие.</summary>
        public void Back()
        {
            if (layout != null)
            {
                layout.Cancel();
            }
            else if (confirm != null)
            {
                Destroy(confirm);
                confirm = null;
            }
            else if (keys != null)
            {
                keys.Back();
            }
            else
            {
                Close();
            }
        }

        public void Close()
        {
            Destroy(gameObject);
            onClosed?.Invoke();
        }

        private void ShowTab(int index)
        {
            tab = index;
            for (int i = 0; i < tabButtons.Count; i++)
            {
                tabButtons[i].GetComponent<Image>().color = i == tab ? MenuUi.AccentColor : MenuUi.ButtonColor;
            }
            for (int i = body.childCount - 1; i >= 0; i--)
            {
                Destroy(body.GetChild(i).gameObject);
            }
            refreshers.Clear();
            row = 0;
            switch (tab)
            {
                case 0: BuildGraphics(); break;
                case 1: BuildAudio(); break;
                case 2: BuildControls(); break;
                default: BuildGame(); break;
            }
            Refresh();
        }

        private void Refresh()
        {
            if (builtLanguage != GameSettings.Language && panelRoot != null)
            {
                // Новый язык — перестроить окно (тексты берутся при постройке)
                Destroy(dim);
                Destroy(panelRoot);
                BuildPanel(tab);
                return;
            }
            foreach (Action refresh in refreshers)
            {
                refresh();
            }
        }

        // ---------- Вкладки ----------

        private int row;

        private Vector2 NextRow() => new Vector2(0f, FirstRowY - RowStep * row++);

        private void AddStepper(string titleKey, Action prev, Action next, Func<string> value, Func<float> share = null)
        {
            Text text = MenuUi.Stepper(body, "Row_" + row, Loc.Get(titleKey), NextRow(), RowWidth, () => prev(), () => next(), out Image meter);
            refreshers.Add(() =>
            {
                text.text = value();
                if (share != null)
                {
                    MenuUi.SetMeter(meter, share());
                }
            });
        }

        private void AddToggle(string titleKey, Func<bool> get, Action<bool> set)
        {
            AddStepper(titleKey, () => set(!get()), () => set(!get()), () => OnOff(get()));
        }

        private void AddPercent(string titleKey, Func<float> get, Action<float> set, float min, float max, float step)
        {
            AddStepper(titleKey,
                () => set(Mathf.Max(min, Round(get() - step))),
                () => set(Mathf.Min(max, Round(get() + step))),
                () => Mathf.RoundToInt(get() * 100f) + "%", () => get() / max);
        }

        private static float Round(float v) => Mathf.Round(v * 100f) / 100f;

        private static string OnOff(bool value) => Loc.Get(value ? "ui.settings.on" : "ui.settings.off");

        private void AddNote(string key)
        {
            MenuUi.Label(body, "Note_" + row, Loc.Get(key), 28, TextAnchor.MiddleCenter, NextRow(),
                new Vector2(RowWidth, 80f), MenuUi.DimTextColor);
        }

        private void BuildGraphics()
        {
            AddStepper("ui.settings.quality",
                () => GameSettings.SetQuality((GameSettings.Quality + 2) % 3),
                () => GameSettings.SetQuality((GameSettings.Quality + 1) % 3),
                () => Loc.Get(GameSettings.Preset(GameSettings.Quality).nameKey));
            AddPercent("ui.settings.render_scale", () => GameSettings.RenderScale, GameSettings.SetRenderScale, 0.5f, 1f, 0.05f);
            AddToggle("ui.settings.shadows", () => GameSettings.Shadows, GameSettings.SetShadows);
            if (GameSettings.IsDesktop)
            {
                AddToggle("ui.settings.vsync", () => GameSettings.VSync, GameSettings.SetVSync);
                AddStepper("ui.settings.fps", ToggleFps, ToggleFps,
                    () => GameSettings.VSync ? Loc.Get("ui.settings.fps_vsync") : GameSettings.TargetFps.ToString());
                AddStepper("ui.settings.window",
                    () => GameSettings.SetFullscreen(!GameSettings.Fullscreen),
                    () => GameSettings.SetFullscreen(!GameSettings.Fullscreen),
                    () => Loc.Get(GameSettings.Fullscreen ? "ui.settings.fullscreen" : "ui.settings.windowed"));
                AddStepper("ui.settings.resolution", () => StepResolution(-1), () => StepResolution(1), ResolutionText);
            }
            else
            {
                AddStepper("ui.settings.fps", ToggleFps, ToggleFps, () => GameSettings.TargetFps.ToString());
                AddNote("ui.settings.fps_note");
            }
        }

        private static void ToggleFps() => GameSettings.SetTargetFps(GameSettings.TargetFps >= 60 ? 30 : 60);

        private void BuildAudio()
        {
            AddPercent("ui.settings.vol_master", () => GameSettings.Volume(VolumeChannel.Master),
                v => GameSettings.SetVolume(VolumeChannel.Master, v), 0f, 1f, 0.1f);
            AddPercent("ui.settings.vol_music", () => GameSettings.Volume(VolumeChannel.Music),
                v => GameSettings.SetVolume(VolumeChannel.Music, v), 0f, 1f, 0.1f);
            AddPercent("ui.settings.vol_effects", () => GameSettings.Volume(VolumeChannel.Effects),
                v => GameSettings.SetVolume(VolumeChannel.Effects, v), 0f, 1f, 0.1f);
            AddPercent("ui.settings.vol_ambient", () => GameSettings.Volume(VolumeChannel.Ambient),
                v => GameSettings.SetVolume(VolumeChannel.Ambient, v), 0f, 1f, 0.1f);
            AddNote("ui.settings.audio_note");
        }

        private void BuildControls()
        {
            AddToggle("ui.settings.auto_aim", () => GameSettings.AutoAim, GameSettings.SetAutoAim);
            AddPercent("ui.settings.buttons_scale", () => GameSettings.ButtonsScale, GameSettings.SetButtonsScale, 0.6f, 1.4f, 0.1f);
            AddPercent("ui.settings.buttons_opacity", () => GameSettings.ButtonsOpacity, GameSettings.SetButtonsOpacity, 0.2f, 1f, 0.1f);
            AddToggle("ui.settings.left_handed", () => GameSettings.LeftHanded, GameSettings.SetLeftHanded);
            AddToggle("ui.settings.vibration", () => GameSettings.Vibration, GameSettings.SetVibration);
            bool layout = TouchLayoutEditor.Available;
            bool pc = GameSettings.IsDesktop;
            Vector2 place = layout || pc ? NextRow() : default;
            var half = new Vector2(330f, 0f);
            if (layout)
            {
                // Своя раскладка: двигать кнопки по экрану (окна на это время прячутся)
                MenuUi.Button(body, "ButtonsLayout", Loc.Get("ui.settings.buttons_layout"), pc ? place - half : place,
                    new Vector2(640f, 74f), () => layout = TouchLayoutEditor.Begin(null), null, 34);
            }
            if (pc)
            {
                MenuUi.Button(body, "Keys", Loc.Get("ui.settings.keys"), layout ? place + half : place,
                    new Vector2(610f, 74f), () => keys = KeysWindow.Open(transform), null, 34);
            }
            AddNote(layout ? "ui.settings.controls_note" : "ui.settings.buttons_layout_note");
        }

        private static string[] Languages => new[] { "ru", "uk", "en" };

        private void BuildGame()
        {
            AddStepper("ui.settings.language", () => StepLanguage(-1), () => StepLanguage(1),
                () => Loc.Get("ui.settings.lang." + GameSettings.Language));
            AddNote("ui.settings.language_note");
            AddToggle("ui.settings.damage_numbers", () => GameSettings.DamageNumbers, GameSettings.SetDamageNumbers);
            AddToggle("ui.settings.camera_shake", () => GameSettings.CameraShake, GameSettings.SetCameraShake);
            AddStepper("ui.settings.text_size", () => GameSettings.SetTextSize(GameSettings.TextSize - 1),
                () => GameSettings.SetTextSize(GameSettings.TextSize + 1), () => Loc.Get("ui.settings.text_size." + GameSettings.TextSize));
            AddPercent("ui.settings.camera_height", () => GameSettings.CameraHeight, GameSettings.SetCameraHeight,
                GameSettings.MinCameraHeight, GameSettings.MaxCameraHeight, 0.1f);
            if (onResetProgress != null)
            {
                Vector2 pos = NextRow() + new Vector2(0f, -10f);
                MenuUi.Button(body, "ResetProgress", Loc.Get("ui.settings.reset_progress"), pos,
                    new Vector2(640f, 84f), AskReset, MenuUi.DangerColor, 36);
            }
        }

        private static void StepLanguage(int dir)
        {
            int i = Array.IndexOf(Languages, GameSettings.Language);
            i = ((i < 0 ? 0 : i) + dir + Languages.Length) % Languages.Length;
            GameSettings.SetLanguage(Languages[i]);
        }

        // Двойное подтверждение: второй раз — уже совсем точно
        private void AskReset()
        {
            confirm = MenuUi.Confirm(transform, Loc.Get("ui.settings.reset_confirm1"), Loc.Get("ui.settings.reset_yes"),
                Loc.Get("ui.settings.cancel"), () =>
                {
                    confirm = MenuUi.Confirm(transform, Loc.Get("ui.settings.reset_confirm2"), Loc.Get("ui.settings.reset_yes2"),
                        Loc.Get("ui.settings.cancel"), () =>
                        {
                            confirm = null;
                            onResetProgress?.Invoke();
                        }, () => confirm = null);
                }, () => confirm = null);
        }

        // ---------- Разрешение (ПК) ----------

        private List<Vector2Int> Resolutions()
        {
            if (resolutions != null)
            {
                return resolutions;
            }
            resolutions = new List<Vector2Int>();
            foreach (Resolution r in Screen.resolutions)
            {
                var size = new Vector2Int(r.width, r.height);
                if (!resolutions.Contains(size))
                {
                    resolutions.Add(size);
                }
            }
            return resolutions;
        }

        private void StepResolution(int dir)
        {
            List<Vector2Int> list = Resolutions();
            if (list.Count == 0)
            {
                return;
            }
            int current = CurrentResolutionListIndex(list);
            int next = Mathf.Clamp(current + dir, 0, list.Count - 1);
            // Индекс в Screen.resolutions — первое разрешение с таким размером
            Resolution[] all = Screen.resolutions;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].width == list[next].x && all[i].height == list[next].y)
                {
                    GameSettings.SetResolution(i);
                    return;
                }
            }
        }

        private int CurrentResolutionListIndex(List<Vector2Int> list)
        {
            Resolution[] all = Screen.resolutions;
            int index = GameSettings.ResolutionIndex;
            Vector2Int size = index >= 0 && index < all.Length
                ? new Vector2Int(all[index].width, all[index].height)
                : new Vector2Int(Screen.width, Screen.height);
            int found = list.IndexOf(size);
            return found >= 0 ? found : list.Count - 1;
        }

        private string ResolutionText()
        {
            List<Vector2Int> list = Resolutions();
            if (list.Count == 0)
            {
                return Screen.width + "×" + Screen.height;
            }
            Vector2Int s = list[CurrentResolutionListIndex(list)];
            return s.x + "×" + s.y;
        }
    }
}
