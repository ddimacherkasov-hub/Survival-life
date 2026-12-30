using System;
using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Enemies;
using SurvivalLife.Raid;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Ночная орда, которую Вилли отбивает сам (26.12). Зомби — рейдовые префабы: здоровье, броня, удары и смерть обычные.
    /// Снаружи сетки для ходьбы нет, поэтому до пролома их ведёт этот класс: идут волнами, рвут секции забора, достают
    /// Вилли через доски. Сломали секцию — лезут в дыру (<see cref="FenceBreach"/>). Во дворе кто-то ломает турель у
    /// пролома, остальные бегут к Вилли: дальше <see cref="ZombieAI"/> охотится сам. Охрана и турели стреляют, как раньше, но теперь по-настоящему.
    /// Начинает и заканчивает бой <see cref="NightDefense"/>.
    /// </summary>
    public partial class NightBattleView
    {
        private class LiveZombie
        {
            public ZombieAI Ai;
            public Health Body;
            /// <summary>Сколько единиц силы орды в этом зомби.</summary>
            public float Weight;
            /// <summary>Поднял мину заставы: не дойдёт.</summary>
            public bool Mined;
            public float Walked;
            public bool Inside;
            public float Height;
            /// <summary>Какую секцию забора рвёт; −1 — ещё не выбрал.</summary>
            public int Section = -1;
            /// <summary>Пролез и ломает эту турель; null — охотится на Вилли.</summary>
            public BuildingLot Prey;
            public float PreyHealth;
            public float NextSwing;
            /// <summary>С какого времени стоит у забора: чем дольше, тем злее (<see cref="NightAttackSettings.rageSeconds"/>).</summary>
            public float AtFenceSince;
            public float NextLook;
            public float NextHunt;
            public float TrapTick;
            public Action Died;
            /// <summary>Сначала сюда (в обход застав у дороги), потом к ограде.</summary>
            public Vector3? Via;
        }

        private class Wave
        {
            public Vector3 Side;
            /// <summary>«Последний рубеж»: идут сразу отсюда; null — обычная волна.</summary>
            public Vector3[] Sides;
            public readonly List<(GameObject prefab, float weight)> Members = new List<(GameObject, float)>();
        }

        /// <summary>Что творится с одной стороны ограды — для стрелок на экране.</summary>
        public struct Threat
        {
            public int Count;
            /// <summary>Ближайший к герою зомби с этой стороны.</summary>
            public Vector3 Nearest;
            /// <summary>Когда по ограде с этой стороны били в последний раз.</summary>
            public float HitAt;
        }

        private const float ApproachFrom = 13f;   // из темноты выходят в стольких метрах от ограды
        private const float SectionReach = 5f;    // секцию забора выбирает не дальше этого от себя
        private const float PreyReach = 4.5f;     // турель у пролома, до которой дотянутся
        private const float PreyChance = 0.7f;    // столько пролезших бросаются на турель, остальные — к Вилли
        private const float HeroNear = 4f;        // Вилли ближе — турель подождёт
        private const float HoleReach = 16f;      // свернёт к готовой дыре, если она не дальше
        private const float FenceBite = 2.3f;     // достаёт Вилли через доски
        private const float Quiet = 45f;          // столько секунд ничего не происходит — отставшие уходят
        private const float RoadHalf = 3f;        // дорога к воротам
        private const float OutpostEnd = 14.5f;   // по сторонам от неё — участки заставы
        private const float MaxHarmWeight = 6f;   // Таран весит за десятерых, но склад один грабит не быстрее толстяка
        private const float SideShare = 0.75f;    // доля волны, что идёт с главной стороны

        private static Vector3 SideOf(int index) => index switch
        {
            0 => Vector3.forward,
            1 => Vector3.right,
            2 => Vector3.back,
            _ => Vector3.left,
        };

        private bool live;
        private Health hero;
        private NightShade shade; // пятна под ногами у всех, кто во дворе
        private readonly Queue<Wave> waves = new Queue<Wave>();
        private Wave current;
        private float nextSpawn;
        private float nextWave;
        private int maxAlive;
        private float estimate;          // на сколько секунд растянут огонь охраны и турелей
        private bool campHits;           // этот урон нанёс лагерь, а не Вилли
        private float eventAt;
        private float insideSeconds;
        private float nextFlush;
        private readonly Dictionary<BuildingLot, float> clawed = new Dictionary<BuildingLot, float>();
        private readonly Dictionary<BuildingLot, float> trapLeft = new Dictionary<BuildingLot, float>();
        private readonly Dictionary<int, float> torn = new Dictionary<int, float>();
        private List<BuildingLot> trapLots = new List<BuildingLot>();
        private readonly Threat[] threats = new Threat[4];

        /// <summary>Идёт настоящий бой с ордой.</summary>
        public bool IsLive => live;
        public int WaveCount { get; private set; }
        public int WaveNumber { get; private set; }
        /// <summary>Сколько зомби сейчас на базе.</summary>
        public int AliveCount => zombies.Count;
        public int InsideCount { get; private set; }
        public int EverInside { get; private set; }
        /// <summary>Орда кончилась.</summary>
        public bool IsWon => live && current == null && waves.Count == 0 && zombies.Count == 0;
        public IReadOnlyList<Threat> Threats => threats;
        /// <summary>Волну перебили, следующая ещё не пошла.</summary>
        public bool BetweenWaves => live && WaveNumber > 0 && current == null && waves.Count > 0;

        /// <summary>Ближайший живой зомби (inside — только во дворе); null — таких нет.</summary>
        public Vector3? NearestZombie(Vector3 from, bool inside = false)
        {
            Vector3? best = null;
            foreach (Zombie z in zombies)
            {
                if (z.Go != null && z.Live != null && (!inside || z.Live.Inside) &&
                    (best == null || Flat(z.Go.transform.position - from).sqrMagnitude < Flat(best.Value - from).sqrMagnitude))
                {
                    best = z.Go.transform.position;
                }
            }
            return best;
        }

        /// <summary>Ближайший охранник или турель; null — помочь некому.</summary>
        public Vector3? NearestHelper(Vector3 from)
        {
            Vector3? best = null;
            foreach (Shooter shooter in shooters)
            {
                if (shooter.Source != null &&
                    (best == null || Flat(shooter.Source.position - from).sqrMagnitude < Flat(best.Value - from).sqrMagnitude))
                {
                    best = shooter.Source.position;
                }
            }
            return best;
        }

        /// <summary>Зомби убит. true — это сделал Вилли, false — охрана, турели, ловушка или мина.</summary>
        public event Action<ZombieAI, bool> Slain;
        /// <summary>Пошла волна: номер и сторона света (0 — север, дальше по часовой).</summary>
        public event Action<int, int> WaveStarted;
        /// <summary>Пролом: в этом месте ограда рухнула.</summary>
        public event Action<Vector3> Breached;

        public static int SideIndex(Vector3 outward) => Mathf.Abs(outward.x) > Mathf.Abs(outward.z)
            ? (outward.x > 0f ? 1 : 3)
            : (outward.z > 0f ? 0 : 2);

        // ---------- Начало и конец ----------

        public void BeginLive(Health player)
        {
            if (active)
            {
                Clear();
            }
            NightAttackSettings s = attacks.Numbers;
            live = active = true;
            ending = raidMode = breaking = false;
            hero = player;
            shade = gameObject.AddComponent<NightShade>();
            shade.Setup(player.transform, GameSession.Instance.ConditionSettings, true, false);
            if (fence == null)
            {
                fence = FindAnyObjectByType<FenceBreach>();
            }
            focusPoints.Clear();
            foreach (BuildingLot lot in camp.DefenseLots())
            {
                focusPoints.Add(Flat(lot.transform.position));
            }
            clawed.Clear();
            trapLeft.Clear();
            torn.Clear();
            trapLots = camp.TrapLots();
            announced.Clear();
            if (fence != null)
            {
                foreach (FenceBreach.Hole hole in fence.Holes)
                {
                    announced.Add(hole); // эти дыры были и до боя: забор не починили
                }
            }
            insideSeconds = 0f;
            InsideCount = EverInside = 0;
            current = null;
            nextWave = Time.time + 2f;
            boss = null;
            if (attacks.IsLastStand)
            {
                PlanStand(attacks.Stand);
            }
            else
            {
                float size = SizeOf(attacks.BattleStrength);
                estimate = Mathf.Lerp(s.battleSeconds.x, s.battleSeconds.y, size);
                maxAlive = Mathf.RoundToInt(Mathf.Lerp(s.maxAlive.x, s.maxAlive.y, size));
                PlanWaves(size);
            }
            eventAt = Time.time;
            nextLine = Time.time + 3f;
            for (int i = 0; i < threats.Length; i++)
            {
                threats[i] = new Threat { HitAt = float.NegativeInfinity };
            }
            RefreshShooters();
            Debug.Log($"[Camp] Орда пошла: сила {attacks.BattleStrength - attacks.BattleSlain:0.#}, волн {WaveCount}, " +
                      $"стрелков {shooters.Count}, огонь растянут на {estimate:0} с");
        }

        /// <summary>Бой окончен: живых убрать, оборону досчитать.</summary>
        public void EndLive()
        {
            if (!live)
            {
                return;
            }
            FlushDamage();
            Destroy(shade);
            foreach (KeyValuePair<BuildingLot, float> trap in new List<KeyValuePair<BuildingLot, float>>(trapLeft))
            {
                SpendTrap(trap.Key); // хоть раз сработала — к утру от неё ничего не осталось
            }
            foreach (Zombie z in zombies)
            {
                z.Live.Body.Died -= z.Live.Died;
                Destroy(z.Go);
            }
            zombies.Clear();
            waves.Clear();
            current = null;
            hero = null;
            live = false;
            Clear();
        }

        private float SizeOf(float strength) =>
            Mathf.Clamp01((strength - 8f) / Mathf.Max(1f, attacks.Numbers.fullStrength - 8f));

        // ---------- Волны ----------

        private void PlanWaves(float size)
        {
            NightAttackSettings s = attacks.Numbers;
            waves.Clear();
            float left = Mathf.Max(0f, attacks.BattleStrength - attacks.BattleSlain);
            WaveCount = Mathf.Max(1, Mathf.RoundToInt(Mathf.Lerp(s.waves.x, s.waves.y, size)));
            WaveNumber = 0;
            float parts = WaveCount * (WaveCount + 3) / 2f; // волны растут: 2, 3, 4...
            float budget = 0f;
            for (int i = 0; i < WaveCount; i++)
            {
                int main = attacks.ComingSide; // первая, третья, пятая волна — оттуда, откуда обещало радио
                int side = i % 2 == 0 ? main : PickSide(main);
                var wave = new Wave { Side = SideOf(side) };
                budget += left * (i + 2) / parts;
                while (budget > 0.05f)
                {
                    GameObject prefab = PickMember(s, size, budget, out float weight);
                    if (prefab == null)
                    {
                        break;
                    }
                    wave.Members.Add((prefab, Mathf.Min(weight, budget)));
                    budget -= weight;
                }
                waves.Enqueue(wave);
            }
        }

        /// <summary>Отвлекающая волна: чаще туда, где стоит оборона, но не с главной стороны.</summary>
        private int PickSide(int not)
        {
            var weights = new float[4];
            for (int i = 0; i < 4; i++)
            {
                weights[i] = i == not ? 0f : 1f;
            }
            foreach (Vector3 focus in focusPoints)
            {
                int side = SideIndex(focus);
                weights[side] += side == not ? 0f : 0.5f;
            }
            float roll = Random.value * (weights[0] + weights[1] + weights[2] + weights[3]);
            for (int i = 0; i < 4; i++)
            {
                roll -= weights[i];
                if (roll <= 0f && weights[i] > 0f)
                {
                    return i;
                }
            }
            return not == 0 ? 1 : 0;
        }

        private GameObject PickMember(NightAttackSettings s, float size, float budget, out float weight)
        {
            weight = 1f;
            float total = 0f;
            HordeMember lightest = null;
            float lightestWeight = float.MaxValue;
            foreach (HordeMember member in s.horde)
            {
                float own = WeightOf(member, s);
                if (own <= 0f)
                {
                    continue;
                }
                if (own < lightestWeight)
                {
                    lightestWeight = own;
                    lightest = member;
                }
                total += own <= budget + 0.5f ? Mathf.Lerp(member.weight, member.fullWeight, size) : 0f;
            }
            float roll = Random.value * total;
            foreach (HordeMember member in s.horde)
            {
                float own = WeightOf(member, s);
                if (own <= 0f || own > budget + 0.5f)
                {
                    continue;
                }
                roll -= Mathf.Lerp(member.weight, member.fullWeight, size);
                if (roll <= 0f)
                {
                    weight = own;
                    return member.prefab;
                }
            }
            weight = lightestWeight;
            return lightest?.prefab;
        }

        private static float WeightOf(HordeMember member, NightAttackSettings s)
        {
            if (member == null || member.prefab == null || !member.prefab.TryGetComponent(out ZombieAI ai) || ai.Data == null)
            {
                return 0f;
            }
            return ai.Data.maxHealth / s.healthPerStrength;
        }

        private void UpdateWaves()
        {
            if (current == null)
            {
                if (waves.Count == 0 || Time.time < nextWave)
                {
                    return;
                }
                current = waves.Dequeue();
                WaveNumber++;
                nextSpawn = Time.time;
                WaveStarted?.Invoke(WaveNumber, SideIndex(current.Side));
            }
            if (current.Members.Count == 0 && attacks.IsLastStand)
            {
                EndStandWave();
                return;
            }
            if (current.Members.Count == 0)
            {
                // Следующая — когда эту почти перебили или когда с ней возятся слишком долго
                bool late = Time.time - nextSpawn > attacks.Numbers.waveMax && zombies.Count < maxAlive * 0.7f;
                if (zombies.Count <= Mathf.Max(1, maxAlive / 4) || late)
                {
                    current = null;
                    nextWave = Time.time + attacks.Numbers.waveGap;
                }
                return;
            }
            if (Time.time < nextSpawn || zombies.Count >= maxAlive)
            {
                return;
            }
            nextSpawn = Time.time + Random.Range(0.35f, 0.9f);
            (GameObject prefab, float weight) member = current.Members[current.Members.Count - 1];
            current.Members.RemoveAt(current.Members.Count - 1);
            Vector3 from = current.Sides != null ? current.Sides[Random.Range(0, current.Sides.Length)]
                : Random.value < SideShare ? current.Side : SideOf(Random.Range(0, 4));
            SpawnLive(member.prefab, member.weight, from);
        }

        private void SpawnLive(GameObject prefab, float weight, Vector3 outward)
        {
            Vector3 along = Vector3.Cross(Vector3.up, outward);
            float shift = Random.Range(-fenceHalf + 2f, fenceHalf - 2f);
            // На этой стороне есть оборона — большинство идёт к ней, а не в пустой угол
            var near = focusPoints.FindAll(f => Vector3.Dot(f.normalized, outward) > 0.7f);
            if (near.Count > 0 && Random.value < 0.7f)
            {
                shift = Mathf.Clamp(Vector3.Dot(near[Random.Range(0, near.Count)], along) + Random.Range(-3f, 3f),
                    -fenceHalf + 1f, fenceHalf - 1f);
            }
            Vector3 target = outward * (fenceHalf + 0.9f) + along * shift;
            Vector3 start = target + outward * (ApproachFrom + Random.Range(-1f, 2.5f)) + along * Random.Range(-2.5f, 2.5f);
            float height = prefab.TryGetComponent(out NavMeshAgent agent) ? agent.baseOffset : 1f;
            GameObject go = Instantiate(prefab, start + Vector3.up * height, Quaternion.LookRotation(-outward), transform);
            var ai = go.GetComponent<ZombieAI>();
            ai.LeadByHand();
            if (go.TryGetComponent(out Items.LootDropOnDeath drop))
            {
                drop.enabled = false; // добычу за ночь собирают утром, см. отчёт
            }
            var zombie = new Zombie
            {
                Go = go,
                State = ZState.Walking,
                Target = target,
                Live = new LiveZombie
                {
                    Ai = ai, Body = go.GetComponent<Health>(), Weight = weight, Height = height,
                    NextLook = Time.time + Random.Range(0f, 0.5f),
                },
            };
            if (outward.z < -0.5f && Mathf.Abs(shift) > RoadHalf && Mathf.Abs(shift) < OutpostEnd)
            {
                // Перед воротами по сторонам дороги стоят застава и минное поле: идут по дороге, а у забора расходятся
                float lane = Mathf.Sign(shift) * Random.Range(0.3f, RoadHalf);
                go.transform.position = outward * (fenceHalf + ApproachFrom + Random.Range(0f, 2.5f)) + along * lane + Vector3.up * height;
                zombie.Live.Via = outward * (fenceHalf + 1.1f) + along * lane;
            }
            bool isBoss = go.TryGetComponent(out StandBoss strong);
            zombie.Live.Mined = minesLeft > 0f && !isBoss;
            minesLeft -= zombie.Live.Mined ? weight : 0f;
            zombie.Live.Died = () => OnLiveDied(zombie);
            zombie.Live.Body.Died += zombie.Live.Died;
            zombies.Add(zombie);
            eventAt = Time.time;
            if (isBoss)
            {
                boss = strong;
                BossCame?.Invoke(strong);
            }
        }

        private float minesLeft;

        /// <summary>Минное поле заставы: первые зомби на столько силы подорвутся на подходе.</summary>
        public void LayMines(float strength) => minesLeft = strength;

        private void OnLiveDied(Zombie z)
        {
            z.State = ZState.Dying;
            zombies.Remove(z);
            InsideCount -= z.Live.Inside ? 1 : 0;
            eventAt = Time.time;
            attacks.ReportSlain(z.Live.Weight);
            Slain?.Invoke(z.Live.Ai, !campHits);
        }

        // ---------- Кадр боя ----------

        private void UpdateLive(float dt)
        {
            if (hero == null)
            {
                return;
            }
            if (Time.time >= nextShooterRefresh)
            {
                RefreshShooters();
            }
            Shoot();
            UpdateFlashes();
            Chatter();
            UpdateWaves();
            for (int i = 0; i < threats.Length; i++)
            {
                threats[i].Count = 0;
            }
            for (int i = zombies.Count - 1; i >= 0; i--)
            {
                if (i < zombies.Count) // мина могла убить и соседа
                {
                    MoveLive(zombies[i], dt);
                }
            }
            Separate();
            if (Time.time >= nextFlush)
            {
                nextFlush = Time.time + 1f;
                FlushDamage();
            }
            if (zombies.Count > 0 && Time.time - eventAt > Quiet)
            {
                LeaveStragglers();
            }
        }

        private void MoveLive(Zombie z, float dt)
        {
            LiveZombie own = z.Live;
            Transform t = z.Go.transform;
            Vector3 at = Flat(t.position);
            if (own.Inside)
            {
                Rampage(z, dt);
                return;
            }
            Note(z, at);
            if (own.Mined && z.State == ZState.Walking && own.Walked > 4.5f)
            {
                EffectPool.Explosion(at + Vector3.up * 0.3f, 2.5f);
                CampHit(z, 100000f);
                return;
            }
            if (StepOnMine(at))
            {
                return;
            }
            if (own.Ai.Rooted)
            {
                return; // ревёт стоя
            }
            if (Bite(z, at))
            {
                return;
            }
            switch (z.State)
            {
                case ZState.Walking:
                    if (LookForHole(z, at))
                    {
                        return;
                    }
                    if (own.Via.HasValue)
                    {
                        if (StepTo(z, own.Via.Value, Mathf.Lerp(own.Ai.LedSpeed, own.Ai.LedRunSpeed, 0.4f), dt))
                        {
                            own.Via = null;
                        }
                        return;
                    }
                    if (StepTo(z, z.Target, Mathf.Lerp(own.Ai.LedSpeed, own.Ai.LedRunSpeed, 0.4f), dt))
                    {
                        z.State = ZState.AtFence;
                        own.AtFenceSince = Time.time;
                        PickSection(z);
                        own.NextSwing = Time.time + Random.Range(0.1f, 0.6f);
                    }
                    Trap(z, at, dt);
                    break;
                case ZState.AtFence:
                    if (LookForHole(z, at))
                    {
                        return;
                    }
                    if ((z.Target - at).sqrMagnitude > 0.35f)
                    {
                        StepTo(z, z.Target, own.Ai.LedSpeed, dt); // оттолкнули соседи или взрыв
                    }
                    t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(-Facing(z.Target)), 240f * dt);
                    Claw(z);
                    Trap(z, at, dt);
                    break;
                case ZState.Breaking:
                    if (own.Prey != null)
                    {
                        Gnaw(z, dt); // прямо за дырой турель: пока цела, дальше не пройти
                        return;
                    }
                    if (StepTo(z, z.Target, own.Ai.LedRunSpeed, dt))
                    {
                        if (z.Route.Count > 0)
                        {
                            z.Target = z.Route.Dequeue();
                            if (z.Route.Count == 0)
                            {
                                own.Prey = InTheWay(z.Hole);
                            }
                        }
                        else
                        {
                            GetIn(z);
                        }
                    }
                    break;
            }
        }

        /// <summary>Мина за забором: рвётся под первым, кто подошёл, и задевает соседних. Своих и забор не трогает.</summary>
        private bool StepOnMine(Vector3 at)
        {
            int side = SideIndex(at);
            NightAttackSettings s = attacks.Numbers;
            for (int i = 0; i < CampController.MinesPerSide; i++)
            {
                if (!camp.HasMine(side, i))
                {
                    continue;
                }
                Vector3 mine = CampController.MinePoint(side, i, fenceHalf);
                if ((mine - at).sqrMagnitude > s.mineTrigger * s.mineTrigger)
                {
                    continue;
                }
                camp.SpendMine(side, i);
                attacks.ReportFenceMine();
                EffectPool.Explosion(mine + Vector3.up * 0.3f, s.mineBlast);
                foreach (Zombie near in zombies.ToArray()) // убитые уходят из списка по ходу
                {
                    if (near.Go != null && !near.Live.Inside &&
                        (Flat(near.Go.transform.position) - mine).sqrMagnitude <= s.mineBlast * s.mineBlast)
                    {
                        CampHit(near, s.mineDamage);
                    }
                }
                return true;
            }
            return false;
        }

        private void Note(Zombie z, Vector3 at)
        {
            ref Threat threat = ref threats[SideIndex(at)];
            Vector3 from = Flat(hero.transform.position);
            if (threat.Count == 0 || (at - from).sqrMagnitude < (Flat(threat.Nearest) - from).sqrMagnitude)
            {
                threat.Nearest = z.Go.transform.position;
            }
            threat.Count++;
        }

        /// <summary>Шаг рукой: модель сама поймёт, идёт она или бежит. true — дошёл.</summary>
        private static bool StepTo(Zombie z, Vector3 target, float speed, float dt)
        {
            Transform t = z.Go.transform;
            Vector3 at = Flat(t.position);
            Vector3 left = Flat(target) - at;
            if (left.sqrMagnitude > 0.0004f)
            {
                t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(left), 360f * dt);
            }
            Vector3 next = Vector3.MoveTowards(at, Flat(target), speed * dt);
            z.Live.Walked += (next - at).magnitude;
            t.position = next + Vector3.up * z.Live.Height;
            return left.magnitude <= speed * dt + 0.15f;
        }

        /// <summary>Рядом уже дыра — туда. Раз в полсекунды.</summary>
        private bool LookForHole(Zombie z, Vector3 at)
        {
            LiveZombie own = z.Live;
            if (fence == null || Time.time < own.NextLook)
            {
                return false;
            }
            own.NextLook = Time.time + 0.4f;
            FenceBreach.Hole hole = fence.OpenNear(at, HoleReach);
            if (hole == null)
            {
                return false;
            }
            Announce(hole);
            Vector3 along = Vector3.Cross(Vector3.up, hole.Outward) * Random.Range(-0.3f, 0.3f);
            z.Hole = hole;
            z.State = ZState.Breaking;
            z.Route.Clear();
            z.Target = hole.Lane + hole.Outward * 1.3f + along;
            z.Route.Enqueue(hole.Lane + hole.Outward * 0.2f + along);
            z.Route.Enqueue(hole.Lane - hole.Outward * 2.6f + along);
            return true;
        }

        private void Announce(FenceBreach.Hole hole)
        {
            if (hole != null && !announced.Contains(hole))
            {
                announced.Add(hole);
                eventAt = Time.time;
                Breached?.Invoke(hole.Lane);
            }
        }

        private readonly HashSet<FenceBreach.Hole> announced = new HashSet<FenceBreach.Hole>();

        // ---------- У ограды ----------

        /// <summary>Вилли стоит прямо за досками — достаёт его, а не ограду.</summary>
        private bool Bite(Zombie z, Vector3 at)
        {
            LiveZombie own = z.Live;
            Vector3 to = Flat(hero.transform.position) - at;
            if (!hero.IsAlive || to.magnitude > FenceBite)
            {
                return false;
            }
            Transform t = z.Go.transform;
            t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(to), 360f * Time.deltaTime);
            if (Time.time >= own.NextSwing)
            {
                own.NextSwing = Time.time + own.Ai.AttackCooldown;
                own.Ai.Swing();
                hero.TakeDamage(own.Ai.AttackDamage);
            }
            return true;
        }

        private void Claw(Zombie z)
        {
            LiveZombie own = z.Live;
            if (Time.time < own.NextSwing)
            {
                return;
            }
            float pause = own.Ai.AttackCooldown;
            own.NextSwing = Time.time + pause;
            own.Ai.Swing();
            Vector3 outward = Facing(z.Target);
            threats[SideIndex(outward)].HitAt = Time.time;
            eventAt = Time.time;
            float damage = ClawDamage(own);
            if (own.Section < 0)
            {
                PickSection(z);
                return;
            }
            if (camp.IsSectionBroken(own.Section))
            {
                own.Section = -1; // доски рушатся: дальше — в дыру (LookForHole)
                return;
            }
            torn.TryGetValue(own.Section, out float sum);
            torn[own.Section] = sum + damage;
            EffectPool.Impact(z.Target - outward * 0.7f + Vector3.up * Random.Range(0.5f, 1.2f), outward, null);
            WallHits++;
        }

        /// <summary>Подошёл к забору: рвёт секцию, которая уже трещит, — туда и встаёт.</summary>
        private void PickSection(Zombie z)
        {
            LiveZombie own = z.Live;
            own.Section = fence != null ? fence.Weakest(Flat(z.Go.transform.position), SectionReach) : -1;
            if (own.Section < 0)
            {
                return;
            }
            Vector3 outward = Facing(z.Target);
            Vector3 along = Vector3.Cross(Vector3.up, outward);
            Vector3 lane = fence.LaneOf(own.Section);
            z.Target = outward * (fenceHalf + 0.9f) + along * (Vector3.Dot(lane, along) + Random.Range(-1f, 1f));
        }

        /// <summary>Урон ограде — раз в секунду: каждая поломка перерисовывает постройку.</summary>
        private void FlushDamage()
        {
            foreach (KeyValuePair<BuildingLot, float> hit in clawed)
            {
                attacks.ReportDamage(camp.DamageLot(hit.Key, hit.Value));
            }
            clawed.Clear();
            foreach (KeyValuePair<int, float> hit in torn)
            {
                attacks.ReportDamage(camp.DamageSection(hit.Key, hit.Value));
            }
            torn.Clear();
            trapLots = camp.TrapLots();
        }

        // ---------- Ловушки ----------

        private void Trap(Zombie z, Vector3 at, float dt)
        {
            LiveZombie own = z.Live;
            own.TrapTick += dt;
            if (own.TrapTick < 0.5f)
            {
                return;
            }
            own.TrapTick = 0f;
            foreach (BuildingLot lot in trapLots)
            {
                TrapData trap = camp.TrapOf(lot);
                if (trap == null || (Flat(lot.transform.position) + Facing(lot.transform.position) * 2f - at).sqrMagnitude > 9f)
                {
                    continue;
                }
                if (!trapLeft.TryGetValue(lot, out float left))
                {
                    left = trap.power * attacks.Numbers.healthPerStrength;
                }
                float damage = Mathf.Min(left, attacks.Numbers.trapDamagePerSecond * 0.5f);
                trapLeft[lot] = left - damage;
                own.Ai.ApplySlow(attacks.Numbers.trapSlow, 0.7f);
                if (trapLeft[lot] <= 0f)
                {
                    SpendTrap(lot);
                }
                CampHit(z, damage);
                return;
            }
        }

        private void SpendTrap(BuildingLot lot)
        {
            TrapData trap = camp.TrapOf(lot);
            trapLeft.Remove(lot);
            if (trap != null)
            {
                attacks.ReportTrap(trap.power);
                camp.SpendTrap(lot);
            }
        }

        // ---------- Во дворе ----------

        private void GetIn(Zombie z)
        {
            LiveZombie own = z.Live;
            z.State = ZState.Leaving; // по нему охрана тоже стреляет
            own.Inside = true;
            InsideCount++;
            EverInside++;
            eventAt = Time.time;
            own.Prey = !HeroClose(z) && Random.value < PreyChance ? TurretNear(Flat(z.Go.transform.position)) : null;
            own.PreyHealth = own.Body.Current;
            if (own.Prey == null)
            {
                Release(z);
            }
        }

        private static void Release(Zombie z)
        {
            z.Live.Prey = null;
            if (!z.Live.Ai.LetGo())
            {
                Debug.LogWarning("[Camp] Зомби пролез, а сетки рядом нет: " + z.Go.transform.position);
            }
        }

        private bool HeroClose(Zombie z) =>
            hero.IsAlive && Flat(hero.transform.position - z.Go.transform.position).sqrMagnitude < HeroNear * HeroNear;

        /// <summary>Целая турель прямо за дырой. null — пройти можно (пусто, рядом есть щель или одну уже сломали).</summary>
        private BuildingLot InTheWay(FenceBreach.Hole hole)
        {
            BuildingLot nearest = null;
            float best = float.MaxValue;
            foreach (BuildingLot lot in camp.DefenseLots())
            {
                Vector3 to = Flat(lot.transform.position) - Flat(hole.Lane);
                float aside = Mathf.Abs(Vector3.Dot(to, Vector3.Cross(Vector3.up, hole.Outward)));
                if (Mathf.Abs(Vector3.Dot(to, hole.Outward)) > 3f || aside > Mathf.Max(lot.Footprint.x, lot.Footprint.y) / 2f + 0.3f)
                {
                    continue;
                }
                if (camp.IsBroken(lot))
                {
                    return null;
                }
                if (aside < best)
                {
                    best = aside;
                    nearest = lot;
                }
            }
            return nearest;
        }

        private BuildingLot TurretNear(Vector3 at)
        {
            BuildingLot nearest = null;
            float best = PreyReach * PreyReach;
            foreach (BuildingLot lot in camp.DefenseLots())
            {
                float d = (Flat(lot.transform.position) - at).sqrMagnitude;
                if (d < best && !camp.IsBroken(lot))
                {
                    best = d;
                    nearest = lot;
                }
            }
            return nearest;
        }

        /// <summary>Ломает турель у пролома. Сломал, получил пулю или Вилли рядом — дальше охотится на него.</summary>
        private void Gnaw(Zombie z, float dt)
        {
            LiveZombie own = z.Live;
            bool down = camp.IsBroken(own.Prey) || !camp.HasDurability(own.Prey);
            if (!own.Inside)
            {
                if (down)
                {
                    own.Prey = null; // путь свободен — лезет дальше
                    return;
                }
            }
            else if (down || HeroClose(z) || own.Body.Current < own.PreyHealth * 0.7f)
            {
                Release(z);
                return;
            }
            Vector3 at = Flat(z.Go.transform.position);
            Vector3 center = Flat(own.Prey.transform.position);
            Vector2 half = own.Prey.Footprint * 0.4f;
            var edge = new Vector3(Mathf.Clamp(at.x, center.x - half.x, center.x + half.x), 0f, Mathf.Clamp(at.z, center.z - half.y, center.z + half.y));
            if ((edge - at).magnitude > 0.8f)
            {
                StepTo(z, edge, own.Ai.LedRunSpeed, dt);
                return;
            }
            Transform t = z.Go.transform;
            Vector3 to = center - at;
            if (to.sqrMagnitude > 0.01f)
            {
                t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(to), 360f * dt);
            }
            if (Time.time < own.NextSwing)
            {
                return;
            }
            own.NextSwing = Time.time + own.Ai.AttackCooldown;
            own.Ai.Swing();
            eventAt = Time.time;
            clawed.TryGetValue(own.Prey, out float sum);
            clawed[own.Prey] = sum + ClawDamage(own);
            own.Prey.FlashHit();
            EffectPool.Impact(edge + Vector3.up * Random.Range(0.5f, 1.1f), -to.normalized, own.Prey.GetComponentInChildren<Collider>());
            WallHits++;
        }

        private float ClawDamage(LiveZombie own) => Mathf.Max(0.3f, own.Weight) * attacks.Numbers.clawPerSecond *
                                                    own.Ai.AttackCooldown * (attacks.IsGentleBattle ? 0.4f : 1f) *
                                                    Mathf.Min(attacks.Numbers.rageMax, 1f + (Time.time - own.AtFenceSince) / attacks.Numbers.rageSeconds);

        private void Rampage(Zombie z, float dt)
        {
            LiveZombie own = z.Live;
            if (own.Prey != null)
            {
                Gnaw(z, dt);
                return;
            }
            if (Time.time >= own.NextHunt)
            {
                own.NextHunt = Time.time + 4f;
                own.Ai.HuntPlayer(8f);
            }
            insideSeconds += Mathf.Min(own.Weight, MaxHarmWeight) * dt;
            if (insideSeconds > attacks.Numbers.breachGrace && !attacks.IsGentleBattle)
            {
                attacks.ReportHarm(Mathf.Min(own.Weight, MaxHarmWeight) * dt);
            }
        }

        /// <summary>Не слипались: снаружи их ведут руками, сетка их не расталкивает.</summary>
        private void Separate()
        {
            for (int i = 0; i < zombies.Count; i++)
            {
                for (int j = i + 1; j < zombies.Count; j++)
                {
                    Zombie a = zombies[i], b = zombies[j];
                    if (a.Live.Inside && a.Live.Prey == null || b.Live.Inside && b.Live.Prey == null)
                    {
                        continue;
                    }
                    Vector3 apart = Flat(a.Go.transform.position - b.Go.transform.position);
                    float distance = apart.magnitude;
                    float need = a.State == ZState.Breaking || b.State == ZState.Breaking ? 0.55f : 0.85f;
                    if (distance >= need || distance < 0.001f)
                    {
                        continue;
                    }
                    Vector3 push = apart / distance * ((need - distance) * 0.5f * Mathf.Min(1f, Time.deltaTime * 8f));
                    // У ограды — только вдоль неё: иначе вдавят сквозь доски
                    Slide(a, push);
                    Slide(b, -push);
                }
            }
        }

        private void Slide(Zombie z, Vector3 push)
        {
            Vector3 at = z.Go.transform.position + push;
            Vector3 outward = Facing(at);
            float depth = Vector3.Dot(at, outward) - (fenceHalf + 0.6f);
            if (z.State != ZState.Breaking && !z.Live.Inside && depth < 0f)
            {
                at -= outward * depth;
            }
            z.Go.transform.position = at;
        }

        /// <summary>Долго ничего не происходит (кто-то застрял) — орда отходит, ночь засчитана.</summary>
        private void LeaveStragglers()
        {
            Debug.Log($"[Camp] Отставшие ушли: {zombies.Count}");
            foreach (Zombie z in zombies)
            {
                z.Live.Body.Died -= z.Live.Died;
                attacks.ReportSlain(z.Live.Weight);
                Destroy(z.Go);
            }
            zombies.Clear();
            InsideCount = 0;
            eventAt = Time.time;
        }

        // ---------- Огонь лагеря ----------

        private void CampHit(Zombie z, float damage)
        {
            campHits = true;
            z.Live.Body.TakeDamage(damage);
            campHits = false;
        }

        /// <summary>
        /// Урон в секунду каждого стрелка: доля его огня (defenseShare), растянутая на весь бой. Дольше бой — больше и
        /// настреляют, так что стойкая оборона орду дожмёт и сама, только не так быстро, как с Вилли.
        /// </summary>
        private void RateShooters()
        {
            NightAttackSettings s = attacks.Numbers;
            float perPower = s.defenseShare * s.healthPerStrength / Mathf.Max(10f, estimate);
            foreach (Shooter shooter in shooters)
            {
                float power = 0f;
                if (shooter.Turret)
                {
                    BuildingLot lot = shooter.Source != null ? shooter.Source.GetComponent<BuildingLot>() : null;
                    power = lot != null ? camp.LoadedFirePower(lot) : 0f;
                }
                else
                {
                    foreach (SurvivorState guard in camp.Guards)
                    {
                        if (life != null && life.GuardOnPost(guard) == shooter.Source)
                        {
                            power = camp.GuardPower(guard) * (1f + camp.GuardFireBonus);
                        }
                    }
                }
                shooter.DamagePerSecond = power * perPower;
            }
        }
    }
}
