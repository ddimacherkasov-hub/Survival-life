using System;
using System.Collections;
using SurvivalLife.Audio;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Localization;
using SurvivalLife.Quests;
using SurvivalLife.Save;
using SurvivalLife.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Ракетница Элиаса — подарок за «Вечерний рейс» (<see cref="LastingGifts.FlareGun"/>). Раз за рейд: ракета, самолёт и ящик на парашюте
    /// рядом с героем, а на свет идут зомби. Нужно открытое небо: в доме и под землёй не сработает и не потратится.
    /// Клавиша V, крестовина влево, ячейка в ряду предметов (<see cref="ItemBarHud"/>). Ставит себя на героя сама, пока подарка нет — убирает.
    /// </summary>
    public class FlareGun : MonoBehaviour
    {
        private const float TipAfter = 9f; // подсказка — когда прочли первую надпись рейда

        private FlareGunSettings settings;
        private InputAction action;
        private Health health;

        public Sprite Icon => settings.icon;
        public bool Used => GameSession.Instance.FlareUsed;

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
            var loaded = Resources.Load<FlareGunSettings>(FlareGunSettings.ResourcePath);
            if (player == null || loaded == null || !scene.name.StartsWith("Raid_", StringComparison.Ordinal) ||
                player.TryGetComponent(out FlareGun _) || !LastingGifts.Has(LastingGifts.FlareGun))
            {
                return;
            }
            player.AddComponent<FlareGun>().settings = loaded;
        }

        private void Awake()
        {
            health = GetComponent<Health>();
            action = new InputAction("Flare", InputActionType.Button);
            action.AddBinding("<Keyboard>/v");
            action.AddBinding("<Gamepad>/dpad/left");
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
                RaidNotice.ShowOnce("flare", touch ? Loc.Get("ui.flare.tip_touch") : Loc.Format("ui.flare.tip", KeyBindings.Label("flare")), 7f);
            }
        }

        private void Update()
        {
            if (action.WasPressedThisFrame())
            {
                TryFire();
            }
        }

        /// <summary>Пустить ракету. false — нельзя или уже пускали: надпись говорит почему, выстрел не тратится.</summary>
        public bool TryFire()
        {
            if (Time.timeScale <= 0f || !health.IsAlive)
            {
                return false;
            }
            if (Used)
            {
                RaidNotice.Show(Loc.Get("ui.flare.used"));
                return false;
            }
            var raid = FindAnyObjectByType<RaidEvents>();
            var lower = FindAnyObjectByType<LowerLevel>();
            if (raid == null || lower != null && lower.IsBelow || !raid.UnderOpenSky(transform.position + Vector3.down * transform.position.y, transform))
            {
                RaidNotice.Show(Loc.Get("ui.flare.roof"), 5f);
                return false;
            }
            if (!settings.drop.Begin(raid))
            {
                RaidNotice.Show(Loc.Get("ui.flare.no_place"), 5f);
                return false;
            }
            GameSession.Instance.FlareUsed = true;
            NoiseEvents.Emit(transform.position, settings.noise);
            SoundPlayer.PlayAt("shot_launcher", transform.position, 1f, 1.25f);
            RaidNotice.Show(Loc.Get("ui.flare.fired"), 5f);
            Redraw();
            StartCoroutine(Burn());
            return true;
        }

        private static void Redraw()
        {
            var bar = FindAnyObjectByType<ItemBarHud>();
            if (bar != null)
            {
                bar.Redraw();
            }
        }

        /// <summary>Взлетела, повисла и медленно опускается, дымя. Гаснет сама.</summary>
        private IEnumerator Burn()
        {
            Transform view = Camera.main != null ? Camera.main.transform : transform;
            Vector3 ahead = Vector3.ProjectOnPlane(view.right, Vector3.up).normalized * 3.2f; // сбоку от надписи рейда
            Vector3 from = transform.position + Vector3.up * 0.8f, top = from + ahead + Vector3.up * settings.height;
            Transform flare = Instantiate(settings.flare, from, Quaternion.identity).transform;
            Light glow = flare.GetComponentInChildren<Light>();
            float power = glow.intensity;
            for (float t = 0f; t < 1f; t += Time.deltaTime / settings.riseSeconds)
            {
                flare.position = Vector3.Lerp(from, top, 1f - (1f - t) * (1f - t));
                yield return null;
            }
            for (float t = 0f; t < settings.burnSeconds; t += Time.deltaTime)
            {
                float end = Mathf.Clamp01((settings.burnSeconds - t) / 2.5f);
                flare.position = top + new Vector3(Mathf.Sin(t * 0.7f) * 0.5f, -0.35f * t, 0f);
                glow.intensity = power * end * (0.85f + 0.15f * Mathf.PerlinNoise(Time.time * 9f, 3f));
                yield return null;
            }
            glow.enabled = false;
            foreach (ParticleSystem smoke in flare.GetComponentsInChildren<ParticleSystem>())
            {
                smoke.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
            Destroy(flare.gameObject, 3f);
        }
    }
}
