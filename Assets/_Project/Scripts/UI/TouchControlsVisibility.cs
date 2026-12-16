using UnityEngine;
using UnityEngine.InputSystem;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Прячет экранные кнопки/стик на ПК без сенсорного экрана.
    /// В редакторе по умолчанию показывает их, чтобы можно было тестировать мышкой.
    /// </summary>
    public class TouchControlsVisibility : MonoBehaviour
    {
        [SerializeField] private bool showInEditor = true;

        private void Awake()
        {
            bool show = Application.isMobilePlatform
                        || Touchscreen.current != null
                        || (Application.isEditor && showInEditor);

            gameObject.SetActive(show);
        }
    }
}
