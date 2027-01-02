using System.Collections.Generic;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Житель бункера (проба): работает у своего места, потом идёт куда-нибудь ещё и возвращается. Комнаты стоят в ряд, поэтому
    /// сетка ходьбы не нужна: к проходу вдоль переднего края, по нему до места или до лифта. Модель — <see cref="ResidentFigure"/>.
    /// </summary>
    public class BunkerWalker : MonoBehaviour
    {
        private enum Step { Busy, ToLane, AlongLane, ToSpot, Waiting, Boarding, Riding, Exiting, ToLadder, Down, FromPit, Up, OffLadder }

        private const float Pace = 1.55f, Turn = 420f, LiftEdge = 2.55f, Climb = 1.3f, LadderX = 1.2f, LadderZ = -0.24f;

        private BunkerProbe home;
        private BunkerLift lift;
        private ResidentFigure figure;
        private Transform shade;
        private BunkerSpot spot, own;
        private BunkerSpot bed;   // ночь: здесь спит
        private bool hired;       // own — рабочее место, его дал игрок
        private bool lies;        // на кровати
        private Vector3 bedside;  // встанет здесь
        private float round;      // стоит за вещью: выходить через эту точку по ширине
        private bool settled = true;
        private float drop; // на сколько спустился по лестнице ниже пола этажа
        private Step step;
        private int floor, seat = -1;
        private float lane, until, away, tall, row;
        private bool queued;
        private System.Random dice;

        public string Title { get; private set; }
        public SurvivorState Who { get; private set; }
        public ResidentFigure Figure => figure;
        /// <summary>Место у забоя, куда послал игрок; null — живёт сам по себе.</summary>
        public BunkerSpot Duty { get; private set; }
        /// <summary>Дошёл до забоя и копает.</summary>
        public bool AtDuty => Duty != null && step == Step.Busy && settled;
        public bool CanDig => figure.Can(WorkPose.Dig) && !Who.StaysHome && !Who.IsInjuredNow;
        /// <summary>Работает в комнате, а его место пропало: комнату перестроили.</summary>
        public bool Evicted => hired && (own == null || own.Gone);
        /// <summary>Со своего места не отходит: лежит, учится или торгует.</summary>
        public bool Stays { get; private set; }
        /// <summary>Стоит на своём месте.</summary>
        public bool AtOwn => spot == own && step == Step.Busy && settled;
        public Transform Shade => shade;
        public float OwnX => own != null ? own.At.x : transform.position.x;
        /// <summary>Идёт или ждёт лифт: уступит дорогу. За работой, в кабине и у мебели стоит на месте.</summary>
        public bool Gives => step is Step.ToLane or Step.AlongLane or Step.ToSpot or Step.Waiting or Step.Exiting && transform.position.z < 1.75f;
        /// <summary>На сколько отступил от своего ряда.</summary>
        public float Aside { get; private set; }

        public void Shift(float to)
        {
            Aside = Mathf.MoveTowards(Aside, to, 1.9f * Time.deltaTime);
            figure.Aside = new Vector3(0f, 0f, Aside);
        }

        public bool Asleep => lies && bed != null;
        /// <summary>Этаж, куда везти; на поверхность лифт не поднимается, оттуда выходят у гермодвери.</summary>
        public int Goal => Mathf.Max(1, spot.Floor);
        public bool Seated => step == Step.Riding;
        public bool Leaving => step == Step.Exiting;
        /// <summary>Чем занят: ключ текста.</summary>
        public string Doing => step == Step.Busy && settled ? spot.DoingKey : step == Step.Waiting ? "ui.bunker.waits" : step == Step.Riding || step == Step.Boarding ? "ui.bunker.rides" : Duty != null ? "ui.bunker.to_dig" : "ui.bunker.walks";
        public string RoomKey => step == Step.Busy || step == Step.ToSpot ? spot.RoomKey : null;
        /// <summary>Стоит в тире с оружием.</summary>
        public bool Aims { get; private set; }
        public Vector3 Head => figure.transform.position + Vector3.up * (lies ? 0.45f : spot.Pose == BunkerPose.Sit && step == Step.Busy ? tall - 0.28f : tall + 0.14f);
        public Vector3 Middle => figure.transform.position + Vector3.up * (lies ? 0f : 0.95f);

        public void Setup(BunkerProbe probe, BunkerLift cab, SurvivorState who, ResidentFigure body, Transform blob, string title, float height, BunkerSpot first, bool ownPlace, int number)
        {
            home = probe;
            lift = cab;
            Who = who;
            figure = body;
            shade = blob;
            Title = title;
            tall = height;
            dice = new System.Random(number * 77 + 5);
            row = lane = 0.75f + number % 4 * 0.25f;
            figure.LyingSize = 0.88f;
            own = ownPlace ? first : null;
            first.Taken = this;
            spot = first;
            floor = first.Floor;
            round = first.Around;
            transform.position = first.At;
            transform.rotation = Quaternion.Euler(0f, first.Yaw, 0f);
            Busy(0.3f);
        }

        private void Busy(float share = 1f)
        {
            step = Step.Busy;
            until = Time.time + (bed != null && spot != bed ? Between(0.5f, 3f) : (spot == own ? Between(22f, 40f) : Between(9f, 18f)) * share);
        }

        /// <summary>Послать копать: бросает свои дела и идёт к забою.</summary>
        public void Send(BunkerSpot to)
        {
            spot.Taken = null;
            to.Taken = this;
            Duty = spot = to;
            if (step == Step.Busy || step == Step.ToLane || step == Step.AlongLane || step == Step.ToSpot)
            {
                Leave();
            }
        }

        /// <summary>Поставить на рабочее место; null — места нет, живёт сам по себе. stay — с места не отходит. Копатель придёт туда, когда докопает.</summary>
        public void Work(BunkerSpot to, bool stay = false)
        {
            Stays = stay && to != null;
            if (own != null && own.Owner == this)
            {
                own.Owner = null;
            }
            bool left = hired && to == null;
            hired = to != null;
            own = to;
            if (to != null)
            {
                to.Owner = this;
                if (to.Taken != null && to.Taken != this)
                {
                    to.Taken.Yield();
                }
            }
            if (Duty != null || spot == to)
            {
                return;
            }
            if (bed != null && !Stays)
            {
                until = Mathf.Min(until, Time.time + Between(0.3f, 1.2f)); // ночь: за дело возьмётся утром
                return;
            }
            if (left)
            {
                until = Mathf.Min(until, Time.time + Between(0.3f, 1.2f)); // снят: скоро уйдёт
            }
            else if (to != null)
            {
                spot.Taken = null;
                to.Taken = this;
                spot = to;
                if (step == Step.Busy || step == Step.ToLane || step == Step.AlongLane || step == Step.ToSpot)
                {
                    Leave();
                }
            }
        }

        /// <summary>Ночь: место, где спит; null — утро. Копает, лежит в лазарете или учится — ляжет, когда закончит.</summary>
        public void Sleep(BunkerSpot to)
        {
            if (bed == to)
            {
                return;
            }
            bool up = to == null;
            bed = to;
            if (Duty == null && !Stays)
            {
                until = Mathf.Min(until, Time.time + (up ? Between(0.2f, 5f) : Between(0.3f, 9f))); // ложатся и встают не все разом
            }
        }

        /// <summary>Сразу в кровать, без дороги: игру открыли ночью.</summary>
        public void LieDown()
        {
            if (bed == null || Duty != null || Stays)
            {
                return;
            }
            spot.Taken = null;
            bed.Taken = this;
            spot = bed;
            floor = spot.Floor;
            round = spot.Around;
            transform.position = spot.At;
            settled = true;
            Busy();
        }

        /// <summary>Не стоять, сразу идти по своим делам.</summary>
        public void Hurry() => until = Mathf.Min(until, Time.time + 0.2f);

        /// <summary>Место понадобилось работнику.</summary>
        private void Yield()
        {
            spot.Taken = null;
            spot = new BunkerSpot { At = spot.At, Yaw = spot.Yaw, Floor = spot.Floor, RoomKey = spot.RoomKey, DoingKey = "ui.bunker.do.rest", Around = spot.Around, Taken = this };
            until = 0f; // стоит — сразу уходит, идёт — дойдёт и уйдёт дальше
        }

        /// <summary>Раскопка кончилась: отряхнулся и пошёл по своим делам.</summary>
        public void Free()
        {
            if (Duty != null)
            {
                Duty.Gone = true;
                Duty.Taken = null;
                Duty = null;
                until = Time.time + Between(0.3f, 1.6f);
            }
        }

        private void Leave()
        {
            settled = true;
            away = Between(0f, 1.2f);
            lane = row;
            step = drop > 0f ? Step.FromPit : Step.ToLane;
        }

        private float Between(float a, float b) => a + (b - a) * (float)dice.NextDouble();

        private void Update()
        {
            if (lies && (step != Step.Busy || spot.Pose != BunkerPose.Sleep))
            {
                GetUp();
            }
            if (queued && step != Step.Waiting)
            {
                lift.Quit(this);
                queued = false;
            }
            switch (step)
            {
                case Step.Busy:
                    settled = Duty == null || Go(spot.At.x, spot.At.z); // забой отступает, копатель за ним
                    drop = drop > 0f && Duty != null ? Mathf.MoveTowards(drop, home.Grid.PitDrop, Climb * Time.deltaTime) : drop;
                    if (settled && !lies)
                    {
                        Face(spot.Yaw);
                    }
                    if (Duty == null && (Time.time >= until || spot.Gone && spot.Pose != BunkerPose.Dig))
                    {
                        Next();
                    }
                    break;
                case Step.ToLane:
                    if (round != 0f)
                    {
                        round = Go(round, transform.position.z) ? 0f : round;
                    }
                    else if (Go(transform.position.x, lane))
                    {
                        step = Step.AlongLane;
                    }
                    break;
                case Step.AlongLane:
                    if (spot.Floor == floor && Side == Mathf.Sign(spot.Way))
                    {
                        if (Go(spot.Way + spot.Ladder * away, lane)) // у лестницы ждут не в одной точке
                        {
                            step = spot.Ladder != 0 ? Step.ToLadder : Step.ToSpot;
                        }
                    }
                    else if (Queue()) // и на ту же сторону, и через шахту: только через кабину
                    {
                        step = Step.Waiting;
                        lift.Join(this, floor, Side);
                        queued = true;
                    }
                    break;
                case Step.ToSpot:
                    if (spot.Around != round)
                    {
                        round = Go(spot.Around, spot.At.z) ? spot.Around : round;
                    }
                    else if (Go(spot.At.x, spot.At.z))
                    {
                        Busy(spot.Gone ? 0.02f : 1f);
                    }
                    break;
                case Step.Waiting:
                    if (Queue())
                    {
                        Face(floor == 0 ? 0f : Side > 0f ? -90f : 90f);
                    }
                    if (lift.Turn(this, floor, Side) > 0)
                    {
                        lift.Call(Mathf.Max(1, floor));
                        break; // сначала те, кто стоит впереди
                    }
                    seat = lift.Board(this, Mathf.Max(1, floor));
                    if (seat >= 0 && floor == 0) // с поверхности: вошёл в гермодверь и уже в кабине
                    {
                        floor = 1;
                        transform.position = new Vector3((seat - 1.5f) * 0.6f, home.Level(1), 1.2f + seat % 2 * 0.45f);
                    }
                    if (seat >= 0)
                    {
                        step = Step.Boarding;
                    }
                    break;
                case Step.Boarding:
                    if (Go((seat - 1.5f) * 0.6f, 1.2f + seat % 2 * 0.45f))
                    {
                        step = Step.Riding;
                    }
                    break;
                case Step.Riding:
                    Face(180f + (seat - 1.5f) * 14f);
                    if (lift.Arrived(1) && spot.Floor == 0)
                    {
                        lift.Leave(this);
                        floor = 0;
                        transform.position = new Vector3(Mathf.Sign(spot.Way) * 0.5f, 0f, lane);
                        step = Step.AlongLane;
                    }
                    else if (spot.Floor > 0 && lift.Arrived(spot.Floor))
                    {
                        floor = spot.Floor;
                        lane = 1.62f; // мимо очереди, ближе к стене
                        step = Step.Exiting;
                    }
                    break;
                case Step.Exiting:
                    if (Go(Mathf.Sign(spot.Way) * (LiftEdge + 0.1f), lane))
                    {
                        lift.Leave(this);
                        step = Step.AlongLane;
                    }
                    break;
                case Step.ToLadder:
                    if (spot.Gone || spot.Ladder == 0)
                    {
                        step = Step.OffLadder;
                    }
                    else if (Ladder() && Go(spot.Ladder * LadderX, LadderZ))
                    {
                        step = Step.Down;
                    }
                    break;
                case Step.Down:
                    Face(0f);
                    drop = Mathf.MoveTowards(drop, home.Grid.PitDrop, Climb * Time.deltaTime);
                    if (spot.Gone || spot.Ladder == 0)
                    {
                        step = Step.Up;
                    }
                    else if (drop >= home.Grid.PitDrop)
                    {
                        home.OnLadder = null;
                        step = Step.ToSpot;
                    }
                    break;
                case Step.FromPit:
                    if (Ladder() && Go(home.Grid.LadderAt(floor) * LadderX, LadderZ))
                    {
                        step = Step.Up;
                    }
                    break;
                case Step.Up:
                    Face(0f);
                    drop = Mathf.MoveTowards(drop, 0f, Climb * Time.deltaTime);
                    if (drop <= 0f)
                    {
                        step = Step.OffLadder;
                    }
                    break;
                case Step.OffLadder:
                    home.OnLadder = home.OnLadder == this ? null : home.OnLadder;
                    if (Go(home.Grid.LadderAt(floor) * 2.1f, lane))
                    {
                        step = Step.AlongLane;
                    }
                    break;
            }
            float y = step == Step.Riding || step == Step.Boarding || step == Step.Exiting ? lift.Y : home.Level(floor) - drop;
            transform.position = new Vector3(transform.position.x, y, transform.position.z);
            bool aims = step == Step.Busy && settled && !spot.Gone && spot.Pose == BunkerPose.Aim && figure.Shoots;
            figure.Raised = aims ? y - ResidentFigure.PostStep : y;
            float foot = home.Level(floor) - (floor < home.Grid.Depth ? BunkerSize.Storey : home.Grid.PitDrop);
            figure.Climb(step == Step.Down || step == Step.Up, new Vector3(transform.position.x, foot + 0.27f, 0.16f));
            bool busy = step == Step.Busy && settled && !spot.Gone;
            WorkPose work = busy && spot.Pose >= BunkerPose.Dig && spot.Pose <= BunkerPose.Heal ? (WorkPose)(spot.Pose - BunkerPose.Dig + 1) : WorkPose.None;
            bool bed = busy && spot.Pose == BunkerPose.Sleep;
            if (bed)
            {
                lies = true;
                bedside = new Vector3(spot.At.x, y, spot.At.z);
                transform.SetPositionAndRotation(spot.At + spot.Lie + Vector3.up * (0.3f * figure.LyingSize), Quaternion.Euler(0f, spot.Turn, 0f) * Quaternion.Euler(0f, 0f, -90f)); // голова к подушке, 0.3 — как у кроватей фермы
            }
            else if (lies)
            {
                GetUp();
            }
            figure.Show(bed, aims, aims, work);
            figure.Seat(busy && spot.Pose == BunkerPose.Sit);
            Aims = aims;
            shade.gameObject.SetActive(!(busy && spot.Pose == BunkerPose.Sleep) && step != Step.Down && step != Step.Up);
            shade.position = new Vector3(transform.position.x, y + 0.06f, transform.position.z - 0.08f + Aside);
        }

        private void GetUp()
        {
            lies = false;
            transform.SetPositionAndRotation(bedside, Quaternion.Euler(0f, 180f, 0f));
        }

        private bool Ladder()
        {
            home.OnLadder = home.OnLadder == null ? this : home.OnLadder;
            return home.OnLadder == this;
        }

        /// <summary>Идёт к своему месту в очереди: два ряда, за ними остаётся проход. true — стоит на нём.</summary>
        private bool Queue()
        {
            int turn = lift.Turn(this, floor, Side);
            return floor == 0 ? Go(Side * (0.5f + turn * 0.6f), 0.7f) : Go(Side * (LiftEdge + 0.35f + turn * 0.45f), turn % 2 == 0 ? 1.1f : 0.55f);
        }

        private float Side => transform.position.x >= 0f ? 1f : -1f;

        private void Next()
        {
            if (Stays && own != null && spot == own && !own.Gone)
            {
                Busy();
                return;
            }
            if (own != null && own.Gone)
            {
                own = null; // комнату перестроили
            }
            if (bed != null && !bed.Gone)
            {
                if (spot != bed)
                {
                    spot.Taken = null;
                    bed.Taken = this;
                    spot = bed;
                    Leave();
                    return;
                }
                Busy();
                return;
            }
            if (hired && own != null && spot == own && dice.Next(3) > 0)
            {
                Busy(0.7f); // работает дольше, чем отдыхает
                return;
            }
            BunkerSpot next = own != null && spot != own && own.Taken == null ? own : home.Free(this, dice);
            if (next == null)
            {
                Busy(0.5f);
                return;
            }
            spot.Taken = null;
            next.Taken = this;
            spot = next;
            Leave();
        }

        private bool Go(float x, float z)
        {
            Vector3 at = transform.position, to = new Vector3(x, at.y, z), way = to - at;
            if (way.sqrMagnitude < 0.0009f)
            {
                return true;
            }
            float yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
            Face(yaw);
            float off = Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, yaw)); // сначала повернулся, потом пошёл
            transform.position = Vector3.MoveTowards(at, to, Pace * Mathf.Clamp01(1.3f - off / 90f) * Time.deltaTime);
            return false;
        }

        private void Face(float yaw) =>
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.Euler(0f, yaw, 0f), Turn * Time.deltaTime);
    }
}
