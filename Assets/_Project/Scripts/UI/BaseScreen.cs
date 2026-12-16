using System.Collections.Generic;
using System.Text;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Экран базы (прототип): итог рейда, склад, что возьмёшь в рейд, кнопка «В рейд».
    /// </summary>
    public class BaseScreen : MonoBehaviour
    {
        [SerializeField] private Text titleText;
        [SerializeField] private Text resultText;
        [SerializeField] private Text stashText;
        [SerializeField] private Text loadoutText;
        [SerializeField] private Button raidButton;
        [SerializeField] private Text raidButtonLabel;
        [SerializeField] private Button resetButton;
        [SerializeField] private Text resetButtonLabel;

        private readonly StringBuilder builder = new StringBuilder();

        private void Start()
        {
            if (raidButton != null)
            {
                raidButton.onClick.AddListener(OnRaidClicked);
            }
            if (resetButton != null)
            {
                resetButton.onClick.AddListener(OnResetClicked);
            }
            Refresh();
        }

        private void OnRaidClicked()
        {
            GameSession.Instance.StartRaid();
        }

        private void OnResetClicked()
        {
            GameSession.Instance.ResetSave();
            Refresh();
        }

        public void Refresh()
        {
            GameSession session = GameSession.Instance;

            SetText(titleText, Loc.Get("ui.base.title"));
            SetText(raidButtonLabel, Loc.Get("ui.base.to_raid"));
            SetText(resetButtonLabel, Loc.Get("ui.base.reset_save"));

            // Итог рейда
            RaidResult last = session.LastRaid;
            if (last == null)
            {
                SetText(resultText, Loc.Get("ui.base.first_visit"));
                if (resultText != null)
                {
                    resultText.color = Color.white;
                }
            }
            else
            {
                builder.Clear();
                builder.Append(Loc.Get(last.Survived ? "ui.base.raid_success" : "ui.base.raid_failed"));
                AppendItems(last.Items);
                SetText(resultText, builder.ToString());
                if (resultText != null)
                {
                    resultText.color = last.Survived ? new Color(0.6f, 1f, 0.6f) : new Color(1f, 0.55f, 0.5f);
                }
            }

            // Склад
            builder.Clear();
            builder.Append(Loc.Get("ui.base.stash"));
            if (session.Stash.Count == 0)
            {
                builder.Append('\n').Append(Loc.Get("ui.base.stash_empty"));
            }
            else
            {
                AppendItems(session.Stash);
            }
            SetText(stashText, builder.ToString());

            // Сборы
            builder.Clear();
            builder.Append(Loc.Get("ui.base.loadout"));
            AppendItems(session.PreviewLoadout());
            SetText(loadoutText, builder.ToString());
        }

        private void AppendItems(IEnumerable<ItemStack> items)
        {
            bool any = false;
            foreach (ItemStack stack in items)
            {
                if (stack == null || stack.IsEmpty)
                {
                    continue;
                }
                any = true;
                builder.Append('\n').Append(Loc.Get(stack.item.nameKey)).Append("  ×").Append(stack.count);
            }
            if (!any)
            {
                builder.Append('\n').Append(Loc.Get("ui.base.nothing"));
            }
        }

        private static void SetText(Text target, string value)
        {
            if (target != null)
            {
                target.text = value;
            }
        }
    }
}
