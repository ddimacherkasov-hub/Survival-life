using System;
using System.Collections.Generic;
using SurvivalLife.Items;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Дело в клетке: раскопка комнаты, шахты или стройка. Только данные, лежит в сохранении: готовое считается от начала по часам,
    /// поэтому дело идёт и при закрытой игре.
    /// </summary>
    [Serializable]
    public class BunkerJob
    {
        [Tooltip("room_<этаж>_<место> или shaft_<этаж>")]
        public string place;
        [Tooltip("Что строим; пусто — копаем")]
        public string kind = "";
        public int level = 1;
        [Tooltip("Сколько было готово, когда начали")]
        public float from;
        public long startUtcTicks;
        [Tooltip("Сколько секунд на остаток")]
        public float seconds = 1f;
        public List<string> crew = new List<string>();
        [Tooltip("Где каждый работал до раскопки: туда и вернётся")]
        public List<string> before = new List<string>();
        [Tooltip("Что потратили на стройку: при отмене вернётся")]
        public List<BunkerRules.Price> paid = new List<BunkerRules.Price>();

        public bool Building => !string.IsNullOrEmpty(kind);
        [Tooltip("Улучшаем то, что уже стоит")]
        public bool upgrade;
        public bool Shaft => place.StartsWith("shaft_");
        public float Share(DateTime now) => from + (1f - from) * Mathf.Clamp01((float)(now - new DateTime(startUtcTicks, DateTimeKind.Utc)).TotalSeconds / Mathf.Max(0.01f, seconds));
        public float Left(DateTime now) => Mathf.Clamp(seconds - (float)(now - new DateTime(startUtcTicks, DateTimeKind.Utc)).TotalSeconds, 0f, seconds);
        public long FinishTicks => startUtcTicks + (long)(seconds * (double)TimeSpan.TicksPerSecond);
    }

    /// <summary>
    /// Раскопки и стройка бункера: что можно, сколько займёт, кто копает, когда готово. Клетки меняет <see cref="BunkerGrid"/>, людей
    /// водит <see cref="BunkerWalker"/>, окна — UI/BunkerWorkUi. Кого послать, решает игрок. Числа — <see cref="BunkerRules"/>.
    /// </summary>
    public partial class BunkerWork : MonoBehaviour
    {
        /// <summary>Порода убывает такими долями: на каждой перестраивается картинка.</summary>
        private const int Steps = 12;
        public const string DigJob = "dig:";

        [SerializeField] private BunkerRules rules;
        [SerializeField] private BunkerGrid grid;
        [SerializeField] private BunkerProbe home;
        [Tooltip("Во сколько раз быстрее идёт время. Только для пробы: в игре единица")]
        [SerializeField, Min(1f)] private float hurry = 1f;

        private readonly List<BunkerJob> jobs = new List<BunkerJob>();
        private BunkerState state = new BunkerState();
        private float nextAccrue;
        private bool keeps; // состояние настоящее, его пишем в сохранение

        public BunkerRules Rules => rules;
        public IReadOnlyList<BunkerJob> Jobs => jobs;
        public float Hurry => hurry;
        /// <summary>Сколько осталось по часам игры: в пробе они идут быстрее настоящих.</summary>
        public float Left(BunkerJob job) => job.Left(DateTime.UtcNow) * hurry;
        public float Share(BunkerJob job) => job.Share(DateTime.UtcNow);
        /// <summary>Дело началось, кончилось или людей отозвали.</summary>
        public event Action Changed;
        /// <summary>Готово. Что отдала порода, лежит в <see cref="LootOf"/>.</summary>
        public event Action<BunkerJob> Finished;

        private static GameSession Session => GameSession.Instance;

        // ---------- Сохранение ----------

        /// <summary>
        /// Поставить бункер из сохранения и досчитать, что случилось, пока игра была закрыта. keep — дальше писать сюда же;
        /// у «всей базы» для проверки сохранять нечего.
        /// </summary>
        public void Load(BunkerState saved, bool keep)
        {
            state = saved;
            keeps = keep;
            jobs.Clear();
            grid.Load(saved.cells, saved.depth, saved.pit);
            jobs.AddRange(saved.jobs);
            jobs.RemoveAll(j => !j.Shaft && grid.Cell(j.place) == null);
            state.crafts.RemoveAll(c => !c.HasCraft || grid.Cell(c.lotId) is not { Open: true } room || !Crafts(room.kind));
            state.lessons.RemoveAll(l => grid.Cell(l.place) is not { Open: true } lane || !Teaches(lane.kind) || !Folk.Exists(w => w.id == l.who));
            CheckJobs();
            lying.Clear();
            sick.Clear();
            CatchUp();
            Lay(false);
            told.Clear();
            TellCrafts(true);
            Resize();
            Store();
            Changed?.Invoke();
        }

        /// <summary>Жители расставлены: копатели возвращаются к своим забоям.</summary>
        public void Man()
        {
            foreach (BunkerJob job in jobs.FindAll(j => !j.Building))
            {
                job.crew.RemoveAll(id => home.WalkerOf(id) == null); // человека в лагере больше нет
                if (job.crew.Count == 0)
                {
                    Recall(job);
                    continue;
                }
                job.crew.ForEach(id => home.WalkerOf(id).Who.job = DigJob + job.place);
                Post(job);
            }
        }

        /// <summary>Записать бункер в лагерь и на диск.</summary>
        public void Store()
        {
            if (!keeps)
            {
                return;
            }
            state.depth = grid.Depth;
            state.pit = grid.Pit;
            state.cells = new List<BunkerCell>();
            foreach (BunkerCell cell in grid.Cells)
            {
                if (!cell.Rock)
                {
                    state.cells.Add(cell);
                }
            }
            state.jobs = new List<BunkerJob>(jobs);
            Session.Save();
        }

        private void Touch()
        {
            Store();
            Changed?.Invoke();
        }

        public static string ShaftId(int floor) => "shaft_" + floor;
        public BunkerJob At(string place) => jobs.Find(j => j.place == place);
        public bool Digs(SurvivorState who) => jobs.Exists(j => j.crew.Contains(who.id));

        // ---------- Можно ли ----------

        /// <summary>Почему здесь нельзя копать: ключ текста; null — можно. number — этаж или уровень в тексте.</summary>
        public string WhyNot(BunkerCell cell, out int floor)
        {
            floor = cell.floor;
            return cell.floor > grid.Depth ? "ui.bunker.dig.need_shaft" : grid.CanDig(cell) ? null : "ui.bunker.dig.far";
        }

        /// <summary>Почему шахту нельзя углубить; null — можно.</summary>
        public string WhyNotShaft(out int floor, out int power)
        {
            floor = grid.Depth;
            power = rules.PowerFor(grid.Depth + 1);
            if (grid.LadderSide == 0)
            {
                return "ui.bunker.dig.need_room";
            }
            floor = grid.Depth + 1;
            int have = 0;
            foreach (BunkerCell cell in grid.Cells)
            {
                have = cell.Open && cell.kind == "generator" ? Mathf.Max(have, cell.level) : have;
            }
            return have < power ? "ui.bunker.dig.need_power" : null;
        }

        /// <summary>Сколько минут осталось копать одному.</summary>
        public float Minutes(BunkerCell cell)
        {
            int open = 0;
            foreach (BunkerCell other in grid.Cells)
            {
                open += other.Open ? 1 : 0;
            }
            return rules.RoomMinutes(open) * (1f - cell.dug);
        }

        public float ShaftMinutes => rules.ShaftMinutes(grid.Depth + 1) * (1f - grid.Pit);

        /// <summary>Сколько таких комнат стоит и строится.</summary>
        public int CountOf(string kind)
        {
            int count = jobs.FindAll(j => j.kind == kind && !j.upgrade).Count;
            foreach (BunkerCell cell in grid.Cells)
            {
                count += cell.Open && cell.kind == kind ? 1 : 0;
            }
            return count;
        }

        /// <summary>Бункер помнит уровень: новая комната сразу такая же, как лучшая из прежних или как постройка на ферме.</summary>
        public int LevelOf(string kind)
        {
            BuildingData farm = rules.Room(kind)?.building;
            int level = Mathf.Clamp(farm != null ? state.Remembered(farm.id) : 1, 1, Mathf.Max(1, grid.Kit.Levels(kind)));
            foreach (BunkerCell cell in grid.Cells)
            {
                level = cell.Open && cell.kind == kind ? Mathf.Max(level, cell.level) : level;
            }
            return level;
        }

        // ---------- Ток ----------

        public int PowerHave => PowerWith(null, 0);

        /// <summary>Сколько будет тока, если комнаты рядом с raised поднять до level. null — как сейчас.</summary>
        public int PowerWith(BunkerCell raised, int level)
        {
            int sum = rules.emergency;
            foreach (BunkerCell cell in grid.Cells)
            {
                if (!cell.Open || cell.kind != "generator")
                {
                    continue;
                }
                List<BunkerCell> group = grid.Group(cell);
                if (group[0] == cell)
                {
                    sum += rules.PowerOf(raised != null && group.Contains(raised) ? level : cell.level, group.Count);
                }
            }
            return sum;
        }

        /// <summary>Занято построенным и тем, что строится.</summary>
        public int PowerUsed
        {
            get
            {
                int sum = 0;
                foreach (BunkerCell cell in grid.Cells)
                {
                    sum += cell.Open ? UseOf(cell.kind) : 0;
                }
                jobs.ForEach(j => sum += j.Building && !j.upgrade ? UseOf(j.kind) : 0);
                return sum;
            }
        }

        public int UseOf(string kind) => rules.Room(kind)?.power ?? 0;

        /// <summary>Почему комнату здесь не построить: ключ текста; null — можно. need и free — нужный и свободный ток.</summary>
        public string WhyNotBuild(BunkerCell cell, string kind, out int need, out int free)
        {
            BunkerRules.RoomRule rule = rules.Room(kind);
            need = rule.power;
            free = PowerHave - PowerUsed;
            int count = CountOf(kind);
            return rule.given || rule.max > 0 && count >= rule.max ? rule.max > 1 ? "ui.bunker.build.most" : "ui.bunker.build.one"
                : rule.nextToTwin && count > 0 && !grid.HasTwin(cell, kind) ? "ui.bunker.build.near"
                : need > free ? "ui.bunker.power.short" : null;
        }

        /// <summary>Что делают с комнатой: у объединённых дело одно на всех.</summary>
        public BunkerJob At(BunkerCell cell)
        {
            BunkerJob own = At(cell.Id);
            return own ?? (cell.Open && !string.IsNullOrEmpty(cell.kind) ? jobs.Find(j => j.upgrade && grid.Group(cell).Exists(c => c.Id == j.place)) : null);
        }

        /// <summary>Выше уровня нет.</summary>
        public bool IsTop(BunkerCell cell) => rules.Room(cell.kind) is { given: false } && cell.level >= grid.Kit.Levels(cell.kind);

        public bool CanUpgrade(BunkerCell cell) => cell.Open && rules.Room(cell.kind) is { given: false } && cell.level < grid.Kit.Levels(cell.kind) && At(cell) == null;

        public bool Upgrade(BunkerCell cell)
        {
            if (!CanUpgrade(cell))
            {
                return false;
            }
            List<BunkerRules.Price> cost = rules.UpgradeCost(cell.kind, cell.level + 1, grid.Group(cell).Count);
            if (!Session.TryPayForCamp(Stacks(cost)))
            {
                return false;
            }
            jobs.Add(new BunkerJob { place = cell.Id, kind = cell.kind, level = cell.level + 1, upgrade = true, paid = cost, seconds = Real(rules.UpgradeMinutes(cell.kind, cell.level + 1)), startUtcTicks = DateTime.UtcNow.Ticks });
            Touch();
            return true;
        }

        public List<BunkerRules.Price> LootOf(BunkerJob job)
        {
            var loot = new List<BunkerRules.Price>();
            if (!job.Building)
            {
                foreach (BunkerRules.Price one in rules.rockLoot)
                {
                    loot.Add(new BunkerRules.Price { item = one.item, count = one.count * (job.Shaft ? 2 : 1) });
                }
            }
            return loot;
        }

        // ---------- Начать и закончить ----------

        public bool Dig(BunkerCell cell, List<SurvivorState> crew) =>
            WhyNot(cell, out _) == null && Begin(cell.Id, Minutes(cell), cell.dug, crew, 1);

        public bool DigShaft(List<SurvivorState> crew)
        {
            if (WhyNotShaft(out _, out _) != null || !Begin(ShaftId(grid.Depth + 1), ShaftMinutes, grid.Pit, crew, rules.shaftCrew))
            {
                return false;
            }
            grid.DigShaft(Mathf.Max(0.01f, grid.Pit)); // люк открыт сразу: людям надо спуститься
            return true;
        }

        /// <summary>Минуты игры в секунды настоящих часов.</summary>
        private float Real(float minutes) => minutes * 60f / hurry;

        private bool Begin(string place, float minutes, float from, List<SurvivorState> crew, int least)
        {
            if (At(place) != null || crew.Count < least || crew.Count > rules.mostCrew || crew.Exists(w => Digs(w) || Learns(w) || w.IsInjuredNow || home.WalkerOf(w) == null))
            {
                return false;
            }
            Accrue(DateTime.UtcNow.Ticks); // копатели уходят со своих мест: до этого — по старой скорости
            var job = new BunkerJob { place = place, from = from, seconds = Real(minutes / rules.SpeedOf(crew)), startUtcTicks = DateTime.UtcNow.Ticks };
            jobs.Add(job);
            foreach (SurvivorState who in crew)
            {
                job.crew.Add(who.id);
                job.before.Add(WorkCell(who) != null ? who.job : string.Empty);
                who.job = DigJob + place;
            }
            Post(job);
            Touch();
            return true;
        }

        /// <summary>Отозвать людей: выкопанное остаётся, докопать можно потом.</summary>
        public void Recall(BunkerJob job)
        {
            if (job.Building || !jobs.Contains(job))
            {
                return;
            }
            float share = Mathf.Min(0.99f, Share(job));
            if (job.Shaft)
            {
                grid.DigShaft(share);
            }
            else
            {
                grid.Dig(grid.Cell(job.place), share);
            }
            jobs.Remove(job);
            Accrue(DateTime.UtcNow.Ticks);
            Release(job);
            Touch();
        }

        /// <summary>Отменить стройку или улучшение: потраченное возвращается целиком, время пропадает.</summary>
        public void Cancel(BunkerJob job)
        {
            if (!job.Building || !jobs.Remove(job))
            {
                return;
            }
            Give(job.paid);
            Touch();
        }

        public bool Build(BunkerCell cell, string kind)
        {
            BunkerRules.RoomRule rule = rules.Room(kind);
            if (rule == null || !cell.Open || !string.IsNullOrEmpty(cell.kind) || At(cell.Id) != null || WhyNotBuild(cell, kind, out _, out _) != null)
            {
                return false;
            }
            if (!Session.TryPayForCamp(Stacks(rule.cost)))
            {
                return false;
            }
            jobs.Add(new BunkerJob { place = cell.Id, kind = kind, level = LevelOf(kind), paid = new List<BunkerRules.Price>(rule.cost), seconds = Real(rule.minutes), startUtcTicks = DateTime.UtcNow.Ticks });
            Touch();
            return true;
        }

        private void Update()
        {
            if (CatchUp())
            {
                Resize();
                Store();
            }
            if (state.crafts.Count > 0)
            {
                TellCrafts(false);
            }
            for (int i = jobs.Count - 1; i >= 0; i--)
            {
                if (!jobs[i].Building)
                {
                    Deepen(jobs[i], Share(jobs[i]));
                }
            }
        }

        /// <summary>
        /// Закончить всё, чему вышло время, по порядку: до каждой новой комнаты еда и вода копятся по-старому. true — что-то готово.
        /// </summary>
        private bool CatchUp()
        {
            long now = DateTime.UtcNow.Ticks;
            bool any = false;
            while (true)
            {
                BunkerJob next = null;
                foreach (BunkerJob job in jobs)
                {
                    job.startUtcTicks = Math.Min(job.startUtcTicks, now); // часы перевели назад: ждать дольше полного срока не надо
                    next = job.FinishTicks <= now && (next == null || job.FinishTicks < next.FinishTicks) ? job : next;
                }
                BunkerLesson lesson = null;
                foreach (BunkerLesson one in state.lessons)
                {
                    one.startUtcTicks = Math.Min(one.startUtcTicks, now);
                    lesson = one.FinishTicks <= now && (lesson == null || one.FinishTicks < lesson.FinishTicks) ? one : lesson;
                }
                if (lesson != null && (next == null || lesson.FinishTicks <= next.FinishTicks))
                {
                    Accrue(lesson.FinishTicks);
                    Learn(lesson);
                    any = true;
                    continue;
                }
                if (next == null)
                {
                    break;
                }
                Accrue(next.FinishTicks);
                jobs.Remove(next);
                Release(next);
                Finish(next);
                any = true;
            }
            if (any || Time.unscaledTime >= nextAccrue)
            {
                nextAccrue = Time.unscaledTime + 0.5f;
                Accrue(now);
                Lay(home.Ready);
            }
            return any;
        }

        private void Finish(BunkerJob job)
        {
            Give(LootOf(job));
            if (job.upgrade)
            {
                grid.Raise(grid.Cell(job.place), job.level);
            }
            else if (job.Building)
            {
                grid.Build(grid.Cell(job.place), job.kind, Mathf.Max(job.level, LevelOf(job.kind))); // пока строили, такие же могли улучшить
                grid.Cell(job.place).sinceUtcTicks = job.FinishTicks;
            }
            else if (job.Shaft)
            {
                grid.DigShaft(1f);
            }
            else
            {
                grid.Dig(grid.Cell(job.place), 1f);
            }
            Changed?.Invoke();
            Finished?.Invoke(job);
        }

        /// <summary>Картинка идёт за часами ступенями; первая ниша — когда пришёл первый копатель.</summary>
        private void Deepen(BunkerJob job, float share)
        {
            float shown = Mathf.Floor(share * Steps) / Steps;
            if (job.Shaft)
            {
                if (shown > grid.Pit)
                {
                    grid.DigShaft(shown);
                }
                Post(job);
                return;
            }
            BunkerCell cell = grid.Cell(job.place);
            if (cell.Rock && (shown > 0f || grid.EntryOf(cell) == 0 || job.crew.Exists(id => home.WalkerOf(id) is { AtDuty: true })))
            {
                shown = Mathf.Max(shown, 0.01f);
            }
            if (shown > cell.dug)
            {
                grid.Dig(cell, shown);
            }
            Post(job);
        }

        // ---------- Люди ----------

        /// <summary>Расставить бригаду у забоя; он отступает, и люди идут следом.</summary>
        private void Post(BunkerJob job)
        {
            for (int i = 0; i < job.crew.Count; i++)
            {
                BunkerWalker walker = home.WalkerOf(job.crew[i]);
                if (walker == null)
                {
                    continue;
                }
                BunkerSpot spot = walker.Duty ?? new BunkerSpot { Pose = BunkerPose.Dig, DoingKey = "ui.bunker.do.pick", RoomKey = job.Shaft ? "ui.bunker.dig.shaft_name" : "ui.bunker.dig.rock" };
                if (job.Shaft)
                {
                    grid.PitSpot(i, spot);
                }
                else
                {
                    grid.FaceSpot(grid.Cell(job.place), i, spot);
                }
                if (walker.Duty == null)
                {
                    walker.Send(spot);
                }
            }
        }

        private void Release(BunkerJob job)
        {
            for (int i = 0; i < job.crew.Count; i++)
            {
                SurvivorState who = Folk.Find(w => w.id == job.crew[i]);
                if (who != null)
                {
                    BunkerWalker walker = home.WalkerOf(who.id); // пока игра открывается, людей на экране ещё нет
                    if (walker != null)
                    {
                        walker.Free();
                    }
                    Return(who, i < job.before.Count ? job.before[i] : null);
                }
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(BunkerRules numbers, BunkerGrid cells, BunkerProbe owner, SurvivorSettings people, float faster)
        {
            rules = numbers;
            grid = cells;
            home = owner;
            settings = people;
            hurry = faster;
        }
#endif
    }
}
