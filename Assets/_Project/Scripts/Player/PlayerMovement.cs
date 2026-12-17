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
        [Header("Движение")]
        [SerializeField] private float moveSpeed = 5f;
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

        /// <summary>Множитель скорости (навык «Выносливость» в рейде). По умолчанию 1.</summary>
        public float SpeedMultiplier { get; set; } = 1f;

        /// <summary>Направление движения в мире (длина 0..1).</summary>
        public Vector3 MoveDirection { get; private set; }

        public bool IsMoving => MoveDirection.sqrMagnitude > 0.0001f;

        /// <summary>
        /// Куда смотреть вместо направления бега (прицел). Vector3.zero — смотреть по ходу движения.
        /// </summary>
        public Vector3 LookDirectionOverride { get; set; }

        /// <summary>Отбросить героя (м/с по горизонтали). Используют боссы (топот).</summary>
        public void AddImpulse(Vector3 velocity)
        {
            velocity.y = 0f;
            impulse += velocity;
        }

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            // 3D-модель героя (Resources/Skins/Skin_Hero — меню Survival Life → Models → Setup Skins); нет — капсула
            CharacterVisual.AttachFromResources(gameObject, CharacterVisual.HeroSkinPath);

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
        }

        private void OnEnable() => moveAction.Enable();

        private void OnDisable() => moveAction.Disable();

        private void OnDestroy() => moveAction.Dispose();

        private void Update()
        {
            Vector2 input = Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f);
            MoveDirection = InputToWorld(input);

            Vector3 look = LookDirectionOverride.sqrMagnitude > 0.0001f ? LookDirectionOverride : MoveDirection;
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

            Vector3 velocity = MoveDirection * (moveSpeed * SpeedMultiplier) + impulse + Vector3.up * verticalVelocity;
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
