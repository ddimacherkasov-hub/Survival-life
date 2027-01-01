using System;
using System.Collections;
using System.Collections.Generic;
using SurvivalLife.Audio;
using SurvivalLife.Camp;
using SurvivalLife.Combat;
using SurvivalLife.Enemies;
using SurvivalLife.Localization;
using SurvivalLife.Player;
using SurvivalLife.UI;
using SurvivalLife.Visual;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// «Семь имён», часть «Сварщик»: сержант Дойл заперт в камере на нижнем ярусе. Открыл засов — рота начинает обход с фонарями
    /// (<see cref="TorchPatrol"/>), герой прикрывает свой фонарь и ведёт Дойла к лифту или к вентиляции. Бойца, который их узнал, можно
    /// снять, пока он не доложил; доложил или в отсеке горит свет — тревога, караул, прорываться бегом. Погибнуть Дойл не может.
    /// Поднялся с героем наверх — спасён навсегда и остаётся у спуска: прячется в секторе до «Переклички».
    /// </summary>
    public partial class SevenNames
    {
        /// <summary>id задания и счётчик; ключи в сохранениях, не менять.</summary>
        public const string DoyleQuest = "names_welder", StatDoyle = "names_doyle";
        private const int DoyleXp = 150;
        private const float LiftWait = 9f;      // без Дойла рядом наверх не уехать
        private const float SweepEvery = 1.5f;

        [Serializable]
        public class Round
        {
            public RaiderAI prefab;
            public Vector3[] way;
        }

        [Header("Сварщик")]
        [Tooltip("Решётка его камеры: поворачивается вокруг своей точки")]
        [SerializeField] private Transform cage;
        [SerializeField] private HoldSpot bolt;
        [Tooltip("Камера (x, z): пока заперта, зомби внутри нет")]
        [SerializeField] private Rect cell;
        [SerializeField] private Transform doyleStand;
        [SerializeField] private CharacterSkin doyleSkin;
        [SerializeField] private GameObject doyleSign;
        [SerializeField] private float doyleHealth = 160f, doyleSpeed = 6.8f;
        [Tooltip("Обход с фонарями: выходит, когда камера открыта")]
        [SerializeField] private Round[] rounds = new Round[0];
        [Tooltip("Где рота уже прошла: зомби, которых герой не видит, там больше нет")]
        [SerializeField] private Rect swept;
        [SerializeField] private float unseenBelow = 24f;
        [Tooltip("Ближе этого зомби не исчезают, даже если их закрывает стена")]
        [SerializeField] private float hiddenBelow = 11f;
        [Tooltip("Фонарь героя прикрыт рукой: доля обычной дальности")]
        [SerializeField] private float shaded = 0.6f;
        [Tooltip("Сколько секунд боец, который узнал героя, докладывает")]
        [SerializeField] private float reportSeconds = 2.2f;
        [SerializeField] private float litSeconds = 1.4f;
        [SerializeField] private RaiderAI[] hunters = new RaiderAI[0];
        [SerializeField] private Vector3[] hunterGates = new Vector3[0];
        [SerializeField] private float huntSeconds = 28f;

        private readonly List<TorchPatrol> patrols = new List<TorchPatrol>();
        private RescueSurvivor doyle;
        private LowerLevel lower;
        private LowerPower[] powers;
        private HeroLamp lampOfHero;
        private EveningHud doyleHud;
        private bool opened, doyleAlarm, doyleUp, markedCell, toldLeft;
        private float report, lit, nextSweep, nextWait;

        /// <summary>Для проверок.</summary>
        public RescueSurvivor Doyle => doyle;
        public HoldSpot Bolt => bolt;
        public IReadOnlyList<TorchPatrol> Patrols => patrols;
        public bool DoyleAlarm => doyleAlarm;
        public bool DoyleUp => doyleUp;
        public float Report => report;

        private static bool Started(string quest) => Session.Camp.quests.Exists(q => q.id == quest);

        private void StartDoyle()
        {
            lower = FindAnyObjectByType<LowerLevel>();
            if (lower == null || !Started(DoyleQuest) || Is(StatDoyle))
            {
                return;
            }
            powers = FindObjectsByType<LowerPower>();
            cage.gameObject.SetActive(true);
            var night = FindAnyObjectByType<NightLamps>();
            if (night != null)
            {
                night.Add(new NightLamps.Lamp // огарок в камере: видно, что там человек
                {
                    at = doyleStand.position + new Vector3(-2.2f, 1f, 2.4f), range = 4.6f, color = new Color(1f, 0.62f, 0.28f) * 0.75f, fire = true, group = lower.AlwaysGroup,
                    bounds = new Vector4(cell.xMin, cell.yMin, cell.xMax, cell.yMax),
                });
            }

            doyle = MakeDoyle(doyleStand.position, doyleStand.rotation);
            doyle.Fell += () => RaidNotice.Show(Loc.Get("ui.raid.doyle_fell"), 7f);

            bolt.Allowed = () => !opened;
            bolt.Done += () => StartCoroutine(FreeDoyle());
            foreach (LowerLevel.Way way in lower.Ways)
            {
                LowerLevel.Way one = way;
                Func<bool> before = one.bottom.Allowed;
                one.bottom.Allowed = () => (before == null || before()) && !Behind(one.bottom);
                map.AddMark(one.top.transform, "talk", "ui.map.legend.doyle");
            }
        }

        /// <summary>Дойл стоит и ждёт героя со знаком над головой. Погибнуть не может.</summary>
        private RescueSurvivor MakeDoyle(Vector3 at, Quaternion look)
        {
            var person = new SurvivorState { id = "names_doyle", name = "doyle" };
            var root = new GameObject("SergeantDoyle") { layer = 2 }; // Ignore Raycast: свои пули пролетают
            root.transform.SetPositionAndRotation(at + Vector3.up, look);
            var solid = root.AddComponent<CapsuleCollider>();
            solid.radius = 0.3f;
            solid.height = 2f;
            ResidentFigure figure = ResidentFigure.Attach(root, doyleSkin);
            Transform mark = new GameObject("Marker").transform;
            mark.SetParent(root.transform, false);
            mark.localPosition = new Vector3(0f, 1.35f, 0f);
            Instantiate(doyleSign, mark).transform.localPosition = Vector3.zero;
            var man = root.AddComponent<RescueSurvivor>();
            man.Hardy = man.Locked = true;
            man.Init(hero, person, figure, mark, doyleHealth, 2.5f, doyleSpeed);
            man.LowestHealth = 0.05f;
            return man;
        }

        /// <summary>Герой уже у подъёма, а Дойл ещё бежит.</summary>
        private bool Behind(HoldSpot up)
        {
            if (!opened || doyleUp || !doyle.IsFollowing || Flat(doyle.transform.position - up.Place).magnitude < LiftWait)
            {
                return false;
            }
            if (Time.time >= nextWait && Flat(hero.position - up.Place).magnitude < 2.5f)
            {
                nextWait = Time.time + 6f;
                RaidNotice.Show(Loc.Get("ui.raid.doyle_wait"), 4f);
            }
            return true;
        }

        private void TickDoyle()
        {
            if (doyle == null)
            {
                return;
            }
            if (!lower.IsBelow)
            {
                CloseDoyleHud();
                if (doyleUp)
                {
                    FaceHero();
                }
                else if (opened && doyle.IsFollowing)
                {
                    StartCoroutine(DoyleSaved());
                }
                else if (opened && !toldLeft)
                {
                    toldLeft = true;
                    RaidNotice.Show(Loc.Get("ui.raid.doyle_left"), 7f);
                }
                return;
            }
            toldLeft = false;
            if (!markedCell)
            {
                MarkCell();
            }
            bool sweep = Time.time >= nextSweep;
            if (sweep)
            {
                nextSweep = Time.time + SweepEvery;
            }
            if (!opened)
            {
                if (sweep)
                {
                    Sweep(cell, true);
                }
                return;
            }
            if (sweep && !doyleAlarm)
            {
                Sweep(swept, false);
            }
            if (!doyleAlarm)
            {
                Listen();
            }
            ShowDoyleHud();
        }

        private void MarkCell()
        {
            foreach (RaidMap one in FindObjectsByType<RaidMap>())
            {
                if (one != map && one.IsReady)
                {
                    markedCell = true;
                    one.AddMark(doyle.transform, "talk", "ui.map.legend.doyle");
                    StartCoroutine(HintBelow());
                }
            }
        }

        private IEnumerator HintBelow()
        {
            yield return new WaitForSeconds(8.5f); // сначала договорит сам спуск
            if (!opened && lower.IsBelow)
            {
                yield return Lines("ui.raid.doyle_hint_1", "ui.raid.doyle_hint_2");
            }
        }

        /// <summary>Убрать зомби из прямоугольника: в камере их быть не должно, а в коридорах уже прошла рота.</summary>
        private void Sweep(Rect where, bool visibleToo)
        {
            var all = Health.All;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                Health one = all[i];
                if (one != null && one.IsAlive && where.Contains(new Vector2(one.transform.position.x, one.transform.position.z)) &&
                    (visibleToo || Unseen(one.transform.position)) && one.TryGetComponent(out ZombieAI _))
                {
                    Destroy(one.gameObject);
                }
            }
        }

        /// <summary>Герой этого места не видит: далеко или за стеной.</summary>
        private bool Unseen(Vector3 place)
        {
            float away = Flat(place - hero.position).magnitude;
            if (away >= unseenBelow || away < hiddenBelow)
            {
                return away >= unseenBelow;
            }
            return Physics.Linecast(hero.position + Vector3.up * 0.3f, place + Vector3.up * 0.3f, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                   hit.collider.GetComponentInParent<Health>() == null;
        }

        /// <summary>Часовые, которых герой не тронул и не видит, взяли фонари и ушли в обход: вместо них ходит он.</summary>
        private void CallSentries()
        {
            var all = Health.All;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                Health one = all[i];
                if (one != null && one.IsAlive && swept.Contains(new Vector2(one.transform.position.x, one.transform.position.z)) &&
                    one.TryGetComponent(out RaiderAI man) && !man.InCombat && Unseen(one.transform.position))
                {
                    Destroy(one.gameObject);
                }
            }
        }

        // ---------- Камера ----------

        private IEnumerator FreeDoyle()
        {
            opened = true;
            SoundPlayer.PlayAt("switch_heavy", bolt.transform.position);
            SoundPlayer.PlayAt("gate_metal", cage.position, 0.7f, 1.15f);
            foreach (Collider body in cage.GetComponentsInChildren<Collider>())
            {
                body.enabled = false; // дверь уходит внутрь, герой в ней не застрянет
            }
            if (cage.TryGetComponent(out NavMeshObstacle hole))
            {
                hole.enabled = false;
            }
            Quaternion from = cage.rotation, to = from * Quaternion.Euler(0f, -84f, 0f);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 1.3f)
            {
                cage.rotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
            cage.rotation = to;
            doyle.Follow();
            doyle.Freed += () => RaidNotice.Show(Loc.Get("ui.raid.doyle_rose"), 5f); // дальше — только когда поднимут раненого
            lampOfHero = FindAnyObjectByType<HeroLamp>();
            if (lampOfHero != null)
            {
                lampOfHero.Shade = shaded;
            }
            CallSentries();
            yield return SendRounds();
            foreach (string line in new[] { "ui.raid.doyle_free_1", "ui.raid.doyle_free_2", "ui.raid.doyle_free_3" })
            {
                if (!doyleAlarm && lower.IsBelow) // под сирену не до рассказов
                {
                    yield return Lines(line);
                }
            }
            if (!doyleAlarm && lower.IsBelow)
            {
                RaidNotice.Show(Loc.Get("ui.raid.doyle_torch"), 9f);
            }
        }

        private IEnumerator SendRounds()
        {
            foreach (Round round in rounds)
            {
                int from = 0;
                while (from < round.way.Length - 1 && Flat(round.way[from] - hero.position).magnitude < unseenBelow)
                {
                    from++;
                }
                RaiderAI man = Place(round.prefab, round.way[from], "_Torch");
                if (man == null)
                {
                    continue;
                }
                var torch = man.gameObject.AddComponent<TorchPatrol>();
                torch.Setup(round.way, from, hero, doyle.transform, () => doyle != null && doyle.IsFollowing, lower.AlwaysGroup);
                patrols.Add(torch);
                yield return null;
            }
        }

        private RaiderAI Place(RaiderAI prefab, Vector3 at, string suffix)
        {
            if (!NavMesh.SamplePosition(at, out NavMeshHit hit, 5f, NavMesh.AllAreas))
            {
                return null;
            }
            float half = prefab.Data != null ? prefab.Data.scale : 1f;
            RaiderAI man = Instantiate(prefab, hit.position + Vector3.up * half, Quaternion.LookRotation(Flat(hero.position - hit.position)));
            man.name = prefab.name + suffix;
            return man;
        }

        // ---------- Тихо или нет ----------

        private void Listen()
        {
            bool seen = false;
            var all = Health.All;
            for (int i = 0; i < all.Count && !seen; i++)
            {
                seen = all[i] != null && all[i].IsAlive && lower.Area.Contains(all[i].transform.position) && all[i].TryGetComponent(out RaiderAI man) && man.SeesHero;
            }
            report = Mathf.Max(0f, report + (seen ? Time.deltaTime : -Time.deltaTime * 0.5f));
            lit = InLight(hero.position) || doyle.IsFollowing && InLight(doyle.transform.position) ? lit + Time.deltaTime : 0f;
            if (report >= reportSeconds)
            {
                StartCoroutine(Hunt("ui.raid.doyle_seen"));
            }
            else if (lit >= litSeconds)
            {
                StartCoroutine(Hunt("ui.raid.doyle_light"));
            }
        }

        private bool InLight(Vector3 at)
        {
            foreach (LowerPower power in powers)
            {
                if (power != null && power.IsOn && power.Area.Contains(new Vector2(at.x, at.z)))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Тревога: сирена, роте внизу говорят, где герой, из дальних дверей выходит караул. Фонарь прятать уже незачем.</summary>
        private IEnumerator Hunt(string line)
        {
            doyleAlarm = true;
            doyle.Clings = true;
            if (lampOfHero != null)
            {
                lampOfHero.Shade = 1f;
            }
            RaidNotice.Show(Loc.Get(line), 6f);
            StartCoroutine(SendHunters());
            for (float left = huntSeconds; left > 0f && lower.IsBelow; left -= alarmEvery)
            {
                SoundPlayer.PlayAt("siren", hero.position + Vector3.up * 4f, 0.7f);
                foreach (TorchPatrol one in patrols)
                {
                    if (one != null)
                    {
                        one.Rouse(hero.position);
                    }
                }
                var all = Health.All;
                for (int i = all.Count - 1; i >= 0; i--)
                {
                    if (all[i] != null && all[i].IsAlive && lower.Area.Contains(all[i].transform.position) && all[i].TryGetComponent(out RaiderAI man))
                    {
                        man.Alert(hero.position);
                    }
                }
                yield return new WaitForSeconds(alarmEvery);
            }
        }

        private IEnumerator SendHunters()
        {
            yield return new WaitForSeconds(1f);
            var gates = new List<Vector3>(hunterGates);
            gates.RemoveAll(g => Flat(g - hero.position).magnitude < unseenBelow);
            for (int i = 0; i < hunters.Length && gates.Count > 0; i++)
            {
                RaiderAI man = Place(hunters[i], gates[i % Mathf.Min(2, gates.Count)] + new Vector3(i * 1.2f - 1.2f, 0f, 0f), "_Hunter");
                yield return null; // рейдер встаёт на землю в Start
                if (man != null)
                {
                    man.Alert(hero.position);
                }
            }
        }

        // ---------- Табличка вверху ----------

        private void ShowDoyleHud()
        {
            if (doyleHud == null)
            {
                doyleHud = EveningHud.Show(() => doyle != null && doyle.Health != null ? doyle.Health.Current / doyle.Health.Max : 1f, "ui.raid.doyle", true);
            }
            float suspicion = 0f;
            foreach (TorchPatrol one in patrols)
            {
                suspicion = Mathf.Max(suspicion, one != null ? one.Suspicion : 0f);
            }
            doyleHud.Say(Loc.Get(doyle.IsDown ? "ui.raid.doyle_state_down" : doyleAlarm ? "ui.raid.doyle_state_run" : report > 0.1f ? "ui.raid.doyle_state_report" :
                suspicion > 0.02f ? "ui.raid.doyle_state_beam" : doyle.IsWaiting ? "ui.raid.doyle_state_far" : "ui.raid.doyle_state_quiet"));
        }

        private void CloseDoyleHud()
        {
            if (doyleHud != null)
            {
                doyleHud.Close();
                doyleHud = null;
            }
        }

        // ---------- Наверху ----------

        private IEnumerator DoyleSaved()
        {
            doyleUp = true;
            doyle.MarkRescued();
            doyle.Health.enabled = false; // спрятался у спуска: его не ищут и не трогают
            if (lampOfHero != null)
            {
                lampOfHero.Shade = 1f;
            }
            Session.AddStat(StatDoyle);
            RaidXp.ReportXp(DoyleXp);
            foreach (RaidMap one in FindObjectsByType<RaidMap>(FindObjectsInactive.Include))
            {
                one.RemoveMark(doyle.transform);
                foreach (LowerLevel.Way way in lower.Ways)
                {
                    one.RemoveMark(way.top.transform);
                }
            }
            yield return null;
            if (doyle.TryGetComponent(out NavMeshAgent agent) && agent.enabled)
            {
                agent.enabled = false;
            }
            yield return new WaitForSeconds(1.2f);
            yield return Lines("ui.raid.doyle_up_1", "ui.raid.doyle_up_2", "ui.raid.doyle_up_3", "ui.raid.doyle_up_4");
            RaidNotice.Show(Loc.Get("ui.raid.doyle_done"), 7f);
        }

        private void FaceHero()
        {
            Vector3 to = Flat(hero.position - doyle.transform.position);
            if (to.sqrMagnitude > 0.2f && to.sqrMagnitude < 200f)
            {
                doyle.transform.rotation = Quaternion.RotateTowards(doyle.transform.rotation, Quaternion.LookRotation(to), 300f * Time.deltaTime);
            }
        }

#if UNITY_EDITOR
        public void SetupDoyleInEditor(Transform bars, HoldSpot lockBolt, Rect room, Transform stand, CharacterSkin skin, GameObject bang, Round[] walks, Rect clean, RaiderAI[] chase, Vector3[] gates)
        {
            cage = bars;
            bolt = lockBolt;
            cell = room;
            doyleStand = stand;
            doyleSkin = skin;
            doyleSign = bang;
            rounds = walks;
            swept = clean;
            hunters = chase;
            hunterGates = gates;
        }
#endif
    }
}
