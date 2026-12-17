using SurvivalLife.Items;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Склад рейдеров в карьере: в ящик кладётся всё, что банда унесла с базы (GameSession.RaiderStolen).
    /// Открыл ящик — украденное у тебя в рюкзаке (что не влезло — рядом на земле), у рейдеров его больше нет.
    /// Не вынес из рейда (погиб) — пропало, как и любой лут.
    /// </summary>
    [RequireComponent(typeof(LootContainer))]
    public class StolenStash : MonoBehaviour
    {
        private LootContainer container;
        private bool hasStolen;

        private void Awake() => container = GetComponent<LootContainer>();
        private void OnEnable() => container.Opened += OnOpened;
        private void OnDisable() => container.Opened -= OnOpened;

        private void Start()
        {
            GameSession session = GameSession.Instance;
            if (session.Items == null || session.RaiderStolen == null)
            {
                return;
            }
            int kinds = 0;
            foreach (var stolen in session.RaiderStolen)
            {
                ItemData item = session.Items.GetById(stolen.id);
                if (item != null && stolen.count > 0)
                {
                    container.AddExtra(item, stolen.count);
                    kinds++;
                }
            }
            hasStolen = kinds > 0;
            if (hasStolen)
            {
                Debug.Log("[StolenStash] На складе рейдеров украденное с базы: " + kinds + " вид(ов)");
            }
        }

        private void OnOpened(LootContainer opened)
        {
            if (hasStolen)
            {
                GameSession.Instance.ClearRaiderStolen();
                hasStolen = false;
            }
        }
    }
}
