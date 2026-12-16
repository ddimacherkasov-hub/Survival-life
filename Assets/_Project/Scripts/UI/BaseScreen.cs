using System.Collections.Generic;
using System.Text;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Экран базы (прототип): итог рейда (всплывающее окно), окно склада, сборы в рейд, кнопка «В рейд»,
    /// плашка «Рюкзак не разгружен». Уйти в рейд с неразгруженным рюкзаком — только со второго нажатия.
    /// Ресурсы сверху — <see cref="ResourceBar"/>, постройки — <see cref="BuildMenu"/> и <see cref="LotInfoPanel"/>.
    /// </summary>
    public class BaseScreen : MonoBehaviour
    {
        [SerializeField] private Text titleText;

        [Header("Итог рейда / приветствие")]
        [SerializeField] private GameObject resultRoot;
        [SerializeField] private Text resultText;
        [SerializeField] private Button resultOkButton;
        [SerializeField] private Text resultOkLabel;

        [Header("Окно склада")]
        [SerializeField] private Button stashButton;
        [SerializeField] private Text stashButtonLabel;
        [SerializeField] private GameObject stashRoot;
        [SerializeField] private Text stashText;
        [SerializeField] private Button stashCloseButton;
        [SerializeField] private Text stashCloseLabel;

        [Header("Рейд")]
        [SerializeField] private Text loadoutText;
        [SerializeField] private Button raidButton;
        [SerializeField] private Text raidButtonLabel;
        [Tooltip("Сколько секунд кнопка «В рейд» ждёт подтверждения, если рюкзак не разгружен")]
        [SerializeField] private float raidConfirmSeconds = 4f;

        [Header("Рюкзак героя")]
        [Tooltip("Плашка «Рюкзак: N шт. — отнеси на склад» (видна, пока рюкзак не разгружен)")]
        [SerializeField] private GameObject backpackRoot;
        [SerializeField] private Text backpackText;

        [Header("Отладка")]
        [SerializeField] private Button resetButton;
        [SerializeField] private Text resetButtonLabel;
        [Tooltip("Только в отладочных сборках и редакторе")]
        [SerializeField] private Button debugResourcesButton;
        [SerializeField] private Text debugResourcesLabel;
        [SerializeField] private int debugResourcesAmount = 20;

        private readonly StringBuilder builder = new StringBuilder();
        private GameSession session;
        private float raidConfirmUntil;
        private int raidFontSize;

        private void OnEnable()
        {
            session = GameSession.Instance;
            session.StashChanged += Refresh;
            session.CarriedChanged += Refresh;
        }

        private void OnDisable()
        {
            if (session != null)
            {
                session.StashChanged -= Refresh;
                session.CarriedChanged -= Refresh;
            }
        }

        private void Update()
        {
            if (raidConfirmUntil > 0f && Time.unscaledTime > raidConfirmUntil)
            {
                ResetRaidButton();
            }
        }

        private void Start()
        {
            AddListener(raidButton, OnRaidClicked);
            AddListener(resetButton, OnResetClicked);
            AddListener(resultOkButton, () => SetActive(resultRoot, false));
            AddListener(stashButton, () => SetActive(stashRoot, stashRoot != null && !stashRoot.activeSelf));
            AddListener(stashCloseButton, () => SetActive(stashRoot, false));
            if (debugResourcesButton != null)
            {
                debugResourcesButton.gameObject.SetActive(Debug.isDebugBuild);
                debugResourcesButton.onClick.AddListener(OnDebugResourcesClicked);
            }

            SetText(titleText, Loc.Get("ui.base.title"));
            if (raidButtonLabel != null)
            {
                raidFontSize = raidButtonLabel.fontSize;
            }
            ResetRaidButton();
            SetText(resetButtonLabel, Loc.Get("ui.base.reset_save"));
            SetText(debugResourcesLabel, Loc.Format("ui.base.debug_resources", debugResourcesAmount));
            SetText(resultOkLabel, Loc.Get("ui.common.ok"));
            SetText(stashButtonLabel, Loc.Get("ui.base.stash"));
            SetText(stashCloseLabel, Loc.Get("ui.common.close"));

            SetActive(stashRoot, false);
            ShowResult();
            Refresh();
        }

        private void OnRaidClicked()
        {
            // Неразгруженное уйдёт в рейд с героем и пропадёт, если он погибнет — переспрашиваем
            if (GameSession.Instance.CarriedTotal > 0 && raidConfirmUntil <= 0f)
            {
                raidConfirmUntil = Time.unscaledTime + raidConfirmSeconds;
                SetText(raidButtonLabel, Loc.Get("ui.base.raid_confirm"));
                if (raidButtonLabel != null)
                {
                    raidButtonLabel.fontSize = Mathf.RoundToInt(raidFontSize * 0.6f);
                }
                return;
            }
            GameSession.Instance.StartRaid();
        }

        private void ResetRaidButton()
        {
            raidConfirmUntil = 0f;
            SetText(raidButtonLabel, Loc.Get("ui.base.to_raid"));
            if (raidButtonLabel != null && raidFontSize > 0)
            {
                raidButtonLabel.fontSize = raidFontSize;
            }
        }

        private void OnResetClicked()
        {
            GameSession.Instance.ResetSave();
            // Перезагружаем базу, чтобы постройки вернулись к началу игры
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        private void OnDebugResourcesClicked()
        {
            GameSession.Instance.DebugAddResources(debugResourcesAmount);
        }

        /// <summary>Итог последнего рейда; без рейда и с пустым складом — приветствие. Иначе окно не показываем.</summary>
        private void ShowResult()
        {
            GameSession current = GameSession.Instance;
            RaidResult last = current.LastRaid;
            if (last == null)
            {
                bool firstVisit = current.StashTotal == 0;
                SetActive(resultRoot, firstVisit);
                SetText(resultText, Loc.Get("ui.base.first_visit"));
                if (resultText != null)
                {
                    resultText.color = Color.white;
                }
                return;
            }

            builder.Clear();
            builder.Append(Loc.Get(last.Survived ? "ui.base.raid_success" : "ui.base.raid_failed"));
            AppendItems(last.Items);
            if (last.Survived && last.Items.Count > 0)
            {
                builder.Append("\n\n").Append(Loc.Get("ui.base.raid_unload_hint"));
            }
            if (last.Lost.Count > 0)
            {
                builder.Append("\n\n").Append(Loc.Get("ui.base.raid_lost_backpack"));
                AppendItems(last.Lost);
            }
            SetText(resultText, builder.ToString());
            if (resultText != null)
            {
                resultText.color = last.Survived ? new Color(0.6f, 1f, 0.6f) : new Color(1f, 0.55f, 0.5f);
            }
            SetActive(resultRoot, true);
        }

        public void Refresh()
        {
            GameSession current = GameSession.Instance;

            // Окно склада: всё, что лежит
            builder.Clear();
            builder.Append(current.StashCapacity > 0
                ? Loc.Format("ui.base.stash_capacity", current.StashTotal, current.StashCapacity)
                : Loc.Get("ui.base.stash"));
            if (current.Stash.Count == 0)
            {
                builder.Append('\n').Append(Loc.Get("ui.base.stash_empty"));
            }
            else
            {
                AppendItems(current.Stash);
            }
            if (current.CarriedTotal > 0)
            {
                builder.Append("\n\n").Append(UiFormat.Warning(Loc.Get("ui.base.carried")));
                AppendItems(current.Carried);
            }
            SetText(stashText, builder.ToString());

            // Плашка «рюкзак не разгружен»
            SetActive(backpackRoot, current.CarriedTotal > 0);
            SetText(backpackText, Loc.Format("ui.base.backpack_banner", current.CarriedTotal));

            // Сборы — в одну строку, чтобы плашка была маленькой
            builder.Clear();
            builder.Append(Loc.Get("ui.base.loadout")).Append('\n');
            bool any = false;
            foreach (ItemStack stack in current.PreviewLoadout())
            {
                if (stack == null || stack.IsEmpty)
                {
                    continue;
                }
                if (any)
                {
                    builder.Append(", ");
                }
                any = true;
                builder.Append(Loc.Get(stack.item.nameKey)).Append(" ×").Append(stack.count);
            }
            if (!any)
            {
                builder.Append(Loc.Get("ui.base.nothing"));
            }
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

        private static void AddListener(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button != null)
            {
                button.onClick.AddListener(action);
            }
        }

        private static void SetActive(GameObject target, bool value)
        {
            if (target != null)
            {
                target.SetActive(value);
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
