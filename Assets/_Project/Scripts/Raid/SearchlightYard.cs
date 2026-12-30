using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Enemies;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using SurvivalLife.UI;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Плац под прожекторами. Попался в пятно — воет сирена, и рота с округи бежит туда, где тебя видели; зомби тоже слышат.
    /// Рубильник в щитовой гасит все прожекторы сразу. Погашенные считаются в <see cref="StatOut"/> (задание «Без света»).
    /// </summary>
    public class SearchlightYard : MonoBehaviour
    {
        /// <summary>Сколько прожекторов погашено за всё прохождение. Ключ в сохранениях, не менять.</summary>
        public const string StatOut = "searchlights_out";

        [SerializeField] private Searchlight[] lights = new Searchlight[0];
        [SerializeField] private HoldSpot board;
        [Tooltip("Лампы на щите: горят, пока есть ток")]
        [SerializeField] private Renderer[] boardLamps = new Renderer[0];
        [SerializeField] private Material lampOff;
        [SerializeField] private float callRadius = 95f;
        [SerializeField] private float zombieNoise = 40f;
        [Tooltip("Сирена не чаще, с")]
        [SerializeField] private float sirenEvery = 9f;
        [SerializeField] private float tipDistance = 22f;

        private Transform hero;
        private float nextCall, nextSiren;
        private bool told;

        public Searchlight[] Lights => lights;
        /// <summary>Сколько раз поднималась тревога. Для проверок.</summary>
        public int Alarms { get; private set; }

        private int Burning
        {
            get
            {
                int burning = 0;
                foreach (Searchlight light in lights)
                {
                    burning += light != null && !light.IsOut ? 1 : 0;
                }
                return burning;
            }
        }

        private void Start()
        {
            GameObject player = GameObject.FindWithTag("Player");
            hero = player != null ? player.transform : null;
            foreach (Searchlight light in lights)
            {
                light.Caught += OnCaught;
                light.WentOut += OnOut;
            }
            if (board != null)
            {
                board.Allowed = () => Burning > 0;
                board.Done += CutPower;
            }
        }

        private void Update()
        {
            if (told || hero == null)
            {
                return;
            }
            foreach (Searchlight light in lights)
            {
                Vector3 d = light.Spot - hero.position;
                d.y = 0f;
                if (!light.IsOut && d.magnitude < tipDistance)
                {
                    told = true;
                    RaidNotice.Show(Loc.Get("ui.raid.searchlight_near"), 7f);
                    return;
                }
            }
        }

        private void OnCaught(Searchlight light)
        {
            if (Time.time < nextCall)
            {
                return;
            }
            nextCall = Time.time + 1.5f;
            var all = Health.All;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                Health h = all[i];
                if (h != null && h.IsAlive && h.TryGetComponent(out RaiderAI raider) &&
                    (h.transform.position - hero.position).sqrMagnitude < callRadius * callRadius)
                {
                    raider.Alert(hero.position);
                }
            }
            if (Time.time < nextSiren)
            {
                return;
            }
            nextSiren = Time.time + sirenEvery;
            Alarms++;
            NoiseEvents.Emit(light.transform.position, zombieNoise); // сирену с этой точки озвучивает WorldSounds
            RaidNotice.Show(Loc.Get("ui.raid.searchlight_alarm"), 5f);
        }

        private void OnOut(Searchlight light, bool shot)
        {
            GameSession session = GameSession.Instance;
            session.AddStat(StatOut);
            if (shot)
            {
                RaidNotice.Show(Burning > 0 ? Loc.Format("ui.raid.searchlight_shot", Burning) : Loc.Get("ui.raid.searchlight_last"));
            }
        }

        private void CutPower()
        {
            foreach (Searchlight light in lights)
            {
                light.CutPower();
            }
            foreach (Renderer lamp in boardLamps)
            {
                lamp.sharedMaterial = lampOff;
            }
            Audio.SoundPlayer.PlayAt("switch_heavy", board.transform.position);
            RaidNotice.Show(Loc.Get("ui.raid.searchlight_power"), 5f);
        }

#if UNITY_EDITOR
        public void SetupInEditor(Searchlight[] all, HoldSpot powerBoard, Renderer[] lamps, Material off)
        {
            lights = all;
            board = powerBoard;
            boardLamps = lamps;
            lampOff = off;
        }
#endif
    }
}
