using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Общий вид интерфейса: шрифты и плашки «крашеный металл» (<see cref="UiPlate"/>) поверх того, что построили генераторы и код окон.
    /// Сцены пересоздавать не нужно: при загрузке сцены стандартные прямоугольники и шрифт меняются на свои.
    /// Что делают кнопки, их места и цвета по состоянию — по-прежнему в коде окон.
    /// Окно, которое строится позже (в Start или по нажатию), после постройки зовёт <see cref="Apply"/>.
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class UiSkin
    {
        private const string Folder = "UI/Skin/";

        private static Font heavy;
        private static Font body;
        private static Material plate;
        private static Material controls;

        /// <summary>Плотный шрифт заголовков и кнопок.</summary>
        public static Font Heavy => heavy != null ? heavy : heavy = Load<Font>("SurvivalHeavy");

        /// <summary>Шрифт обычного текста.</summary>
        public static Font Body => body != null ? body : body = Load<Font>("SurvivalText");

        public static Material Plate => plate != null ? plate : plate = Load<Material>("UiPlate");

        /// <summary>Круглые кнопки, стик и шкалы.</summary>
        public static Material Controls => controls != null ? controls : controls = Load<Material>("UiControls");

        private static T Load<T>(string file) where T : Object => Resources.Load<T>(Folder + file);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Begin()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            Canvas touch = null;
            RectTransform banner = null;
            int touchOrder = -1;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Canvas canvas in root.GetComponentsInChildren<Canvas>(true))
                {
                    if (canvas.isRootCanvas && canvas.renderMode != RenderMode.WorldSpace)
                    {
                        Apply(canvas.transform);
                        // На базе стик и кнопки — под окнами: раньше закрывали строки окон и кнопку «Постройки»
                        if (canvas.name == "BaseUI" && canvas.sortingOrder > 0)
                        {
                            touchOrder = canvas.sortingOrder - 1;
                            banner = canvas.transform.Find("BackpackBanner") as RectTransform;
                        }
                        else if (canvas.GetComponent<TouchControlsVisibility>() != null)
                        {
                            touch = canvas;
                        }
                    }
                }
            }
            if (touch != null && touchOrder >= 0)
            {
                touch.sortingOrder = touchOrder;
            }
            // На вытянутом экране кнопки слева наезжали на плашку «Рюкзак» — ей свободно справа, под кнопкой героя
            if (banner != null)
            {
                banner.anchorMin = banner.anchorMax = banner.pivot = Vector2.one;
                banner.anchoredPosition = new Vector2(-38f, -250f);
                banner.sizeDelta = new Vector2(430f, banner.sizeDelta.y); // левее — карточка обучения
                if (banner.GetComponentInChildren<Text>(true) is Text label)
                {
                    label.rectTransform.sizeDelta = new Vector2(400f, label.rectTransform.sizeDelta.y);
                }
                // Часы и цель стояли поверх окон: «Журнал» просвечивал сквозь заголовок
                foreach (string behind in new[] { "GoalLine", "ClockPanel" })
                {
                    if (banner.parent.Find(behind) is Transform line)
                    {
                        line.SetAsFirstSibling();
                    }
                }
            }
        }

        /// <summary>Одеть всё под <paramref name="root"/>, включая спрятанные окна и шаблоны строк. Повторный вызов ничего не портит.</summary>
        public static void Apply(Transform root)
        {
            if (root == null || Plate == null)
            {
                return;
            }
            if (root.TryGetComponent(out Canvas canvas) && canvas.isRootCanvas && root.GetComponent<TouchControlsVisibility>() == null
                && root.GetComponent<UiSafeArea>() == null)
            {
                root.gameObject.AddComponent<UiSafeArea>();
            }
            foreach (Text text in root.GetComponentsInChildren<Text>(true))
            {
                Dress(text);
                UiText.Track(text); // «Размер текста» из настроек
            }
            foreach (Image image in root.GetComponentsInChildren<Image>(true))
            {
                Dress(image);
            }
        }

        // ---------- Текст ----------

        private static void Dress(Text text)
        {
            if (text.font == Heavy || text.font == Body)
            {
                return;
            }
            bool strong = text.fontStyle == FontStyle.Bold || text.fontSize >= 44 || text.name.EndsWith("Title")
                          || text.fontSize >= 24 && text.transform.parent != null && text.transform.parent.GetComponent<Button>() != null && !IsCard(text.transform.parent.name);
            text.font = strong ? Heavy : Body;
            if (text.fontStyle == FontStyle.Bold)
            {
                text.fontStyle = FontStyle.Normal; // шрифт уже жирный, второй раз утолщать не нужно
            }
            if (text.TryGetComponent(out Outline outline))
            {
                if (text.color.grayscale < 0.35f)
                {
                    outline.enabled = false; // чёрная обводка вокруг тёмных букв превращала их в кляксу
                }
                else if (text.fontSize < 28)
                {
                    outline.effectDistance = new Vector2(1f, -1f); // и мелкие буквы под толстой обводкой слипались
                }
            }
        }

        // ---------- Плашки ----------

        private static void Dress(Image image)
        {
            if (image.GetComponent<UiPlate>() != null)
            {
                return;
            }
            if (image.type == Image.Type.Filled)
            {
                // Полоски здоровья, обыска, перезарядки: стандартная картинка растягивалась и расплывалась по краям
                if (image.fillMethod == Image.FillMethod.Horizontal && (image.sprite == null || image.sprite.name == "UISprite"))
                {
                    Set(image, UiPlate.Kind.Fill, 0f, false);
                    if (image.transform.parent != null && image.name == "Fill" && image.transform.parent.TryGetComponent(out Image body))
                    {
                        body.color = Color.white;
                        Set(body, UiPlate.Kind.Gauge, 5f, false);
                    }
                }
                return;
            }
            bool standard = image.sprite != null && image.sprite.name == "UISprite";
            bool empty = image.sprite == null;
            if (!standard && !empty || image.name.Contains("Icon"))
            {
                return;
            }
            string name = image.name;
            if (image.color.a < 0.3f && standard && image.GetComponent<Selectable>() == null)
            {
                return; // прозрачные строки-обёртки
            }
            bool button = image.GetComponent<Selectable>() != null;
            if (empty && !button)
            {
                // Без картинки бывают затемнения, полоски и рамки обучения — из них одеваем только известные
                if (name == "TopBar")
                {
                    Set(image, UiPlate.Kind.Strip, 0f, false);
                    image.color = new Color(0.17f, 0.155f, 0.135f, 0.97f);
                }
                else if (name == "CapacityBar" || name == "Progress")
                {
                    Set(image, UiPlate.Kind.Groove, 2f, false);
                    image.color = new Color(0.1f, 0.09f, 0.08f, 0.9f);
                }
                return;
            }
            if (button)
            {
                if (image.color.a < 0.3f && empty)
                {
                    return; // «Пропустить» и подобные — просто текст
                }
                if (IsCard(name))
                {
                    Set(image, UiPlate.Kind.Row, 5f, false);
                }
                else
                {
                    Set(image, UiPlate.Kind.Button, 7f, true);
                }
                return;
            }
            if (name.EndsWith("Card") || name.Contains("Toast"))
            {
                Color solid = image.color; // под карточкой бывает открытое окно: сквозь неё не должно быть видно строк
                solid.a = Mathf.Max(solid.a, 0.98f);
                image.color = solid;
                Set(image, UiPlate.Kind.Card, 6f, false);
            }
            else if (image.color.grayscale > 0.6f && name != "CellTemplate")
            {
                Set(image, UiPlate.Kind.Paper, 4f, false);
            }
            else if (name.EndsWith("Window") || name.EndsWith("Panel") || name.EndsWith("Menu"))
            {
                Window(image);
            }
            else if (name.EndsWith("Bar"))
            {
                Set(image, UiPlate.Kind.Groove, 3f, false);
                image.color = new Color(0.1f, 0.09f, 0.08f, 0.85f);
            }
            else
            {
                Set(image, UiPlate.Kind.Row, 5f, false);
            }
        }

        /// <summary>Кнопки-карточки с несколькими строками текста и ячейки: спокойнее, без заклёпок.</summary>
        private static bool IsCard(string name)
        {
            foreach (string part in new[]
                     {
                         "Template", "Gear", "Change", "Send", "Make", "Backpack_", "Pouch_", "Equip_", "Slot", "ClockPanel", "GoalLine",
                         "Toast", "Barter", "Special", "MarketLot", "Cell", "Piece",
                     })
            {
                if (name.Contains(part))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Окно: металлическая рама с заклёпками, внутри тёмная краска. Отступы растут на ширину рамы.</summary>
        public static void Window(Image image)
        {
            Color own = image.color;
            Color dark = Color.Lerp(own, new Color(0.15f, 0.135f, 0.12f), 0.65f);
            dark.a = 1f; // сквозь раму сцена просвечивала пятнами
            image.color = dark;
            if (image.TryGetComponent(out LayoutGroup layout))
            {
                RectOffset p = layout.padding;
                layout.padding = new RectOffset(p.left + 10, p.right + 10, p.top + 12, p.bottom + 10);
            }
            if (image.GetComponent<UiWindowFit>() == null)
            {
                image.gameObject.AddComponent<UiWindowFit>();
            }
            Set(image, UiPlate.Kind.Window, 9f, true);
        }

        public static void Set(Image image, UiPlate.Kind kind, float corner, bool bolts)
        {
            if (Plate == null || kind >= UiPlate.Kind.Round && Controls == null)
            {
                return;
            }
            if (kind != UiPlate.Kind.Icon)
            {
                image.sprite = null;
            }
            if (kind != UiPlate.Kind.Fill && kind != UiPlate.Kind.Arc) // им нужен fillAmount
            {
                image.type = Image.Type.Simple;
            }
            image.material = kind >= UiPlate.Kind.Round ? Controls : Plate;
            if (!image.TryGetComponent(out UiPlate shape))
            {
                shape = image.gameObject.AddComponent<UiPlate>();
            }
            shape.Setup(kind, corner, bolts);
        }
    }
}
