using System.Collections.Generic;
using SurvivalLife.Combat;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Дорога броневика на любой локации: клетки вокруг героя, где машина пройдёт, место посадки рядом с ним и кратчайший путь туда
    /// из-за края экрана. Считается один раз на вызов. Помехи — всё твёрдое выше колеса; людей и зомби машина раздвигает сама.
    /// </summary>
    public class ApcRoad
    {
        private const float Cell = 1.5f, HalfWidth = 1.95f, Low = 0.3f;
        private const int Size = 64;                       // 96 на 96 метров
        private const float From = 34f, FromLeast = 25f;   // откуда выезжает: за краем экрана
        private const float Near = 7f, Far = 16f;          // место посадки от героя: ближе машина упрётся в него носом
        private const float FromExit = 10f;                // круги не должны налезать друг на друга
        private const float Shy = 3.5f, ShyCost = 12f;     // мимо героя: ближе этого едет, только если иначе никак

        private static readonly (int x, int z)[] Steps = { (1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1) };

        private readonly Collider[] hits = new Collider[24];
        private readonly sbyte[] clear = new sbyte[Size * Size]; // 0 — не смотрели, 1 — пусто, −1 — занято
        private readonly Vector3 hero;
        private readonly RaidEvents sky;
        private readonly ExtractionZone[] exits;

        public ApcRoad(Vector3 around)
        {
            hero = new Vector3(around.x, 0f, around.z);
            hero.y = NavMesh.SamplePosition(around, out NavMeshHit hit, 3f, NavMesh.AllAreas) ? hit.position.y : 0f;
            sky = Object.FindAnyObjectByType<RaidEvents>();
            exits = Object.FindObjectsByType<ExtractionZone>();
        }

        /// <summary>Точки от края до места посадки; null — не проехать.</summary>
        public Vector3[] Find()
        {
            var places = new List<int>();
            for (int cell = 0; cell < Size * Size; cell++)
            {
                int i = cell;
                float away = Away(At(i));
                if (away >= Near && away <= Far && !System.Array.Exists(exits, e => RaidEvents.Flat(e.transform.position - At(i)) < FromExit))
                {
                    places.Add(i);
                }
            }
            places.Sort((a, b) => Away(At(a)).CompareTo(Away(At(b))));
            var dead = new HashSet<int>(); // отсюда не выехать
            foreach (int place in places)
            {
                if (dead.Contains(place) || !Roomy(place))
                {
                    continue;
                }
                List<int> way = Way(place, dead);
                if (way != null)
                {
                    return Straighten(way);
                }
            }
            return null;
        }

        private static int Index(int x, int z) => z * Size + x;

        private Vector3 At(int i) => hero + new Vector3((i % Size - Size / 2) * Cell, 0f, (i / Size - Size / 2) * Cell);

        private float Away(Vector3 at) => new Vector2(at.x - hero.x, at.z - hero.z).magnitude;

        /// <summary>Машине есть где встать: свободно и по соседству.</summary>
        private bool Roomy(int i)
        {
            int x = i % Size, z = i / Size;
            foreach ((int dx, int dz) in Steps)
            {
                if (!Clear(x + dx, z + dz))
                {
                    return false;
                }
            }
            return Clear(x, z);
        }

        private bool Clear(int x, int z)
        {
            if (x < 0 || z < 0 || x >= Size || z >= Size)
            {
                return false;
            }
            int i = Index(x, z);
            if (clear[i] == 0)
            {
                clear[i] = Look(At(i)) ? (sbyte)1 : (sbyte)-1;
            }
            return clear[i] > 0;
        }

        private bool Look(Vector3 at)
        {
            if (!NavMesh.SamplePosition(at, out NavMeshHit ground, 0.9f, NavMesh.AllAreas) || Mathf.Abs(ground.position.y - hero.y) > 1f ||
                FloodWater.DepthAt(at) > 0.25f || sky == null || !sky.UnderOpenSky(at))
            {
                return false;
            }
            int found = Physics.OverlapCapsuleNonAlloc(at + Vector3.up * (HalfWidth + Low), at + Vector3.up * (HalfWidth + Low + 0.2f), HalfWidth, hits,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < found; i++)
            {
                if (hits[i].bounds.max.y > hero.y + Low && hits[i].GetComponentInParent<NavMeshAgent>() == null && hits[i].GetComponentInParent<CharacterController>() == null)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>Кратчайший путь от места посадки наружу. Не вышло — всё, куда отсюда доехать, помечено в dead.</summary>
        private List<int> Way(int place, HashSet<int> dead)
        {
            var cost = new Dictionary<int, float> { [place] = 0f };
            var back = new Dictionary<int, int>();
            var open = new List<int> { place };
            var done = new HashSet<int>();
            int best = -1;
            while (open.Count > 0)
            {
                int pick = 0;
                for (int i = 1; i < open.Count; i++)
                {
                    if (cost[open[i]] < cost[open[pick]])
                    {
                        pick = i;
                    }
                }
                int here = open[pick];
                open[pick] = open[open.Count - 1];
                open.RemoveAt(open.Count - 1);
                if (!done.Add(here))
                {
                    continue;
                }
                float away = Away(At(here));
                if (away >= From)
                {
                    best = here;
                    break;
                }
                if (away >= FromLeast && (best < 0 || away > Away(At(best))))
                {
                    best = here;
                }
                int x = here % Size, z = here / Size;
                foreach ((int dx, int dz) in Steps)
                {
                    if (!Clear(x + dx, z + dz) || dx != 0 && dz != 0 && !(Clear(x + dx, z) && Clear(x, z + dz)))
                    {
                        continue;
                    }
                    int next = Index(x + dx, z + dz);
                    float price = cost[here] + (dx != 0 && dz != 0 ? 1.414f : 1f) + (Away(At(next)) < Shy ? ShyCost : 0f);
                    if (!done.Contains(next) && (!cost.TryGetValue(next, out float old) || price < old))
                    {
                        cost[next] = price;
                        back[next] = here;
                        open.Add(next);
                    }
                }
            }
            if (best < 0)
            {
                dead.UnionWith(done);
                return null;
            }
            var way = new List<int> { best };
            while (way[way.Count - 1] != place)
            {
                way.Add(back[way[way.Count - 1]]);
            }
            return way;
        }

        /// <summary>Лишние точки убраны: прямая остаётся прямой, пока на ней свободно.</summary>
        private Vector3[] Straighten(List<int> way)
        {
            var points = new List<Vector3> { At(way[0]) };
            int from = 0;
            while (from < way.Count - 1)
            {
                int to = way.Count - 1;
                while (to > from + 1 && !Free(At(way[from]), At(way[to])))
                {
                    to--;
                }
                points.Add(At(way[to]));
                from = to;
            }
            return points.ToArray();
        }

        private bool Free(Vector3 a, Vector3 b)
        {
            int steps = Mathf.CeilToInt(Vector3.Distance(a, b) / (Cell * 0.5f));
            for (int i = 0; i <= steps; i++)
            {
                Vector3 point = Vector3.Lerp(a, b, i / (float)steps), at = (point - hero) / Cell;
                if (Away(point) < Shy || !Clear(Mathf.RoundToInt(at.x) + Size / 2, Mathf.RoundToInt(at.z) + Size / 2))
                {
                    return false;
                }
            }
            return true;
        }
    }
}
