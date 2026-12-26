using SurvivalLife.Core;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// С самолёта сбрасывают ящик с припасами: он спускается на парашюте недалеко от героя, дымит и собирает к себе зомби.
    /// Внутри хорошая добыча, но открывать дольше обычного.
    /// </summary>
    [CreateAssetMenu(fileName = "RV_SupplyDrop", menuName = "Survival Life/Raid Events/Supply Drop")]
    public class SupplyDropEvent : RaidEventData
    {
        public SupplyDrop prefab;
        [Tooltip("Как далеко от героя падает (м, от и до). Нет места — ищем ближе")]
        public Vector2 distance = new Vector2(22f, 40f);
        [Tooltip("Свободное место вокруг ящика, м")]
        [Min(1f)] public float room = 2f;
        [Tooltip("Сколько зомби идёт на шум на первой локации")]
        [Min(0)] public int crowd = 4;
        [Tooltip("…и на сколько больше с каждой следующей")]
        [Min(0f)] public float crowdPerLocation = 0.7f;

        public override bool Begin(RaidEvents raid)
        {
            if (prefab == null ||
                (!raid.TryFindPlace(raid.Hero.position, distance.x, distance.y, room, true, out Vector3 place) &&
                 !raid.TryFindPlace(raid.Hero.position, distance.x * 0.5f, distance.x, room, true, out place)))
            {
                return false;
            }
            Instantiate(prefab).Launch(raid, this, place);
            return true;
        }

        public int CrowdSize(int locationOrder) =>
            Mathf.RoundToInt((crowd + crowdPerLocation * locationOrder) * RaidDanger.Zombies * RaidConditions.Zombies);
    }
}
