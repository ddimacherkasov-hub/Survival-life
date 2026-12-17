using UnityEngine;

namespace SurvivalLife.Core
{
    /// <summary>Главное меню: красный огонёк на радиовышке мигает (объект включается и выключается).</summary>
    public class MenuBlink : MonoBehaviour
    {
        [SerializeField] private GameObject target;
        [SerializeField] private float period = 1.6f;
        [Range(0f, 1f)] [SerializeField] private float onFraction = 0.35f;

        private void Update()
        {
            if (target != null)
            {
                target.SetActive(Mathf.Repeat(Time.unscaledTime, period) < period * onFraction);
            }
        }
    }
}
