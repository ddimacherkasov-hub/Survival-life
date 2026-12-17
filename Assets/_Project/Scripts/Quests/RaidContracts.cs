using System;
using System.Collections.Generic;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Quests
{
    /// <summary>
    /// Заказы на рейд (этап 8.5, на объекте Camp): раз в несколько часов реального времени (и пока игра закрыта)
    /// выдаёт случайный доступный шаблон заказа — перебить зомби (всех, по типу, на локации), снова одолеть босса,
    /// принести находку. Цели считаются по счётчикам рейда (Raid/RaidStats → GameSession.AddStat) с момента выдачи,
    /// засчитываются по возвращении на базу. Не успел за срок — заказ пропадает.
    /// </summary>
    [DefaultExecutionOrder(31)] // после QuestController
    public class RaidContracts : MonoBehaviour
    {
        [SerializeField] private QuestController quests;
        [SerializeField] private RaidContractSettings settings;

        private float nextCheck;

        public RaidContractSettings Settings => settings;
        private GameSession Session => GameSession.Instance;

        private void Awake()
        {
            if (quests == null)
            {
                quests = GetComponent<QuestController>();
            }
        }

        private void Start()
        {
            Process();
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + 1f;
                Process();
            }
        }

        /// <summary>Через сколько секунд следующий заказ (0 — расписание не начато).</summary>
        public float SecondsToNext => Session.Camp.nextRaidContractUtcTicks > 0
            ? Mathf.Max(0f, (float)((Session.Camp.nextRaidContractUtcTicks - DateTime.UtcNow.Ticks) / (double)TimeSpan.TicksPerSecond))
            : 0f;

        public void Process()
        {
            if (settings == null || quests == null || Session == null || Available().Count == 0 && Session.Camp.nextRaidContractUtcTicks == 0)
            {
                return; // ещё нечего выдавать (заказы не открылись по цепочке)
            }
            long now = DateTime.UtcNow.Ticks;
            if (Session.Camp.nextRaidContractUtcTicks == 0)
            {
                Session.Camp.nextRaidContractUtcTicks = now + Hours(settings.firstHours);
                Session.Save();
                return;
            }
            if (now < Session.Camp.nextRaidContractUtcTicks)
            {
                return;
            }
            TryStart();
            Session.Camp.nextRaidContractUtcTicks = now + Hours(UnityEngine.Random.Range(settings.minIntervalHours, settings.maxIntervalHours));
            Session.Save();
        }

        /// <summary>Доступные сейчас шаблоны заказов.</summary>
        public List<QuestData> Available()
        {
            var list = new List<QuestData>();
            if (quests != null && quests.Database != null)
            {
                foreach (QuestData quest in quests.Database.Quests)
                {
                    if (quests.IsContractAvailable(quest))
                    {
                        list.Add(quest);
                    }
                }
            }
            return list;
        }

        /// <summary>Выдать случайный доступный заказ (или этот id — отладка и тесты). false — нечего или уже максимум.</summary>
        public bool TryStart(string templateId = null)
        {
            if (templateId == null && quests.ActiveContracts >= settings.maxActive)
            {
                return false;
            }
            List<QuestData> available = Available();
            if (templateId != null)
            {
                available.RemoveAll(q => q.id != templateId);
            }
            if (available.Count == 0)
            {
                return false;
            }
            return quests.StartContract(available[UnityEngine.Random.Range(0, available.Count)]);
        }

        private static long Hours(float hours) => (long)(hours * TimeSpan.TicksPerHour);

        /// <summary>Отладка и тесты: сдвинуть расписание и сроки на часы вперёд.</summary>
        public void DebugSkipHours(float hours)
        {
            if (Session.Camp.nextRaidContractUtcTicks > 0)
            {
                Session.Camp.nextRaidContractUtcTicks -= Hours(hours);
            }
            quests.DebugSkipRequestHours(hours);
            Process();
        }

#if UNITY_EDITOR
        public void SetupInEditor(QuestController questController, RaidContractSettings contractSettings)
        {
            quests = questController;
            settings = contractSettings;
        }
#endif
    }
}
