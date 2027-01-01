using SurvivalLife.Audio;
using SurvivalLife.Combat;
using SurvivalLife.Localization;
using SurvivalLife.Raid;
using SurvivalLife.UI;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Умения бойцов «Железной роты» с военной базы (<see cref="RaiderData.trick"/>): щитоносец идёт на героя за щитом,
    /// сапёр ставит мины у себя за спиной и бросает гранаты, даже когда видит героя, при офицере рядом все стреляют метче.
    /// </summary>
    public partial class RaiderAI
    {
        private const float WatchTurn = 110f; // градусов в секунду: за спину можно успеть зайти

        private Vector3 watchPost;
        private System.Func<Vector3> watch;

        /// <summary>Сторожит: не бродит, стоит на месте и смотрит, куда скажут (охрана водителя на заводе).</summary>
        public void Watch(Vector3 post, System.Func<Vector3> look)
        {
            watchPost = post;
            watch = look;
        }

        private void TickWatch()
        {
            if (FlatDistance(watchPost) > 1f)
            {
                if (Time.time >= nextGuardMove)
                {
                    nextGuardMove = Time.time + 1f;
                    agent.isStopped = false;
                    agent.SetDestination(SnapToNavMesh(watchPost));
                }
                return;
            }
            agent.isStopped = true;
            Vector3 way = Flat(watch() - transform.position);
            if (way.sqrMagnitude > 0.1f)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(way), WatchTurn * Time.deltaTime);
            }
        }

        // ---------- Уходит ----------

        private const float LeavePause = 1.1f, LeaveSeconds = 45f, GoneAway = 30f;

        private Vector3 leaveTo;
        private float leaveAt, leaveUntil;
        private Camera view;

        /// <summary>Опустил оружие и уходит: он больше не враг, пули и зомби его не трогают.</summary>
        public bool GaveUp { get; private set; }

        /// <summary>Наслушался (перекличка в секторе): опускает оружие, идёт к этой точке и пропадает, когда его не видно. Убитым не считается.</summary>
        public void GiveUp(Vector3 to)
        {
            if (GaveUp || state == State.Dead)
            {
                return;
            }
            GaveUp = true;
            SoundPlayer.PlayAt("weapon_drop", transform.position, 1f, 1f, 0.35f);
            SeesHero = false;
            StopAim();
            target = null;
            state = State.Guard;
            health.Untouchable = true;
            health.SetTeam(Team.Neutral);
            foreach (Collider part in GetComponentsInChildren<Collider>())
            {
                part.enabled = false; // уходит сквозь толпу и под пулями
            }
            leaveTo = to;
            leaveAt = Time.time + LeavePause;
            leaveUntil = leaveAt + LeaveSeconds;
            view = Camera.main;
            agent.updateRotation = true;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
            if (agent.enabled && agent.isOnNavMesh)
            {
                agent.isStopped = true;
            }
        }

        private void TickLeaving()
        {
            if (body != null)
            {
                body.Set(false, false, false, false, null);
            }
            if (Time.time < leaveAt)
            {
                return; // постоял, опустил оружие
            }
            if (agent.isStopped)
            {
                agent.isStopped = false;
                agent.stoppingDistance = 0.5f;
                agent.SetDestination(SnapToNavMesh(leaveTo));
            }
            agent.speed = Mathf.Lerp(data.walkSpeed, data.runSpeed, 0.35f);
            bool came = !agent.pathPending && agent.remainingDistance < 1f;
            bool far = player == null || FlatDistance(player.transform.position) > GoneAway;
            if ((came || far || Time.time > leaveUntil) && !OnScreen())
            {
                Destroy(gameObject);
            }
        }

        private bool OnScreen()
        {
            if (view == null)
            {
                return false;
            }
            Vector3 at = view.WorldToViewportPoint(transform.position);
            return at.z > 0f && at.x > -0.06f && at.x < 1.06f && at.y > -0.1f && at.y < 1.06f;
        }

        private const float OrdersReach = 17f;
        private const float OrderedSpread = 0.5f;
        private const float PlantTime = 0.95f;
        private const int MinesAtOnce = 3;

        [Tooltip("Мина сапёра")]
        [SerializeField] private GameObject minePrefab;

        private RiotShield shield;
        private bool ordered;          // рядом живой офицер
        private float nextOrders;
        private float plantEnd = -1f;
        private float nextMine;
        private readonly GameObject[] mines = new GameObject[MinesAtOnce];

        public RiotShield Shield => shield;
        public bool UnderOrders => ordered;

        private void SetupTrick()
        {
            if (data.trick == RaiderTrick.Shield)
            {
                shield = RiotShield.Attach(gameObject, visual != null ? visual.Model : null, data.shieldHealth, Scale);
            }
            nextMine = Time.time + 2f;
        }

        private float TurnSpeed => shield != null && !shield.Broken ? data.shieldTurn : 540f;
        private float SpreadFactor => ordered ? OrderedSpread : 1f;

        private void TickOrders()
        {
            if (Time.time < nextOrders)
            {
                return;
            }
            nextOrders = Time.time + 0.8f;
            ordered = false;
            if (!data.ownArmy || data.trick == RaiderTrick.Officer)
            {
                return;
            }
            var all = Health.All;
            for (int i = 0; i < all.Count; i++)
            {
                Health h = all[i];
                if (h != null && h.IsAlive && h != health && h.TryGetComponent(out RaiderAI other) && other.data != null && !other.GaveUp &&
                    other.data.trick == RaiderTrick.Officer && FlatDistance(h.transform.position) <= OrdersReach)
                {
                    ordered = true;
                    if (InCombat && target == player)
                    {
                        RaidNotice.ShowOnce("officer", Loc.Get("ui.raid.officer"), 7f);
                    }
                    return;
                }
            }
        }

        /// <summary>true — занят своим делом, обычный бой в этом кадре не нужен.</summary>
        private bool TickTrick(bool sees)
        {
            switch (data.trick)
            {
                case RaiderTrick.Shield when shield != null && !shield.Broken:
                    TickShieldman(sees);
                    return true;
                case RaiderTrick.Sapper:
                    return TickSapper(sees);
            }
            return false;
        }

        /// <summary>Идёт прямо на героя, лицом к нему, и стреляет из-за щита. Прятаться ему незачем; поворачивается медленно.</summary>
        private void TickShieldman(bool sees)
        {
            Vector3 at = sees ? target.transform.position : lastSeenPosition;
            float distance = FlatDistance(at);
            phase = CombatPhase.Fire;
            if (!sees || distance > 3.6f)
            {
                MoveTo(at, distance > 14f ? data.runSpeed : data.walkSpeed);
            }
            else
            {
                agent.isStopped = true;
            }
            agent.updateRotation = !sees;
            if (!sees)
            {
                return;
            }
            Face(at);
            bool onTarget = Vector3.Angle(transform.forward, Flat(at - transform.position)) < 14f;
            if (onTarget && !reloading && distance <= data.range * 0.85f && Time.time >= nextShot && ammo > 0)
            {
                Shoot();
                nextShot = Time.time + 1f / data.fireRate;
            }
        }

        private bool TickSapper(bool sees)
        {
            if (plantEnd > 0f)
            {
                agent.isStopped = true;
                phase = CombatPhase.Hide; // присел
                if (Time.time < plantEnd)
                {
                    return true;
                }
                plantEnd = -1f;
                PlantMine();
                if (TryFindCover(target.transform.position, true, out Vector3 away))
                {
                    MoveTo(away, data.runSpeed);
                    phaseEndTime = Time.time + 2.2f;
                }
                return true;
            }
            if (minePrefab != null && sees && target == player && Time.time >= nextMine && FlatDistance(target.transform.position) < 10f && FreeMine() >= 0)
            {
                nextMine = Time.time + 13f;
                StopAim();
                plantEnd = Time.time + PlantTime;
                RaidNotice.ShowOnce("sapper", Loc.Get("ui.raid.sapper"), 7f);
                return true;
            }
            return false;
        }

        private int FreeMine()
        {
            for (int i = 0; i < mines.Length; i++)
            {
                if (mines[i] == null)
                {
                    return i;
                }
            }
            return -1;
        }

        private void PlantMine()
        {
            int slot = FreeMine();
            Vector3 at = transform.position + transform.forward * 0.55f;
            if (slot < 0 || !NavMesh.SamplePosition(at, out NavMeshHit hit, 2f, NavMesh.AllAreas))
            {
                return;
            }
            mines[slot] = Instantiate(minePrefab, new Vector3(hit.position.x, 0f, hit.position.z), Quaternion.Euler(0f, Random.value * 360f, 0f));
            if (mines[slot].TryGetComponent(out LandMine mine))
            {
                mine.Plant();
            }
        }

        /// <summary>Сапёр кидает гранату и на виду, но не в упор.</summary>
        private bool SapperThrows(bool sees)
        {
            if (data.trick != RaiderTrick.Sapper || !sees || plantEnd > 0f || target != player)
            {
                return false;
            }
            float distance = FlatDistance(target.transform.position);
            return distance > 6.5f && distance < 16f;
        }

        private void DropTrick()
        {
            if (shield != null && !shield.Broken)
            {
                shield.Break(transform.forward);
            }
            if (data != null && data.trick == RaiderTrick.Officer && InCombatNear())
            {
                RaidNotice.ShowOnce("officer_dead", Loc.Get("ui.raid.officer_dead"), 5f);
            }
        }

        private bool InCombatNear()
        {
            var all = Health.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] != null && all[i].IsAlive && all[i].TryGetComponent(out RaiderAI other) && other != this && other.ordered)
                {
                    return true;
                }
            }
            return false;
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }
    }
}
