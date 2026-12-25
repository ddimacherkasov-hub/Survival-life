using System.Collections.Generic;
using System.Text;
using SurvivalLife.Camp;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Quests;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.UI
{
    /// <summary>Тексты квестов на день: строки ящиков в окне «Задания» и список на паузе в рейде (там нет QuestController).</summary>
    public static class DailyText
    {
        private const string Done = "#9ccc65";
        private const string Reward = "#ffd54f";
        private const string Hint = "#ffb74d";

        /// <summary>«Аптечка 1, Детали 3».</summary>
        public static string Items(List<ItemStack> stacks)
        {
            var parts = new List<string>();
            foreach (ItemStack stack in stacks)
            {
                if (stack != null && stack.item != null && stack.count > 0)
                {
                    parts.Add(Loc.Get(stack.item.nameKey) + " " + stack.count);
                }
            }
            return string.Join(", ", parts);
        }

        /// <summary>Строка ящика дня: сколько заданий сделано, что внутри, когда новые задания.</summary>
        public static string Box(DailyQuests daily)
        {
            int total = daily.Today.Count;
            var text = new StringBuilder();
            text.Append("<b><size=30>").Append(Loc.Get("ui.daily.box")).Append("</size></b>  ").Append(daily.DoneToday).Append('/').Append(total);
            if (daily.BoxClaimed)
            {
                text.Append("  <color=").Append(Done).Append('>').Append(Loc.Get("ui.daily.claimed")).Append("</color>");
            }
            else
            {
                text.Append('\n').Append(Loc.Get("ui.daily.box_desc"));
                text.Append("\n<color=").Append(Reward).Append('>')
                    .Append(Loc.Format("ui.quests.reward", Items(daily.BoxRewards()))).Append("</color>");
            }
            text.Append("\n<color=").Append(Hint).Append('>')
                .Append(Loc.Format("ui.daily.next", UiFormat.Duration(daily.SecondsToMidnight))).Append("</color>");
            return text.ToString();
        }

        /// <summary>Строка большого ящика: полных дней 3 из 5.</summary>
        public static string BigBox(DailyQuests daily)
        {
            string rewards = Items(daily.BigBoxRewards());
            if (!daily.BigBoxReady)
            {
                rewards += ", " + Loc.Format("ui.daily.rare", daily.Settings.bigBoxRares);
            }
            return "<b><size=30>" + Loc.Get("ui.daily.big") + $"</size></b>  {daily.BigBoxProgress}/{daily.Settings.bigBoxDays}\n" +
                   Loc.Format("ui.daily.big_desc", daily.Settings.bigBoxDays) +
                   $"\n<color={Reward}>" + Loc.Format("ui.quests.reward", rewards) + "</color>";
        }

        /// <summary>Список на паузе в рейде: «✓ Убить битой: 20/20». Пусто — квесты на день ещё не открыты.</summary>
        public static string RaidList(GameSession session)
        {
            DailyQuestSettings settings = DailyQuestSettings.Load();
            DailyState daily = session.Camp.daily;
            var text = new StringBuilder();
            if (settings == null || daily == null)
            {
                return string.Empty;
            }
            foreach (string id in daily.quests)
            {
                QuestData quest = settings.GetById(id);
                QuestState state = session.Camp.quests.Find(s => s.id == id);
                if (quest == null || state == null)
                {
                    continue;
                }
                for (int i = 0; i < quest.goals.Count; i++)
                {
                    QuestGoal goal = quest.goals[i];
                    int target = DailyQuestSettings.Target(goal, state.easy);
                    int current = Mathf.Clamp(session.GetStat(goal.stat) - (i < state.baseline.Count ? state.baseline[i] : 0), 0, target);
                    bool done = state.status != QuestState.Active || current >= target;
                    text.Append(text.Length > 0 ? "\n\n" : string.Empty);
                    text.Append(done ? $"<color={Done}>✓ " : "• ").Append(Loc.Format(goal.textKey, done ? target : current, target));
                    text.Append(done ? "</color>" : string.Empty);
                    if (!done && goal.stat == GameSession.StatCleanRaids)
                    {
                        text.Append("\n<color=").Append(Hint).Append('>').Append(session.HurtThisRaid
                            ? Loc.Get("ui.daily.hurt")
                            : Loc.Format("ui.daily.not_hurt", Mathf.Min(session.KillsThisRaid, settings.cleanRaidKills), settings.cleanRaidKills))
                            .Append("</color>");
                    }
                }
            }
            return text.ToString();
        }
    }
}
