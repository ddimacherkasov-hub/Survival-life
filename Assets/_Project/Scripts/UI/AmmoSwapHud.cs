using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Значок смены патронов слева от их количества: на ПК на нём буква клавиши (из настроек), нажать на него тоже можно.
    /// Виден, только если к стволу в руках бывают разные патроны. Менять не на что — тусклый, а нажатие рассказывает, где взять другие.
    /// Ставит себя сам (<see cref="AmmoHud"/>): пересоздавать сцены не нужно.
    /// </summary>
    public class AmmoSwapHud : MonoBehaviour
    {
        public const string ButtonName = "AmmoSwapButton";

        private const float Size = 58f;
        private const float TouchSize = 76f;
        private const float Gap = 16f;
        private const float WidthStep = 32f; // чтобы значок не дрожал от каждой цифры

        private static Color ReadyColor => new Color(0.62f, 0.42f, 0.12f, 0.95f);
        private static Color IdleColor => new Color(0.30f, 0.285f, 0.255f, 0.75f);

        private PlayerShooter shooter;
        private Inventory inventory;
        private Text ammoText;
        private RectTransform rect;
        private GameObject button;
        private Image back;
        private Image icon;
        private Image keyBack;
        private Text key;
        private bool touch;
        private bool dirty = true;

        public static void Install(Text ammoText, PlayerShooter shooter)
        {
            if (ammoText == null || shooter == null || ammoText.GetComponent<AmmoSwapHud>() != null)
            {
                return;
            }
            ammoText.gameObject.AddComponent<AmmoSwapHud>().Build(ammoText, shooter);
        }

        private void Build(Text text, PlayerShooter owner)
        {
            ammoText = text;
            shooter = owner;
            shooter.TryGetComponent(out inventory);
            touch = FindAnyObjectByType<TouchControlsVisibility>() != null;
            float size = touch ? TouchSize : Size;

            Button made = MenuUi.Button(text.transform, ButtonName, string.Empty, Vector2.zero, new Vector2(size, size), OnPressed, IdleColor);
            made.navigation = new Navigation { mode = Navigation.Mode.None }; // пробел — это огонь
            button = made.gameObject;
            rect = (RectTransform)made.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 0.5f);
            back = button.GetComponent<Image>();
            UiSkin.Set(back, UiPlate.Kind.Row, 5f, false);

            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(button.transform, false);
            iconGo.transform.SetAsFirstSibling();
            MenuUi.Rect(iconGo, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size - 4f, size - 4f));
            icon = iconGo.GetComponent<Image>();
            icon.sprite = Resources.Load<Sprite>("UI/TouchIcons/ammo");
            icon.preserveAspect = true;
            icon.raycastTarget = false;

            // Клавиша — на жёлтой плашке под углом значка, как в обучении
            var keyGo = new GameObject("KeyPlate", typeof(RectTransform), typeof(Image));
            keyGo.transform.SetParent(button.transform, false);
            MenuUi.Rect(keyGo, new Vector2(0f, 0f), new Vector2(0.5f, 0.5f), new Vector2(2f, 4f), new Vector2(28f, 28f));
            keyBack = keyGo.GetComponent<Image>();
            keyBack.color = new Color(0.93f, 0.70f, 0.18f, 1f);
            keyBack.raycastTarget = false;
            UiSkin.Set(keyBack, UiPlate.Kind.Row, 5f, false);
            key = button.transform.Find("Text").GetComponent<Text>();
            key.transform.SetParent(keyGo.transform, false);
            key.fontSize = 22;
            key.resizeTextForBestFit = true; // «Left Alt»
            key.resizeTextMinSize = 9;
            key.resizeTextMaxSize = 22;
            key.horizontalOverflow = HorizontalWrapMode.Wrap;
            key.rectTransform.sizeDelta = new Vector2(26f, 28f);

            shooter.AmmoChanged += MarkDirty;
            shooter.WeaponChanged += OnWeaponChanged;
            GameSettings.Changed += MarkDirty;
            if (inventory != null)
            {
                inventory.Changed += MarkDirty;
            }
        }

        private void OnDestroy()
        {
            GameSettings.Changed -= MarkDirty;
            if (shooter != null)
            {
                shooter.AmmoChanged -= MarkDirty;
                shooter.WeaponChanged -= OnWeaponChanged;
            }
            if (inventory != null)
            {
                inventory.Changed -= MarkDirty;
            }
        }

        private void MarkDirty() => dirty = true;

        private void OnWeaponChanged(WeaponData weapon) => dirty = true;

        private void LateUpdate()
        {
            if (dirty && shooter != null)
            {
                dirty = false;
                Refresh();
            }
            // Само переключение по клавише делает PlayerShooter; здесь — только ответ, когда менять не на что
            if (Time.timeScale > 0f && button.activeSelf && KeyBindings.WasPressed("ammo") && shooter.enabled && shooter.NextAmmo() == null)
            {
                TellNothing();
            }
        }

        private void Refresh()
        {
            bool shown = shooter.HasAmmoKinds;
            button.SetActive(shown);
            if (!shown)
            {
                return;
            }
            bool ready = shooter.NextAmmo() != null;
            back.color = ready ? ReadyColor : IdleColor;
            icon.color = new Color(1f, 1f, 1f, ready ? 1f : 0.45f);
            keyBack.gameObject.SetActive(!touch);
            key.text = KeyBindings.Label("ammo");
            float width = Mathf.Ceil(ammoText.preferredWidth / WidthStep) * WidthStep;
            rect.anchoredPosition = new Vector2(-width - Gap, -34f);
        }

        private void OnPressed()
        {
            if (Time.timeScale <= 0f || !shooter.enabled)
            {
                return; // пауза, рюкзак или карта
            }
            if (shooter.NextAmmo() == null)
            {
                TellNothing();
                return;
            }
            shooter.CycleAmmo();
        }

        private static void TellNothing() => RaidNotice.Show(Loc.Get("ui.pocket.no_other_ammo"));
    }
}
