using System;
using UnityEngine;

namespace SurvivalLife.Items
{
    /// <summary>
    /// Обыск контейнеров героем: стоишь рядом с необысканным ящиком — идёт прогресс;
    /// отошёл — прогресс сбрасывается. Вешается на героя вместе с Inventory.
    /// </summary>
    [RequireComponent(typeof(Inventory))]
    public class LootSearcher : MonoBehaviour
    {
        [SerializeField] private float searchRadius = 1.9f;

        private Inventory inventory;
        private LootContainer current;
        private float elapsed;

        public LootContainer Current => current;

        /// <summary>0..1 для текущего ящика.</summary>
        public float Progress => current != null && current.SearchTime > 0f ? elapsed / current.SearchTime : 0f;

        public event Action<LootContainer> ContainerOpened;

        private SurvivalLife.Player.PlayerSkills skills;

        private void Awake()
        {
            skills = GetComponent<SurvivalLife.Player.PlayerSkills>();
            inventory = GetComponent<Inventory>();
        }

        private void Update()
        {
            LootContainer nearest = FindNearest();
            if (nearest != current)
            {
                current = nearest;
                elapsed = 0f;
            }

            if (current == null)
            {
                return;
            }

            elapsed += Time.deltaTime * (skills != null ? skills.SearchSpeedMultiplier : 1f);
            if (elapsed >= current.SearchTime)
            {
                LootContainer opened = current;
                opened.Open(inventory);
                current = null;
                elapsed = 0f;
                ContainerOpened?.Invoke(opened);
            }
        }

        private LootContainer FindNearest()
        {
            Collider[] hits = Physics.OverlapSphere(transform.position, searchRadius, ~0, QueryTriggerInteraction.Collide);
            LootContainer best = null;
            float bestDistance = float.MaxValue;

            foreach (Collider hit in hits)
            {
                LootContainer container = hit.GetComponentInParent<LootContainer>();
                if (container == null || container.IsSearched)
                {
                    continue;
                }

                float distance = (container.transform.position - transform.position).sqrMagnitude;
                if (distance < bestDistance)
                {
                    best = container;
                    bestDistance = distance;
                }
            }

            return best;
        }
    }
}
