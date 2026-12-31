using System.Collections.Generic;
using SurvivalLife.Audio;
using SurvivalLife.Core;
using SurvivalLife.Enemies;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using SurvivalLife.UI;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Периметр «Карьера-4»: ведёт героя от мёртвой гермодвери к открытой. Нет тока → найти генератор по кабелям → три рубильника
    /// в случайных постройках → дверь. Открытая дверь остаётся открытой и в следующих рейдах (счётчик <see cref="StatGate"/>, ключ не менять).
    /// </summary>
    public class LabSite : MonoBehaviour
    {
        public const string StatGate = "lab_gate";
        private const float SeePower = 9f, SeeSwitch = 15f;

        [SerializeField] private LowerPower power;
        [SerializeField] private HermeticGate gate;
        [SerializeField] private LabSwitch[] switches = new LabSwitch[0];
        [Tooltip("Искры на оборванных концах кабелей: сыплются, только когда есть ток")]
        [SerializeField] private GameObject[] sparks = new GameObject[0];
        [SerializeField] private int needed = 3;
        [Tooltip("Начальник охраны: стоит в шлюзе выключенным, пока дверь закрыта")]
        [SerializeField] private SecurityChief chief;

        private readonly List<LabSwitch> live = new List<LabSwitch>();
        private Transform hero;
        private RaidMap map;
        private bool powerSeen;
        private int thrown;

        public IReadOnlyList<LabSwitch> Live => live;
        public int Thrown => thrown;
        public int Needed => needed;

        private void Start()
        {
            GameObject player = GameObject.FindWithTag("Player");
            hero = player != null ? player.transform : null;
            foreach (GameObject spark in sparks)
            {
                spark.SetActive(false);
            }
            foreach (LabSwitch one in switches)
            {
                one.Thrown += OnThrown;
            }
            power.Started += OnPower;
            gate.Opened += OnOpened;
            if (chief != null)
            {
                gate.Revealing += () => chief.gameObject.SetActive(true);
                gate.Lit += () => chief.Wake(true); // выходит из шлюза, пока герой ещё смотрит на дверь
            }
            if (GameSession.Instance.GetStat(StatGate) > 0)
            {
                powerSeen = true;
                power.Restore();
                gate.StandOpen();
                if (chief != null)
                {
                    chief.gameObject.SetActive(true); // ждёт в шлюзе
                }
                foreach (LabSwitch one in switches)
                {
                    one.Rest();
                }
            }
        }

        private void OnPower()
        {
            gate.SetPower(true);
            if (GameSession.Instance.GetStat(LabStory.StatPower) == 0)
            {
                GameSession.Instance.AddStat(LabStory.StatPower);
            }
            foreach (GameObject spark in sparks)
            {
                spark.SetActive(true);
            }
            var pool = new List<LabSwitch>(switches);
            for (int i = 0; i < needed && pool.Count > 0; i++)
            {
                int pick = Random.Range(0, pool.Count);
                live.Add(pool[pick]);
                pool[pick].Wake();
                pool.RemoveAt(pick);
            }
            foreach (LabSwitch one in switches)
            {
                one.Powered = true;
            }
        }

        private void OnThrown(LabSwitch one)
        {
            thrown++;
            Map()?.RemoveMark(one.transform);
            gate.Release(thrown - 1);
            SoundPlayer.PlayAt("gate_metal", gate.transform.position, 1f, 0.8f, 0.5f);
            SoundPlayer.Play("far_metal", 0.9f, 0.85f, 0.5f); // удар замка слышно по всему карьеру
            IsometricCameraFollow.ShakeMain(0.12f, 0.5f);
            bool all = thrown >= needed;
            RaidNotice.Show(all ? Loc.Get("ui.raid.lab_locks_all") : Loc.Format("ui.raid.lab_locks", thrown, needed), all ? 6f : 4.5f);
            if (all)
            {
                gate.Unlock();
            }
        }

        private void OnOpened()
        {
            GameSession session = GameSession.Instance;
            if (session.GetStat(StatGate) == 0)
            {
                session.AddStat(StatGate);
            }
        }

        private RaidMap Map()
        {
            if (map == null)
            {
                map = FindAnyObjectByType<RaidMap>();
            }
            return map != null && map.IsReady ? map : null;
        }

        /// <summary>На карту попадает только то, что герой уже увидел сам.</summary>
        private void Update()
        {
            if (hero == null || Map() == null)
            {
                return;
            }
            if (!powerSeen && Near(power.transform, SeePower))
            {
                powerSeen = true;
                map.AddMark(power.transform, "lever", "ui.map.legend.lab_power");
                if (!power.IsLoud)
                {
                    RaidNotice.Show(Loc.Get("ui.raid.lab_power_found"), 5f);
                }
            }
            foreach (LabSwitch one in live)
            {
                if (!one.IsThrown && Near(one.transform, SeeSwitch))
                {
                    map.AddMark(one.transform, "lever", "ui.map.legend.lab_switch"); // второй раз тот же значок карта не ставит
                }
            }
        }

        private bool Near(Transform place, float reach)
        {
            Vector3 away = place.position - hero.position;
            away.y = 0f;
            return away.sqrMagnitude < reach * reach;
        }

#if UNITY_EDITOR
        public void SetupInEditor(LowerPower generator, HermeticGate door, LabSwitch[] boards, GameObject[] tornEnds)
        {
            power = generator;
            gate = door;
            switches = boards;
            sparks = tornEnds;
        }

        public void SetChiefInEditor(SecurityChief who) => chief = who;
#endif
    }
}
