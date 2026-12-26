using System.Collections.Generic;
using SurvivalLife.Combat;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Проломы в дедовом заборе. Своей прочности у забора нет — он держится, пока держится оборона: рядом с каждой
    /// сломанной постройкой у ограды (<see cref="CampController.IsBroken"/>) проломлен один пролёт, починили
    /// постройку — пролёт снова цел. Поэтому в сохранении ничего нового, и цена починки прежняя.
    /// При прорыве орда и рейдеры лезут в лагерь через эти дыры (<see cref="NightBattleView"/>).
    /// Только вид: невидимые стены ограды остаются. Ставит себя сам (<see cref="BaseFence"/>).
    /// </summary>
    public class FenceBreach : MonoBehaviour
    {
        private const float LaneShift = 0.5f;      // насколько проход может быть сбоку от середины пролёта
        private const float EnoughClearance = 1.2f; // просторнее уже не важно

        /// <summary>Один пролёт забора (на всех уровнях стоит на одном месте).</summary>
        private class Span
        {
            public Vector3 Center;
            public Vector3 Outward;
            public Quaternion Rotation;
            public Vector3 Scale;
            public GameObject[] Parts;
            /// <summary>Где проходить: подальше от построек у ограды.</summary>
            public Vector3 Lane;
            public float Clearance;
            public Hole Hole;
        }

        /// <summary>Пролом. Есть, пока сломана хоть одна его постройка.</summary>
        public class Hole
        {
            internal int SpanIndex;
            internal readonly List<BuildingLot> Lots = new List<BuildingLot>();
            /// <summary>Проломили там, где обороны рядом нет: держится, пока не починят ближайшую (или до выхода из лагеря).</summary>
            internal bool Extra;
            internal GameObject Remains;
            internal GameObject Debris;
            internal readonly List<Flying> Pieces = new List<Flying>();
            internal float CollapseAt = -1f;
            internal int Blows;

            /// <summary>Середина прохода на линии забора и направление наружу.</summary>
            public Vector3 Lane { get; internal set; }
            public Vector3 Outward { get; internal set; }
            /// <summary>Доски уже выбиты — можно лезть.</summary>
            public bool IsOpen { get; internal set; }
        }

        internal class Flying
        {
            public Transform Body;
            public FenceBreakLook.Piece Piece;
            public float Start;
            public float Duration;
            public float Arc;
            public Vector3 Spin;
        }

        private const float Patience = 8f; // нападающие не дошли — рухнет само

        private BaseFence fence;
        private CampController camp;
        private FenceBreakLook look;
        private readonly List<Span> spans = new List<Span>();
        private readonly Dictionary<BuildingLot, int> spanOfLot = new Dictionary<BuildingLot, int>();
        private readonly List<Hole> holes = new List<Hole>();
        private bool synced;
        private bool dirty;
        private bool held;
        private int shownLevel = -1;

        /// <summary>Все проломы, которые сейчас есть (и те, что вот-вот рухнут).</summary>
        public IReadOnlyList<Hole> Holes => holes;
        public int SpanCount => spans.Count;

        /// <summary>Включить проломы у забора. У ворот пролётов нет — там ничего не делает.</summary>
        public static void Attach(BaseFence fence, CampController camp)
        {
            var look = Resources.Load<FenceBreakLook>(FenceBreakLook.ResourcePath);
            if (look == null || look.levels.Length == 0 || camp == null)
            {
                return;
            }
            var breach = fence.gameObject.AddComponent<FenceBreach>();
            breach.fence = fence;
            breach.camp = camp;
            breach.look = look;
            breach.FindSpans();
            if (breach.spans.Count == 0)
            {
                Destroy(breach);
                return;
            }
            breach.FindLanes();
            camp.LotChanged += breach.OnLotChanged;
            breach.dirty = true;
        }

        private void OnDestroy()
        {
            if (camp != null)
            {
                camp.LotChanged -= OnLotChanged;
            }
        }

        private void OnLotChanged(BuildingLot lot) => dirty = true;

        // ---------- Где можно проломить ----------

        private void FindSpans()
        {
            for (int level = 0; level < fence.LevelCount; level++)
            {
                int index = 0;
                foreach (GameObject root in fence.Parts(level))
                {
                    if (root == null)
                    {
                        continue;
                    }
                    foreach (Transform part in root.transform)
                    {
                        if (!part.name.StartsWith("fence_") || part.name.StartsWith("fence_post"))
                        {
                            continue;
                        }
                        if (level == 0)
                        {
                            spans.Add(new Span
                            {
                                Center = Flat(part.position),
                                Outward = Flat(part.forward).normalized,
                                Rotation = part.rotation,
                                Scale = part.lossyScale,
                                Parts = new GameObject[fence.LevelCount],
                            });
                        }
                        if (index < spans.Count)
                        {
                            spans[index].Parts[level] = part.gameObject;
                        }
                        index++;
                    }
                }
            }
        }

        /// <summary>
        /// У каждого пролёта — место, где пройти между постройками у ограды; у каждой такой постройки — её пролёт:
        /// самый просторный из ближних, общий с соседкой, если можно.
        /// </summary>
        private void FindLanes()
        {
            var perimeter = new List<BuildingLot>();
            foreach (BuildingLot lot in camp.Lots)
            {
                if (lot != null && lot.Size == LotSize.Perimeter)
                {
                    perimeter.Add(lot);
                }
            }
            foreach (Span span in spans)
            {
                Vector3 along = Along(span);
                span.Lane = span.Center;
                for (int i = 0; i <= 10; i++)
                {
                    float shift = (i % 2 == 0 ? 1f : -1f) * ((i + 1) / 2) * LaneShift / 5f; // от середины к краям
                    Vector3 point = span.Center + along * shift;
                    float free = EnoughClearance;
                    foreach (BuildingLot lot in perimeter)
                    {
                        Vector3 to = Flat(lot.Center) - point;
                        if (Mathf.Abs(Vector3.Dot(to, span.Outward)) < 3f)
                        {
                            float half = Mathf.Max(lot.Footprint.x, lot.Footprint.y) / 2f;
                            free = Mathf.Min(free, Mathf.Abs(Vector3.Dot(to, along)) - half);
                        }
                    }
                    if (i == 0 || free > span.Clearance + 0.01f)
                    {
                        span.Clearance = free;
                        span.Lane = point;
                    }
                }
            }
            foreach (BuildingLot lot in perimeter)
            {
                int best = -1;
                float bestScore = float.MinValue;
                for (int i = 0; i < spans.Count; i++)
                {
                    float distance = (spans[i].Center - Flat(lot.Center)).magnitude;
                    if (distance > look.lotReach || spans[i].Clearance < look.clearance)
                    {
                        continue;
                    }
                    float score = spans[i].Clearance * 10f + (spanOfLot.ContainsValue(i) ? 1.5f : 0f) - distance;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = i;
                    }
                }
                if (best >= 0)
                {
                    spanOfLot[lot] = best;
                }
            }
        }

        // ---------- Проломы по состоянию обороны ----------

        private void Update()
        {
            if (fence.Shown >= 0 && shownLevel != fence.Shown)
            {
                ShowLevel(fence.Shown);
            }
            if (dirty && (!held || !synced) && shownLevel >= 0)
            {
                dirty = false;
                Sync(synced);
                synced = true;
            }
            for (int i = holes.Count - 1; i >= 0; i--)
            {
                if (holes[i].CollapseAt >= 0f && Time.time >= holes[i].CollapseAt)
                {
                    Collapse(holes[i]);
                }
                Fly(holes[i]);
            }
        }

        /// <summary>Сверить дыры с тем, что сломано. <paramref name="animate"/> — на глазах у игрока, а не при входе в лагерь.</summary>
        private void Sync(bool animate)
        {
            for (int i = holes.Count - 1; i >= 0; i--)
            {
                Hole hole = holes[i];
                bool alone = hole.Extra && hole.Lots.Count == 0;
                if (!alone && !hole.Lots.Exists(camp.IsBroken))
                {
                    Close(hole, animate);
                }
            }
            foreach (KeyValuePair<BuildingLot, int> pair in spanOfLot)
            {
                if (!camp.IsBroken(pair.Key))
                {
                    continue;
                }
                Hole hole = Ensure(pair.Value);
                if (!hole.Lots.Contains(pair.Key))
                {
                    hole.Lots.Add(pair.Key);
                }
                if (hole.IsOpen || hole.CollapseAt >= 0f)
                {
                    continue;
                }
                if (animate)
                {
                    hole.CollapseAt = Time.time + Random.Range(0.2f, 1.2f);
                }
                else
                {
                    Open(hole);
                }
            }
        }

        private Hole Ensure(int index)
        {
            Span span = spans[index];
            if (span.Hole == null)
            {
                span.Hole = new Hole { SpanIndex = index, Lane = span.Lane, Outward = span.Outward };
                holes.Add(span.Hole);
            }
            return span.Hole;
        }

        // ---------- Бой ----------

        /// <summary>Идёт бой: оборона ломается в расчёте сразу вся — забор рухнет, когда до него дойдут.</summary>
        public void Hold() => held = true;

        /// <summary>
        /// Бой решён. Прорыв (<paramref name="attackers"/> не null): у каждого нападающего — его пролом (в том же
        /// порядке), сам он рухнет от ударов (<see cref="Strike"/>). Остальные дыры открываются сами.
        /// </summary>
        public List<Hole> Release(IReadOnlyList<Vector3> attackers)
        {
            held = false;
            dirty = false;
            Sync(true);
            var chosen = new List<Hole>();
            if (attackers == null)
            {
                return chosen;
            }
            foreach (Vector3 from in attackers)
            {
                Hole hole = Nearest(from);
                if (hole == null || (hole.Lane - from).magnitude > look.attackerReach)
                {
                    hole = BreakNear(from) ?? hole;
                }
                if (hole != null && !hole.IsOpen)
                {
                    hole.CollapseAt = Time.time + Patience; // раньше — от ударов
                }
                chosen.Add(hole);
            }
            return chosen;
        }

        /// <summary>
        /// Настоящая ночная орда: в этом месте уже можно пролезть? Открытый пролом на той же стороне не дальше reach метров.
        /// </summary>
        public Hole OpenNear(Vector3 from, float reach)
        {
            Hole best = null;
            foreach (Hole hole in holes)
            {
                float distance = (hole.Lane - from).magnitude;
                if (hole.IsOpen && distance <= reach && Outside(hole.Lane, hole.Outward, from) &&
                    (best == null || distance < (best.Lane - from).magnitude))
                {
                    best = hole;
                }
            }
            return best;
        }

        /// <summary>Доски поддались: проломить ближайший пролёт сейчас. null — ломать нечего.</summary>
        public Hole BreakAt(Vector3 from)
        {
            Hole hole = OpenNear(from, look.attackerReach) ?? BreakNear(from);
            if (hole != null && !hole.IsOpen)
            {
                Collapse(hole);
            }
            return hole;
        }

        /// <summary>По доскам ударили. Возвращает true, если пролёт рухнул от этого удара.</summary>
        public bool Strike(Hole hole)
        {
            if (hole.IsOpen || ++hole.Blows < look.blows)
            {
                return false;
            }
            Collapse(hole);
            return true;
        }

        /// <summary>Рвануло у забора (рейдеры): пролёт рушится сразу.</summary>
        public void Blast(Hole hole)
        {
            if (!hole.IsOpen)
            {
                Collapse(hole);
            }
        }

        /// <summary>Ближайший пролом на той же стороне ограды.</summary>
        private Hole Nearest(Vector3 from)
        {
            Hole best = null;
            foreach (Hole hole in holes)
            {
                if (Outside(hole.Lane, hole.Outward, from) &&
                    (best == null || (hole.Lane - from).sqrMagnitude < (best.Lane - from).sqrMagnitude))
                {
                    best = hole;
                }
            }
            return best;
        }

        /// <summary>Рядом нет сломанной обороны — ломают забор там, где стоят.</summary>
        private Hole BreakNear(Vector3 from)
        {
            int best = -1;
            for (int i = 0; i < spans.Count; i++)
            {
                if (spans[i].Clearance >= look.clearance && Outside(spans[i].Center, spans[i].Outward, from) &&
                    (best < 0 || (spans[i].Lane - from).sqrMagnitude < (spans[best].Lane - from).sqrMagnitude))
                {
                    best = i;
                }
            }
            if (best < 0)
            {
                return null;
            }
            Hole hole = Ensure(best);
            if (hole.Lots.Count == 0)
            {
                hole.Extra = true;
                BuildingLot nearest = null;
                foreach (BuildingLot lot in camp.DefenseLots())
                {
                    if (camp.IsBroken(lot) && (nearest == null ||
                        (lot.Center - hole.Lane).sqrMagnitude < (nearest.Center - hole.Lane).sqrMagnitude))
                    {
                        nearest = lot;
                    }
                }
                if (nearest != null)
                {
                    hole.Lots.Add(nearest);
                }
            }
            return hole;
        }

        /// <summary>Точка снаружи именно этой стороны ограды (а не за углом).</summary>
        private static bool Outside(Vector3 onFence, Vector3 outward, Vector3 point) =>
            Vector3.Dot(point - onFence, outward) > 0f && Vector3.Dot(point.normalized, outward) > 0.65f;

        // ---------- Вид ----------

        private void ShowLevel(int level)
        {
            shownLevel = level;
            foreach (Hole hole in holes)
            {
                if (hole.IsOpen)
                {
                    Clear(hole);
                    Open(hole); // Дом улучшили — забор другой, дыра та же
                }
            }
        }

        private FenceBreakLook.Level Look => look.levels[Mathf.Clamp(shownLevel, 0, look.levels.Length - 1)];

        /// <summary>Дыра есть: целый пролёт спрятан, стоят обломки, доски лежат.</summary>
        private void Open(Hole hole)
        {
            hole.IsOpen = true;
            hole.CollapseAt = -1f;
            Span span = spans[hole.SpanIndex];
            ShowSpan(span, false);
            hole.Remains = Place(Look.remains, span);
            hole.Debris = Place(Look.debris, span);
        }

        /// <summary>Пролёт рушится на глазах: пыль, треск, доски летят во двор.</summary>
        private void Collapse(Hole hole)
        {
            Open(hole);
            Span span = spans[hole.SpanIndex];
            if (hole.Debris != null)
            {
                hole.Debris.SetActive(false);
            }
            foreach (FenceBreakLook.Piece piece in Look.pieces)
            {
                var body = new GameObject("FencePiece", typeof(MeshFilter), typeof(MeshRenderer));
                body.transform.SetParent(transform, false);
                body.GetComponent<MeshFilter>().sharedMesh = piece.mesh;
                body.GetComponent<MeshRenderer>().sharedMaterial = look.material;
                var flying = new Flying
                {
                    Body = body.transform,
                    Piece = piece,
                    Start = Time.time + Random.Range(0f, 0.12f),
                    Duration = Random.Range(look.flight.x, look.flight.y),
                    Arc = Random.Range(look.arc.x, look.arc.y),
                    Spin = Random.onUnitSphere * Random.Range(120f, 360f),
                };
                hole.Pieces.Add(flying);
                Pose(flying, span, 0f);
            }
            Vector3 along = Along(span);
            for (int i = -1; i <= 1; i++)
            {
                // Щепки по доскам и пыль у земли (кольцо от удара босса не годится: ночью светится)
                EffectPool.Impact(span.Center + along * (i * 0.6f) + Vector3.up * (0.7f + 0.25f * i), -span.Outward, null);
                EffectPool.Impact(span.Center + along * (i * 0.5f) - span.Outward * 0.7f + Vector3.up * 0.1f, Vector3.up, null);
            }
            fence.OnBroke(span.Center);
        }

        private void Fly(Hole hole)
        {
            if (hole.Pieces.Count == 0)
            {
                return;
            }
            bool landed = true;
            foreach (Flying piece in hole.Pieces)
            {
                float k = Mathf.Clamp01((Time.time - piece.Start) / piece.Duration);
                landed &= k >= 1f;
                Pose(piece, spans[hole.SpanIndex], k);
            }
            if (landed)
            {
                // Все легли — вместо десятка досок одна модель в тех же позах
                RemovePieces(hole);
                if (hole.Debris != null)
                {
                    hole.Debris.SetActive(true);
                }
            }
        }

        private static void Pose(Flying flying, Span span, float k)
        {
            Vector3 local = Vector3.Lerp(flying.Piece.from, flying.Piece.to, k) + Vector3.up * (4f * flying.Arc * k * (1f - k));
            Quaternion turn = Quaternion.Slerp(flying.Piece.fromRotation, flying.Piece.toRotation, k) *
                              Quaternion.Euler(flying.Spin * (k * (1f - k)));
            flying.Body.SetPositionAndRotation(span.Center + span.Rotation * Vector3.Scale(local, span.Scale), span.Rotation * turn);
        }

        private void Close(Hole hole, bool animate)
        {
            Clear(hole);
            Span span = spans[hole.SpanIndex];
            ShowSpan(span, true);
            span.Hole = null;
            holes.Remove(hole);
            if (animate && hole.IsOpen)
            {
                EffectPool.Impact(span.Center + Vector3.up * 0.7f, span.Outward, null);
                fence.OnMended(span.Center);
            }
        }

        private static void Clear(Hole hole)
        {
            RemovePieces(hole);
            Destroy(hole.Remains);
            Destroy(hole.Debris);
        }

        private static void RemovePieces(Hole hole)
        {
            foreach (Flying piece in hole.Pieces)
            {
                Destroy(piece.Body.gameObject);
            }
            hole.Pieces.Clear();
        }

        private static void ShowSpan(Span span, bool show)
        {
            foreach (GameObject part in span.Parts)
            {
                if (part != null)
                {
                    part.SetActive(show);
                }
            }
        }

        private GameObject Place(GameObject prefab, Span span)
        {
            if (prefab == null)
            {
                return null;
            }
            GameObject go = Instantiate(prefab, span.Center, span.Rotation, transform);
            go.transform.localScale = span.Scale;
            return go;
        }

        private static Vector3 Along(Span span) => Vector3.Cross(Vector3.up, span.Outward);

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
