using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Localization;
using SurvivalLife.Raid;
using SurvivalLife.UI;
using SurvivalLife.Visual;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// R-7: потерял треть здоровья — ползёт к ближайшей целой колбе и пьёт (<see cref="SerumFlask"/>), заживая понемногу. Разбей её
    /// раньше или пока пьёт — лечения нет, а разлитое его жжёт. В третьей части к колбам уже не ползёт.
    /// </summary>
    public partial class BossEight
    {
        [Header("Сыворотка R-7")]
        [Tooltip("Потерял столько здоровья с прошлого раза — хочет пить")]
        [Range(0.05f, 1f)] [SerializeField] private float thirstEvery = 0.33f;
        [Tooltip("Лечит вся колба, доля здоровья")]
        [SerializeField] private float drinkHeal = 0.08f;
        [SerializeField] private float drinkSeconds = 2.8f;
        [SerializeField] private float drinkReach = 3.1f;
        [Tooltip("К колбе ползёт быстрее обычного")]
        [SerializeField] private float thirstSpeed = 1.5f;
        [Tooltip("Не дополз за столько секунд — бросает")]
        [SerializeField] private float thirstSeconds = 14f;

        private EightHall hall;
        private SerumFlask flask;
        private float thirstAt = 1f, giveUp;

        /// <summary>К какой колбе ползёт или из какой пьёт.</summary>
        public SerumFlask Flask => flask;

        private void SetupSerum() => hall = FindAnyObjectByType<EightHall>();

        private bool Thirsty => hall != null && !IsFrenzied && health.Current <= health.Max * (thirstAt - thirstEvery);

        /// <summary>Хочет пить — ползёт к колбе и ни на что не отвлекается. false — пить не хочет или нечего.</summary>
        private bool GoDrink(float turn)
        {
            if (flask == null)
            {
                if (!Thirsty)
                {
                    return false;
                }
                thirstAt = health.Current / health.Max;
                flask = NearestFlask();
                if (flask == null)
                {
                    return false;
                }
                giveUp = Time.time + thirstSeconds;
                RaidNotice.Show(Loc.Get("ui.raid.eight_thirst"), 5f);
            }
            if (!flask.IsFull || IsFrenzied || Time.time >= giveUp)
            {
                LoseFlask(); // разбили раньше
                return current != EightAction.None;
            }
            Vector3 at = flask.transform.position;
            float distance = FlatDistance(at), off = Vector3.Angle(Flat(transform.forward), Flat(at - transform.position));
            if (distance <= drinkReach && off < 20f)
            {
                StopMoving();
                Begin(EightAction.Drinking, drinkSeconds + 1f, CrawlBody.Move.Drink);
                return true;
            }
            // Поворачивает туда, куда ведёт путь: колонны обходит
            Vector3 ahead = distance > drinkReach && agent.isOnNavMesh && agent.hasPath ? agent.steeringTarget : at;
            FaceTowards(ahead, turn);
            agent.speed *= thirstSpeed;
            Crawl(at, distance, Vector3.Angle(Flat(transform.forward), Flat(ahead - transform.position)), drinkReach * 0.95f);
            return true;
        }

        private float nextGulp;

        private void TickDrink()
        {
            StopMoving();
            if (flask == null || !flask.IsFull)
            {
                bool spilled = flask != null && flask.Burning;
                LoseFlask();
                if (!spilled)
                {
                    Begin(EightAction.Flinch, 0.3f);
                }
                return;
            }
            FaceTowards(flask.transform.position, turnSpeed);
            body?.Hold(flask.transform.position + Vector3.up * 1.5f);
            if (Time.time >= actionEnd)
            {
                LoseFlask();
                return;
            }
            if (body != null && body.Share * (drinkSeconds + 1f) < 0.8f)
            {
                return; // ещё тянется
            }
            if (Time.time >= nextGulp)
            {
                nextGulp = Time.time + drinkSeconds;
                Say("drink", EightHead.Front);
            }
            health.Heal(health.Max * drinkHeal * flask.Drink(Time.deltaTime / drinkSeconds));
        }

        private void LoseFlask()
        {
            Shut("drink");
            nextGulp = 0f;
            body?.Hold(null);
            bool spilled = flask != null && flask.Burning && FlatDistance(flask.transform.position) < 6f;
            flask = null;
            if (spilled)
            {
                Begin(EightAction.Flinch, 1.1f, CrawlBody.Move.Roar); // обожгло: корчится в луже
            }
            else if (current == EightAction.Drinking)
            {
                Begin(EightAction.Flinch, 0.3f, CrawlBody.Move.Crawl);
            }
        }

        private SerumFlask NearestFlask()
        {
            SerumFlask best = null;
            float least = float.MaxValue;
            foreach (SerumFlask one in hall.Flasks)
            {
                if (one == null || !one.IsFull)
                {
                    continue;
                }
                float away = FlatDistance(one.transform.position);
                if (away < least)
                {
                    least = away;
                    best = one;
                }
            }
            return best;
        }

        /// <summary>Влетел в колбу на рывке: лопнула прямо на него.</summary>
        private void SmashFlasks(float reach)
        {
            if (hall == null)
            {
                return;
            }
            foreach (SerumFlask one in hall.Flasks)
            {
                if (one != null && one.IsFull && FlatDistance(one.transform.position) <= reach)
                {
                    one.Smash();
                }
            }
        }
    }
}
