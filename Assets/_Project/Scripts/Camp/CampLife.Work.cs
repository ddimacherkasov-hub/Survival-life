using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Работа на виду: у огорода копают, у мастерской чинят, у лазарета готовят бинты и лекарства. Где стоять и что делать —
    /// <see cref="SurvivorLooks.workPlaces"/>. Назначенный игроком работник идёт на своё место; свободный фермер, механик
    /// и медсестра иногда сами занимаются своим делом, если их постройка есть и там свободно. Только вид: назначения,
    /// добыча и сохранения не меняются.
    /// </summary>
    public partial class CampLife
    {
        [Header("Работа на виду")]
        [Tooltip("Сколько секунд свободный житель занят своим делом, прежде чем пройтись (от–до)")]
        [SerializeField] private Vector2 ownWorkSeconds = new Vector2(45f, 80f);
        [Tooltip("Сколько секунд он потом гуляет по двору (от–до)")]
        [SerializeField] private Vector2 ownRestSeconds = new Vector2(15f, 30f);

        private const float TurnSpeed = 540f;
        private const float FigureHeight = 1f; // середина фигуры над землёй
        private const float WayReach = 1.2f; // насколько далеко от начала пути может быть сетка ходьбы

        /// <summary>Место и дорога к нему: внутрь участка сетка ходьбы не заходит, последние шаги житель делает сам.</summary>
        private class WorkRoute
        {
            public string LotId;
            public int Spot;
            public Vector3[] Way;
            public float Yaw;
            public WorkPose Pose;
        }

        /// <summary>Свободное место у постройки; null — мест нет или к нему не подойти (тогда житель стоит у края участка).</summary>
        private WorkRoute RouteTo(BuildingLot lot, Figure figure, bool assigned, WorkRoute last)
        {
            SurvivorLooks.WorkPlace place = looks != null && figure.Look != null ? looks.PlaceFor(lot.Building.id) : null;
            if (place == null || lot.IsConstructing || !figure.Look.Can(place.pose))
            {
                return null;
            }
            if (last != null && last.LotId == lot.Id && last.Pose == place.pose && last.Spot < place.spots.Count &&
                StillThere(lot, last) &&
                !SpotTaken(lot.Id, last.Spot, figure, assigned))
            {
                return last;
            }
            for (int i = 0; i < place.spots.Count; i++)
            {
                SurvivorLooks.WorkSpot spot = place.spots[i];
                if (spot.way == null || spot.way.Length == 0 || SpotTaken(lot.Id, i, figure, assigned) ||
                    !NavMesh.SamplePosition(lot.Center + spot.way[0], out NavMeshHit _, WayReach, NavMesh.AllAreas))
                {
                    continue;
                }
                var way = new Vector3[spot.way.Length];
                for (int k = 0; k < way.Length; k++)
                {
                    way[k] = lot.Center + spot.way[k];
                }
                return new WorkRoute { LotId = lot.Id, Spot = i, Way = way, Yaw = spot.yaw, Pose = place.pose };
            }
            return null;
        }

        /// <summary>Постройка стоит там же, где стояла, когда прокладывали дорогу (её могли переставить).</summary>
        private bool StillThere(BuildingLot lot, WorkRoute route)
        {
            SurvivorLooks.WorkPlace place = looks != null && !lot.IsEmpty ? looks.PlaceFor(lot.Building.id) : null;
            return place != null && route.Spot < place.spots.Count &&
                   (route.Way[0] - lot.Center - place.spots[route.Spot].way[0]).sqrMagnitude < 0.01f;
        }

        /// <summary>Место занято. Назначенный игроком важнее: свободный ему уступает.</summary>
        private bool SpotTaken(string lotId, int spot, Figure figure, bool assigned)
        {
            foreach (Figure other in figures)
            {
                if (other != figure && other.Route != null && other.Route.LotId == lotId && other.Route.Spot == spot &&
                    (!assigned || other.Survivor.WorkLotId == lotId))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Свободный житель: своя постройка есть, там не занято и сейчас не время пройтись.</summary>
        private WorkRoute OwnWork(Figure figure, WorkRoute last)
        {
            if (figure.Survivor.HasJob || figure.Survivor.IsGrandpa || IsNight || BattleMode || looks == null || camp == null)
            {
                return null;
            }
            string trade = looks.TradeOf(figure.Survivor);
            if (string.IsNullOrEmpty(trade))
            {
                return null;
            }
            if (Time.unscaledTime >= figure.NextShift)
            {
                figure.Resting = figure.NextShift > 0f && !figure.Resting;
                Vector2 seconds = figure.Resting ? ownRestSeconds : ownWorkSeconds;
                figure.NextShift = Time.unscaledTime + Random.Range(seconds.x, seconds.y);
            }
            if (figure.Resting)
            {
                return null;
            }
            foreach (BuildingLot lot in camp.Lots)
            {
                if (!lot.IsEmpty && lot.Building.id == trade)
                {
                    WorkRoute route = RouteTo(lot, figure, false, last);
                    if (route != null)
                    {
                        return route;
                    }
                }
            }
            return null;
        }

        /// <summary>Житель сошёл с сетки к рабочему месту (или стоит на нём): он останется или пора выходить?</summary>
        private void ThinkInside(Figure figure, WorkRoute route)
        {
            bool leave = route != figure.Inside;
            if (leave == figure.Leaving)
            {
                return;
            }
            figure.Leaving = leave;
            figure.Step = Mathf.Max(0, figure.Step + (leave ? -1 : 1));
            if (leave)
            {
                figure.Activity = Activity.Walking;
            }
        }

        private void Enter(Figure figure, WorkRoute route, bool atOnce)
        {
            if (figure.Agent != null)
            {
                figure.Agent.enabled = false;
            }
            figure.Inside = route;
            figure.Leaving = false;
            figure.Step = 0;
            figure.TargetLotId = route.LotId;
            figure.Target = route.Way[0];
            figure.Activity = Activity.Walking;
            Transform t = figure.Go.transform;
            if (t.position.y < FigureHeight * 0.5f)
            {
                // Только что вышел из дверей прямо к рабочему месту: сетка ещё не подняла его на рост, стоял бы по пояс в земле
                t.position = new Vector3(t.position.x, FigureHeight, t.position.z);
            }
            if (atOnce)
            {
                Vector3 place = route.Way[route.Way.Length - 1];
                t.SetPositionAndRotation(new Vector3(place.x, FigureHeight, place.z), Quaternion.Euler(0f, route.Yaw, 0f));
                figure.Step = route.Way.Length;
                figure.Activity = Activity.Working;
            }
        }

        /// <summary>Шаги между краем участка и рабочим местом (через калитку).</summary>
        private void WalkInside(Figure figure)
        {
            WorkRoute route = figure.Inside;
            Transform t = figure.Go.transform;
            Quaternion turn = Quaternion.Euler(0f, route.Yaw, 0f);
            if (figure.Step < 0)
            {
                // Вышел — дальше снова по сетке
                Quaternion rotation = t.rotation;
                StandUp(figure, route.Way[0]);
                t.rotation = rotation;
                return;
            }
            if (figure.Step < route.Way.Length)
            {
                Vector3 target = new Vector3(route.Way[figure.Step].x, t.position.y, route.Way[figure.Step].z);
                Vector3 delta = target - t.position;
                if (delta.sqrMagnitude > 0.0025f)
                {
                    turn = Quaternion.LookRotation(delta);
                }
                t.position = Vector3.MoveTowards(t.position, target, walkSpeed * Time.deltaTime);
                if ((target - t.position).sqrMagnitude < 0.0001f)
                {
                    figure.Step += figure.Leaving ? -1 : 1;
                }
            }
            else
            {
                figure.Activity = Activity.Working;
            }
            t.rotation = Quaternion.RotateTowards(t.rotation, turn, TurnSpeed * Time.deltaTime);
        }

        private static WorkPose PoseOf(Figure figure) =>
            figure.Inside != null && figure.Activity == Activity.Working ? figure.Inside.Pose : WorkPose.None;
    }
}
