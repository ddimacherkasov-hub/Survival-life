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
        private enum Step { Busy, ToLane, AlongLane, ToSpot, Waiting, Boarding, Riding, Exiting }

        private const float Pace = 1.55f, Turn = 420f, LiftEdge = 2.55f;

        private BunkerProbe home;
        private BunkerLift lift;
        private ResidentFigure figure;
        private Transform shade;
        private BunkerSpot spot, own;
        private Step step;
        private int floor, seat = -1;
        private float lane, until, away, tall;
        private System.Random dice;

        public string Title { get; private set; }
        public int Goal => spot.Floor;
        public bool Seated => step == Step.Riding;
        public bool Leaving => step == Step.Exiting;
        /// <summary>Чем занят: ключ текста.</summary>
        public string Doing => step == Step.Busy ? spot.DoingKey : step == Step.Waiting ? "ui.bunker.waits" : step == Step.Riding || step == Step.Boarding ? "ui.bunker.rides" : "ui.bunker.walks";
        public string RoomKey => step == Step.Busy || step == Step.ToSpot ? spot.RoomKey : null;
        public Vector3 Head => figure.transform.position + Vector3.up * (spot.Pose == BunkerPose.Sleep && step == Step.Busy ? 1.25f : tall + 0.14f);
        public Vector3 Middle => figure.transform.position + Vector3.up * 0.95f;

        public void Setup(BunkerProbe probe, BunkerLift cab, ResidentFigure body, Transform blob, string title, float height, BunkerSpot first, bool ownPlace, int number)
        {
            home = probe;
            lift = cab;
            figure = body;
            shade = blob;
            Title = title;
            tall = height;
            dice = new System.Random(number * 77 + 5);
            lane = 0.75f + number % 4 * 0.28f;
            own = ownPlace ? first : null;
            first.Taken = this;
            spot = first;
            floor = first.Floor;
            transform.position = first.At;
            transform.rotation = Quaternion.Euler(0f, first.Yaw, 0f);
            Busy(0.3f);
        }

        private void Busy(float share = 1f)
        {
            step = Step.Busy;
            until = Time.time + (spot == own ? Between(22f, 40f) : Between(9f, 18f)) * share;
        }

        private float Between(float a, float b) => a + (b - a) * (float)dice.NextDouble();

        private void Update()
        {
            switch (step)
            {
                case Step.Busy:
                    Face(spot.Yaw);
                    if (Time.time >= until || spot.Gone)
                    {
                        Next();
                    }
                    break;
                case Step.ToLane:
                    if (Go(transform.position.x, lane))
                    {
                        step = Step.AlongLane;
                    }
                    break;
                case Step.AlongLane:
                    if (spot.Floor == floor && Side == Mathf.Sign(spot.At.x))
                    {
                        if (Go(spot.At.x, lane))
                        {
                            step = Step.ToSpot;
                        }
                    }
                    else if (Go(Side * (LiftEdge + 0.35f + away), lane)) // и на ту же сторону, и через шахту: только через кабину
                    {
                        step = Step.Waiting;
                    }
                    break;
                case Step.ToSpot:
                    if (Go(spot.At.x, spot.At.z))
                    {
                        Busy();
                    }
                    break;
                case Step.Waiting:
                    Face(Side > 0f ? -90f : 90f);
                    seat = lift.Board(this, floor);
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
                    if (lift.Arrived(spot.Floor))
                    {
                        floor = spot.Floor;
                        step = Step.Exiting;
                    }
                    break;
                case Step.Exiting:
                    if (Go(Mathf.Sign(spot.At.x) * (LiftEdge + 0.1f), lane))
                    {
                        lift.Leave(this);
                        step = Step.AlongLane;
                    }
                    break;
            }
            float y = step == Step.Riding || step == Step.Boarding || step == Step.Exiting ? lift.Y : home.Level(floor);
            transform.position = new Vector3(transform.position.x, y, transform.position.z);
            figure.Raised = y;
            bool busy = step == Step.Busy;
            WorkPose work = busy && spot.Pose >= BunkerPose.Dig ? (WorkPose)(spot.Pose - BunkerPose.Dig + 1) : WorkPose.None;
            figure.Show(busy && spot.Pose == BunkerPose.Sleep, false, false, work);
            shade.gameObject.SetActive(!(busy && spot.Pose == BunkerPose.Sleep));
            shade.position = new Vector3(transform.position.x, y + 0.06f, transform.position.z - 0.08f);
        }

        private float Side => transform.position.x >= 0f ? 1f : -1f;

        private void Next()
        {
            if (own != null && own.Gone)
            {
                own = null; // комнату перестроили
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
            away = Between(0f, 1.2f);
            step = Step.ToLane;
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
