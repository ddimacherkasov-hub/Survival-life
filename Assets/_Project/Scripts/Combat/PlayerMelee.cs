using System;
using System.Collections.Generic;
using SurvivalLife.Audio;
using SurvivalLife.Core;
using SurvivalLife.Enemies;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Player;
using SurvivalLife.Raid;
using SurvivalLife.Save;
using SurvivalLife.UI;
using SurvivalLife.Visual;
using UnityEngine;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

namespace SurvivalLife.Combat
{
    /// <summary>Кого можно оттолкнуть ударом (зомби, рейдеры). Боссы не реализуют — их не сдвинуть.</summary>
    public interface IShovable
    {
        void Shove(Vector3 direction, float distance);
    }

    /// <summary>
    /// Ближний бой. Бита всегда с героем и места не занимает; бита с гвоздями, топор или бензопила в слоте экипировки её
    /// заменяют. Бензопила режет, пока держишь кнопку, и ест топливо из рюкзака; кончилось — герой снова бьёт битой. F / левый курок геймпада / экранная кнопка «Удар»; кончились патроны —
    /// бьёт и «Огонь». Оружие менять не надо: на время взмаха ствол убран, потом снова в руках.
    /// Ставит и ведёт её <see cref="PlayerShooter"/> (прицел, поворот героя и запрет стрелять во взмахе — там).
    /// </summary>
    public class PlayerMelee : MonoBehaviour
    {
        internal const string DataPath = "Melee/Bat";
        private const float MaxHeightDifference = 1.6f; // со дна ямы наверх не достать

        private readonly List<(Health health, float distance)> targets = new List<(Health, float)>();
        private readonly RaycastHit[] wallHits = new RaycastHit[8];

        private const float SawHold = 0.2f;        // пила не глохнет между кадрами
        private const float SawNoiseInterval = 0.5f;
        private const float ChainPause = 0.6f;     // нажал не позже этого после готовности — удар подряд
        private const int SurroundedBy = 3;        // столько врагов рядом и не все спереди — обступили

        private MeleeWeaponData bat;               // бита, которая всегда с собой
        private MeleeWeaponData worn;              // что в слоте; пусто — бита
        private MeleeWeaponData data;              // чем бьём сейчас: пила без топлива уступает бите
        private Inventory inventory;
        private ItemData fuel;
        private float tank;                        // секунд реза осталось в баке
        private float nextNoise;
        private float nextCut;
        private float cutUntil;
        private SawSound sawSound;
        private InputAction hitAction;
        private PlayerSkills skills;
        private PlayerMovement movement;
        private CharacterVisual visual;
        private Transform chest;
        private Transform hips;
        private readonly Dictionary<MeleeWeaponData, Transform> models = new Dictionary<MeleeWeaponData, Transform>();
        private IMeleeSwing pose;
        private SawPose sawPose;
        private HandleGrip grip;
        private Transform sheath;                  // ножны: на спине всегда, даже пока клинок в руках
        private bool inHands;                      // оружие сейчас в руках, а не за спиной
        private Transform posed;                   // на какую модель собрана поза
        private float startTime = float.NegativeInfinity;
        private int landed = int.MaxValue;         // сколько попаданий этого взмаха уже прошло
        private MeleeAttack attack;                // удар клипом; null — взмах из кода
        private ArcBolts bolts;                    // искры наконечника под током
        private float chainUntil;                  // до этого времени следующий удар — продолжение

        /// <summary>Чем герой вооружён для ближнего боя (пила — и без топлива).</summary>
        public MeleeWeaponData Data => worn;

        /// <summary>Руки заняты ношей: ствол в них не показывать.</summary>
        public bool HandsFull { get; set; }

        /// <summary>Пила режет прямо сейчас.</summary>
        public bool IsSawing => data.kind == MeleeKind.Saw && IsSwinging;

        /// <summary>Идёт взмах: стрелять нельзя, герой смотрит в сторону удара.</summary>
        public bool IsSwinging => Time.time < startTime + (data.kind == MeleeKind.Saw ? SawHold : SwingTime);

        private float SwingTime => attack != null ? attack.SwingTime : data.swingTime;
        private float Cooldown => attack != null ? attack.cooldown : data.cooldown;

        public bool Ready => Time.time >= startTime + Cooldown;

        /// <summary>Игрок просит удар: взмах — по нажатию, пила — пока держит.</summary>
        public bool Wanted => hitAction.WasPressedThisFrame() || worn.kind == MeleeKind.Saw && data == worn && hitAction.IsPressed();
        public Vector3 Direction { get; private set; } = Vector3.forward;

        /// <summary>Удар прошёл: скольких задел (0 — мимо). Для обучения и звуков.</summary>
        public event Action<int> Landed;

        public static PlayerMelee Install(GameObject hero)
        {
            var melee = Resources.Load<MeleeWeaponData>(DataPath);
            if (melee == null)
            {
                return null;
            }
            var component = hero.AddComponent<PlayerMelee>();
            component.bat = component.worn = component.data = melee;
            return component;
        }

        private void Awake()
        {
            hitAction = new InputAction("Melee", InputActionType.Button);
            hitAction.AddBinding("<Keyboard>/f");
            hitAction.AddBinding("<Gamepad>/leftTrigger");
            KeyBindings.Track(hitAction);
            TryGetComponent(out skills);
            TryGetComponent(out inventory);
            TryGetComponent(out movement);
        }

        private void OnEnable() => hitAction.Enable();

        private void OnDisable()
        {
            hitAction.Disable();
            startTime = float.NegativeInfinity;
            landed = int.MaxValue;
            movement.WorkSpeed = 1f;
            if (sawSound != null)
            {
                sawSound.Set(false, false);
            }
            if (visual != null)
            {
                visual.SetHeldVisible(true);
            }
        }

        private void OnDestroy()
        {
            hitAction.Dispose();
            if (bolts != null)
            {
                Destroy(bolts.gameObject);
            }
            (pose as System.IDisposable)?.Dispose();
            if (inventory != null)
            {
                inventory.Changed -= Refresh;
            }
        }

        private void Start()
        {
            if (inventory != null)
            {
                inventory.Changed += Refresh;
            }
            // Модель героя вешается в Awake движения — к Start она уже есть
            if (!TryGetComponent(out visual) || visual.Animator == null || !visual.Animator.isHuman)
            {
                visual = null;
                Refresh();
                return;
            }
            chest = visual.Animator.GetBoneTransform(HumanBodyBones.Chest) ?? visual.Animator.GetBoneTransform(HumanBodyBones.Spine);
            hips = visual.Animator.GetBoneTransform(HumanBodyBones.Hips);
            Refresh();
        }

        /// <summary>В слоте другое — другое и на спине. Идущий взмах не обрываем: сменится после него.</summary>
        private void Refresh()
        {
            ItemData item = inventory != null ? inventory.Equipped[(int)EquipmentSlot.Melee - 1].item : null;
            MeleeWeaponData now = item != null && item.melee != null ? item.melee : bat;
            if (now == worn && (visual == null || models.ContainsKey(worn)))
            {
                return;
            }
            worn = data = now;
            movement.WorkSpeed = 1f;
            if (sawSound != null)
            {
                sawSound.Set(false, false);
            }
            startTime = float.NegativeInfinity;
            landed = int.MaxValue;
            attack = null;
            fuel = worn.kind == MeleeKind.Saw ? GameSession.Instance.Items.GetById("fuel") : null;
            if (worn.kind == MeleeKind.Saw && sawSound == null)
            {
                sawSound = gameObject.AddComponent<SawSound>();
            }
            foreach (var pair in models)
            {
                pair.Value.gameObject.SetActive(pair.Key == worn);
            }
            Model(worn);
            if (sheath != null)
            {
                Destroy(sheath.gameObject);
                sheath = null;
            }
            if (visual != null && worn.sheath != null)
            {
                sheath = Instantiate(worn.sheath).transform;
                sheath.SetParent(transform, true);
            }
        }

        /// <summary>Модель оружия у героя; создаётся, когда впервые понадобилась.</summary>
        private Transform Model(MeleeWeaponData weapon)
        {
            if (visual == null || weapon.model == null)
            {
                return null;
            }
            if (!models.TryGetValue(weapon, out Transform model))
            {
                model = Instantiate(weapon.model).transform;
                model.name = weapon.name;
                model.SetParent(transform, true);
                models[weapon] = model;
            }
            return model;
        }

        // ---------- Удар ----------

        /// <summary>Замахнуться. <paramref name="aim"/> — куда целится игрок; ноль — в ближайшего рядом или вперёд.</summary>
        public bool Swing(Vector3 aim)
        {
            if (!enabled)
            {
                return false;
            }
            if (worn.kind == MeleeKind.Saw && !IsSwinging)
            {
                PickSawOrBat();
            }
            if (data.kind == MeleeKind.Saw)
            {
                return Saw(aim);
            }
            if (!Ready)
            {
                return false;
            }
            if (aim.sqrMagnitude < 0.001f)
            {
                Collect(transform.forward, 360f, data.reach + 0.8f);
                aim = targets.Count > 0 ? targets[0].health.transform.position - transform.position : transform.forward;
            }
            aim.y = 0f;
            Direction = aim.sqrMagnitude > 0.001f ? aim.normalized : transform.forward;
            attack = PickAttack();
            startTime = Time.time;
            landed = 0;
            chainUntil = Time.time + Cooldown + ChainPause;
            Whoosh(attack != null ? attack.HitTime(0) : data.hitTime);
            return true;
        }

        private void Whoosh(float untilHit)
        {
            // Свист чуть раньше удара, иначе он закрывает звук попадания
            SoundPlayer.Play(data.swingSound, 1f, 1f, Mathf.Max(0f, untilHit - 0.08f - data.swingPeak));
        }

        /// <summary>
        /// Обступили — круговой; бьёт подряд — обычный и продолжение по очереди; иначе обычный. Клипов нет — null, взмах из кода.
        /// </summary>
        private MeleeAttack PickAttack()
        {
            MeleeAttack first = Attack(MeleeAttackUse.First);
            if (first == null)
            {
                return null;
            }
            MeleeAttack around = Attack(MeleeAttackUse.Surrounded);
            if (around != null)
            {
                Collect(Direction, 360f, data.reach);
                int near = targets.Count;
                Collect(Direction, first.arc, data.reach);
                if (near >= SurroundedBy && targets.Count < near)
                {
                    return around;
                }
            }
            MeleeAttack chain = Attack(MeleeAttackUse.Chain);
            return chain != null && attack == first && Time.time < chainUntil ? chain : first;
        }

        private MeleeAttack Attack(MeleeAttackUse use)
        {
            foreach (MeleeAttack one in data.attacks)
            {
                if (one.use == use && one.clip != null && visual != null)
                {
                    return one;
                }
            }
            return null;
        }

        // ---------- Бензопила ----------

        /// <summary>Есть топливо — пила, нет — бита. Канистра из рюкзака уходит, когда бак пуст.</summary>
        private void PickSawOrBat()
        {
            MeleeWeaponData now = Refuel() ? worn : bat;
            if (now == bat && data == worn)
            {
                RaidNotice.Show(Loc.Get("ui.raid.saw_empty"));
            }
            data = now;
            attack = null;
        }

        private bool Refuel()
        {
            if (tank <= 0f && fuel != null && inventory != null && inventory.Remove(fuel, 1) > 0)
            {
                tank = worn.fuelSeconds;
            }
            return tank > 0f;
        }

        /// <summary>Зовётся каждый кадр, пока игрок держит удар.</summary>
        private bool Saw(Vector3 aim)
        {
            bool started = !IsSwinging;
            if (aim.sqrMagnitude < 0.001f)
            {
                // Без мыши — в ближайшего рядом, никого — куда идёт герой
                Collect(transform.forward, 360f, data.reach + 0.8f);
                Vector3 walk = movement.MoveDirection;
                aim = targets.Count > 0 ? targets[0].health.transform.position - transform.position
                    : walk.sqrMagnitude > 0.01f ? walk : transform.forward;
            }
            aim.y = 0f;
            Direction = aim.sqrMagnitude > 0.001f ? aim.normalized : transform.forward;
            startTime = Time.time;
            if (started)
            {
                nextCut = Time.time + 0.2f; // разгон цепи
                nextNoise = 0f;
            }
            return true;
        }

        private void UpdateSaw()
        {
            bool working = IsSawing;
            sawSound.Set(working, working && Time.time < cutUntil);
            movement.WorkSpeed = working ? data.moveSpeed : 1f;
            if (!working)
            {
                return;
            }
            tank -= Time.deltaTime;
            if (Time.time >= nextNoise)
            {
                nextNoise = Time.time + SawNoiseInterval;
                NoiseEvents.Emit(transform.position, data.noiseRadius);
            }
            if (Time.time >= nextCut)
            {
                nextCut = Time.time + data.cooldown;
                if (Hit() > 0)
                {
                    cutUntil = Time.time + data.cooldown + 0.1f;
                }
            }
            if (!Refuel())
            {
                startTime = float.NegativeInfinity; // заглохла; дальше бьёт бита, по новому нажатию
                RaidNotice.Show(Loc.Get("ui.raid.saw_empty"));
                data = bat;
                attack = null;
            }
        }

        private void Update()
        {
            if (worn.kind == MeleeKind.Saw)
            {
                UpdateSaw();
            }
            if (data.kind == MeleeKind.Saw)
            {
                return;
            }
            int hits = attack != null ? attack.clipHits.Length : 1;
            if (landed < hits && Time.time >= startTime + (attack != null ? attack.HitTime(landed) : data.hitTime))
            {
                landed++;
                if (landed < hits)
                {
                    Whoosh(attack.HitTime(landed) - attack.HitTime(landed - 1));
                }
                Hit();
            }
        }

        private int Hit()
        {
            Collect(Direction, attack != null ? attack.arc : data.arc, data.reach);
            int count = Mathf.Min(targets.Count, data.maxTargets);
            int killsBefore = RaidStats.KillCount;
            SoundPlayer.Hush("hit_flesh", 0.05f); // у оружия свой звук попадания, общий мокрый поверх не нужен
            for (int i = 0; i < count; i++)
            {
                Health enemy = targets[i].health;
                bool critical = skills != null && Random.value < skills.CritChance;
                Vector3 away = enemy.transform.position - transform.position;
                away.y = 0f;
                float boss = data.bossDamage < 1f && enemy.TryGetComponent(out BossBase _) ? data.bossDamage : 1f;
                HitKind kind = critical ? HitKind.Critical : HitKind.Normal;
                float amount = data.damage * (attack != null ? attack.damage : 1f) * boss * (critical ? 2f : 1f);
                if (data.stunTime > 0f)
                {
                    Shock(enemy); // до урона: мокрого и боссов ток открывает для этого же удара
                }
                if (data.pierce > 0f)
                {
                    amount = Mathf.Lerp(DamageCalc.Resolve(enemy, amount, DamageType.Physical, false, kind),
                        DamageCalc.Resolve(enemy, amount, DamageType.Physical, true, kind), data.pierce);
                    if (amount > 0f)
                    {
                        enemy.TakeDamage(amount, kind);
                    }
                }
                else
                {
                    DamageCalc.Apply(enemy, amount, DamageType.Physical, kind);
                }
                if (data.bleedDps > 0f && enemy != null && enemy.TryGetComponent(out HitEffect flesh)) // есть кровь — есть чем истекать
                {
                    flesh.Play(enemy.transform.position + Vector3.up * 0.2f, away, critical ? HitKind.Critical : HitKind.Normal);
                    BleedEffect.Apply(enemy, data.bleedDps * boss, data.bleedTime);
                }
                if (enemy != null && enemy.IsAlive && enemy.TryGetComponent(out IShovable shovable))
                {
                    // Больше вбок по взмаху не кидаем: от героя, чтобы разорвать дистанцию
                    shovable.Shove(away.sqrMagnitude > 0.001f ? away.normalized : Direction, data.push);
                }
            }
            RaidStats.RecordHow(RaidStats.BatKills, killsBefore);
            if (count > 0)
            {
                bool saw = data.kind == MeleeKind.Saw;
                // Не PlayAt: у звука из точки может пропасть начало, а удар весь в нём
                SoundPlayer.Play(data.hitSound, saw ? 0.85f : 1f);
                IsometricCameraFollow.ShakeMain(saw ? 0.03f : 0.07f, 0.09f);
            }
            if (data.kind != MeleeKind.Saw)
            {
                NoiseEvents.Emit(transform.position, data.noiseRadius);
            }
            Landed?.Invoke(count);
            return count;
        }

        /// <summary>Наконечник под током: обычный враг встаёт на месте, боссу, которого берёт ток, — как от «Разряда».</summary>
        private void Shock(Health enemy)
        {
            if (enemy.TryGetComponent(out IArcSensitive wired))
            {
                wired.OnArc(false);
            }
            if (!enemy.TryGetComponent(out BossBase _) && enemy.TryGetComponent(out ISlowable slowable))
            {
                slowable.ApplySlow(0.05f, data.stunTime);
            }
            if (bolts == null)
            {
                bolts = new GameObject("MeleeBolts").AddComponent<ArcBolts>();
            }
            Vector3 at = enemy.transform.position;
            Vector3 aside = Vector3.Cross(Vector3.up, Direction) * 0.45f;
            bolts.Strike(at + aside - Vector3.up * 0.2f, at - aside + Vector3.up * 0.5f, 0.6f);
            bolts.Flash(at, 0.8f);
            SoundPlayer.PlayAt("arc_jump", at);
        }

        /// <summary>Живые враги, до которых достанет бита, — ближние первыми.</summary>
        private void Collect(Vector3 direction, float arc, float reach)
        {
            targets.Clear();
            Vector3 origin = transform.position;
            foreach (Health candidate in Health.All)
            {
                if (candidate == null || !candidate.IsAlive || candidate.Team != Team.Enemy)
                {
                    continue;
                }
                Vector3 offset = candidate.transform.position - origin;
                if (Mathf.Abs(offset.y) > MaxHeightDifference || offset.sqrMagnitude > 64f)
                {
                    continue;
                }
                // До края тела: у толстяков и боссов центр далеко
                var body = candidate.GetComponentInChildren<Collider>();
                Vector3 edge = (body != null ? body.bounds.ClosestPoint(origin) : candidate.transform.position) - origin;
                offset.y = 0f;
                edge.y = 0f;
                bool aside = data.lineWidth > 0f && arc < 360f
                    ? !OnLine(direction, offset, body)
                    : edge.magnitude > 0.3f && Vector3.Angle(direction, offset) > arc * 0.5f;
                if (edge.magnitude > reach || aside ||
                    BehindWall(candidate, offset))
                {
                    continue;
                }
                targets.Add((candidate, edge.magnitude));
            }
            targets.Sort((a, b) => a.distance.CompareTo(b.distance));
        }

        /// <summary>Укол: тело врага задевает полосу перед героем.</summary>
        private bool OnLine(Vector3 direction, Vector3 offset, Collider body)
        {
            float radius = body != null ? Mathf.Min(body.bounds.extents.x, body.bounds.extents.z) : 0.3f;
            float ahead = Vector3.Dot(direction, offset);
            return ahead > -0.1f && (offset - direction * ahead).magnitude <= data.lineWidth * 0.5f + radius;
        }

        /// <summary>Между героем и врагом стена, ящик или машина. Другие враги биту не останавливают.</summary>
        private bool BehindWall(Health candidate, Vector3 offset)
        {
            float distance = offset.magnitude;
            if (distance < 0.01f)
            {
                return false;
            }
            Vector3 origin = transform.position;
            int count = Physics.RaycastNonAlloc(origin, offset / distance, wallHits, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (wallHits[i].collider.GetComponentInParent<Health>() == null)
                {
                    return true;
                }
            }
            return QuarantineCurtain.Blocks(origin, candidate.transform.position);
        }

        // ---------- Вид ----------

        private void LateUpdate()
        {
            Transform model = visual != null && !visual.IsDead ? Model(data) : null;
            if (model == null)
            {
                return;
            }
            if (posed != model)
            {
                posed = model;
                (pose as System.IDisposable)?.Dispose();
                grip?.Close(0f);
                grip = new HandleGrip(visual.Animator, visual.Hands);
                pose = data.kind != MeleeKind.Swing ? null
                    : Attack(MeleeAttackUse.First) != null ? new ClipSwing(visual.Animator, model, data, grip)
                    : data.swing == MeleeSwing.Thrust ? new ThrustSwing(visual.Animator, model, grip)
                    : data.swing == MeleeSwing.Chop ? new BodySwing(visual.Animator, model, data, grip) : new BatPose(visual.Animator, model, data, grip);
                sawPose = data.kind == MeleeKind.Saw ? new SawPose(visual.Animator, model, grip) : null;
            }
            float time = Time.time - startTime;
            if (pose is ClipSwing clips && attack != null)
            {
                clips.Use(attack);
            }
            float weight = sawPose != null ? sawPose.Apply(Direction, IsSawing, Time.time < cutUntil)
                : time < SwingTime ? pose.Apply(Direction, time, data.hitTime, SwingTime) : 0f;
            if (weight <= 0f)
            {
                grip.Close(0f);
            }
            inHands = weight > 0.5f;
            visual.SetHeldVisible(!inHands && !HandsFull);
            // Бита вместо пустой пилы видна только в руках, сама пила остаётся за спиной
            if (data != worn)
            {
                model.gameObject.SetActive(inHands);
            }
            if (!inHands || data != worn)
            {
                Carry(Model(worn), worn);
            }
            if (sheath != null)
            {
                Carry(sheath, worn, weight); // после позы удара: спина уже наклонилась
            }
        }

        /// <summary>
        /// Герой погиб и падает своей анимацией: оружие больше никто не ведёт, поэтому крепим его к телу —
        /// к руке, если погиб в ударе, иначе к спине. Без этого оно повисло бы в воздухе.
        /// </summary>
        public void FallWithBody()
        {
            if (visual == null)
            {
                return;
            }
            Transform hand = visual.Animator.GetBoneTransform(HumanBodyBones.RightHand);
            foreach (var pair in models)
            {
                pair.Value.SetParent(inHands && pair.Key == data ? hand : chest, true);
            }
            if (sheath != null)
            {
                sheath.SetParent(chest, true);
            }
            visual.SetHeldVisible(!inHands && !HandsFull);
        }

        /// <summary>За спину. Наклоняется вместе со спиной: на бегу корпус подан вперёд.</summary>
        private void Carry(Transform model, MeleeWeaponData weapon, float swing = 0f)
        {
            if (model == null || chest == null)
            {
                return;
            }
            Vector3 up = (chest.position - hips.position).normalized;
            Vector3 front = transform.forward;
            if (swing > 0f) // в ударе корпус крутится отдельно от героя — ведём по плечам
            {
                Vector3 across = visual.Animator.GetBoneTransform(HumanBodyBones.RightUpperArm).position
                    - visual.Animator.GetBoneTransform(HumanBodyBones.LeftUpperArm).position;
                front = Vector3.Slerp(front, Vector3.Cross(across, up).normalized, swing);
            }
            Quaternion back = Quaternion.LookRotation(Vector3.ProjectOnPlane(front, up), up);
            model.SetPositionAndRotation(chest.position + back * (weapon.backPosition + Vector3.back * visual.BackGap), back * Quaternion.Euler(weapon.backRotation));
        }
    }
}
