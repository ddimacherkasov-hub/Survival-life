using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Items;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.Visual
{
    /// <summary>
    /// 3D-модель персонажа поверх «кубиков»: ставит модель из <see cref="CharacterSkin"/> ступнями на землю нужного роста,
    /// прячет кубики (коллайдеры и хитбоксы остаются — стрельба и баланс не меняются) и ведёт аниматор:
    /// скорость и направление движения — сама по перемещению, удар/выстрел/перезарядка/бросок — по вызовам ИИ и героя,
    /// реакция на попадание — сама по урону, смерть — <see cref="PlayDeath"/>.
    /// Нет модели в скине — ничего не делает, остаются кубики.
    /// Параметры аниматора (меню Survival Life → Models → Build Animators): Speed, MoveX, MoveZ, Attack, Hit, Shoot,
    /// Reload, Throw, Dead. Каких-то нет в своём аниматоре — просто не задаются.
    /// </summary>
    public class CharacterVisual : MonoBehaviour
    {
        public const string ZombieControllerPath = "Animators/AC_Zombie";
        public const string HumanControllerPath = "Animators/AC_Human";
        public const string HeroSkinPath = "Skins/Skin_Hero";
        /// <summary>Состояние покоя слоя действий без своего клипа (зомби): Build Animators даёт слою вес 0.</summary>
        public const string EmptyActionState = "Empty";

        private const float HitInterval = 0.4f;
        private const float Smoothing = 10f;
        private const float MaxMoveRate = 2.5f; // во сколько раз можно ускорить ходьбу/бег (MoveRate)
        private const float ActionsFade = 0.1f;   // за сколько секунд слой действий включается и гаснет
        private const float ActionsFadeOutAt = 0.7f; // с какой доли клипа удара/попадания начинать гасить

        private Animator animator;
        public SidearmPose Sidearm { get; private set; }
        private CharacterSkin activeSkin;
        private int strideId;
        private CombatStride combatStride;
        private PlayerShooter shooter;
        private SurvivalLife.Player.PlayerMovement player;

        private void LateUpdate()
        {
            // At base there is no shooter to apply the stride before the weapon pose.
            if (combatStride != null && !shooter) ApplyCombatStride();
        }

        public void ApplyCombatStride()
        {
            if (!dead && Time.deltaTime > 0) combatStride?.Apply();
        }
        private Transform model;
        private Transform held;
        private MagazineSwap magazine; // съёмный магазин «Гвоздя»
        private HeroWear wear; // броня на герое

        /// <summary>Насколько броня толще обычной одежды на спине, в метрах.</summary>
        public float BackGap => wear ? wear.Back : 0f;
        private HeroHands hands; // новые кисти героя, у остальных людей нет
        private DrumSpin drum; // барабан гранатомёта, у остальных стволов нет
        private Transform heldLeft;
        private Health health;
        private Vector3 lastPosition;
        private Vector2 move;
        private float speed;
        private float runSpeed = 4f;
        private float nextHit;
        private bool dead;
        // Слой действий с пустым покоем (зомби): у Humanoid пустое состояние с весом 1 ставит верх тела в нейтральную
        // позу мышц вместо ходьбы — поэтому вес слоя 0 и поднимается только на время удара/попадания.
        private bool fadeActions;
        private int emptyActionHash;
        private float actionsWeight;
        private float actionsHoldUntil;

        private int speedId;
        private int moveRateId;
        private int moveXId;
        private int moveZId;
        private int attackId;
        private int screamId;
        private int screamRateId;
        private int hitId;
        private int shootId;
        private int reloadId;
        private int throwId;
        private int deadId;
        private readonly System.Collections.Generic.HashSet<int> parameters = new System.Collections.Generic.HashSet<int>();

        public Animator Animator => animator;
        public Transform Model => model;
        public bool IsDead => dead;
        public CharacterSkin Skin => activeSkin;

        /// <summary>Повесить модель на персонажа. null — скина/модели нет (остаются кубики).</summary>
        public static CharacterVisual Attach(GameObject root, CharacterSkin skin, float bodyScale = 1f)
        {
            if (root == null || skin == null || skin.model == null)
            {
                return null;
            }
            if (root.TryGetComponent(out CharacterVisual existing))
            {
                return existing;
            }
            var visual = root.AddComponent<CharacterVisual>();
            visual.Build(skin, Mathf.Max(0.1f, bodyScale));
            return visual;
        }

        /// <summary>Скин из Resources (герой: <see cref="HeroSkinPath"/>).</summary>
        public static CharacterVisual AttachFromResources(GameObject root, string skinPath, float bodyScale = 1f) =>
            Attach(root, Resources.Load<CharacterSkin>(skinPath), bodyScale);

        private void Build(CharacterSkin skin, float bodyScale)
        {
            activeSkin = skin;
            health = GetComponent<Health>();
            HideProtoParts(skin.keepParts);

            float feet = FeetOffset();
            GameObject instance = Instantiate(skin.model, transform);
            instance.name = "Model";
            model = instance.transform;
            model.localPosition = new Vector3(0f, feet, 0f);
            model.localRotation = Quaternion.Euler(0f, skin.yawOffset, 0f);
            model.localScale = Vector3.one;
            ApplyMaterials(instance, skin.materials);
            float height = skin.height * bodyScale;
            if (!skin.fitStandingMesh || !FitStandingMesh(height, feet))
                FitToHeight(height, feet);

            // Пули и лучи видимости упираются только в коллайдеры «кубиков»
            foreach (Collider c in instance.GetComponentsInChildren<Collider>(true))
            {
                Destroy(c);
            }

            animator = instance.GetComponentInChildren<Animator>();
            if (animator == null)
            {
                animator = instance.AddComponent<Animator>();
            }
            animator.applyRootMotion = false; // двигают NavMeshAgent и CharacterController
            animator.cullingMode = skin.fitStandingMesh ? AnimatorCullingMode.AlwaysAnimate : AnimatorCullingMode.CullUpdateTransforms;
            RuntimeAnimatorController controller = skin.controller != null
                ? skin.controller
                : Resources.Load<RuntimeAnimatorController>(skin.kind == SkinKind.Human ? HumanControllerPath : ZombieControllerPath);
            animator.runtimeAnimatorController = controller;
            CacheParameters();
            emptyActionHash = Animator.StringToHash(EmptyActionState);
            fadeActions = animator.layerCount > 1 &&
                          (animator.HasState(1, emptyActionHash) ||
                           animator.HasState(1, Animator.StringToHash(animator.GetLayerName(1) + "." + EmptyActionState)));
            if (fadeActions)
            {
                animator.SetLayerWeight(1, 0f);
            }
            if (strideId != 0 && animator.isHuman && TryGetComponent(out player))
            {
                TryGetComponent(out shooter);
                combatStride = new CombatStride(animator);
            }

            runSpeed = skin.runSpeed * bodyScale;
            foreach (CharacterSkin.Attachment attachment in skin.attachments)
            {
                AttachToBone(attachment.prefab, attachment.bone, attachment.position, attachment.rotation, attachment.scale);
            }

            wear = HeroWear.On(animator, skin);
            lastPosition = transform.position;
            if (TryGetComponent(out HitFlash flash))
            {
                flash.Refresh(); // мигать при попадании должна модель
            }
            if (health != null)
            {
                health.Damaged += OnDamaged;
            }
        }

        private void OnDestroy()
        {
            if (health != null)
            {
                health.Damaged -= OnDamaged;
            }
        }

        // ---------- Команды от ИИ и героя ----------

        public void Attack() => Trigger(attackId);

        /// <summary>Попали и сдвинули с места (ночной бой на базе, там нет Health): вздрагивает, а сдвиг за шаг не считает.</summary>
        public void Flinch()
        {
            lastPosition = transform.position;
            if (Time.time < nextHit)
            {
                return;
            }
            nextHit = Time.time + HitInterval;
            Trigger(hitId);
        }

        public void Scream(float windup)
        {
            if (dead || screamId == 0 || !animator) return;
            // Крик достигает пика через секунду. В ярости ускоряем его вместе с предупреждением.
            if (screamRateId != 0) animator.SetFloat(screamRateId, 1f / Mathf.Max(.01f, windup));
            if (hitId != 0) animator.ResetTrigger(hitId);
            nextHit = Time.time + windup;
            if (!Again("Scream")) animator.SetTrigger(screamId); // визг сразу за криком — новый замах, а не хвост старого
        }

        public void Shoot()
        {
            Trigger(shootId);
            if (drum) drum.Step();
        }

        /// <param name="seconds">Сколько длится перезарядка: столько крутится барабан.</param>
        public void Reload(float seconds = 1.5f)
        {
            Trigger(reloadId);
            if (drum && !(hands && hands.LoadsDrum)) drum.Reload(seconds); // с новыми руками барабан откидывают и набивают по одной
            if (magazine) magazine.Reload(seconds);
        }

        public void Throw() => Trigger(throwId);

        /// <summary>
        /// Своё действие босса (аниматор из Survival Life → Models, BossModels): триггер <paramref name="name"/>.
        /// Пик клипа — на 1-й секунде, поэтому скорость (параметр name + "Rate") = 1 / windup: удар в анимации
        /// совпадает с ударом в игре, и в ярости, когда предупреждение короче. Нет такого параметра — ничего.
        /// </summary>
        public void Action(string name, float windup)
        {
            int id = Animator.StringToHash(name);
            if (dead || animator == null || !parameters.Contains(id))
            {
                return;
            }
            ActionRate(name, windup);
            if (!Again(name))
            {
                Trigger(id);
            }
        }

        /// <summary>
        /// Начать действие сразу, если оно ещё не доиграло (второй топот, вторая волна, второй веер) или идёт смена клипов
        /// (крюк сразу после рывка): в то же состояние аниматор сам не переходит, а во время смены триггер ждёт, и тело
        /// отставало бы от удара. false — ничего не мешает, хватит обычного триггера.
        /// </summary>
        public bool Again(string state)
        {
            if (dead || animator == null)
            {
                return false;
            }
            int id = Animator.StringToHash(state);
            for (int layer = 0; layer < animator.layerCount; layer++)
            {
                if (animator.HasState(layer, id) &&
                    (animator.IsInTransition(layer) || animator.GetCurrentAnimatorStateInfo(layer).shortNameHash == id))
                {
                    animator.CrossFadeInFixedTime(id, 0.08f, layer, 0f);
                    return true;
                }
            }
            return false;
        }

        /// <summary>Сменить скорость уже идущего действия: замах был коротким, а рука возвращается не спеша.</summary>
        public void ActionRate(string name, float windup)
        {
            int rate = Animator.StringToHash(name + "Rate");
            if (animator != null && parameters.Contains(rate))
            {
                animator.SetFloat(rate, 1f / Mathf.Max(0.01f, windup));
            }
        }

        /// <summary>Состояние, которое держится, пока флаг поднят (у Мясника — рывок и оглушение).</summary>
        public void SetFlag(string name, bool on)
        {
            int id = Animator.StringToHash(name);
            if (animator != null && parameters.Contains(id))
            {
                animator.SetBool(id, on);
            }
        }

        /// <summary>
        /// Анимация смерти. true — она есть (тело не надо класть поворотом, модель упадёт сама),
        /// false — анимации нет, пусть вызывающий кладёт тело по-старому.
        /// </summary>
        public bool PlayDeath()
        {
            if (animator == null || animator.runtimeAnimatorController == null)
            {
                return false;
            }
            dead = true;
            if (deadId != 0)
            {
                animator.SetBool(deadId, true);
            }
            if (animator.layerCount > 1)
            {
                animator.SetLayerWeight(1, 0f); // верх тела больше не стреляет и не дёргается
            }
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            return deadId != 0 && (animator.HasState(0, Animator.StringToHash("Death")) ||
                                   animator.HasState(0, Animator.StringToHash("Base Layer.Death")));
        }

        /// <summary>Оружие в руке (герой, рейдеры); null — убрать. Парное (узи) — второе зеркально в левой.</summary>
        /// <param name="attachments">Обвесы на стволе: модели встают в его точки Att_….</param>
        public void SetWeapon(WeaponData weapon, IReadOnlyList<ItemData> attachments = null)
        {
            if (hands) hands.Take(null, null);
            Sidearm?.ReleaseGrip();
            Sidearm = null;
            drum = null;
            magazine = null;
            if (held != null)
            {
                held.gameObject.SetActive(false);
                Destroy(held.gameObject);
                held = null;
            }
            if (heldLeft != null)
            {
                heldLeft.gameObject.SetActive(false);
                Destroy(heldLeft.gameObject);
                heldLeft = null;
            }
            if (weapon == null || weapon.model == null)
            {
                return;
            }
            held = AttachToBone(weapon.model, HumanBodyBones.RightHand, weapon.gripPosition, weapon.gripRotation, weapon.modelScale);
            if (weapon.dualWield)
            {
                Vector3 p = weapon.gripPosition;
                Vector3 r = weapon.gripRotation;
                heldLeft = AttachToBone(weapon.model, HumanBodyBones.LeftHand, new Vector3(-p.x, p.y, p.z),
                    new Vector3(r.x, -r.y, -r.z), weapon.modelScale);
            }
            drum = held ? held.GetComponentInChildren<DrumSpin>() : null;
            magazine = held ? held.GetComponentInChildren<MagazineSwap>() : null;
            Equip(held, weapon, attachments);
            Equip(heldLeft, weapon, attachments);
            if (held && held.Find("Muzzle") is Transform muzzle)
            {
                var grip = wear ? wear.Whole : activeSkin ? activeSkin.pistolGripMesh : null;
                hands = HeroHands.On(animator, activeSkin);
                Sidearm = new SidearmPose(animator, held, muzzle, grip, heldLeft, weapon.dualOffset, hands, speed > .1f);
                if (hands) hands.Take(held, weapon);
            }
        }

        /// <summary>
        /// Поставить обвесы. Точка обвеса задаёт место, поворот и размер; точки самой модели обвеса двигают точки ствола:
        /// Muzzle — пуля выходит из глушителя, Support — левая рука берётся за рукоятку.
        /// </summary>
        private static void Equip(Transform gun, WeaponData weapon, IReadOnlyList<ItemData> attachments)
        {
            for (int i = 0; gun != null && attachments != null && i < attachments.Count; i++)
            {
                Transform place = gun.Find("Att_" + attachments[i].attachSlot);
                if (place == null || attachments[i].attachmentModel == null)
                {
                    continue;
                }
                Transform model = Instantiate(attachments[i].attachmentModel, place).transform;
                AttachmentSlot slot = attachments[i].attachSlot;
                AttachmentVisuals.Apply(gun, model, weapon, attachments[i]);
                foreach (string name in new[] { "Muzzle", "Support" })
                {
                    Transform from = model.Find(name);
                    Transform to = gun.Find(name);
                    if (from != null && to != null)
                    {
                        to.SetPositionAndRotation(from.position, from.rotation);
                    }
                }
            }
        }

        /// <summary>Новые кисти героя (перчатки с пальцами). null — это не герой рейда.</summary>
        internal HeroHands Hands => hands ? hands : hands = HeroHands.On(animator, activeSkin);

        /// <summary>Спрятать ствол из рук на время удара битой и вернуть.</summary>
        public void SetHeldVisible(bool visible)
        {
            if (hands) hands.Show(visible);
            foreach (Transform gun in new[] { held, heldLeft })
            {
                if (gun != null && gun.gameObject.activeSelf != visible)
                {
                    gun.gameObject.SetActive(visible);
                }
            }
        }

        // ---------- Внутреннее ----------

        private void Update()
        {
            if (animator == null)
            {
                return;
            }
            float dt = Time.deltaTime;
            Vector3 delta = transform.position - lastPosition;
            lastPosition = transform.position;
            if (dead || dt <= 0f)
            {
                return;
            }
            delta.y = 0f;
            Vector3 velocity = delta / dt;
            if (velocity.sqrMagnitude > 400f)
            {
                velocity = Vector3.zero; // телепорт, а не бег
            }
            Vector3 local = transform.InverseTransformDirection(velocity);
            float k = 1f - Mathf.Exp(-Smoothing * dt);
            move = Vector2.Lerp(move, new Vector2(local.x, local.z) / runSpeed, k);
            speed = Mathf.Lerp(speed, velocity.magnitude / runSpeed, k);
            float blend = speed;
            if (strideId != 0)
            {
                // runSpeed герой набирает при speed = 1; таблица темпа ног — в м/с
                animator.SetFloat(strideId, combatStride != null
                    ? combatStride.Cadence(player.CombatAim, speed * runSpeed, new Vector3(move.x, 0f, move.y) * runSpeed, dt, out blend)
                    : local.z < -.1f ? -1f : 1f);
            }
            if (speedId != 0)
            {
                animator.SetFloat(speedId, blend);
            }
            if (moveRateId != 0)
            {
                // Speed выше 1 — быстрее клипа бега: ускоряем ходьбу/бег, чтобы ноги не скользили
                animator.SetFloat(moveRateId, Mathf.Clamp(speed, 1f, MaxMoveRate));
            }
            if (moveXId != 0)
            {
                animator.SetFloat(moveXId, move.x);
            }
            if (moveZId != 0)
            {
                animator.SetFloat(moveZId, move.y);
            }
            UpdateActionsWeight(dt);
        }

        /// <summary>Вес слоя действий с пустым покоем: 1, пока идёт удар/попадание, к концу клипа — плавно 0.</summary>
        private void UpdateActionsWeight(float dt)
        {
            if (!fadeActions)
            {
                return;
            }
            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(1);
            bool acting = state.shortNameHash != emptyActionHash;
            bool ending = acting && !state.loop && state.normalizedTime >= ActionsFadeOutAt;
            bool leaving = animator.IsInTransition(1) &&
                           animator.GetNextAnimatorStateInfo(1).shortNameHash == emptyActionHash;
            bool up = Time.time < actionsHoldUntil || (acting && !ending && !leaving);
            actionsWeight = Mathf.MoveTowards(actionsWeight, up ? 1f : 0f, dt / ActionsFade);
            animator.SetLayerWeight(1, actionsWeight);
        }

        private void OnDamaged(float amount)
        {
            if (dead || Time.time < nextHit || (health != null && !health.IsAlive))
            {
                return;
            }
            nextHit = Time.time + HitInterval;
            Trigger(hitId);
        }

        private void Trigger(int id)
        {
            if (animator != null && !dead && id != 0)
            {
                animator.SetTrigger(id);
                actionsHoldUntil = Time.time + ActionsFade; // слой поднимается, пока аниматор входит в действие
            }
        }

        private void CacheParameters()
        {
            speedId = moveRateId = moveXId = moveZId = attackId = hitId = shootId = reloadId = throwId = deadId = 0;
            parameters.Clear();
            if (animator.runtimeAnimatorController == null)
            {
                return;
            }
            foreach (AnimatorControllerParameter p in animator.parameters)
            {
                parameters.Add(p.nameHash);
                switch (p.name)
                {
                    case "Speed": speedId = p.nameHash; break;
                    case "MoveRate": moveRateId = p.nameHash; break;
                    case "StrideDirection": strideId = p.nameHash; break;
                    case "MoveX": moveXId = p.nameHash; break;
                    case "MoveZ": moveZId = p.nameHash; break;
                    case "Attack": attackId = p.nameHash; break;
                    case "Scream": screamId = p.nameHash; break;
                    case "ScreamRate": screamRateId = p.nameHash; break;
                    case "Hit": hitId = p.nameHash; break;
                    case "Shoot": shootId = p.nameHash; break;
                    case "Reload": reloadId = p.nameHash; break;
                    case "Throw": throwId = p.nameHash; break;
                    case "Dead": deadId = p.nameHash; break;
                }
            }
        }

        /// <summary>Свои материалы скина (свет и тени под модель) вместо материалов из FBX — по совпадению исходного материала.</summary>
        private static void ApplyMaterials(GameObject instance, CharacterSkin.MaterialOverride[] overrides)
        {
            if (overrides == null || overrides.Length == 0)
            {
                return;
            }
            foreach (Renderer r in instance.GetComponentsInChildren<Renderer>(true))
            {
                Material[] slots = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < slots.Length; i++)
                {
                    foreach (CharacterSkin.MaterialOverride o in overrides)
                    {
                        if (o.source != null && o.material != null && slots[i] == o.source)
                        {
                            slots[i] = o.material;
                            changed = true;
                            break;
                        }
                    }
                }
                if (changed)
                {
                    r.sharedMaterials = slots;
                }
            }
        }

        /// <summary>Прячет «кубики» (включённые MeshRenderer персонажа), кроме перечисленных в keepParts.</summary>
        private void HideProtoParts(string[] keepParts)
        {
            foreach (MeshRenderer part in GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!part.enabled)
                {
                    continue; // выключенные (вспышка выстрела) живут своей жизнью
                }
                bool keep = false;
                if (keepParts != null)
                {
                    foreach (string keepName in keepParts)
                    {
                        keep |= !string.IsNullOrEmpty(keepName) && part.name == keepName;
                    }
                }
                if (!keep)
                {
                    part.enabled = false;
                }
            }
        }

        /// <summary>Где земля относительно корня персонажа (локально).</summary>
        private float FeetOffset()
        {
            if (TryGetComponent(out NavMeshAgent agent))
            {
                return -agent.baseOffset;
            }
            if (TryGetComponent(out CharacterController controller))
            {
                return controller.center.y - controller.height * 0.5f;
            }
            if (TryGetComponent(out CapsuleCollider capsule))
            {
                return capsule.center.y - capsule.height * 0.5f;
            }
            return 0f;
        }

        // SkinnedMeshRenderer.bounds includes padding for animation. Measure once, before
        // assigning the AnimatorController, while the hero is still in the upright bind pose.
        private bool FitStandingMesh(float targetHeight, float feet)
        {
            if (!MeasureMesh(out float bottom, out float top)) return false;
            if (TryGetComponent(out CharacterController capsule)) feet -= capsule.skinWidth;
            float scale = targetHeight / (top - bottom);
            model.localScale = Vector3.one * scale;
            model.localPosition = Vector3.up * (feet - bottom * scale);
            return true;
        }

        /// <summary>Подошвы и макушка самой фигуры в исходной позе, в единицах модели.</summary>
        private bool MeasureMesh(out float bottom, out float top)
        {
            var mesh = new Mesh();
            bottom = float.PositiveInfinity;
            top = float.NegativeInfinity;
            foreach (var part in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!part.enabled || !part.sharedMesh) continue;
                // Убираем масштаб FBX из вершин, иначе localToWorld применит его второй раз.
                part.BakeMesh(mesh, true);
                var toLocal = model.worldToLocalMatrix * part.transform.localToWorldMatrix;
                foreach (var vertex in mesh.vertices)
                {
                    float y = toLocal.MultiplyPoint3x4(vertex).y;
                    bottom = Mathf.Min(bottom, y);
                    top = Mathf.Max(top, y);
                }
            }
            Destroy(mesh);
            return top - bottom >= .01f;
        }

        private void FitToHeight(float targetHeight, float feet)
        {
            if (!ModelBounds(out Bounds bounds))
            {
                return;
            }
            float rootScale = Mathf.Max(0.0001f, transform.lossyScale.y);
            float measured = bounds.size.y / rootScale;
            if (measured > 0.01f)
            {
                model.localScale = Vector3.one * (targetHeight / measured);
            }
            // Подошвы — ровно на землю. По самой фигуре: в границах есть запас на анимацию, по ним зомби висели над землёй
            if (activeSkin.soles == null && MeasureMesh(out float soles, out _))
            {
                activeSkin.soles = soles; // у орды сотни одинаковых: каждого не меряем
            }
            if (activeSkin.soles != null)
            {
                model.localPosition = Vector3.up * (feet - activeSkin.soles.Value * model.localScale.y);
            }
            else if (ModelBounds(out bounds))
            {
                float bottom = transform.InverseTransformPoint(bounds.min).y;
                model.localPosition += Vector3.up * (feet - bottom); // ступни — ровно на землю
            }
        }

        private bool ModelBounds(out Bounds bounds)
        {
            bounds = default;
            bool any = false;
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer)
                {
                    continue;
                }
                if (!any)
                {
                    bounds = r.bounds;
                    any = true;
                }
                else
                {
                    bounds.Encapsulate(r.bounds);
                }
            }
            return any;
        }

        private Transform AttachToBone(GameObject prefab, HumanBodyBones bone, Vector3 position, Vector3 rotation, float scale)
        {
            if (prefab == null || animator == null || !animator.isHuman)
            {
                return null;
            }
            Transform boneTransform = animator.GetBoneTransform(bone);
            if (boneTransform == null)
            {
                return null;
            }
            GameObject item = Instantiate(prefab, boneTransform);
            // Сдвиг и размер — в метрах мира, независимо от масштаба модели и кости
            float boneScale = Mathf.Max(0.0001f, boneTransform.lossyScale.x);
            item.transform.localPosition = position / boneScale;
            item.transform.localRotation = Quaternion.Euler(rotation);
            item.transform.localScale = Vector3.one * ((scale > 0f ? scale : 1f) / boneScale);
            foreach (Collider c in item.GetComponentsInChildren<Collider>(true))
            {
                Destroy(c);
            }
            return item.transform;
        }
    }
}
