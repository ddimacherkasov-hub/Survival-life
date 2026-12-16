using SurvivalLife.Combat;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Счётчик патронов «в магазине / в запасе» и полоска перезарядки.
    /// </summary>
    public class AmmoHud : MonoBehaviour
    {
        [SerializeField] private PlayerShooter shooter;
        [SerializeField] private Text ammoText;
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

            reloadBar.enabled = shooter.IsReloading;
            reloadBar.fillAmount = shooter.ReloadProgress;
        }

        private void Refresh()
        {
            if (shooter == null || ammoText == null)
            {
                return;
            }

            ammoText.text = shooter.AmmoInMagazine + " / " + shooter.ReserveAmmo;
            ammoText.color = shooter.AmmoInMagazine > 0 ? normalColor : emptyColor;
        }
    }
}
