using SurvivalLife.Audio;
using SurvivalLife.Localization;
using SurvivalLife.UI;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// По карте бродит редкий сильный зомби: издалека слышен его рёв, на карте — значок. Кто справится, получит хорошую добычу.
    /// Другой такой враг — ещё один ассет этого же события со своим префабом.
    /// </summary>
    [CreateAssetMenu(fileName = "RV_Roaming", menuName = "Survival Life/Raid Events/Roaming Enemy")]
    public class RoamingEnemyEvent : RaidEventData
    {
        public RoamingElite prefab;
        [Tooltip("Как далеко от героя появляется (м, от и до). Нет места — ищем ближе")]
        public Vector2 distance = new Vector2(40f, 75f);
        [Tooltip("На столько больше здоровья с каждой следующей локацией")]
        [Min(0f)] public float healthPerLocation = 0.15f;
        public string startKey = "ui.event.roadman";
        public string hintKey = "ui.event.roadman_hint";
        public string deadKey = "ui.event.roadman_dead";
        [Tooltip("Рёв издалека: событие началось")]
        public string startCue = "roadman_far";

        public override bool Begin(RaidEvents raid)
        {
            if (prefab == null ||
                (!raid.TryFindPlace(raid.Hero.position, distance.x, distance.y, 1.2f, true, out Vector3 place) &&
                 !raid.TryFindPlace(raid.Hero.position, distance.x * 0.7f, distance.x, 1.2f, true, out place)))
            {
                return false;
            }
            RoamingElite elite = Instantiate(prefab, place, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            elite.Setup(raid, this);
            SoundPlayer.Play(startCue);
            RaidNotice.Show(Loc.Get(startKey) + "\n<size=26>" + Loc.Get(hintKey) + "</size>", 6f);
            raid.Mark(elite.transform, this);
            return true;
        }
    }
}
