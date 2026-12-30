using SurvivalLife.Combat;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Название оружия в руках, счётчик патронов «в магазине / в запасе» и полоска перезарядки.
    /// </summary>
    public class AmmoHud : MonoBehaviour
    {
        [SerializeField] private PlayerShooter shooter;
        [SerializeField] private Text ammoText;
        [Tooltip("Название оружия (необязательно)")]
        [SerializeField] private Text weaponText;
        [Tooltip("Image с Image Type = Filled")]
        [SerializeField] private Image reloadBar;
        [SerializeField] private Color normalColor = Color.white;
        [SerializeField] private Color emptyColor = new Color(1f, 0.35f, 0.3f);

        private void OnEnable()
        {
            if (shooter != null)
            {
                shooter.AmmoChanged += Refresh;
            }
            Refresh();
        }

        private void Start()
        {
            WeaponSlotsHud.Install(transform, shooter);
            ItemBarHud.Install(transform, shooter);
            PickupFeed.Install(transform, shooter);
            AimCursor.Install(shooter);
            AmmoSwapHud.Install(ammoText, shooter);
            // Герой мог проинициализироваться позже HUD — обновим ещё раз
            Refresh();
        }

        private void OnDisable()
        {
            if (shooter != null)
            {
                shooter.AmmoChanged -= Refresh;
            }
        }

        private void Update()
        {
            if (reloadBar == null || shooter == null)
            {
                return;
            }

            // Та же полоска показывает и заряд «Гвоздя»
            reloadBar.enabled = shooter.IsReloading || shooter.RailProgress > 0f;
            reloadBar.fillAmount = shooter.IsReloading ? shooter.ReloadProgress : shooter.RailProgress;
        }

        private void Refresh()
        {
            if (shooter == null || ammoText == null)
            {
                return;
            }

            ammoText.text = shooter.AmmoInMagazine + " / " + shooter.ReserveAmmo;
            ammoText.color = shooter.AmmoInMagazine > 0 ? normalColor : emptyColor;

            if (weaponText != null)
            {
                WeaponData weapon = shooter.Weapon;
                string weaponName = weapon != null ? Loc.Get(weapon.nameKey) : string.Empty;
                int count = shooter.Weapons.Count;
                string text = count > 1
                    ? weaponName + "  (" + (shooter.CurrentWeaponIndex + 1) + "/" + count + ")"
                    : weaponName;

                // Чем стреляет сейчас: особые патроны в магазине. Выбрал другие, но ещё не дозарядил — что пойдёт следом
                ItemData next = shooter.CurrentAmmoItem;
                ItemData loaded = shooter.AmmoInMagazine > 0 ? shooter.LoadedAmmoItem : next;
                if (weapon != null && loaded != null && loaded != weapon.ammoItem)
                {
                    text += "\n" + Loc.Get(loaded.nameKey);
                }
                if (weapon != null && next != null && loaded != next)
                {
                    text += "\n" + Loc.Format("ui.ammo.next", Loc.Get(next.nameKey));
                }
                weaponText.text = text;
            }
        }
    }
}
