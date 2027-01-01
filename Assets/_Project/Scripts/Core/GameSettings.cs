using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SurvivalLife.Core
{
    public enum VolumeChannel { Master, Music, Effects, Ambient }

    /// <summary>
    /// Настройки игрока (графика, звук, управление, интерфейс, язык). Хранятся на устройстве (PlayerPrefs),
    /// не в сохранении игры. Применяются при запуске любой сцены и сразу при изменении.
    /// Графика — пресет (<see cref="GraphicsPresets"/>) + ручки: чёткость, тени, FPS, V-Sync, окно и разрешение (ПК).
    /// Пресет меняется на КОПИИ ассета URP: в редакторе файлы настроек рендера не портятся, при выходе из Play
    /// возвращается исходный ассет.
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class GameSettings
    {
        private const string Prefix = "settings.";
        public const string CharacterTextures = "Characters";
        private static TextureMipmapLimitSettings? originalCharacterLimit;

        private static bool initialized;
        private static bool valuesLoaded;
        private static GraphicsPresets presets;
        private static UniversalRenderPipelineAsset originalPipeline;
        private static UniversalRenderPipelineAsset runtimePipeline;

        private static int quality;
        private static float renderScale;
        private static bool shadows;
        private static int targetFps;
        private static bool vSync;
        private static bool fullscreen;
        private static int resolutionIndex;
        private static readonly float[] volumes = { 1f, 0.8f, 1f, 0.8f };
        private static float buttonsScale;
        private static float buttonsOpacity;
        private static bool leftHanded;
        private static bool vibration;
        private static bool autoAim;
        private static bool damageNumbers;
        private static bool cameraShake;
        private static float cameraHeight;
        private static int textSize;
        private static string language;

        /// <summary>Что-то поменялось (окна и экранные кнопки обновляются).</summary>
        public static event Action Changed;

        public static bool IsDesktop => !Application.isMobilePlatform;
        public static int Quality { get { Init(); return quality; } }
        public static float RenderScale { get { Init(); return renderScale; } }
        public static bool Shadows { get { Init(); return shadows; } }
        public static int TargetFps { get { Init(); return targetFps; } }
        public static bool VSync { get { Init(); return vSync; } }
        public static bool Fullscreen { get { Init(); return fullscreen; } }
        public static int ResolutionIndex { get { Init(); return resolutionIndex; } }
        public static float ButtonsScale { get { Init(); return buttonsScale; } }
        public static float ButtonsOpacity { get { Init(); return buttonsOpacity; } }
        public static bool LeftHanded { get { Init(); return leftHanded; } }
        public static bool Vibration { get { Init(); return vibration; } }
        public static bool AutoAim { get { Init(); return autoAim; } }
        public static bool DamageNumbers { get { Init(); return damageNumbers; } }
        public static bool CameraShake { get { Init(); return cameraShake; } }
        public const float MinCameraHeight = 0.7f;
        /// <summary>Дальше не пускаем: в бою видно слишком много, а за забором локаций кончается местность.</summary>
        public const float MaxCameraHeight = 1.3f;
        /// <summary>Высота камеры в рейде, доля обычной. Её же меняют колесо и щипок.</summary>
        public static float CameraHeight { get { Init(); return cameraHeight; } }
        /// <summary>Размер текста: 0 — обычный, 1 — крупный, 2 — очень крупный.</summary>
        public static int TextSize { get { Init(); return textSize; } }
        public static float TextScale => 1f + 0.15f * TextSize;
        public static string Language { get { Init(); return language; } }

        public static float Volume(VolumeChannel channel)
        {
            Init();
            return volumes[(int)channel];
        }

        public static GraphicsPreset Preset(int level)
        {
            if (presets == null)
            {
                presets = Resources.Load<GraphicsPresets>(GraphicsPresets.ResourcePath);
                if (presets == null)
                {
                    presets = ScriptableObject.CreateInstance<GraphicsPresets>(); // значения по умолчанию из класса
                }
            }
            return presets.Get(level);
        }

        // ---------- Запуск ----------

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Init()
        {
            if (!valuesLoaded)
            {
                valuesLoaded = true;
                Load();
            }
            // В редакторе вне Play (генераторы зовут Loc.Get → язык) — только читаем настройки, рендер не трогаем
            if (initialized || !Application.isPlaying)
            {
                return;
            }
            initialized = true;
            ApplyAll();
            Application.quitting += RestorePipeline;
        }

        private static void Load()
        {
            int defaultQuality = DefaultQuality();
            quality = Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "quality", defaultQuality), 0, 2);
            GraphicsPreset p = Preset(quality);
            renderScale = Mathf.Clamp(PlayerPrefs.GetFloat(Prefix + "render_scale", p.renderScale), 0.5f, 1f);
            shadows = PlayerPrefs.GetInt(Prefix + "shadows", p.shadows ? 1 : 0) == 1;
            targetFps = PlayerPrefs.GetInt(Prefix + "fps", IsDesktop ? 60 : p.mobileFps);
            vSync = PlayerPrefs.GetInt(Prefix + "vsync", 1) == 1;
            fullscreen = PlayerPrefs.GetInt(Prefix + "fullscreen", 1) == 1;
            resolutionIndex = PlayerPrefs.GetInt(Prefix + "resolution", -1);
            volumes[0] = PlayerPrefs.GetFloat(Prefix + "vol_master", 1f);
            volumes[1] = PlayerPrefs.GetFloat(Prefix + "vol_music", 0.8f);
            volumes[2] = PlayerPrefs.GetFloat(Prefix + "vol_effects", 1f);
            volumes[3] = PlayerPrefs.GetFloat(Prefix + "vol_ambient", 0.8f);
            buttonsScale = PlayerPrefs.GetFloat(Prefix + "buttons_scale", 1f);
            buttonsOpacity = PlayerPrefs.GetFloat(Prefix + "buttons_opacity", 1f);
            leftHanded = PlayerPrefs.GetInt(Prefix + "left_handed", 0) == 1;
            vibration = PlayerPrefs.GetInt(Prefix + "vibration", 1) == 1;
            autoAim = PlayerPrefs.GetInt(Prefix + "auto_aim", 1) == 1;
            damageNumbers = PlayerPrefs.GetInt(Prefix + "damage_numbers", 1) == 1;
            cameraShake = PlayerPrefs.GetInt(Prefix + "camera_shake", 1) == 1;
            cameraHeight = Mathf.Clamp(PlayerPrefs.GetFloat(Prefix + "camera_height", 1f), MinCameraHeight, MaxCameraHeight);
            textSize = Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "text_size", 0), 0, 2);
            language = PlayerPrefs.GetString(Prefix + "language", SystemLanguageCode());
        }

        /// <summary>Язык по устройству: украинский → uk, русский/белорусский → ru, испанский → es,
        /// португальский → pt, немецкий → de, остальные → en.</summary>
        private static string SystemLanguageCode()
        {
            switch (Application.systemLanguage)
            {
                case SystemLanguage.Ukrainian:
                    return "uk";
                case SystemLanguage.Russian:
                case SystemLanguage.Belarusian:
                    return "ru";
                case SystemLanguage.Spanish:
                    return "es";
                case SystemLanguage.Portuguese:
                    return "pt";
                case SystemLanguage.German:
                    return "de";
                default:
                    return "en";
            }
        }

        /// <summary>Первый запуск: ПК — высокое, телефон — среднее, слабый телефон — низкое.</summary>
        private static int DefaultQuality()
        {
            if (IsDesktop)
            {
                return 2;
            }
            bool weak = SystemInfo.systemMemorySize > 0 && SystemInfo.systemMemorySize < 4000
                        || SystemInfo.graphicsMemorySize > 0 && SystemInfo.graphicsMemorySize < 1500
                        || SystemInfo.processorCount < 6;
            return weak ? 0 : 1;
        }

        private static void ApplyAll()
        {
            ApplyGraphics();
            ApplyAudio();
        }

        /// <summary>Дальность теней для сцены с далёкой камерой (база). 0 — вернуть значение из пресета. Выключенные тени не включает.</summary>
        public static void SetSceneShadowDistance(float metres)
        {
            if (runtimePipeline == null || !shadows)
            {
                return;
            }
            float target = metres > 0f ? metres : Preset(quality).shadowDistance;
            if (!Mathf.Approximately(runtimePipeline.shadowDistance, target))
            {
                runtimePipeline.shadowDistance = target;
            }
        }

        private static void ApplyGraphics()
        {
            GraphicsPreset p = Preset(quality);
            if (originalPipeline == null)
            {
                originalPipeline = QualitySettings.renderPipeline as UniversalRenderPipelineAsset
                                   ?? GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            }
            if (originalPipeline != null)
            {
                if (runtimePipeline == null)
                {
                    runtimePipeline = UnityEngine.Object.Instantiate(originalPipeline);
                    runtimePipeline.name = originalPipeline.name + " (настройки)";
                }
                runtimePipeline.renderScale = renderScale;
                runtimePipeline.shadowDistance = shadows ? p.shadowDistance : 0f;
                runtimePipeline.shadowCascadeCount = Mathf.Clamp(p.shadowCascades, 1, 4);
                runtimePipeline.msaaSampleCount = p.msaa >= 8 ? 8 : p.msaa >= 4 ? 4 : p.msaa >= 2 ? 2 : 1;
                runtimePipeline.supportsHDR = p.hdr;
                QualitySettings.renderPipeline = runtimePipeline;
            }
            // Контуры комикс-стиля (ComicOutline): на низком качестве выключены — экономим телефон
            Shader.SetGlobalFloat("_ComicOutlineOff", quality == 0 ? 1f : 0f);

            // Только текстуры моделей: 2048 / 1024 / 512. Не затрагиваем интерфейс и окружение.
            if (TextureMipmapLimitGroups.HasGroup(CharacterTextures))
            {
                var current = QualitySettings.GetTextureMipmapLimitSettings(CharacterTextures);
                originalCharacterLimit ??= current;
                int limit = 2 - quality;
                if (current.limitBias != limit || current.limitBiasMode != TextureMipmapLimitBiasMode.OffsetGlobalLimit)
                {
                    current.limitBiasMode = TextureMipmapLimitBiasMode.OffsetGlobalLimit;
                    current.limitBias = limit;
                    QualitySettings.SetTextureMipmapLimitSettings(CharacterTextures, current);
                }
            }

            if (IsDesktop)
            {
                QualitySettings.vSyncCount = vSync ? 1 : 0;
                Application.targetFrameRate = vSync ? -1 : targetFps;
                ApplyScreen();
            }
            else
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = targetFps;
            }
        }

        private static void ApplyScreen()
        {
            if (Application.isEditor)
            {
                return; // в редакторе окно Game живёт своей жизнью
            }
            Resolution[] list = Screen.resolutions;
            FullScreenMode mode = fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            if (resolutionIndex >= 0 && resolutionIndex < list.Length)
            {
                Resolution r = list[resolutionIndex];
                Screen.SetResolution(r.width, r.height, mode);
            }
            else
            {
                Screen.fullScreenMode = mode;
            }
        }

        private static void ApplyAudio()
        {
            // Пока есть только общая громкость; музыка/эффекты/атмосфера пойдут в AudioMixer со звуком
            AudioListener.volume = volumes[0];
        }

        /// <summary>Выход из игры / из Play в редакторе — вернуть исходный ассет URP (копию не сохраняем никуда).</summary>
        private static void RestorePipeline()
        {
            if (originalCharacterLimit.HasValue && TextureMipmapLimitGroups.HasGroup(CharacterTextures))
            {
                QualitySettings.SetTextureMipmapLimitSettings(CharacterTextures, originalCharacterLimit.Value);
                originalCharacterLimit = null;
            }
            if (originalPipeline != null && QualitySettings.renderPipeline == runtimePipeline)
            {
                QualitySettings.renderPipeline = originalPipeline;
            }
        }

        // ---------- Изменение ----------

        /// <summary>Пресет: чёткость и тени возвращаются к значениям пресета.</summary>
        public static void SetQuality(int value)
        {
            Init();
            quality = Mathf.Clamp(value, 0, 2);
            GraphicsPreset p = Preset(quality);
            renderScale = p.renderScale;
            shadows = p.shadows;
            if (!IsDesktop)
            {
                targetFps = p.mobileFps;
            }
            PlayerPrefs.SetInt(Prefix + "quality", quality);
            PlayerPrefs.SetFloat(Prefix + "render_scale", renderScale);
            PlayerPrefs.SetInt(Prefix + "shadows", shadows ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "fps", targetFps);
            Commit(true);
        }

        public static void SetRenderScale(float value) => SetFloat("render_scale", ref renderScale, Mathf.Clamp(value, 0.5f, 1f), true);
        public static void SetShadows(bool value) => SetBool("shadows", ref shadows, value, true);
        public static void SetVSync(bool value) => SetBool("vsync", ref vSync, value, true);
        public static void SetFullscreen(bool value) => SetBool("fullscreen", ref fullscreen, value, true);
        public static void SetButtonsScale(float value) => SetFloat("buttons_scale", ref buttonsScale, Mathf.Clamp(value, 0.6f, 1.4f), false);
        public static void SetButtonsOpacity(float value) => SetFloat("buttons_opacity", ref buttonsOpacity, Mathf.Clamp(value, 0.2f, 1f), false);
        public static void SetLeftHanded(bool value) => SetBool("left_handed", ref leftHanded, value, false);
        public static void SetVibration(bool value) => SetBool("vibration", ref vibration, value, false);
        public static void SetAutoAim(bool value) => SetBool("auto_aim", ref autoAim, value, false);
        public static void SetDamageNumbers(bool value) => SetBool("damage_numbers", ref damageNumbers, value, false);
        public static void SetCameraShake(bool value) => SetBool("camera_shake", ref cameraShake, value, false);
        public static void SetCameraHeight(float value) => SetFloat("camera_height", ref cameraHeight, Mathf.Clamp(value, MinCameraHeight, MaxCameraHeight), false);

        public static void SetTextSize(int value)
        {
            Init();
            textSize = Mathf.Clamp(value, 0, 2);
            PlayerPrefs.SetInt(Prefix + "text_size", textSize);
            Commit(false);
        }

        public static void SetTargetFps(int value)
        {
            Init();
            targetFps = value >= 60 ? 60 : 30;
            PlayerPrefs.SetInt(Prefix + "fps", targetFps);
            Commit(true);
        }

        public static void SetResolution(int index)
        {
            Init();
            resolutionIndex = index;
            PlayerPrefs.SetInt(Prefix + "resolution", resolutionIndex);
            Commit(true);
        }

        public static void SetVolume(VolumeChannel channel, float value)
        {
            Init();
            volumes[(int)channel] = Mathf.Clamp01(value);
            string key = channel == VolumeChannel.Master ? "vol_master" : channel == VolumeChannel.Music ? "vol_music"
                : channel == VolumeChannel.Effects ? "vol_effects" : "vol_ambient";
            PlayerPrefs.SetFloat(Prefix + key, volumes[(int)channel]);
            ApplyAudio();
            Commit(false);
        }

        public static void SetLanguage(string value)
        {
            Init();
            language = string.IsNullOrEmpty(value) ? "ru" : value;
            PlayerPrefs.SetString(Prefix + "language", language);
            Commit(false);
        }

        private static void SetBool(string key, ref bool field, bool value, bool graphics)
        {
            Init();
            field = value;
            PlayerPrefs.SetInt(Prefix + key, value ? 1 : 0);
            Commit(graphics);
        }

        private static void SetFloat(string key, ref float field, float value, bool graphics)
        {
            Init();
            field = value;
            PlayerPrefs.SetFloat(Prefix + key, value);
            Commit(graphics);
        }

        private static void Commit(bool graphics)
        {
            PlayerPrefs.Save();
            if (graphics)
            {
                ApplyGraphics();
            }
            Changed?.Invoke();
        }

        // ---------- Расположение экранных кнопок ----------

        /// <summary>
        /// Сдвиг кнопки от места по умолчанию (единицы холста 1920×1080), своя раскладка для правши и левши.
        /// Хранится в PlayerPrefs по имени кнопки (MoveStick_Background, Fire…): общий стик у рейда и базы.
        /// </summary>
        public static Vector2 ButtonOffset(string buttonName)
        {
            string key = LayoutKey(buttonName);
            return new Vector2(PlayerPrefs.GetFloat(key + ".x", 0f), PlayerPrefs.GetFloat(key + ".y", 0f));
        }

        public static bool HasButtonOffset(string buttonName) => PlayerPrefs.HasKey(LayoutKey(buttonName) + ".x");

        /// <summary>Сохранить раскладку (несколько кнопок за раз) и обновить экранные кнопки.</summary>
        public static void SetButtonOffsets(IEnumerable<KeyValuePair<string, Vector2>> offsets)
        {
            Init();
            foreach (KeyValuePair<string, Vector2> pair in offsets)
            {
                string key = LayoutKey(pair.Key);
                PlayerPrefs.SetFloat(key + ".x", pair.Value.x);
                PlayerPrefs.SetFloat(key + ".y", pair.Value.y);
            }
            Commit(false);
        }

        /// <summary>Вернуть кнопки на места по умолчанию (для текущей руки).</summary>
        public static void ResetButtonOffsets(IEnumerable<string> buttonNames)
        {
            Init();
            foreach (string name in buttonNames)
            {
                string key = LayoutKey(name);
                PlayerPrefs.DeleteKey(key + ".x");
                PlayerPrefs.DeleteKey(key + ".y");
            }
            Commit(false);
        }

        private static string LayoutKey(string buttonName) => Prefix + "layout." + (LeftHanded ? "l." : "r.") + buttonName;

        // ---------- Клавиши ПК ----------

        /// <summary>Своя клавиша действия (см. <see cref="KeyBindings"/>); пусто — по умолчанию.</summary>
        public static string KeyPath(string id) => PlayerPrefs.GetString(Prefix + "key." + id, string.Empty);

        /// <summary>Под какой набор клавиш по умолчанию записан выбор игрока (<see cref="KeyBindings"/>).</summary>
        public static int KeyLayout
        {
            get => PlayerPrefs.GetInt(Prefix + "key_layout", 1);
            set => PlayerPrefs.SetInt(Prefix + "key_layout", value);
        }

        /// <summary>Сохранить клавиши (null — вернуть по умолчанию) и обновить подсказки.</summary>
        public static void SetKeyPaths(IEnumerable<KeyValuePair<string, string>> paths)
        {
            Init();
            foreach (KeyValuePair<string, string> pair in paths)
            {
                if (pair.Value == null)
                {
                    PlayerPrefs.DeleteKey(Prefix + "key." + pair.Key);
                }
                else
                {
                    PlayerPrefs.SetString(Prefix + "key." + pair.Key, pair.Value);
                }
            }
            Commit(false);
        }

        // ---------- Прочее ----------

        /// <summary>Короткая вибрация (телефон, если включена в настройках).</summary>
        public static void Vibrate()
        {
#if UNITY_ANDROID || UNITY_IOS
            if (Vibration)
            {
                Handheld.Vibrate();
            }
#endif
        }
    }
}
