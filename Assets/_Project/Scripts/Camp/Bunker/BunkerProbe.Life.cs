using System.Collections.Generic;
using SurvivalLife.Save;
using SurvivalLife.Visual;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Кто приходит и уходит и как ночует: гости у гермодвери, ушедшие по сигналу, новые жители, ночь по часам базы. Кто где числится,
    /// решает сохранение лагеря, здесь люди только догоняют его. Ночью лампы приглушены, спят все, кроме копателей и учеников.
    /// </summary>
    public partial class BunkerProbe
    {
        [SerializeField] private DayCycle clock;
        [SerializeField] private SurvivorController survivors;
        [SerializeField] private RadioBroadcast broadcast;
        [SerializeField] private RadioEventController radio;

        private static readonly Vector4 DayLight = new Vector4(0.52f, 0.50f, 0.46f, 0f), NightLight = new Vector4(0.22f, 0.26f, 0.38f, 0f),
            DayFill = new Vector4(-0.20f, -0.20f, -0.20f, 0f), NightFill = new Vector4(-0.46f, -0.44f, -0.36f, 0f);

        private readonly List<BunkerWalker> visitors = new List<BunkerWalker>(), gone = new List<BunkerWalker>();
        private readonly Dictionary<string, (BunkerSpot spot, GameObject mat)> mats = new Dictionary<string, (BunkerSpot, GameObject)>();
        private bool night;
        private float dusk, nextCheck;

        public DayCycle Clock => clock;
        public SurvivorController Survivors => survivors;
        public RadioBroadcast Broadcast => broadcast;
        public RadioEventController Radio => radio;
        public bool Night => night;
        /// <summary>Насколько уже ночь, 0–1: вечер наступает за несколько секунд.</summary>
        public float Dusk => dusk;
        /// <summary>Гости у гермодвери: ждут, пустят их или нет.</summary>
        public IReadOnlyList<BunkerWalker> Visitors => visitors;
        public bool IsResident(BunkerWalker walker) => walker != Guest && !visitors.Contains(walker);

        private void Live()
        {
            if (!Whole && Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + 0.25f;
                Meet();
            }
            Part();
            for (int i = gone.Count - 1; i >= 0; i--)
            {
                if (gone[i].AtOwn)
                {
                    Remove(gone[i]);
                    gone.RemoveAt(i);
                }
            }
            if (clock.IsNight != night)
            {
                night = clock.IsNight;
                Bed();
            }
            float want = night ? 1f : 0f;
            if (dusk != want)
            {
                dusk = Mathf.MoveTowards(dusk, want, Time.deltaTime / 4f);
                Dim();
            }
        }

        private void Dim()
        {
            Shader.SetGlobalVector(DarkId, Vector4.Lerp(DayLight, NightLight, dusk));
            Shader.SetGlobalVector(FillId, Vector4.Lerp(DayFill, NightFill, dusk));
        }

        private void Remove(BunkerWalker walker)
        {
            people.Remove(walker);
            lift.Leave(walker);
            Destroy(walker.Shade.gameObject);
            Destroy(walker.gameObject);
        }

        /// <summary>Сверить людей на экране с сохранением: кто пришёл, кого приняли, кто ушёл и кто вернулся.</summary>
        private void Meet()
        {
            CampState camp = GameSession.Instance.Camp;
            bool moved = false;
            for (int i = visitors.Count - 1; i >= 0; i--)
            {
                SurvivorState who = visitors[i].Who;
                if (!camp.visitors.Contains(who))
                {
                    BunkerWalker walker = visitors[i];
                    visitors.RemoveAt(i);
                    if (!camp.survivors.Contains(who))
                    {
                        Leave(walker);
                    }
                }
            }
            foreach (SurvivorState who in camp.visitors)
            {
                if (WalkerOf(who) == null)
                {
                    bool fresh = System.DateTime.UtcNow.Ticks - who.arrivedUtcTicks < 3 * System.TimeSpan.TicksPerSecond;
                    BunkerSpot door = Doorstep();
                    BunkerWalker walker = Enter(who, looks.SkinFor(who), who.DisplayName, fresh ? Outside : door, false, people.Count);
                    walker.Work(door, true);
                    visitors.Add(walker);
                }
            }
            foreach (SurvivorState who in camp.survivors)
            {
                if (!Folk.Contains(who))
                {
                    Folk.Add(who);
                    moved = true;
                    Seat(who); // гость уже здесь: идёт от двери внутрь
                    WalkerOf(who)?.Hurry();
                }
                BunkerWalker walker = WalkerOf(who);
                if (who.IsAway)
                {
                    if (walker != null && !gone.Contains(walker))
                    {
                        Leave(walker);
                    }
                }
                else if (walker == null || gone.Remove(walker))
                {
                    CharacterSkin skin = who.IsGrandpa ? grandpa : looks.SkinFor(who);
                    walker ??= Enter(who, skin, who.DisplayName, Outside, false, people.Count);
                    Seat(who);
                    walker.Hurry();
                    moved = true;
                }
            }
            for (int i = Folk.Count - 1; i >= 0; i--)
            {
                if (!camp.survivors.Contains(Folk[i]))
                {
                    BunkerWalker walker = WalkerOf(Folk[i]);
                    Folk.RemoveAt(i);
                    moved = true;
                    if (walker != null)
                    {
                        Leave(walker);
                    }
                }
            }
            if (moved)
            {
                Bed();
            }
        }

        private void Leave(BunkerWalker walker)
        {
            walker.Sleep(null);
            walker.Work(Outside, true);
            gone.Add(walker);
        }

        // ---------- Разойтись ----------

        private const float Elbow = 0.6f, Ahead = 0.9f, Front = 0.3f, Back = 1.7f; // м: сколько нужно двоим, за сколько начинают отступать, край пола и ряд мебели
        private readonly List<float> rows = new List<float>();

        /// <summary>
        /// Встречные отступают в сторону заранее и не проходят друг сквозь друга. Тот, кто работает, сидит или едет в лифте, стоит на месте,
        /// обходят его. Сдвигается только вид, дорогу ищет по-прежнему <see cref="BunkerWalker"/>.
        /// </summary>
        private void Part()
        {
            rows.Clear();
            people.ForEach(w => rows.Add(w.transform.position.z));
            for (int pass = 0; pass < 3; pass++)
            {
                for (int i = 0; i < people.Count; i++)
                {
                    for (int j = i + 1; j < people.Count; j++)
                    {
                        BunkerWalker a = people[i], b = people[j];
                        Vector3 way = b.transform.position - a.transform.position;
                        if (!a.Gives && !b.Gives || Mathf.Abs(way.y) > 1f || Mathf.Abs(way.x) >= Ahead || a.Asleep || b.Asleep)
                        {
                            continue;
                        }
                        float need = Elbow * Mathf.SmoothStep(0f, 1f, (Ahead - Mathf.Abs(way.x)) / (Ahead - 0.25f)), apart = rows[j] - rows[i], seen = way.z + b.Aside - a.Aside;
                        float miss = need - (seen < 0f ? -apart : apart); // кто уже ближе к стене, тот там и остаётся
                        if (miss <= 0f)
                        {
                            continue;
                        }
                        miss *= seen < 0f ? -1f : 1f;
                        rows[i] = a.Gives ? Mathf.Clamp(rows[i] - miss * (b.Gives ? 0.5f : 1f), Front, Back) : rows[i];
                        rows[j] = b.Gives ? Mathf.Clamp(rows[j] + miss * (a.Gives ? 0.5f : 1f), Front, Back) : rows[j];
                    }
                }
            }
            for (int i = 0; i < people.Count; i++)
            {
                people[i].Shift(people[i].Gives ? rows[i] - people[i].transform.position.z : 0f);
            }
        }

        /// <summary>Место у гермодвери, где ещё никто не ждёт.</summary>
        private BunkerSpot Doorstep()
        {
            int place = 0;
            while (visitors.Exists(v => Mathf.Abs(v.OwnX - DoorX(place)) < 0.1f))
            {
                place++;
            }
            return new BunkerSpot { At = new Vector3(DoorX(place), 0f, 0.7f), Yaw = 200f, Floor = 0, DoingKey = "ui.bunker.air.waits" };
        }

        private static float DoorX(int place) => 2.7f + place * 1.15f;

        // ---------- Ночь ----------

        /// <summary>Разложить людей по кроватям и матрасам, а утром поднять.</summary>
        private void Bed()
        {
            var used = new HashSet<string>();
            foreach (SurvivorState who in Folk)
            {
                BunkerWalker walker = WalkerOf(who);
                if (walker != null && !gone.Contains(walker))
                {
                    walker.Sleep(night ? BedFor(who, used) : null);
                }
            }
            foreach (var (key, (spot, mat)) in mats)
            {
                mat.SetActive(used.Contains(key));
            }
        }

        private BunkerSpot BedFor(SurvivorState who, HashSet<string> used)
        {
            BunkerCell cell = work.BedOf(who, out int number);
            if (cell != null)
            {
                return Spots(s => s.Pose == BunkerPose.Sleep && grid.Has(cell, s)) is var beds && number < beds.Count ? beds[number] : null;
            }
            List<(BunkerCell cell, float x)> floor = Floor();
            if (number >= floor.Count)
            {
                return null; // и на полу места нет: эту ночь не спит
            }
            string key = floor[number].cell.Id + ":" + floor[number].x.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
            used.Add(key);
            if (!mats.TryGetValue(key, out var mat) || mat.mat == null)
            {
                mats[key] = mat = Unroll(floor[number].cell, floor[number].x);
            }
            mat.spot.RoomKey = grid.TitleOf(floor[number].cell);
            return mat.spot;
        }

        /// <summary>Где в комнате матрас не мешает мебели, в порядке: жилой отсек, пустая, остальные. В прочих комнатах не стелют.</summary>
        private static readonly (string kind, float[] at)[] MatPlaces =
        {
            ("living", new[] { -2.5f, 0f, 2.5f }), ("", new[] { 0.6f, 2.86f }), ("storage", new[] { -2.5f, 0f, 2.5f }), ("garden", new[] { -2.5f, 0f, 2.5f }),
            ("water", new[] { -2f, 2f }), ("command", new[] { -2f }), ("workshop", new[] { -2.3f, 2.3f }),
        };

        private List<(BunkerCell cell, float x)> Floor()
        {
            var result = new List<(BunkerCell, float)>();
            foreach ((string kind, float[] at) in MatPlaces)
            {
                foreach (BunkerCell cell in grid.Cells)
                {
                    if (cell.Open && (cell.kind ?? string.Empty) == kind)
                    {
                        foreach (float x in at)
                        {
                            result.Add((cell, x));
                        }
                    }
                }
            }
            return result;
        }

        private (BunkerSpot, GameObject) Unroll(BunkerCell cell, float x)
        {
            var at = new Vector3(BunkerSize.X(cell.place) + x, BunkerSize.Y(cell.floor), 2.25f); // ближе к стене: спереди ходят
            var mat = new GameObject("Mat", typeof(MeshFilter), typeof(MeshRenderer));
            mat.transform.SetParent(transform, false);
            mat.transform.position = at;
            mat.GetComponent<MeshFilter>().sharedMesh = grid.Kit.mat;
            mat.GetComponent<MeshRenderer>().sharedMaterial = grid.Kit.plain;
            return (new BunkerSpot { At = at, Yaw = 180f, Floor = cell.floor, Pose = BunkerPose.Sleep, DoingKey = "ui.bunker.do.mat", RoomKey = grid.TitleOf(cell), Lie = new Vector3(0f, 0.15f, 0f) }, mat);
        }

        /// <summary>Только для пробы: сразу вечер, а ночью — сразу утро.</summary>
        public void SkipNight() => clock.DebugOffsetHours += Mathf.Repeat((clock.IsNight ? clock.MorningHour : clock.NightHour) + 0.05f - clock.Hour, 24f);

#if UNITY_EDITOR
        public void SetLifeInEditor(DayCycle hours, SurvivorController folk, RadioBroadcast air, RadioEventController signals)
        {
            clock = hours;
            survivors = folk;
            broadcast = air;
            radio = signals;
        }
#endif
    }
}
