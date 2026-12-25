using SurvivalLife.Combat;
using SurvivalLife.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Что выбрано для броска и сколько осталось: «Граната ×2». Когда на экране есть панель предметов
    /// (<see cref="ItemBarHud"/>), надпись не нужна и прячется.
    /// </summary>
    public class ThrowableHud : MonoBehaviour
    {
        [SerializeField] private GrenadeThrower thrower;
        [SerializeField] private Text text;

        private void OnEnable()
        {
            if (thrower != null)
            {
                thrower.SelectionChanged += Refresh;
            }
            Refresh();
        }

        private bool replaced;

        /// <summary>Выбранный бросок теперь показывает панель предметов.</summary>
        public void Hide()
        {
            replaced = true;
            Refresh();
        }

        private void Start()
        {
            // С экранными кнопками на этом месте рюкзак — надпись встаёт левее него
            if (text != null && FindAnyObjectByType<TouchControlsVisibility>() != null)
            {
                text.rectTransform.anchoredPosition += new Vector2(-165f, 0f);
            }
            Refresh();
        }

        private void OnDisable()
        {
            if (thrower != null)
            {
                thrower.SelectionChanged -= Refresh;
            }
        }

        private void Refresh()
        {
            if (thrower == null || text == null)
            {
                return;
            }

            int count = thrower.SelectedCount;
            text.enabled = !replaced && thrower.SelectedItem != null && count > 0;
            if (text.enabled)
            {
                text.text = Loc.Get(thrower.SelectedItem.nameKey) + "  ×" + count;
            }
        }
    }
}
