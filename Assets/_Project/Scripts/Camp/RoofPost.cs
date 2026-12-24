using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>Место стрелка на модели постройки (площадка вышки): точка — середина, по ней ходит <see cref="TowerSniper"/>.</summary>
    public class RoofPost : MonoBehaviour
    {
        [Tooltip("Насколько можно отойти от середины: X и Z модели (м)")]
        [SerializeField] private Vector2 reach = new Vector2(1f, 0.6f);

        /// <summary><see cref="reach"/> в осях мира с учётом масштаба (модель повёрнута по 90°).</summary>
        public Vector2 WorldReach
        {
            get
            {
                Vector3 size = transform.TransformVector(new Vector3(reach.x, 0f, reach.y));
                return new Vector2(Mathf.Abs(size.x), Mathf.Abs(size.z));
            }
        }

#if UNITY_EDITOR
        public void SetReachInEditor(Vector2 value) => reach = value;
#endif
    }
}
