using SurvivalLife.Visual;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Снайпер на сторожевой вышке: стоит на площадке достроенной вышки, днём осматривается и иногда смотрит в прицел, в бою
    /// (<see cref="NightBattleView"/>) целится и стреляет за вышку. Только вид — это не выживший: не ест, не занимает кровать,
    /// в сохранение не пишется, урон и патроны считает расчёт обороны. Вышка сломана, её нет или нет модели — снайпера нет.
    /// </summary>
    [DefaultExecutionOrder(30)] // после CampController
    public partial class TowerSniper : MonoBehaviour
    {
        [SerializeField] private CampController camp;
        [SerializeField] private SurvivorLooks looks;
        [SerializeField] private float checkInterval = 0.5f;
        [Tooltip("Как далеко от середины площадки подходит к краю, в сторону которого смотрит: X — вдоль участка, Y — поперёк (м). У модели вышки — своё (RoofPost)")]
        [SerializeField] private Vector2 edge = new Vector2(1.6f, 0.9f);
        [Tooltip("Поворот: спокойно и в бою (градусов в секунду)")]
        [SerializeField] private Vector2 turnSpeed = new Vector2(80f, 200f);
        [Tooltip("Сколько стоит и смотрит в одну сторону (с)")]
        [SerializeField] private Vector2 lookTime = new Vector2(6f, 12f);
        [Tooltip("Насколько отворачивается от дороги, когда осматривается (градусы)")]
        [SerializeField] private float lookSpread = 80f;
        [Tooltip("Как часто смотрит в прицел, а не просто вдаль")]
        [Range(0f, 1f)] [SerializeField] private float scopeChance = 0.3f;

        private const float AimHold = 3f;       // не опускает винтовку столько секунд после последней цели
        private const float RaiseTime = 0.35f;  // вскидывает
        private const float OnTarget = 4f;      // градусов до цели, когда уже можно стрелять
        private const float AtEdge = 0.35f;     // метров до своего места у перил, когда уже можно стрелять
        private const float MaxPitch = 48f;     // ниже не наклоняется
        private const float BoreHeight = 0.52f; // ствол выше поясницы на столько (м)
        private const float ScopeDistance = 28f;
        [NoAutoStaticsCleanup] private static readonly string[] SpineBones = { "Spine", "Spine1", "Spine2" };

        private GameObject figure;
        private CharacterVisual visual;
        private Transform muzzle;
        private readonly Transform[] spine = new Transform[3];
        private readonly Quaternion[] spinePose = new Quaternion[3];  // как поставил аниматор
        private readonly Quaternion[] spineBent = new Quaternion[3];  // после наклона к цели
        private BuildingLot tower;
        private float nextCheck;
        private float yaw;
        private float yawVelocity;
        private float lookYaw;
        private float nextLook;
        private bool scope;
        private Vector3 target;
        private float aimUntil;
        private float raisedAt;
        private bool aiming;
        private float pitch;
        private float pitchVelocity;
        private float aimWeight;
        private float legs;
        private Vector3 stand;
        private Vector3 standVelocity;

        /// <summary>Фигура снайпера; null — ещё не появлялась.</summary>
        public GameObject Figure => figure;
        /// <summary>Стоит на вышке прямо сейчас.</summary>
        public bool OnDuty => figure != null && figure.activeSelf && tower != null;
        /// <summary>Конец ствола — отсюда вспышка и пуля.</summary>
        public Vector3 Barrel => muzzle.position;

        /// <summary>Это её вышка — стреляет она, а не сама постройка?</summary>
        public bool Holds(Transform lot) => OnDuty && tower.transform == lot;

        /// <summary>Бой, каждый кадр: держит точку на мушке. true — винтовка поднята и наведена, можно стрелять.</summary>
        public bool Aim(Vector3 point)
        {
            if (!aiming)
            {
                raisedAt = Time.time + RaiseTime;
                aiming = true;
            }
            target = point;
            aimUntil = Time.time + AimHold;
            scope = false;
            return Time.time >= raisedAt && Mathf.Abs(Mathf.DeltaAngle(yaw, YawTo(point))) < OnTarget &&
                   Mathf.Abs(pitch - PitchTo(point)) < OnTarget &&
                   (stand - EdgeTo(YawTo(point))).sqrMagnitude < AtEdge * AtEdge; // дошла до перил — пуля идёт над ними
        }

        /// <summary>Выстрел: отдача, потом сама передёргивает затвор.</summary>
        public void Fire() => visual.Action("Fire", 1f);

        private void Update()
        {
            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + checkInterval;
                Check();
            }
            if (!OnDuty)
            {
                return;
            }
            tower.HideBarrels(); // ствол-заглушка на крыше — это и есть её винтовка
            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }
            Look();
            float goal = aiming ? YawTo(target) : lookYaw;
            bool battle = aiming && !scope;
            yaw = Mathf.SmoothDampAngle(yaw, goal, ref yawVelocity, battle ? 0.12f : 0.45f, battle ? turnSpeed.y : turnSpeed.x, dt);
            stand = Vector3.SmoothDamp(stand, EdgeTo(yaw), ref standVelocity, battle ? 0.25f : 0.4f, battle ? 2.2f : 1.5f, dt);
            figure.transform.SetPositionAndRotation(tower.PostCenter + stand, Quaternion.Euler(0f, yaw, 0f));

            pitch = Mathf.SmoothDampAngle(pitch, aiming ? PitchTo(target) : 0f, ref pitchVelocity, 0.15f, 240f, dt);
            aimWeight = Mathf.MoveTowards(aimWeight, aiming ? 1f : 0f, dt / RaiseTime);
            visual.SetFlag("Aim", aiming);
            // Поворачивается и отходит — переступает, а не скользит
            float moving = Mathf.Clamp01(Mathf.Max(Mathf.Abs(yawVelocity) / 45f, standVelocity.magnitude / 0.4f) - 0.15f);
            legs = Mathf.MoveTowards(legs, moving, dt * 5f);
            if (visual.Animator.layerCount > 1)
            {
                visual.Animator.SetLayerWeight(1, legs);
            }
        }

        /// <summary>Наклон к цели: гнётся спина, руки и винтовка едут вместе с ней, поэтому хват не меняется.</summary>
        private void LateUpdate()
        {
            if (!OnDuty)
            {
                return;
            }
            float bend = pitch * Mathf.SmoothStep(0f, 1f, aimWeight) / spine.Length;
            Vector3 across = figure.transform.right;
            for (int i = 0; i < spine.Length; i++)
            {
                if (spine[i] == null)
                {
                    return;
                }
                // Аниматор в этом кадре позу не ставил (пауза) — берём прежнюю, иначе наклон накопится
                if (spine[i].localRotation != spineBent[i])
                {
                    spinePose[i] = spine[i].localRotation;
                }
                spine[i].localRotation = spinePose[i];
                spine[i].rotation = Quaternion.AngleAxis(bend, across) * spine[i].rotation;
                spineBent[i] = spine[i].localRotation;
            }
        }

        /// <summary>Спокойный пост: смотрит то на дорогу, то по сторонам, иногда в прицел.</summary>
        private void Look()
        {
            if (aiming && Time.time >= aimUntil)
            {
                aiming = scope = false;
                nextLook = Time.time + Random.Range(1f, 2f);
            }
            if (aiming || Time.time < nextLook)
            {
                return;
            }
            nextLook = Time.time + Random.Range(lookTime.x, lookTime.y);
            lookYaw = Outward + Random.Range(-lookSpread, lookSpread);
            if (Random.value < scopeChance)
            {
                scope = aiming = true;
                target = tower.Center + Quaternion.Euler(0f, lookYaw, 0f) * Vector3.forward * ScopeDistance;
                aimUntil = Time.time + Random.Range(3.5f, 5.5f);
            }
        }

        /// <summary>Наружу от лагеря — туда, где дорога.</summary>
        private float Outward
        {
            get
            {
                Vector3 at = tower.Center;
                return Mathf.Abs(at.x) > Mathf.Abs(at.z) ? (at.x > 0f ? 90f : -90f) : (at.z > 0f ? 0f : 180f);
            }
        }

        /// <summary>Место у края площадки с той стороны, куда смотрит.</summary>
        private Vector3 EdgeTo(float direction)
        {
            Vector3 toEdge = Quaternion.Euler(0f, direction, 0f) * Vector3.forward;
            Vector2 reach = tower.PostReach(edge);
            return new Vector3(toEdge.x * reach.x, 0f, toEdge.z * reach.y);
        }

        private float YawTo(Vector3 point)
        {
            Vector3 to = point - figure.transform.position;
            return Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
        }

        private float PitchTo(Vector3 point)
        {
            Vector3 to = point - spine[0].position;
            float flat = new Vector2(to.x, to.z).magnitude;
            float lift = Mathf.Asin(Mathf.Clamp(BoreHeight / Mathf.Max(1f, to.magnitude), 0f, 0.5f)); // ствол выше оси наклона
            return Mathf.Clamp((Mathf.Atan2(-to.y, flat) + lift) * Mathf.Rad2Deg, -20f, MaxPitch);
        }

        private void Check()
        {
            BuildingLot found = FindTower();
            if (found == null)
            {
                tower = null;
                if (figure != null)
                {
                    figure.SetActive(false);
                }
                return;
            }
            if (figure == null && !Build())
            {
                return;
            }
            if (tower != found || !figure.activeSelf)
            {
                tower = found;
                yaw = lookYaw = Outward;
                yawVelocity = pitch = pitchVelocity = aimWeight = legs = 0f;
                aiming = scope = false;
                stand = standVelocity = Vector3.zero;
                nextLook = Time.time + Random.Range(2f, 5f);
                figure.transform.SetPositionAndRotation(tower.PostCenter, Quaternion.Euler(0f, yaw, 0f));
                figure.SetActive(true);
            }
        }

        private bool Build()
        {
            CharacterSkin skin = looks != null ? looks.towerSniper : null;
            if (skin == null || skin.model == null)
            {
                return false;
            }
            figure = new GameObject("TowerSniper");
            figure.transform.SetParent(transform, false);
            visual = CharacterVisual.Attach(figure, skin);
            foreach (Transform bone in figure.GetComponentsInChildren<Transform>(true))
            {
                int part = System.Array.IndexOf(SpineBones, bone.name);
                if (part >= 0)
                {
                    spine[part] = bone;
                }
                else if (bone.name == "Muzzle")
                {
                    muzzle = bone;
                }
            }
            // Наклон и винтовка уводят её далеко от места в файле модели: без этого у края экрана она пропадала бы
            foreach (SkinnedMeshRenderer part in figure.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                part.updateWhenOffscreen = true;
            }
            return true;
        }

        private BuildingLot FindTower()
        {
            if (camp == null)
            {
                return null;
            }
            foreach (BuildingLot lot in camp.Lots)
            {
                if (!lot.IsEmpty && lot.Level > 0 && lot.Building.id == CampController.WatchtowerId && !camp.IsBroken(lot))
                {
                    return lot;
                }
            }
            return null;
        }

#if UNITY_EDITOR
        public void SetupInEditor(CampController controller, SurvivorLooks survivorLooks)
        {
            camp = controller;
            looks = survivorLooks;
        }
#endif
    }
}
