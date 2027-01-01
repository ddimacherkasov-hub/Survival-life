using SurvivalLife.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using SurvivalLife.Visual;

namespace SurvivalLife.Player
{
    /// <summary>
    /// Движение героя по земле относительно изометрической камеры.
    /// Ввод: WASD / стрелки / левый стик геймпада / экранный стик (он эмулирует левый стик геймпада).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMovement : MonoBehaviour
    {
        /// <summary>Обычная скорость героя, м/с (для сравнения в дневнике там, где героя на сцене нет).</summary>
        public const float DefaultSpeed = 5f;

        [Header("Движение")]
        [SerializeField] private float moveSpeed = DefaultSpeed;
        [Tooltip("Градусов в секунду")]
        [SerializeField] private float rotationSpeed = 720f;
        [SerializeField] private float gravity = -20f;

        [Header("Ссылки")]
        [Tooltip("Если пусто — берётся Camera.main")]
        [SerializeField] private Transform cameraTransform;

        private CharacterController controller;
        private InputAction moveAction;
        private float verticalVelocity;
        private Vector3 impulse;
        private bool backpedal; // отступает лицом к цели

        /// <summary>Множитель скорости (навык «Выносливость» в рейде). По умолчанию 1.</summary>
        public float SpeedMultiplier { get; set; } = 1f;

        /// <summary>Доля скорости, пока руки заняты тяжёлым: режет бензопилой.</summary>
        public float WorkSpeed { get; set; } = 1f;

        /// <summary>Что-то мешает бежать (спасательный круг Паромщика): доля скорости, 1 — ничего.</summary>
        public float Snare { get; set; } = 1f;

        /// <summary>Несёт тяжёлое в руках (<see cref="Raid.HeavyLoad"/>): доля скорости, 1 — руки свободны.</summary>
        public float Burden { get; set; } = 1f;

        /// <summary>Болотники Лукаса: мелкая вода не замедляет.</summary>
        public bool Waders { get; set; }

        /// <summary>Доля от обычного, с болотниками меньше: громкость плеска и ожог от луж под ногами.</summary>
        public float PuddleShare { get; set; } = 1f;

        /// <summary>Направление движения в мире (длина 0..1).</summary>
        public Vector3 MoveDirection { get; private set; }

        public bool IsMoving => MoveDirection.sqrMagnitude > 0.0001f;

        /// <summary>
        /// Прицел разворачивает героя на месте и во время стрельбы.
        /// </summary>
        public Vector3 LookDirectionOverride { get; set; }
        public bool CombatAim { get; set; }

        /// <summary>Отбросить героя (м/с по горизонтали). Используют боссы (топот).</summary>
        public void AddImpulse(Vector3 velocity)
        {
            velocity.y = 0f;
            impulse += velocity;
        }

        // Его держат (зомби из машины)
        private Vector3 holdPoint;
        private float heldUntil;

        /// <summary>Героя держат: ходить нельзя, стрелять и бить можно. Подтягивает к <paramref name="point"/>.</summary>
        public bool IsHeld => Time.time < heldUntil;

        public void Hold(Vector3 point, float seconds)
        {
            holdPoint = point;
            heldUntil = Time.time + seconds;
        }

        public void Release() => heldUntil = 0f;

        /// <summary>Скорость бега без навыков и замедлений.</summary>
        public float BaseSpeed => moveSpeed;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            var skin = Resources.Load<CharacterSkin>("Skins/Skin_RaidHero");
            if (skin == null) skin = Resources.Load<CharacterSkin>(CharacterVisual.HeroSkinPath);
            CharacterVisual.Attach(gameObject, skin);

            if (cameraTransform == null && Camera.main != null)
            {
                cameraTransform = Camera.main.transform;
            }

            moveAction = new InputAction("Move", InputActionType.Value);
            moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow")
                .With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow")
                .With("Right", "<Keyboard>/rightArrow");
            moveAction.AddBinding("<Gamepad>/leftStick");
            KeyBindings.Track(moveAction);
        }

        private void OnEnable() => moveAction.Enable();

        private void OnDisable() => moveAction.Disable();

        private void OnDestroy() => moveAction.Dispose();

        private void Update()
        {
            Vector2 input = Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f);
            MoveDirection = IsHeld ? Vector3.zero : InputToWorld(input);

            Vector3 look = IsMoving ? MoveDirection : LookDirectionOverride;
            if (CombatAim && IsMoving && LookDirectionOverride.sqrMagnitude > .0001f)
            {
                var aim = LookDirectionOverride.normalized;
                // Ровно вбок от цели — не дёргаться между «лицом» и «спиной»: сторона меняется с запасом
                float ahead = Vector3.Dot(aim,MoveDirection.normalized);
                backpedal = backpedal ? ahead < .2f : ahead < -.2f;
                var step = backpedal ? -MoveDirection : MoveDirection;
                look = Vector3.RotateTowards(aim,step.normalized,Mathf.Deg2Rad*48f,0);
            }
            look.y = 0f;
            if (look.sqrMagnitude > 0.0001f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(look, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation, targetRotation, rotationSpeed * Time.deltaTime);
            }

            if (controller.isGrounded && verticalVelocity < 0f)
            {
                verticalVelocity = -2f;
            }
            verticalVelocity += gravity * Time.deltaTime;

            // Толчок (отбрасывание боссом) — быстро затухает
            impulse = Vector3.MoveTowards(impulse, Vector3.zero, 25f * Time.deltaTime);

            Vector3 velocity = MoveDirection * (moveSpeed * SpeedMultiplier * WorkSpeed * Snare * Burden * (Waders ? 1f : Raid.FloodWater.SpeedAt(transform.position))) + impulse + Vector3.up * verticalVelocity;
            if (IsHeld)
            {
                Vector3 pull = holdPoint - transform.position;
                pull.y = 0f;
                velocity += Vector3.ClampMagnitude(pull * 8f, 4f);
            }
            controller.Move(velocity * Time.deltaTime);
        }

        /// <summary>Переводит ввод (x, y) в направление на земле относительно камеры.</summary>
        private Vector3 InputToWorld(Vector2 input)
        {
            if (cameraTransform == null)
            {
                return new Vector3(input.x, 0f, input.y);
            }

            Vector3 forward = cameraTransform.forward;
            forward.y = 0f;
            forward.Normalize();

            Vector3 right = cameraTransform.right;
            right.y = 0f;
            right.Normalize();

            return right * input.x + forward * input.y;
        }
    }
}
