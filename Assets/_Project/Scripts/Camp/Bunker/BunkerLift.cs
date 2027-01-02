using System.Collections.Generic;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Кабина лифта бункера (проба): одна на всех, берёт четверых. Стоит на этаже, пока из неё выходят и в неё садятся, потом едет туда,
    /// куда едут пассажиры, а пустая — туда, где ждут. Жителей двигает <see cref="BunkerWalker"/>, лифт только говорит «можно».
    /// </summary>
    public class BunkerLift : MonoBehaviour
    {
        public const int Seats = 4;

        [SerializeField] private float storey = 4.2f;
        [SerializeField] private float speed = 3f;
        [Tooltip("Сколько стоит на этаже после того, как все сели и вышли")]
        [SerializeField] private float pause = 0.5f;
        [Tooltip("Тросы: тянутся от кабины до верха шахты")]
        [SerializeField] private Transform cables;
        [SerializeField] private float top = 1f;

        private readonly BunkerWalker[] seats = new BunkerWalker[Seats];
        private readonly List<int> calls = new List<int>();
        private readonly List<(BunkerWalker who, int floor, float side)> line = new List<(BunkerWalker, int, float)>();
        private int floor = 1, goal = 1;
        private float leaveAt, pace;

        public float Y => transform.localPosition.y;
        public bool Moving => floor != goal;

        private float Level(int number) => -number * storey;

        private void Awake() => Place(Level(floor));

        public void Call(int number)
        {
            if (!calls.Contains(number))
            {
                calls.Add(number);
            }
        }

        /// <summary>Которым стоит в очереди на этом этаже со своей стороны; ещё не встал — каким станет.</summary>
        public int Turn(BunkerWalker who, int number, float side)
        {
            int ahead = 0;
            foreach ((BunkerWalker other, int floorOf, float sideOf) in line)
            {
                if (other == who)
                {
                    return ahead;
                }
                ahead += floorOf == number && sideOf == side ? 1 : 0;
            }
            return ahead;
        }

        public void Join(BunkerWalker who, int number, float side) => line.Add((who, number, side));

        public void Quit(BunkerWalker who) => line.RemoveAll(l => l.who == who);

        /// <summary>Занять место в кабине; −1 — кабина не здесь или полна.</summary>
        public int Board(BunkerWalker who, int number)
        {
            if (Moving || floor != number)
            {
                Call(number);
                return -1;
            }
            foreach (BunkerWalker rider in seats)
            {
                if (rider != null && rider.Leaving)
                {
                    return -1; // сначала выпускаем
                }
            }
            int seat = System.Array.IndexOf(seats, null);
            if (seat >= 0)
            {
                seats[seat] = who;
                leaveAt = Time.time + pause;
            }
            return seat;
        }

        public bool Arrived(int number) => !Moving && floor == number;

        public void Leave(BunkerWalker who)
        {
            Quit(who);
            int seat = System.Array.IndexOf(seats, who);
            if (seat >= 0)
            {
                seats[seat] = null;
                leaveAt = Time.time + pause;
            }
        }

        private void Update()
        {
            if (Moving)
            {
                float to = Level(goal), left = Mathf.Abs(to - Y);
                pace = Mathf.MoveTowards(pace, Mathf.Min(speed, Mathf.Sqrt(2f * 1.8f * left) + 0.05f), 1.8f * Time.deltaTime * (left < 1.7f ? 4f : 1f));
                float y = Mathf.MoveTowards(Y, to, pace * Time.deltaTime);
                Place(y);
                if (Mathf.Approximately(y, to))
                {
                    floor = goal;
                    pace = 0f;
                    calls.Remove(floor);
                    leaveAt = Time.time + pause;
                }
                return;
            }
            calls.Remove(floor);
            if (Time.time < leaveAt)
            {
                return;
            }
            int next = 0;
            foreach (BunkerWalker rider in seats)
            {
                if (rider == null)
                {
                    continue;
                }
                if (!rider.Seated || rider.Goal == floor)
                {
                    return; // ещё заходит или выходит
                }
                if (next == 0 || Mathf.Abs(rider.Goal - floor) < Mathf.Abs(next - floor))
                {
                    next = rider.Goal;
                }
            }
            if (next == 0 && calls.Count > 0)
            {
                next = calls[0];
            }
            if (next != 0)
            {
                goal = next;
            }
        }

        private void Place(float y)
        {
            transform.localPosition = new Vector3(0f, y, 0f);
            if (cables != null)
            {
                cables.localScale = new Vector3(1f, Mathf.Max(0.01f, top - y - 2.7f), 1f);
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(float storeyHeight, Transform ropes, float shaftTop)
        {
            storey = storeyHeight;
            cables = ropes;
            top = shaftTop;
            transform.localPosition = new Vector3(0f, -storeyHeight, 0f);
        }
#endif
    }
}
