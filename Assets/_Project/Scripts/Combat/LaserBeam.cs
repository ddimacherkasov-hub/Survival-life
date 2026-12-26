using UnityEngine;

namespace SurvivalLife.Combat
{
    /// <summary>
    /// Луч лазерного целеуказателя: тонкая красная линия от прибора до первого препятствия.
    /// Только вид — точность даёт сам обвес (<see cref="Items.AttachmentMods"/>). Стоит на модели AttLaser.
    /// </summary>
    [RequireComponent(typeof(LineRenderer))]
    public class LaserBeam : MonoBehaviour
    {
        [SerializeField] private float length = 14f;
        [Tooltip("Откуда выходит луч, в осях прибора")]
        [SerializeField] private Vector3 lens = new Vector3(0f, -0.021f, 0.06f);

        private LineRenderer line;

        public void SetLens(Vector3 point) => lens = point;

        private void Awake() => line = GetComponent<LineRenderer>();

        // После позы оружия: иначе луч отстаёт от ствола на кадр
        private void LateUpdate()
        {
            Vector3 from = transform.TransformPoint(lens);
            Vector3 forward = transform.forward;
            bool hit = Physics.Raycast(from, forward, out RaycastHit wall, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Vector3 to = hit ? wall.point : from + forward * length;
            line.SetPosition(0, from);
            line.SetPosition(1, to);
        }
    }
}
