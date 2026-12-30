using System.Collections.Generic;
using SurvivalLife.Audio;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Player;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Седьмой — босс Военного сектора, заперт в круглом зале изолятора. На руках длинные цепи (<see cref="SevenChains"/>).
    /// - Удар: круг перед собой, когда герой вплотную.
    /// - Раскрутка: красное кольцо. Внутри, вплотную к нему, и снаружи безопасно.
    /// - Рывок цепью: красная полоса. Попал — подтянул к себе и сразу бьёт. Створка на пути держит один такой бросок.
    /// - Створка: срывает дверь камеры и кидает; упавшая остаётся укрытием (<see cref="SevenDoor"/>). Двери кончились — рвёт куски пола.
    /// - Щитки (<see cref="Raid.ShockBreaker"/>): заманил в лужу и включил — стоит три секунды, броня не держит, урон в полтора раза.
    /// - Ярость: гасит свет в зале (<see cref="Raid.SevenHall"/>) и бьёт чаще.
    /// Ток «Разряда» держится на цепях: пока держится, урон по нему больше.
    /// </summary>
    public class BossSeven : BossBase, IArcSensitive
    {
        private enum SevenAction
        {
            None,
            PunchWindup,
            SpinWindup,
            Spinning,
            ChainWindup,
            Pulling,
            GoToDoor,
            ThrowWindup,
            BarrageWindup,
            Shocked,
            RoarWindup,
        }

        [Header("Удар")]
        [SerializeField] private float punchRange = 3.5f;
        [SerializeField] private float punchRadius = 2.6f;
        [SerializeField] private float punchWindup = 0.8f;
        [SerializeField] private float punchDamage = 30f;
        [SerializeField] private float punchKnockback = 10f;
        [SerializeField] private float punchCooldown = 2f;

        [Header("Раскрутка цепями")]
        [SerializeField] private float spinCooldown = 8f;
        [SerializeField] private float spinInner = 3f;
        [SerializeField] private float spinOuter = 7.8f;
        [SerializeField] private float spinWindup = 1.15f;
        [SerializeField] private float spinSeconds = 1.2f;
        [SerializeField] private float spinDamage = 26f;
        [SerializeField] private float spinTurn = 760f;

        [Header("Рывок цепью")]
        [SerializeField] private float chainCooldown = 7f;
        [SerializeField] private float chainMinRange = 6f;
        [SerializeField] private float chainMaxRange = 16f;
        [SerializeField] private float chainWindup = 0.85f;
        [SerializeField] private float chainWidth = 1.5f;
        [SerializeField] private float chainDamage = 14f;

        [Header("Створки и куски пола")]
        [SerializeField] private float throwCooldown = 9f;
        [SerializeField] private float throwMinRange = 5f;
        [SerializeField] private float throwWindup = 1.05f;
        [SerializeField] private float throwFlight = 1.05f;
        [SerializeField] private float throwRadius = 2.5f;
        [SerializeField] private float throwDamage = 34f;
        [SerializeField] private float doorScale = 1.15f;
        [Tooltip("Больше укрытий сразу не бывает: самое старое он сносит")]
        [SerializeField] private int maxCovers = 3;
        [SerializeField] private SevenDoor[] doors = new SevenDoor[0];
        [SerializeField] private GameObject doorModel;
        [SerializeField] private GameObject chunkModel;

        [Header("Ток")]
        [SerializeField] private float shockSeconds = 3.2f;
        [SerializeField] private float shockDamage = 110f;
        [Tooltip("Во сколько раз больнее, пока его держит ток")]
        [SerializeField] private float shockedMultiplier = 1.5f;
        [Tooltip("То же, пока на цепях держится ток «Разряда»")]
        [SerializeField] private float arcMultiplier = 1.25f;

        [Header("Ярость")]
        [SerializeField] private float roarWindup = 1.2f;

        [Header("Цепи")]
        [SerializeField] private GameObject chainLink;
        [SerializeField] private GameObject chainRing;

        private const float GrabAt = 0.36f; // доля замаха, когда руки у земли (клип Бугая)

        private readonly List<SevenDoor> covers = new List<SevenDoor>();
        private SevenChains chains;
        private ArcBolts bolts;
        private Transform held;
        private SevenAction current = SevenAction.None;
        private float actionEndTime;
        private Vector3 actionDirection;
        private Vector3 aimPoint;
        private float lineLength;
        private float nextPunch, nextSpin, nextChain, nextThrow, nextSpinHit, nextSpark;
        private float arcUntil;
        private bool roarDue;
        private bool secondSpin;
        private SevenDoor goal;
        private bool throwsDoor;
        private Vector3 shockFrom;

        public override bool IsStunned => current == SevenAction.Shocked;
        /// <summary>Для проверок: что делает сейчас.</summary>
        public string Doing => current.ToString();
        public int DoorsLeft
        {
            get
            {
                int left = 0;
                foreach (SevenDoor door in doors)
                {
                    left += door != null && !door.Torn ? 1 : 0;
                }
                return left;
            }
        }

        protected override void Start()
        {
            base.Start();
            chains = SevenChains.Attach(gameObject, Visual != null ? Visual.Animator : null, chainLink, chainRing, BodyScale, spinOuter, chainMaxRange + 1f);
            nextChain = nextThrow = 0f;
        }

        private void OnDestroy()
        {
            if (held != null)
            {
                Destroy(held.gameObject);
            }
        }

        // ---------- Ток ----------

        public override float ModifyDamage(float amount, DamageType type, bool armorPiercing, HitKind kind)
        {
            float more = IsStunned ? shockedMultiplier : Time.time < arcUntil ? arcMultiplier : 1f;
            return base.ModifyDamage(amount, type, armorPiercing || IsStunned, kind) * more;
        }

        public void OnArc(bool full)
        {
            arcUntil = Mathf.Max(arcUntil, Time.time + (full ? 3f : 1.3f));
        }

        /// <summary>Щиток дал ток, а Седьмой стоит в воде.</summary>
        public void Shock(ArcBolts with, Vector3 water)
        {
            if (IsDead || !IsAwake)
            {
                return;
            }
            StopSpin();
            EndWalk();
            DropHeld();
            bolts = with;
            shockFrom = water;
            Begin(SevenAction.Shocked, shockSeconds * (IsEnraged ? 0.85f : 1f));
            Visual?.SetFlag("Stunned", true);
            IsometricCameraFollow.ShakeMain(0.4f, 0.5f);
            NoiseEvents.Emit(transform.position, 25f);
            health.TakeDamage(shockDamage);
        }

        private void Sparks(float every)
        {
            if (bolts == null || Time.time < nextSpark)
            {
                return;
            }
            nextSpark = Time.time + every;
            bool side = Random.value < 0.5f;
            float share = Random.value;
            if (chains != null)
            {
                bolts.Strike(chains.PointOn(side, share), chains.PointOn(side, Mathf.Max(0f, share - 0.4f)) + Random.insideUnitSphere * 0.3f, 0.9f);
            }
            Vector3 chest = transform.position + Random.insideUnitSphere * (0.6f * BodyScale);
            bolts.Strike(chest, chest + Random.insideUnitSphere * 1.6f, 0.8f);
            if (IsStunned && Random.value < 0.4f)
            {
                bolts.Strike(new Vector3(shockFrom.x, 0.1f, shockFrom.z) + Random.insideUnitSphere, transform.position, 1.2f);
                bolts.Flash(transform.position + Vector3.up, 1.6f);
            }
        }

        // ---------- Ход боя ----------

        protected override void OnEnraged()
        {
            base.OnEnraged();
            roarDue = true;
        }

        protected override void OnBossDied()
        {
            Visual?.SetFlag("Stunned", false);
            StopSpin();
            DropHeld();
        }

        protected override void TickAwake()
        {
            if (Time.time < arcUntil && !IsStunned)
            {
                bolts = bolts != null ? bolts : new GameObject("SevenBolts").AddComponent<ArcBolts>();
                Sparks(0.12f);
            }
            if (current == SevenAction.Spinning)
            {
                TickSpin();
                return;
            }
            if (current == SevenAction.GoToDoor)
            {
                TickGoToDoor();
                return;
            }
            if (current != SevenAction.None)
            {
                StopMoving();
                if (IsStunned)
                {
                    Sparks(0.05f);
                }
                else if (current == SevenAction.ThrowWindup || current == SevenAction.BarrageWindup)
                {
                    FaceTowards(aimPoint);
                }
                else if (current == SevenAction.ChainWindup || current == SevenAction.PunchWindup)
                {
                    FaceTowards(transform.position + actionDirection, 420f);
                }
                if (Time.time >= actionEndTime)
                {
                    FinishAction();
                }
                return;
            }
            if (target == null)
            {
                StopMoving();
                return;
            }

            Vector3 hero = target.transform.position;
            float distance = FlatDistance(hero);
            FaceTowards(hero);

            if (roarDue)
            {
                roarDue = false;
                Begin(SevenAction.RoarWindup, roarWindup);
                Visual?.Action("Roar", roarWindup);
                IsometricCameraFollow.ShakeMain(0.35f, 0.7f);
                NoiseEvents.Emit(transform.position, 30f);
            }
            else if (distance <= spinOuter - 0.6f && Time.time >= nextSpin)
            {
                StartSpin();
            }
            else if (distance <= punchRange && Time.time >= nextPunch)
            {
                StartPunch(punchWindup * (IsEnraged ? 0.85f : 1f));
            }
            else if (BarrageDue(22f) && distance > punchRange)
            {
                aimPoint = hero;
                throwsDoor = false;
                Begin(SevenAction.BarrageWindup, throwWindup);
                Visual?.Action("Throw", throwWindup);
            }
            else if (distance >= chainMinRange && distance <= chainMaxRange && Time.time >= nextChain && SeesHero(hero, distance))
            {
                StartChain(LeadPoint(chainWindup * 0.8f));
            }
            else if (distance >= throwMinRange && Time.time >= nextThrow)
            {
                goal = NearestDoor();
                if (goal != null)
                {
                    Begin(SevenAction.GoToDoor, 6f);
                    agent.stoppingDistance = 0.3f; // к двери подходит вплотную
                }
                else
                {
                    StartThrow(false);
                }
            }
            else if (distance > punchRange * 0.8f)
            {
                MoveTo(hero);
            }
            else
            {
                StopMoving();
            }
        }

        private void Begin(SevenAction action, float seconds)
        {
            current = action;
            actionEndTime = Time.time + seconds;
        }

        private void FinishAction()
        {
            SevenAction finished = current;
            current = SevenAction.None;
            switch (finished)
            {
                case SevenAction.PunchWindup:
                    DoPunch();
                    break;
                case SevenAction.SpinWindup:
                    Begin(SevenAction.Spinning, spinSeconds);
                    nextSpinHit = Time.time;
                    break;
                case SevenAction.ChainWindup:
                    DoChain();
                    break;
                case SevenAction.Pulling:
                    if (target != null && FlatDistance(target.transform.position) <= punchRange + 1f)
                    {
                        StartPunch(punchWindup * 0.85f); // подтянул — сразу бьёт: есть миг отскочить
                    }
                    break;
                case SevenAction.ThrowWindup:
                    DoThrow();
                    break;
                case SevenAction.BarrageWindup:
                    DropHeld();
                    StartBarrage();
                    nextThrow = Mathf.Max(nextThrow, Time.time + 3f);
                    break;
                case SevenAction.Shocked:
                    Visual?.SetFlag("Stunned", false);
                    nextPunch = Time.time + 0.6f;
                    nextSpin = Mathf.Max(nextSpin, Time.time + 1.5f);
                    break;
                case SevenAction.RoarWindup:
                    nextPunch = Time.time + 0.4f;
                    break;
            }
        }

        // ---------- Удар ----------

        private void StartPunch(float windup)
        {
            actionDirection = Flat(target.transform.position - transform.position);
            aimPoint = transform.position + actionDirection * (punchRadius * 0.8f);
            Begin(SevenAction.PunchWindup, windup);
            TelegraphMarker.Spawn(aimPoint, punchRadius, windup, telegraphMaterial);
            Visual?.Action("Punch", windup);
        }

        private void DoPunch()
        {
            if (Hurt(aimPoint, 0f, punchRadius, Damage(punchDamage)))
            {
                Push(Flat(target.transform.position - transform.position) * punchKnockback);
            }
            SmashCovers(aimPoint, 0f, punchRadius);
            EffectPool.Stomp(aimPoint, punchRadius * 0.6f);
            NoiseEvents.Emit(aimPoint, 14f);
            IsometricCameraFollow.ShakeMain(0.3f, 0.25f);
            nextPunch = Time.time + punchCooldown * CooldownMultiplier;
        }

        private bool Hurt(Vector3 center, float inner, float outer, float damage)
        {
            if (target == null || !target.IsAlive)
            {
                return false;
            }
            Vector3 d = target.transform.position - center;
            d.y = 0f;
            float away = d.magnitude;
            if (away > outer || away < inner)
            {
                return false;
            }
            target.TakeDamage(damage);
            return true;
        }

        private void Push(Vector3 impulse)
        {
            if (target != null && target.TryGetComponent(out PlayerMovement movement))
            {
                movement.AddImpulse(impulse);
            }
        }

        private void SmashCovers(Vector3 center, float inner, float outer)
        {
            for (int i = covers.Count - 1; i >= 0; i--)
            {
                SevenDoor cover = covers[i];
                if (cover == null)
                {
                    covers.RemoveAt(i);
                    continue;
                }
                Vector3 d = cover.transform.position - center;
                d.y = 0f;
                if (d.magnitude <= outer && d.magnitude >= inner)
                {
                    covers.RemoveAt(i);
                    cover.Smash();
                }
            }
        }

        // ---------- Раскрутка ----------

        private void StartSpin()
        {
            float windup = spinWindup * (IsEnraged ? 0.88f : 1f);
            Begin(SevenAction.SpinWindup, windup);
            TelegraphMarker.SpawnRing(transform.position, spinInner, spinOuter, windup, telegraphMaterial);
            Visual?.Action("SpinWindup", windup);
        }

        private void TickSpin()
        {
            StopMoving();
            Visual?.SetFlag("Spin", true);
            chains?.Spin(true);
            transform.Rotate(0f, spinTurn * Time.deltaTime, 0f);
            if (Time.time >= nextSpinHit && Time.time >= actionEndTime - spinSeconds + 0.12f)
            {
                if (Hurt(transform.position, spinInner, spinOuter, Damage(spinDamage)))
                {
                    nextSpinHit = Time.time + 0.6f;
                    Push(Flat(target.transform.position - transform.position) * 9f); // выносит за круг
                    IsometricCameraFollow.ShakeMain(0.3f, 0.25f);
                }
                SmashCovers(transform.position, spinInner - 1f, spinOuter);
            }
            if (Time.time < actionEndTime)
            {
                return;
            }
            current = SevenAction.None;
            StopSpin();
            if (Combos && !secondSpin && target != null && target.IsAlive && FlatDistance(target.transform.position) <= spinOuter + 2f)
            {
                secondSpin = true;
                StartSpin(); // в ярости раскручивается ещё раз
                return;
            }
            secondSpin = false;
            nextSpin = Time.time + spinCooldown * CooldownMultiplier;
            nextPunch = Time.time + 0.7f;
        }

        private void StopSpin()
        {
            Visual?.SetFlag("Spin", false);
            chains?.Spin(false);
        }

        // ---------- Рывок цепью ----------

        private bool SeesHero(Vector3 hero, float distance)
        {
            Vector3 way = Flat(hero - transform.position);
            float open = ClearWay(way, distance);
            return open >= distance - 0.6f || CoverAt(transform.position + way * open) != null; // за створку бьёт: пусть сносит
        }

        private SevenDoor CoverAt(Vector3 point)
        {
            foreach (SevenDoor cover in covers)
            {
                if (cover != null && new Vector2(cover.transform.position.x - point.x, cover.transform.position.z - point.z).magnitude < 1.9f)
                {
                    return cover;
                }
            }
            return null;
        }

        private void StartChain(Vector3 aim)
        {
            actionDirection = Flat(aim - transform.position);
            lineLength = Mathf.Min(chainMaxRange, FlatDistance(aim) + 2.5f);
            float windup = chainWindup * (IsEnraged ? 0.88f : 1f);
            Begin(SevenAction.ChainWindup, windup);
            TelegraphMarker.SpawnLine(transform.position, actionDirection, lineLength, chainWidth, windup, telegraphMaterial);
            Visual?.Action("Hook", windup);
        }

        private void DoChain()
        {
            Vector3 origin = transform.position;
            float length = ClearWay(actionDirection, lineLength);
            bool hit = false;
            if (target != null && target.IsAlive)
            {
                Vector3 to = target.transform.position - origin;
                to.y = 0f;
                float along = Vector3.Dot(to, actionDirection);
                float across = (to - actionDirection * along).magnitude;
                if (along > 0f && along <= length && across <= chainWidth * 0.5f + 0.4f)
                {
                    hit = true;
                    length = along;
                    target.TakeDamage(Damage(chainDamage));
                    Push(-actionDirection * Mathf.Sqrt(2f * 25f * Mathf.Max(0f, along - 2.6f))); // торможение героя 25 м/с²
                    IsometricCameraFollow.ShakeMain(0.25f, 0.25f);
                }
            }
            Vector3 end = origin + actionDirection * length;
            end.y = target != null ? target.transform.position.y : 1f;
            chains?.Throw(end, hit ? 0.55f : 0.5f, hit ? target.transform : null);
            SoundPlayer.PlayAt("hit_metal", end, 1f, 0.8f);
            NoiseEvents.Emit(end, 12f);
            if (!hit)
            {
                SevenDoor cover = CoverAt(end);
                if (cover != null)
                {
                    covers.Remove(cover);
                    cover.Smash();
                }
                else if (length < lineLength - 0.3f)
                {
                    EffectPool.Impact(end, -actionDirection, null);
                }
            }
            Begin(SevenAction.Pulling, hit ? 0.5f : 0.45f);
            nextChain = Time.time + chainCooldown * CooldownMultiplier;
        }

        // ---------- Створки ----------

        private SevenDoor NearestDoor()
        {
            SevenDoor best = null;
            float near = 15f; // дальше не идёт: рвёт пол под ногами
            foreach (SevenDoor door in doors)
            {
                if (door == null || door.Torn)
                {
                    continue;
                }
                float away = FlatDistance(door.Stand);
                if (away < near)
                {
                    near = away;
                    best = door;
                }
            }
            return best;
        }

        private void EndWalk() => agent.stoppingDistance = data.attackRange * 0.7f;

        private void TickGoToDoor()
        {
            if (goal == null || goal.Torn || target == null || Time.time >= actionEndTime || FlatDistance(target.transform.position) < punchRange * 0.8f)
            {
                EndWalk();
                current = SevenAction.None; // не дошёл или герой сам пришёл под руку
                nextThrow = Time.time + 3f;
                return;
            }
            FaceTowards(goal.transform.position);
            if (FlatDistance(goal.Stand) > 1f)
            {
                MoveTo(goal.Stand);
                return;
            }
            StopMoving();
            EndWalk();
            goal.Tear();
            IsometricCameraFollow.ShakeMain(0.25f, 0.3f);
            NoiseEvents.Emit(transform.position, 18f);
            StartThrow(true);
        }

        private void StartThrow(bool door)
        {
            throwsDoor = door;
            aimPoint = target.transform.position;
            Begin(SevenAction.ThrowWindup, throwWindup);
            Visual?.Action("Throw", throwWindup);
            if (door)
            {
                Hold();
            }
        }

        private void DoThrow()
        {
            Vector3 origin = held != null ? held.position : transform.position + Vector3.up * (1.1f * BodyScale);
            Quaternion turn = held != null ? held.rotation : transform.rotation;
            DropHeld();
            nextThrow = Time.time + throwCooldown * CooldownMultiplier;
            if (target == null)
            {
                return;
            }
            Vector3 point = LeadPoint(throwFlight * 0.7f);
            float radius = throwsDoor ? throwRadius : throwRadius * 0.85f;
            TelegraphMarker.Spawn(point, radius, throwFlight, telegraphMaterial, null, true);
            Vector3 from = transform.position;
            BossDebris.Launch(origin, point, throwFlight, radius, Damage(throwsDoor ? throwDamage : throwDamage * 0.75f), null, 1f,
                throwsDoor ? landed => PlaceCover(landed, from) : (System.Action<Vector3>)null, throwsDoor ? doorModel : chunkModel, turn);
        }

        private void PlaceCover(Vector3 at, Vector3 from)
        {
            covers.RemoveAll(c => c == null);
            if (covers.Count >= maxCovers)
            {
                covers[0].Smash();
                covers.RemoveAt(0);
            }
            // Герой мог остаться на том же месте: створка встаёт перед ним, а не сквозь него
            Vector3 toBoss = Flat(from - at);
            Vector3 place = at + toBoss * 0.9f;
            if (NavMesh.SamplePosition(place, out NavMeshHit hit, 2f, NavMesh.AllAreas))
            {
                place = hit.position;
            }
            covers.Add(SevenDoor.Drop(doorModel, place, from, doorScale));
        }

        protected override void BarrageShot(Vector3 point) =>
            BarrageDebris(transform.position + Vector3.up * (1.1f * BodyScale), point, null, chunkModel, 1f);

        // ---------- Что в руках ----------

        private void Hold()
        {
            if (held == null && (throwsDoor ? doorModel : chunkModel) != null)
            {
                held = Instantiate(throwsDoor ? doorModel : chunkModel).transform;
                foreach (Collider c in held.GetComponentsInChildren<Collider>())
                {
                    Destroy(c);
                }
            }
        }

        private void DropHeld()
        {
            if (held != null)
            {
                Destroy(held.gameObject);
                held = null;
            }
        }

        private void LateUpdate()
        {
            bool throwing = current == SevenAction.ThrowWindup || current == SevenAction.BarrageWindup;
            if (!throwing || IsDead || Visual == null || Visual.Animator == null || !Visual.Animator.isHuman)
            {
                return;
            }
            if (Time.time >= actionEndTime - throwWindup * (1f - GrabAt))
            {
                Hold();
            }
            if (held == null)
            {
                return;
            }
            Transform left = Visual.Animator.GetBoneTransform(HumanBodyBones.LeftHand), right = Visual.Animator.GetBoneTransform(HumanBodyBones.RightHand);
            Vector3 palms = ((left.position - left.parent.position).normalized + (right.position - right.parent.position).normalized) * (0.09f * BodyScale);
            Vector3 across = right.position - left.position;
            // Створка лежит на ладонях поперёк: длинной стороной от руки к руке
            Quaternion turn = throwsDoor ? Quaternion.LookRotation(palms, Vector3.Cross(across, palms)) * Quaternion.Euler(0f, 0f, 90f) : Quaternion.LookRotation(across, palms);
            held.SetPositionAndRotation((left.position + right.position) * 0.5f + palms, turn);
        }
    }
}
