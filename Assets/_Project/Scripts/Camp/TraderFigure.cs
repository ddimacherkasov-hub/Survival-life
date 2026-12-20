using SurvivalLife.Visual;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Торговец у фургона (живёт внутри фургона <see cref="TraderController"/>: виден, пока тот у ворот).
    /// Фургон приехал — выходит из кабины, идёт к навесу и встаёт лицом к воротам. Дальше просто стоит и ждёт:
    /// покой без поворотов (по сторонам не крутится). Вид — 3D-модель (скин Data/Skins/Skin_trader), нет модели —
    /// остаётся капсула. Атак и попаданий нет.
    /// </summary>
    public class TraderFigure : MonoBehaviour
    {
        [SerializeField] private CharacterSkin skin;

        [Header("Путь (в координатах фургона)")]
        [Tooltip("Где появляется — у двери кабины")]
        [SerializeField] private Vector3 doorPoint = new Vector3(-2.1f, 0f, 1.9f);
        [Tooltip("Где стоит и ждёт — перед навесом (под ним шляпа не влезает)")]
        [SerializeField] private Vector3 standPoint = new Vector3(-2.5f, 0f, -0.6f);
        [Tooltip("Куда смотрит, пока ждёт (поворот по Y в координатах фургона)")]
        [SerializeField] private float standYaw = -60f;

        [Tooltip("Под клип ходьбы: Skin_trader.runSpeed / 2")]
        [SerializeField] private float walkSpeed = 1.6f;
        [Tooltip("Градусов в секунду")]
        [SerializeField] private float turnSpeed = 240f;

        private bool walking;

        private void Awake()
        {
            CharacterVisual.Attach(gameObject, skin);
        }

        private void OnEnable()
        {
            // Каждый приезд — снова выходит из кабины
            transform.localPosition = doorPoint;
            Vector3 way = standPoint - doorPoint;
            transform.localRotation = way.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(way) : StandRotation;
            walking = true;
        }

        private Quaternion StandRotation => Quaternion.Euler(0f, standYaw, 0f);

        private void Update()
        {
            if (walking)
            {
                Vector3 to = standPoint - transform.localPosition;
                to.y = 0f;
                float step = walkSpeed * Time.deltaTime;
                if (to.magnitude <= step)
                {
                    transform.localPosition = standPoint;
                    walking = false;
                }
                else
                {
                    transform.localPosition += to.normalized * step;
                    Turn(Quaternion.LookRotation(to));
                }
                return;
            }
            // Встал — один раз развернулся к воротам и больше не крутится
            if (transform.localRotation != StandRotation)
            {
                Turn(StandRotation);
            }
        }

        private void Turn(Quaternion target)
        {
            transform.localRotation = Quaternion.RotateTowards(transform.localRotation, target, turnSpeed * Time.deltaTime);
        }

#if UNITY_EDITOR
        public void SetupInEditor(CharacterSkin traderSkin, Vector3 door, Vector3 stand, float yaw)
        {
            skin = traderSkin;
            doorPoint = door;
            standPoint = stand;
            standYaw = yaw;
        }
#endif
    }
}
