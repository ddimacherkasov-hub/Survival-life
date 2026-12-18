using SurvivalLife.Combat;
using SurvivalLife.Items;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Внешний вид экранной кнопки: тёмный круг, цветной ободок, иконка (Resources/UI/TouchIcons, рисует
    /// Tools/touch_icons.py) и подсказки прямо на кнопке:
    /// огонь — патроны «12 / 30», перезарядка — кольцо прогресса и пульс при пустом магазине,
    /// граната и аптечка — сколько осталось, смена оружия — тусклая, если ствол один.
    /// Ставится сам на все кнопки холста (<see cref="SkinAll"/> из <see cref="TouchControlsVisibility"/>):
    /// пересоздавать сцены не нужно. Кнопка определяется по имени объекта (FireButton, ReloadButton…).
    /// </summary>
    public class TouchButtonView : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        private const string IconsPath = "UI/TouchIcons/";
        private static Color DiscColor => new Color(0.08f, 0.07f, 0.06f, 0.6f);
        private static Color EmptyColor => new Color(1f, 0.45f, 0.35f);

        private enum Kind { Other, Fire, Reload, Grenade, Heal, Swap, Cycle }

        private Kind kind;
        private RectTransform visual;
        private CanvasGroup visualGroup;
        private Image ring;
        private Image progress;
        private Text label;
        private Text badge;
        private GameObject badgeRoot;
        private Color ringColor;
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
            Sprite knob = Load("stick_knob");
            Sprite basis = Load("stick_base");
            if (knob != null && stick.TryGetComponent(out Image knobImage))
            {
                knobImage.sprite = knob;
                knobImage.color = new Color(1f, 1f, 1f, 0.9f);
            }
            Transform parent = stick.transform.parent;
            if (basis != null && parent != null && parent.TryGetComponent(out Image baseImage))
            {
                baseImage.sprite = basis;
                baseImage.color = Color.white;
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
                default: return name.StartsWith("Bag") ? "bag" : null;
            }
        }

        private void Build()
        {
            kind = KindOf(name);
            var rootImage = GetComponent<Image>();
            // Цвет кнопки из генератора идёт на ободок; сама кнопка — прозрачная зона нажатия
            ringColor = rootImage != null ? rootImage.color : Color.white;
            ringColor.a = 1f;
            if (rootImage != null)
            {
                rootImage.color = new Color(0f, 0f, 0f, 0f);
            }

            float size = ((RectTransform)transform).sizeDelta.x;
            visual = Child("Visual", transform, Vector2.zero, Vector2.zero, stretch: true);
            visualGroup = visual.gameObject.AddComponent<CanvasGroup>();
            visualGroup.blocksRaycasts = false;

            Sprite disc = Load("disc");
            Sprite ringSprite = Load("ring");
            AddImage(Child("Disc", visual, Vector2.zero, Vector2.zero, stretch: true), disc, DiscColor);
            ring = AddImage(Child("Ring", visual, Vector2.zero, Vector2.zero, stretch: true), ringSprite, ringColor);
            if (kind == Kind.Reload)
            {
                // Кольцо прогресса перезарядки поверх ободка
                progress = AddImage(Child("Progress", visual, Vector2.zero, Vector2.zero, stretch: true), ringSprite, Color.white);
                progress.type = Image.Type.Filled;
                progress.fillMethod = Image.FillMethod.Radial360;
                progress.fillOrigin = (int)Image.Origin360.Top;
                progress.fillClockwise = true;
                progress.fillAmount = 0f;
            }

            string icon = IconOf(name);
            Sprite iconSprite = icon != null ? Load(icon) : null;
            if (iconSprite != null)
            {
                float k = kind == Kind.Fire ? 0.5f : 0.62f;
                Vector2 offset = kind == Kind.Fire ? new Vector2(0f, size * 0.07f) : Vector2.zero;
                AddImage(Child("Icon", visual, offset, Vector2.one * size * k), iconSprite, Color.white);
            }

            if (kind == Kind.Fire)
            {
                label = AddText(Child("Ammo", visual, new Vector2(0f, -size * 0.29f), new Vector2(size * 0.8f, size * 0.2f)),
                    Mathf.RoundToInt(size * 0.14f));
            }
            if (kind == Kind.Grenade || kind == Kind.Heal)
            {
                float d = size * 0.4f;
                RectTransform b = Child("Badge", visual, new Vector2(size * 0.36f, size * 0.36f), new Vector2(d, d));
                AddImage(b, disc, new Color(0.08f, 0.07f, 0.06f, 0.95f));
                AddImage(Child("BadgeRing", b, Vector2.zero, Vector2.zero, stretch: true), ringSprite, ringColor);
                badge = AddText(Child("Count", b, Vector2.zero, Vector2.zero, stretch: true), Mathf.RoundToInt(d * 0.55f));
                badgeRoot = b.gameObject;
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
                    int full = shooter.Weapon != null ? shooter.Weapon.magazineSize : 0;
                    bool canReload = shooter.ReserveAmmo > 0 && mag < full;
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
            Color ringNow = ringColor;
            if (pulse)
            {
                // Магазин пустой: кнопка «дышит» и ободок вспыхивает
                float wave = 0.5f + 0.5f * Mathf.Sin(time * 8f);
                scale *= 1f + 0.08f * wave;
                ringNow = Color.Lerp(ringColor, Color.white, wave * 0.6f);
            }
            visual.localScale = Vector3.one * Mathf.MoveTowards(visual.localScale.x, scale, Time.unscaledDeltaTime * 3f);
            ring.color = ringNow;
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
                if (!stack.IsEmpty && stack.item.healAmount > 0f)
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

        private static Image AddImage(RectTransform rect, Sprite sprite, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            image.preserveAspect = true;
            return image;
        }

        private static Text AddText(RectTransform rect, int fontSize)
        {
            var text = rect.gameObject.AddComponent<Text>();
            text.font = MenuUi.Font;
            text.fontSize = fontSize;
            text.fontStyle = FontStyle.Bold;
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
