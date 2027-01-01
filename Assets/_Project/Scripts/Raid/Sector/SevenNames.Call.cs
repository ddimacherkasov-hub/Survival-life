using System.Collections;
using System.Collections.Generic;
using SurvivalLife.Audio;
using SurvivalLife.Combat;
using SurvivalLife.Enemies;
using SurvivalLife.Localization;
using SurvivalLife.Player;
using SurvivalLife.UI;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// «Семь имён», финал «Перекличка»: Дойл ждёт за штабом, герой доводит его до пульта громкой связи, и тот читает семь имён, по одному
    /// примерно каждые 15 секунд, пока герой рядом. Рота идёт на штаб всеми силами, но после каждого имени кто-то опускает оружие и уходит
    /// (<see cref="RaiderAI.GiveUp"/>): сначала тяжело, потом легче. К седьмому имени остаются офицер и двое самых упрямых, после него уходят все.
    /// Отошёл от Дойла — он ждёт, прочитанное остаётся. Ушёл из рейда или погиб — в следующий раз всё сначала.
    /// </summary>
    public partial class SevenNames
    {
        /// <summary>id задания и счётчик; ключи в сохранениях, не менять.</summary>
        public const string CallQuest = "names_call", StatRead = "names_read";
        public const int NameCount = 7;
        private const int CallXp = 300;
        private const float MeetAt = 4.5f, MicWait = 9f;

        [Header("Перекличка")]
        [Tooltip("Где Дойл прячется и ждёт героя")]
        [SerializeField] private Transform hideout;
        [Tooltip("Пульт громкой связи и место перед ним")]
        [SerializeField] private HoldSpot microphone;
        [SerializeField] private Transform micStand;
        [SerializeField] private float nameSeconds = 15f, lastSeconds = 9f;
        [Tooltip("Дальше этого от Дойла герой — он молчит")]
        [SerializeField] private float hearsHero = 17f;
        [Tooltip("Сколько бойцов может драться разом, когда прочитано 0, 1, 2… имён; лишние уходят")]
        [SerializeField] private int[] limits = { 9, 8, 7, 6, 5, 3, 3 };
        [Tooltip("Кто приходит по очереди, пока не прочитано столько имён")]
        [SerializeField] private RaiderAI[] force = new RaiderAI[0];
        [SerializeField] private int forceUntil = 4;
        [SerializeField] private float forceEvery = 3.5f;
        [Tooltip("Самые упрямые: приходят к последним именам и уходят только после седьмого")]
        [SerializeField] private RaiderAI[] stubborn = new RaiderAI[0];
        [SerializeField] private float gatherRadius = 75f;

        private readonly List<RaiderAI> ranks = new List<RaiderAI>();
        private readonly List<RaiderAI> firm = new List<RaiderAI>();
        private RescueSurvivor reader;
        private EveningHud callHud;
        private bool met, calling, callDone, silent;
        private int read, gaveUp;
        private float turn, nextAsk;

        /// <summary>Для проверок.</summary>
        public RescueSurvivor Reader => reader;
        public HoldSpot Microphone => microphone;
        public IReadOnlyList<RaiderAI> Ranks => ranks;
        public bool Calling => calling;
        public bool CallDone => callDone;
        public bool Silent => silent;
        public int Read => read;
        public int GaveUp => gaveUp;

        private void StartCall()
        {
            if (hideout == null || !Started(CallQuest) || Is(StatRead))
            {
                microphone.gameObject.SetActive(false);
                return;
            }
            Vector3 place = hideout.position;
            if (NavMesh.SamplePosition(place, out NavMeshHit hit, 5f, NavMesh.AllAreas))
            {
                place = new Vector3(hit.position.x, 0f, hit.position.z);
            }
            reader = MakeDoyle(place, hideout.rotation);
            reader.Fell += () => RaidNotice.Show(Loc.Get("ui.raid.doyle_fell"), 7f);
            map.AddMark(reader.transform, "talk", "ui.map.legend.doyle_hq");
            microphone.Allowed = () => !calling && !callDone && MicReady();
            microphone.Done += () => StartCoroutine(Call());
        }

        /// <summary>К пульту подошли. Без Дойла говорить некому.</summary>
        private bool MicReady()
        {
            bool here = reader.IsFollowing && Flat(reader.transform.position - microphone.Place).magnitude < MicWait;
            if (!here && Time.time >= nextAsk)
            {
                nextAsk = Time.time + 8f;
                RaidNotice.Show(Loc.Get(met ? "ui.raid.call_wait" : "ui.raid.call_alone"), 5f);
            }
            return here;
        }

        private void TickCall()
        {
            if (reader == null)
            {
                return;
            }
            if (!met)
            {
                if (Flat(hero.position - reader.transform.position).magnitude < MeetAt && Mathf.Abs(hero.position.y - reader.transform.position.y) < 3f)
                {
                    met = true;
                    reader.Follow();
                    reader.Freed += () => RaidNotice.Show(Loc.Get("ui.raid.doyle_rose"), 5f); // дальше — только когда поднимут раненого
                    map.RemoveMark(reader.transform);
                    map.AddMark(microphone.transform, "talk", "ui.map.legend.mic");
                    StartCoroutine(Lines("ui.raid.call_meet_1", "ui.raid.call_meet_2"));
                }
                return;
            }
            if (calling)
            {
                callHud.Say(Loc.Format(silent ? "ui.raid.call_state_far" : read >= NameCount - 1 ? "ui.raid.call_state_last" : "ui.raid.call_state", Mathf.Min(read + 1, NameCount), NameCount));
            }
            else if (callDone)
            {
                Turn(reader.transform, Flat(hero.position - reader.transform.position));
            }
        }

        // ---------- Читает ----------

        private IEnumerator Call()
        {
            calling = true;
            reader.MarkRescued();
            reader.Health.enabled = false; // за пультом его не трогают
            map.RemoveMark(microphone.transform);
            StartCoroutine(StandAtMic());
            callHud = EveningHud.Show(() => (read + turn) / NameCount, "ui.raid.call_hud");
            SoundPlayer.PlayAt("switch_heavy", microphone.transform.position);
            SoundPlayer.PlayAt("radio", microphone.transform.position);
            RaidNotice.Show(Loc.Get("ui.raid.call_start"), 6f);
            Gather();
            StartCoroutine(Press());
            StartCoroutine(CallSiren());
            yield return new WaitForSeconds(6f);
            while (read < NameCount)
            {
                yield return ReadName();
            }
            yield return EndCall();
        }

        private IEnumerator ReadName()
        {
            bool last = read == NameCount - 1;
            float length = last ? lastSeconds : nameSeconds;
            bool spoken = false;
            for (turn = 0f; turn < 1f;)
            {
                silent = Flat(hero.position - reader.transform.position).magnitude > hearsHero;
                if (!silent)
                {
                    if (!spoken && turn > (last ? 0.3f : 0f)) // перед седьмым именем молчит
                    {
                        spoken = true;
                        SoundPlayer.PlayAt("radio", microphone.transform.position, 0.8f);
                        RaidNotice.Show(Loc.Get("ui.raid.call_name_" + (read + 1)), last ? 7f : 6.5f);
                    }
                    turn += Time.deltaTime / length;
                }
                yield return null;
            }
            read++;
            turn = 0f;
            if (read < NameCount)
            {
                LetGo();
            }
            if (read == NameCount - 2)
            {
                StartCoroutine(SendStubborn());
            }
        }

        private IEnumerator EndCall()
        {
            calling = false;
            callDone = true;
            silent = false;
            callHud.Close();
            SoundPlayer.Cut("siren", 1.2f);
            Session.AddStat(StatRead);
            RaidXp.ReportXp(CallXp);
            EveryoneLeaves();
            RaidNotice.Show(Loc.Get("ui.raid.call_quiet"), 5f);
            yield return new WaitForSeconds(4.5f);
            yield return Lines("ui.raid.call_done_1", "ui.raid.call_done_2", "ui.raid.call_done_3");
            RaidNotice.Show(Loc.Get("ui.raid.call_done"), 7f);
        }

        private IEnumerator StandAtMic()
        {
            var agent = reader.GetComponent<NavMeshAgent>();
            if (agent.enabled && agent.isOnNavMesh)
            {
                agent.stoppingDistance = 0.1f;
                agent.isStopped = false;
                agent.speed = 2.4f;
                agent.SetDestination(micStand.position);
                for (float wait = 0f; wait < 6f && (agent.pathPending || agent.remainingDistance > 0.25f); wait += Time.deltaTime)
                {
                    yield return null;
                }
            }
            agent.enabled = false;
            while (calling)
            {
                Turn(reader.transform, micStand.forward);
                yield return null;
            }
        }

        private static void Turn(Transform who, Vector3 way)
        {
            if (way.sqrMagnitude > 0.1f)
            {
                who.rotation = Quaternion.RotateTowards(who.rotation, Quaternion.LookRotation(way), 260f * Time.deltaTime);
            }
        }

        private IEnumerator CallSiren()
        {
            while (calling)
            {
                SoundPlayer.PlayAt("siren", microphone.transform.position, Mathf.Lerp(0.75f, 0.3f, read / (float)NameCount)); // с каждым именем тише
                yield return new WaitForSeconds(alarmEvery);
            }
        }

        // ---------- Рота ----------

        private static bool Lost(RaiderAI man) => man == null || man.IsDead || man.GaveUp;

        /// <summary>Кто из роты рядом — сразу к штабу. Остальным каждые несколько секунд говорят, где герой.</summary>
        private void Gather()
        {
            foreach (RaiderAI man in Company())
            {
                if (Flat(man.transform.position - microphone.transform.position).magnitude < gatherRadius)
                {
                    ranks.Add(man);
                    man.Alert(hero.position);
                }
            }
        }

        private List<RaiderAI> Company()
        {
            var found = new List<RaiderAI>();
            var all = Health.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] != null && all[i].IsAlive && map.Covers(all[i].transform.position) && all[i].TryGetComponent(out RaiderAI man) && !man.GaveUp)
                {
                    found.Add(man);
                }
            }
            return found;
        }

        private IEnumerator Press()
        {
            int sent = 0, pair = 0;
            while (calling)
            {
                ranks.RemoveAll(Lost);
                foreach (RaiderAI man in ranks)
                {
                    man.Alert(hero.position);
                }
                int room = read < forceUntil && !silent ? Mathf.Min(2, limits[read] - ranks.Count, force.Length - sent) : 0;
                if (room > 0)
                {
                    yield return Send(force, sent, room, null);
                    sent += room;
                }
                else if (ranks.Count == 0 && !silent && read > pair && read < NameCount - 2)
                {
                    pair = read; // перебил всех — к каждому имени подходит ещё двое, чтобы было кому услышать и уйти
                    yield return Send(force, 0, 2, null);
                }
                yield return new WaitForSeconds(forceEvery);
            }
        }

        private IEnumerator SendStubborn()
        {
            // Офицер со своих постов ещё жив — он и есть самый упрямый
            firm.AddRange(ranks.FindAll(m => !Lost(m) && m.Data.trick == RaiderTrick.Officer));
            yield return Send(stubborn, firm.Count > 0 ? 1 : 0, stubborn.Length - (firm.Count > 0 ? 1 : 0), firm);
        }

        private IEnumerator Send(RaiderAI[] from, int first, int count, List<RaiderAI> also)
        {
            Vector3 gate = Gate(false);
            for (int i = 0; i < count; i++)
            {
                RaiderAI man = Place(from[first + i], gate + new Vector3(i * 1.4f - 0.7f, 0f, 0f), "_Call");
                if (man == null)
                {
                    continue;
                }
                ranks.Add(man);
                also?.Add(man);
                yield return null; // рейдер встаёт на землю в Start
                if (man != null)
                {
                    man.Alert(hero.position);
                }
            }
        }

        /// <summary>Откуда приходят — место, которого герой не видит; куда уходят — самое дальнее от него.</summary>
        private Vector3 Gate(bool farthest)
        {
            var gates = new List<Vector3>(squadGates);
            gates.Sort((a, b) => Flat(b - hero.position).sqrMagnitude.CompareTo(Flat(a - hero.position).sqrMagnitude));
            int good = Mathf.Max(1, gates.FindAll(g => Flat(g - hero.position).magnitude >= unseen).Count);
            return gates[farthest ? Random.Range(0, Mathf.Min(2, good)) : Random.Range(0, good)];
        }

        /// <summary>Имя услышали: лишние опускают оружие и уходят, хотя бы один — на глазах у героя.</summary>
        private void LetGo()
        {
            ranks.RemoveAll(Lost);
            List<RaiderAI> ready = ranks.FindAll(m => !firm.Contains(m));
            ready.Sort((a, b) => Flat(a.transform.position - hero.position).sqrMagnitude.CompareTo(Flat(b.transform.position - hero.position).sqrMagnitude));
            int go = Mathf.Min(ready.Count, Mathf.Max(1, ranks.Count - limits[read]));
            for (int i = 0; i < go; i++)
            {
                ready[i].GiveUp(Gate(true));
                ranks.Remove(ready[i]);
                gaveUp++;
            }
            if (go > 0)
            {
                StartCoroutine(SayLeaving());
            }
        }

        /// <summary>Что говорят уходящие: своя фраза после первого, третьего и пятого имени.</summary>
        private IEnumerator SayLeaving()
        {
            if (read % 2 == 0)
            {
                yield break;
            }
            string key = "ui.raid.call_leave_" + (read / 2 + 1);
            yield return new WaitForSeconds(7f); // сначала прочтут следующее имя
            if (calling && !silent)
            {
                RaidNotice.Show(Loc.Get(key), 6f);
            }
        }

        private void EveryoneLeaves()
        {
            foreach (RaiderAI man in Company())
            {
                man.GiveUp(Gate(true));
                gaveUp++;
            }
            ranks.Clear();
        }

#if UNITY_EDITOR
        public void SetupCallInEditor(Transform hide, HoldSpot mic, Transform stand, RaiderAI[] men, RaiderAI[] last)
        {
            hideout = hide;
            microphone = mic;
            micStand = stand;
            force = men;
            stubborn = last;
        }
#endif
    }
}
