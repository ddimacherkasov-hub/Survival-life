using System;
using System.Collections;
using System.Collections.Generic;
using SurvivalLife.Audio;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Quests;
using SurvivalLife.Save;
using SurvivalLife.UI;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// «Рейс домой» — подарок за «Открыть ворота» (<see cref="LastingGifts.HomeRun"/>). Раз за рейд Итан увозит на склад до шести ячеек добычи,
    /// а рейд продолжается. Какие ячейки, игрок выбирает в окне <see cref="HomeRunWindow"/>; взятое с собой не уезжает. Нужно открытое небо.
    /// Клавиша X, крестовина вправо, ячейка в ряду предметов (<see cref="ItemBarHud"/>). Ставит себя на героя сам, пока подарка нет — не ставит.
    /// </summary>
    public class HomeRun : MonoBehaviour, IRaidCall
    {
        private const float TipAfter = 18f; // после подсказки о ракетнице

        private HomeRunSettings settings;
        private InputAction action;
        private Health health;
        private Inventory pack;
        private HomeRunWindow window;

        public string GiftId => LastingGifts.HomeRun;
        public string KeyId => "haul";
        public Sprite Icon => settings.icon;
        public bool Used => GameSession.Instance.HaulUsed;
        /// <summary>Сколько ячеек увозит за раз.</summary>
        public static int Cells => Mathf.RoundToInt(LastingGifts.Value(LastingGifts.HomeRun));

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Adopt(SceneManager.GetActiveScene());
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single)
            {
                Adopt(scene);
            }
        }

        private static void Adopt(Scene scene)
        {
            GameObject player = GameObject.FindWithTag("Player");
            var loaded = Resources.Load<HomeRunSettings>(HomeRunSettings.ResourcePath);
            if (player == null || loaded == null || !scene.name.StartsWith("Raid_", StringComparison.Ordinal) ||
                player.TryGetComponent(out HomeRun _) || !LastingGifts.Has(LastingGifts.HomeRun))
            {
                return;
            }
            player.AddComponent<HomeRun>().settings = loaded;
            RaidCalls.Attach(player);
        }

        private void Awake()
        {
            health = GetComponent<Health>();
            pack = GetComponent<Inventory>();
            window = gameObject.AddComponent<HomeRunWindow>();
            action = new InputAction("HomeRun", InputActionType.Button);
            action.AddBinding("<Keyboard>/x");
            action.AddBinding("<Gamepad>/dpad/right");
            KeyBindings.Track(action);
        }

        private void OnEnable() => action.Enable();

        private void OnDisable() => action.Disable();

        private void OnDestroy() => action.Dispose();

        private IEnumerator Start()
        {
            Redraw();
            yield return new WaitForSeconds(TipAfter);
            if (!Used)
            {
                bool touch = FindAnyObjectByType<TouchControlsVisibility>() != null;
                RaidNotice.ShowOnce("haul", touch ? Loc.Format("ui.haul.tip_touch", Cells) : Loc.Format("ui.haul.tip", KeyBindings.Label("haul"), Cells), 7f);
            }
        }

        private void Update()
        {
            if (action.WasPressedThisFrame() && !(TryGetComponent(out RaidCallWindow calls) && calls.Busy))
            {
                TryCall();
            }
        }

        /// <summary>Открыть окно выбора. false — сейчас нельзя: надпись говорит почему, вызов не тратится.</summary>
        public bool TryCall()
        {
            if (Time.timeScale <= 0f || !health.IsAlive || window.IsOpen)
            {
                return false;
            }
            if (Used)
            {
                RaidNotice.Show(Loc.Get("ui.haul.used"));
                return false;
            }
            if (!RaidEvents.SkyAbove(transform))
            {
                RaidNotice.Show(Loc.Get("ui.haul.roof"), 5f);
                return false;
            }
            List<GameSession.HaulCell> loot = GameSession.Instance.HaulCells(pack);
            if (loot.Count == 0)
            {
                RaidNotice.Show(Loc.Get("ui.haul.empty"), 5f);
                return false;
            }
            window.Open(loot, Cells, Send);
            return true;
        }

        private void Send(List<GameSession.HaulCell> chosen)
        {
            int sent = GameSession.Instance.SendHome(pack, chosen);
            if (sent == 0)
            {
                RaidNotice.Show(Loc.Get("ui.haul.full"), 5f);
                return;
            }
            SoundPlayer.PlayAt("gate_wood", transform.position, 0.6f, 1.2f);
            SoundPlayer.PlayAt("boat_horn", transform.position + Vector3.right * 22f, 0.7f, 1.5f); // сигналит издали
            RaidNotice.Show(Loc.Format("ui.haul.sent", sent), 6f);
            Redraw();
            StartCoroutine(LeaveBundle());
        }

        private static void Redraw()
        {
            var bar = FindAnyObjectByType<ItemBarHud>();
            if (bar != null)
            {
                bar.Redraw();
            }
        }

        /// <summary>Добыча, связанная в тюк, остаётся рядом; отошёл подальше — её уже забрали.</summary>
        private IEnumerator LeaveBundle()
        {
            Vector3 feet = transform.position + Vector3.down * transform.position.y, at = feet + transform.forward * 1.5f;
            if (NavMesh.SamplePosition(at, out NavMeshHit hit, 1.5f, NavMesh.AllAreas))
            {
                at = hit.position;
            }
            Transform tied = Instantiate(settings.bundle, new Vector3(at.x, feet.y, at.z), Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f)).transform;
            Vector3 size = tied.localScale;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.3f)
            {
                tied.localScale = size * Mathf.SmoothStep(0.4f, 1f, t);
                yield return null;
            }
            tied.localScale = size;
            while (RaidEvents.Flat(tied.position - transform.position) < settings.pickedUpAt)
            {
                yield return new WaitForSeconds(0.5f);
            }
            Destroy(tied.gameObject);
        }
    }
}
