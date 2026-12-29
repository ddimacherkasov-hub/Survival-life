using System.Collections.Generic;
using SurvivalLife.Audio;
using SurvivalLife.Camp;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Экран «Последнего рубежа» поверх <see cref="NightBattleHud"/>: передышка (сколько осталось, откуда пойдут, починка и
    /// «Следующая волна») и здоровье Тарана. Ставит <see cref="NightDefense"/>.
    /// </summary>
    public class LastStandHud : MonoBehaviour
    {
        private const float PanelTop = 112f, PanelWidth = 860f, PanelHeight = 176f;
        private const float BossWidth = 560f;

        private NightAttackController attacks;
        private NightBattleView view;
        private CampController camp;
        private NightBattleHud hud;
        private GameObject panel;
        private Text title;
        private Text hint;
        private Button repair;
        private Button next;
        private RectTransform bossRoot;
        private Image bossFill;
        private float bossShown = 1f;
        private float bossHideAt = -1f;
        private StandBoss boss;
        private RaidNotice notice;
        private InputAction repairAction;
        private InputAction nextAction;
        private float nextRefresh;

        public Button RepairButton => repair;
        public Button NextButton => next;
        public bool PanelShown => panel != null && panel.activeSelf;

        public static LastStandHud Create(Transform parent, NightAttackController attacks, NightBattleView view, CampController camp, NightBattleHud hud)
        {
            Canvas canvas = MenuUi.CreateCanvas(parent, "LastStandHud", 9);
            var own = canvas.gameObject.AddComponent<LastStandHud>();
            own.attacks = attacks;
            own.view = view;
            own.camp = camp;
            own.hud = hud;
            own.Build();
            return own;
        }

        /// <summary>«с востока и с севера»; все четыре — «со всех сторон».</summary>
        public static string Sides(int[] sides)
        {
            if (sides == null || sides.Length == 0 || sides.Length >= 4)
            {
                return Loc.Get("ui.stand.side_all");
            }
            string text = Loc.Get("ui.defense.side." + sides[0]);
            for (int i = 1; i < sides.Length; i++)
            {
                text += (i == sides.Length - 1 ? " " + Loc.Get("ui.stand.and") + " " : ", ") + Loc.Get("ui.defense.side." + sides[i]);
            }
            return text;
        }

        private void Build()
        {
            panel = new GameObject("Breather", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(transform, false);
            MenuUi.Rect(panel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -PanelTop), new Vector2(PanelWidth, PanelHeight));
            var back = panel.GetComponent<Image>();
            back.color = new Color(0.13f, 0.12f, 0.105f, 0.94f);
            back.raycastTarget = false;
            UiSkin.Set(back, UiPlate.Kind.Window, 7f, true);
            title = MenuUi.Heading(panel.transform, "Title", string.Empty, 28, TextAnchor.MiddleCenter, new Vector2(0f, 62f), new Vector2(PanelWidth - 40f, 40f), MenuUi.TitleColor);
            hint = MenuUi.Label(panel.transform, "Hint", Loc.Get("ui.stand.breather_hint"), 21, TextAnchor.MiddleCenter, new Vector2(0f, 27f), new Vector2(PanelWidth - 50f, 34f));
            foreach (Text text in new[] { title, hint })
            {
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = 15;
                text.resizeTextMaxSize = text.fontSize;
            }
            repair = MenuUi.Button(panel.transform, "Repair", string.Empty, new Vector2(-142f, -39f), new Vector2(530f, 74f), Repair, null, 25);
            next = MenuUi.Button(panel.transform, "Next", Loc.Get("ui.stand.next"), new Vector2(276f, -39f), new Vector2(276f, 74f), Next, MenuUi.AccentColor, 25);
            foreach (Button button in new[] { repair, next })
            {
                Text label = button.GetComponentInChildren<Text>();
                label.supportRichText = true;
                label.horizontalOverflow = HorizontalWrapMode.Wrap;
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 15;
                label.resizeTextMaxSize = 25;
                label.rectTransform.sizeDelta = ((RectTransform)button.transform).sizeDelta - new Vector2(28f, 10f);
            }
            panel.SetActive(false);

            var bar = new GameObject("Boss", typeof(RectTransform), typeof(Image));
            bar.transform.SetParent(transform, false);
            bossRoot = MenuUi.Rect(bar, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -PanelTop), new Vector2(BossWidth, 30f));
            var groove = bar.GetComponent<Image>();
            groove.color = new Color(0.13f, 0.1f, 0.08f, 0.95f);
            groove.raycastTarget = false;
            UiSkin.Set(groove, UiPlate.Kind.Gauge, 5f, false);
            var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(bar.transform, false);
            MenuUi.Rect(fill, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(BossWidth, 30f));
            bossFill = fill.GetComponent<Image>();
            bossFill.color = new Color(0.93f, 0.55f, 0.12f);
            bossFill.raycastTarget = false;
            UiSkin.Set(bossFill, UiPlate.Kind.Fill, 0f, false);
            bossFill.type = Image.Type.Filled;
            bossFill.fillMethod = Image.FillMethod.Horizontal;
            MenuUi.Heading(bar.transform, "Name", Loc.Get("enemy.ram.name"), 25, TextAnchor.MiddleCenter, new Vector2(0f, -32f), new Vector2(BossWidth, 34f));
            bar.SetActive(false);

            repairAction = new InputAction("StandRepair", InputActionType.Button, "<Keyboard>/f1");
            repairAction.AddBinding("<Gamepad>/dpad/left");
            nextAction = new InputAction("StandNext", InputActionType.Button, "<Keyboard>/enter");
            nextAction.AddBinding("<Gamepad>/dpad/right");
            repairAction.Enable();
            nextAction.Enable();

            view.WaveStarted += OnWave;
            view.WaveCleared += OnCleared;
            view.BossCame += OnBoss;
        }

        private void OnDestroy()
        {
            repairAction?.Dispose();
            nextAction?.Dispose();
            if (view != null)
            {
                view.WaveStarted -= OnWave;
                view.WaveCleared -= OnCleared;
                view.BossCame -= OnBoss;
            }
        }

        private void OnWave(int number, int side)
        {
            SoundPlayer.PlayFirst("stand_wave", "zombie_alert");
            panel.SetActive(false);
        }

        private void OnCleared(int wave)
        {
            if (wave < view.WaveCount)
            {
                SoundPlayer.PlayFirst("stand_breather", "quest_new");
                nextRefresh = 0f;
            }
        }

        private void OnBoss(StandBoss came)
        {
            boss = came;
            bossShown = 1f;
            bossHideAt = -1f;
            RaidNotice.Show(Loc.Get("ui.stand.boss_came"), 6f);
        }

        private void Repair()
        {
            if (!PanelShown || !camp.TryRepairDefense())
            {
                return;
            }
            SoundPlayer.PlayUi("build_done");
            RaidNotice.Show(Loc.Get("ui.stand.repaired"), 2.5f);
            nextRefresh = 0f;
        }

        private void Next()
        {
            if (PanelShown)
            {
                view.SkipBreather();
            }
        }

        private void Update()
        {
            if (attacks == null || !view.IsLive)
            {
                panel.SetActive(false);
                return;
            }
            float left = view.BreatherLeft;
            panel.SetActive(left > 0f);
            if (Time.timeScale > 0f && repairAction.WasPressedThisFrame())
            {
                Repair();
            }
            if (Time.timeScale > 0f && nextAction.WasPressedThisFrame())
            {
                Next();
            }
            if (PanelShown && Time.unscaledTime >= nextRefresh)
            {
                nextRefresh = Time.unscaledTime + 0.25f;
                Refresh(left);
            }
            ShowBoss();
        }

        private void LateUpdate()
        {
            // Надпись о волне и стрелки сторон — ниже таблички
            float bottom = PanelShown ? PanelTop + PanelHeight : bossRoot.gameObject.activeSelf ? PanelTop + 66f : 0f;
            hud.TaughtTop = bottom > 0f ? bottom + 40f : 0f;
            if (notice == null)
            {
                notice = FindAnyObjectByType<RaidNotice>();
            }
            if (notice != null)
            {
                notice.KeepBelow(bottom > 0f ? bottom + 12f : 0f);
            }
        }

        private void Refresh(float left)
        {
            bool first = view.WaveNumber == 0;
            title.text = Loc.Format(first ? "ui.stand.first_in" : "ui.stand.breather", Mathf.CeilToInt(left), Sides(view.NextSides));
            next.interactable = left > 1.5f;
            List<ItemStack> cost = camp.DefenseRepairCost();
            GameSession session = GameSession.Instance;
            float share = camp.AffordableShare(cost);
            repair.interactable = cost.Count > 0 && share > 0f;
            MenuUi.SetButtonText(repair, cost.Count == 0 ? Loc.Get("ui.stand.repair_none")
                : Loc.Format(share >= 1f ? "ui.stand.repair" : share > 0f ? "ui.stand.repair_part" : "ui.stand.repair_empty", UiFormat.Cost(cost, session)));
        }

        private void ShowBoss()
        {
            if (boss == null && bossHideAt < 0f)
            {
                bossRoot.gameObject.SetActive(false);
                return;
            }
            float share = boss != null && boss.IsAlive ? boss.Health.Current / Mathf.Max(1f, boss.Health.Max) : 0f;
            if (share <= 0f && bossHideAt < 0f)
            {
                bossHideAt = Time.time + 2.5f;
                RaidNotice.Show(Loc.Get("ui.stand.boss_dead"), 3f);
            }
            if (bossHideAt > 0f && Time.time >= bossHideAt)
            {
                boss = null;
                bossHideAt = -1f;
                bossRoot.gameObject.SetActive(false);
                return;
            }
            bossRoot.gameObject.SetActive(true);
            bossShown = Mathf.MoveTowards(bossShown, share, Time.deltaTime);
            bossFill.fillAmount = bossShown;
        }
    }
}
