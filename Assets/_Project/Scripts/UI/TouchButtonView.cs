using SurvivalLife.Combat;
using SurvivalLife.Items;
using SurvivalLife.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Внешний вид экранной кнопки: крашеная железная кнопка (<see cref="UiPlate"/>, UiControls.shader), иконка
    /// (Resources/UI/TouchIcons, рисует Tools/touch_icons.py) и подсказки прямо на кнопке:
    /// огонь — патроны «12 / 30», перезарядка — кольцо прогресса и пульс при пустом магазине,
    /// граната и аптечка — сколько осталось, рюкзак — свободные очки навыков, смена оружия — тусклая, если ствол один.
    /// Ставится сам на все кнопки холста (<see cref="SkinAll"/> из <see cref="TouchControlsVisibility"/>):
    /// пересоздавать сцены не нужно. Кнопка определяется по имени объекта (FireButton, ReloadButton…).
    /// </summary>
    public class TouchButtonView : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        private const string IconsPath = "UI/TouchIcons/";
        private const float FaceAlpha = 0.9f; // сквозь краску чуть видно поле боя
        private static Color ProgressColor => new Color(1f, 0.86f, 0.42f);
        private static Color EmptyColor => new Color(1f, 0.45f, 0.35f);

        private enum Kind { Other, Fire, Reload, Grenade, Heal, Swap, Cycle, Bag }

        private Kind kind;
        private RectTransform visual;
        private CanvasGroup visualGroup;
        private Image face;
        private Image progress;
        private Text label;
        private Text badge;
        private GameObject badgeRoot;
        private Color paint;
        private bool pressed;

        private PlayerShooter shooter;
        private GrenadeThrower thrower;
        private Inventory inventory;
        private float nextLookup;
        private float nextCount;

        /// <summary>Оформить все кнопки и стик на холсте экранного управления.</summary>
        public static void SkinAll(Transform canvas)
        {
            foreach (OnScreenButton button in canvas.GetComponentsInChildren<OnScreenButton>(true))
            {
                if (button.GetComponent<TouchButtonView>() == null)
                {
                    button.gameObject.AddComponent<TouchButtonView>().Build();
                }
            }
            foreach (OnScreenStick stick in canvas.GetComponentsInChildren<OnScreenStick>(true))
            {
                SkinStick(stick);
            }
        }

        private static Sprite Load(string name)
        {
            var sprite = Resources.Load<Sprite>(IconsPath + name);
            if (sprite != null)
            {
                return sprite;
            }
            // Если текстура импортировалась не как спрайт — делаем спрайт сами
            var texture = Resources.Load<Texture2D>(IconsPath + name);
            return texture != null
                ? Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f))
                : null;
        }

        private static void SkinStick(OnScreenStick stick)
        {
            if (stick.TryGetComponent(out Image knobImage))
            {
                knobImage.color = new Color(0.36f, 0.42f, 0.41f);
                UiSkin.Set(knobImage, UiPlate.Kind.Knob, 0f, false);
            }
            Transform parent = stick.transform.parent;
            if (parent != null && parent.TryGetComponent(out Image baseImage))
            {
                baseImage.color = new Color(0.07f, 0.062f, 0.055f);
                UiSkin.Set(baseImage, UiPlate.Kind.Dish, 0f, true);
            }
        }

        private static Kind KindOf(string name)
        {
            if (name.StartsWith("Fire")) return Kind.Fire;
            if (name.StartsWith("Reload")) return Kind.Reload;
            if (name.StartsWith("Grenade")) return Kind.Grenade;
            if (name.StartsWith("Heal")) return Kind.Heal;
            if (name.StartsWith("Swap")) return Kind.Swap;
            if (name.StartsWith("Cycle")) return Kind.Cycle;
            if (name.StartsWith("Bag")) return Kind.Bag;
            return Kind.Other;
        }

        private static string IconOf(string name)
        {
            switch (KindOf(name))
            {
                case Kind.Fire: return "fire";
                case Kind.Reload: return "reload";
                case Kind.Grenade: return "grenade";
                case Kind.Heal: return "heal";
                case Kind.Swap: return "swap";
                case Kind.Cycle: return "cycle";
                case Kind.Bag: return "bag";
                default: return name.StartsWith("Melee") ? "melee" : null;
            }
        }

        private void Build()
        {
            kind = KindOf(name);
            var rootImage = GetComponent<Image>();
            // Цвет кнопки из генератора — цвет краски; сама кнопка — прозрачная зона нажатия
            paint = rootImage != null ? rootImage.color : Color.white;
            paint.a = FaceAlpha;
            if (rootImage != null)
            {
                rootImage.color = new Color(0f, 0f, 0f, 0f);
            }

            float size = ((RectTransform)transform).sizeDelta.x;
            visual = Child("Visual", transform, Vector2.zero, Vector2.zero, stretch: true);
            visualGroup = visual.gameObject.AddComponent<CanvasGroup>();
            visualGroup.blocksRaycasts = false;

            face = AddPlate(Child("Face", visual, Vector2.zero, Vector2.zero, stretch: true), UiPlate.Kind.Round, paint);
            if (kind == Kind.Reload)
            {
                // Перезарядка: обод загорается по кругу
                progress = AddPlate(Child("Progress", visual, Vector2.zero, Vector2.zero, stretch: true), UiPlate.Kind.Arc, ProgressColor);
                progress.fillAmount = 0f;
            }

            string icon = IconOf(name);
            Sprite iconSprite = icon != null ? Load(icon) : null;
            if (iconSprite != null)
            {
                float k = kind == Kind.Fire ? 0.47f : 0.55f;
                Vector2 offset = kind == Kind.Fire ? new Vector2(0f, size * 0.07f) : Vector2.zero;
                Image image = AddPlate(Child("Icon", visual, offset, Vector2.one * size * k), UiPlate.Kind.Icon, Color.white);
                image.sprite = iconSprite;
            }

            if (kind == Kind.Fire)
            {
                label = AddText(Child("Ammo", visual, new Vector2(0f, -size * 0.29f), new Vector2(size * 0.8f, size * 0.2f)),
                    Mathf.RoundToInt(size * 0.14f));
            }
            if (kind == Kind.Grenade || kind == Kind.Heal || kind == Kind.Bag)
            {
                float d = size * 0.4f;
                RectTransform b = Child("Badge", visual, new Vector2(size * 0.36f, size * 0.36f), new Vector2(d, d));
                Color rim = kind == Kind.Bag ? HeroButton.BadgeColor : Color.Lerp(paint, Color.white, 0.15f);
                rim.a = 1f;
                AddPlate(b, UiPlate.Kind.Badge, rim);
                badge = AddText(Child("Count", b, Vector2.zero, Vector2.zero, stretch: true), Mathf.RoundToInt(d * 0.55f));
                badgeRoot = b.gameObject;
                badgeRoot.SetActive(kind != Kind.Bag); // очки навыков бывают не всегда
            }
        }

        // ---------- Нажатие ----------

        public void OnPointerDown(PointerEventData eventData) => pressed = true;

        public void OnPointerUp(PointerEventData eventData) => pressed = false;

        private void OnDisable() => pressed = false;

        // ---------- Подсказки на кнопках ----------

        private void Update()
        {
            if (visual == null)
            {
                return;
            }
            FindPlayer();
            float time = Time.unscaledTime;
            bool usable = true;
            bool pulse = false;

            switch (kind)
            {
                case Kind.Fire when shooter != null:
                    if (time >= nextCount)
                    {
                        int mag = shooter.AmmoInMagazine;
                        label.text = shooter.Weapon != null ? mag + " / " + shooter.ReserveAmmo : "";
                        label.color = mag > 0 || shooter.IsReloading ? Color.white : EmptyColor;
                    }
                    break;
                case Kind.Reload when shooter != null:
                {
                    int mag = shooter.AmmoInMagazine;
                    bool canReload = shooter.CanReload;
                    progress.fillAmount = shooter.IsReloading ? shooter.ReloadProgress : 0f;
                    usable = canReload || shooter.IsReloading;
                    pulse = mag == 0 && canReload && !shooter.IsReloading;
                    break;
                }
                case Kind.Grenade when thrower != null:
                    if (time >= nextCount)
                    {
                        int count = thrower.SelectedCount;
                        badge.text = count.ToString();
                        badgeRoot.SetActive(thrower.SelectedItem != null);
                    }
                    usable = thrower.SelectedCount > 0;
                    break;
                case Kind.Heal when inventory != null:
                    if (time >= nextCount)
                    {
                        badge.text = HealingCount().ToString();
                    }
                    usable = badge.text != "0";
                    break;
                case Kind.Bag:
                    if (time >= nextCount)
                    {
                        int points = HeroProgress.Instance.PointsToSpend; // навыки открываются из рюкзака
                        badge.text = points.ToString();
                        badgeRoot.SetActive(points > 0);
                    }
                    break;
                case Kind.Swap when shooter != null:
                    usable = shooter.Weapons.Count > 1;
                    break;
            }
            if (time >= nextCount)
            {
                nextCount = time + 0.15f;
            }

            visualGroup.alpha = usable ? 1f : 0.4f;
            float scale = pressed ? 0.9f : 1f;
            Color now = paint;
            if (pulse)
            {
                // Магазин пустой: кнопка «дышит» и краска вспыхивает
                float wave = 0.5f + 0.5f * Mathf.Sin(time * 8f);
                scale *= 1f + 0.08f * wave;
                now = Color.Lerp(paint, new Color(1f, 1f, 1f, FaceAlpha), wave * 0.6f);
            }
            visual.localScale = Vector3.one * Mathf.MoveTowards(visual.localScale.x, scale, Time.unscaledDeltaTime * 3f);
            face.color = now;
        }

        private void FindPlayer()
        {
            if ((shooter != null || inventory != null) || Time.unscaledTime < nextLookup)
            {
                return;
            }
            nextLookup = Time.unscaledTime + 1f;
            GameObject player = GameObject.FindWithTag("Player");
            if (player != null)
            {
                shooter = player.GetComponent<PlayerShooter>();
                thrower = player.GetComponent<GrenadeThrower>();
                inventory = player.GetComponent<Inventory>();
            }
        }

        private int HealingCount()
        {
            int count = 0;
            foreach (ItemStack stack in inventory.AllStacks)
            {
                if (!stack.IsEmpty && stack.item.category == ItemCategory.Medical && stack.item.healAmount > 0f)
                {
                    count += stack.count;
                }
            }
            return count;
        }

        // ---------- Постройка ----------

        private static RectTransform Child(string childName, Transform parent, Vector2 position, Vector2 size, bool stretch = false)
        {
            var go = new GameObject(childName, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            if (stretch)
            {
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
            }
            else
            {
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = position;
                rect.sizeDelta = size;
            }
            return rect;
        }

        private static Image AddPlate(RectTransform rect, UiPlate.Kind kind, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            UiSkin.Set(image, kind, 0f, false);
            return image;
        }

        private static Text AddText(RectTransform rect, int fontSize)
        {
            var text = rect.gameObject.AddComponent<Text>();
            text.font = UiSkin.Heavy;
            text.fontSize = fontSize;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            var outline = rect.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
            outline.effectDistance = new Vector2(2f, -2f);
            return text;
        }
    }
}
