using SurvivalLife.Visual;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Гость базы, который приходит и ждёт: Торговец у фургона (<see cref="TraderController"/>), гонец рейдеров у ворот
    /// (<see cref="RaiderController"/>). Объект включают, пока гость здесь. Каждое появление — выходит из точки
    /// startPoint, идёт к standPoint и встаёт лицом туда, куда задано (standYaw). Дальше просто стоит: покой без
    /// поворотов (по сторонам не крутится). Вид — 3D-модель из скина, нет модели — остаётся капсула. Боя нет.
    /// Точки — в координатах родителя.
    /// </summary>
    public class ArrivingFigure : MonoBehaviour
    {
        [SerializeField] private CharacterSkin skin;

        [Header("Путь (в координатах родителя)")]
        [Tooltip("Откуда выходит (Торговец — от кабины, гонец — с дороги)")]
        [SerializeField] private Vector3 startPoint = new Vector3(-2.1f, 0f, 1.9f);
        [Tooltip("Где стоит и ждёт")]
        [SerializeField] private Vector3 standPoint = new Vector3(-2.5f, 0f, -0.6f);
        [Tooltip("Куда смотрит, пока ждёт (поворот по Y в координатах родителя)")]
        [SerializeField] private float standYaw = -60f;

        [Tooltip("Под клип ходьбы: runSpeed скина / 2")]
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
            transform.localPosition = startPoint;
            Vector3 way = standPoint - startPoint;
            way.y = 0f;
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
            // Встал — один раз развернулся и больше не крутится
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
        public void SetupInEditor(CharacterSkin figureSkin, Vector3 start, Vector3 stand, float yaw, float speed)
        {
            skin = figureSkin;
            startPoint = start;
            standPoint = stand;
            standYaw = yaw;
            walkSpeed = speed;
        }
#endif
    }
}