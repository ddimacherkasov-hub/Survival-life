using System.Collections;
using SurvivalLife.Audio;
using SurvivalLife.Camp;
using SurvivalLife.Core;
using SurvivalLife.Enemies;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using SurvivalLife.UI;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Спасение Норы. Она заперта в рубке у зала изолятора. Седьмой упал — над рубильником у двери загорается свет и знак,
    /// герой держит рубильник, дверь уходит в пол, Нора благодарит, отдаёт «Гвоздь» и идёт за ним (<see cref="RescueSurvivor.Safe"/>:
    /// враги её не трогают). Вышли живыми — <see cref="NoraAtHome.StatSaved"/>, и она живёт на ферме. Погиб герой — в следующий
    /// раз всё сначала. «Гвоздь» второй раз не даёт, если он у игрока уже есть. Спасена — рубка пустая, дверь открывается ради ящика.
    /// </summary>
    public class NoraRescue : MonoBehaviour
    {
        private const float TalkRadius = 5.5f;   // подошёл к ней — заговорила
        private const float LineSeconds = 4.6f;
        private const float DoorSeconds = 2.4f, DoorDepth = 3.9f;
        private const float AfterBoss = 4.5f;    // надпись о победе успеет прочитаться
        private const float AfterExits = 4.8f;   // и надпись о выходах тоже
        private const float Speed = 5.4f;
        private const int RescueXp = 150;

        [SerializeField] private HoldSpot lever;
        [SerializeField] private Transform door;
        [Tooltip("Лампы у рубильника: красные, пока заперто; после победы мигают")]
        [SerializeField] private Renderer[] lamps = new Renderer[0];
        [SerializeField] private Material lampLocked, lampReady, lampOpen;
        [Tooltip("Группа света у двери (NightLamps)")]
        [SerializeField] private int lampGroup = 5;
        [Tooltip("Где стоит Нора")]
        [SerializeField] private Transform stand;
        [SerializeField] private SurvivorSettings settings;
        [SerializeField] private SurvivorLooks looks;
        [SerializeField] private ItemData rifle;
        [SerializeField] private GameObject rifleModel;
        [SerializeField] private ItemPickup pickup;
        [Tooltip("Знак «!» над рубильником")]
        [SerializeField] private Transform sign;

        private Transform hero;
        private RescueSurvivor nora;
        private Transform gun;
        private NightLamps night;
        private RaidMap map;
        private BossSeven boss;
        private bool ready, open;
        private float signBase;

        /// <summary>Нора в этом рейде (null — уже спасена).</summary>
        public RescueSurvivor Nora => nora;
        public bool IsOpen => open;
        public bool IsReady => ready;
        public HoldSpot Lever => lever;

        /// <summary>Нора ждёт за дверью: стрелка у края экрана ведёт к рубильнику, а не к выходу (<see cref="ExtractionPointer"/>).</summary>
        public Transform Calling => ready && !open && nora != null ? lever.transform : null;

        private void Start()
        {
            GameObject player = GameObject.FindWithTag("Player");
            hero = player != null ? player.transform : null;
            night = FindAnyObjectByType<NightLamps>();
            boss = FindAnyObjectByType<BossSeven>();
            signBase = sign.localPosition.y;
            sign.gameObject.SetActive(false);
            Paint(lampLocked);
            lever.Allowed = () => ready && !open;
            lever.Done += OpenDoor;
            if (boss != null)
            {
                boss.Defeated += OnBossDefeated;
            }
            if (!NoraAtHome.IsSaved && hero != null)
            {
                Seat();
            }
        }

        private void OnDestroy()
        {
            if (boss != null)
            {
                boss.Defeated -= OnBossDefeated;
            }
        }

        private void Seat()
        {
            SurvivorState person = NoraAtHome.Create(settings);
            var root = new GameObject("NoraKane") { layer = 2 }; // Ignore Raycast, как герой: свои пули пролетают
            root.transform.SetPositionAndRotation(stand.position + Vector3.up, stand.rotation);
            var body = root.AddComponent<CapsuleCollider>();
            body.radius = 0.3f;
            body.height = 2f;
            ResidentFigure figure = ResidentFigure.Attach(root, looks.SkinFor(person));
            nora = root.AddComponent<RescueSurvivor>();
            nora.Safe = nora.Locked = true;
            nora.Init(hero, person, figure, null, 100f, 1f, Speed);
            if (rifleModel != null && !HasRifle())
            {
                CarryRifle(root.transform);
            }
        }

        /// <summary>«Гвоздь» у неё за спиной, пока не отдала.</summary>
        private void CarryRifle(Transform root)
        {
            foreach (Transform bone in root.GetComponentsInChildren<Transform>())
            {
                if (bone.name == "Spine2")
                {
                    gun = Instantiate(rifleModel).transform;
                    gun.SetPositionAndRotation(root.TransformPoint(new Vector3(0.02f, 0.42f, -0.3f)), root.rotation * Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(-52f, 0f, 0f));
                    gun.SetParent(bone, true);
                    return;
                }
            }
        }

        private bool HasRifle()
        {
            GameSession session = GameSession.Instance;
            hero.TryGetComponent(out Inventory bag);
            foreach (ItemData item in session.Items.Items)
            {
                if (item != null && item.weapon != null && item.weapon.family == rifle.weapon.family &&
                    (session.CountOwned(item) > 0 || bag != null && bag.Count(item) + bag.CountHeld(item) > 0))
                {
                    return true;
                }
            }
            return false;
        }

        private void OnBossDefeated() => StartCoroutine(LightLever());

        private IEnumerator LightLever()
        {
            yield return new WaitForSeconds(AfterBoss);
            ready = true;
            sign.gameObject.SetActive(true);
            if (night != null)
            {
                night.Power(lampGroup, true);
            }
            SoundPlayer.PlayAt("switch_heavy", lever.transform.position);
            map = FindAnyObjectByType<RaidMap>();
            if (map != null)
            {
                map.AddMark(lever.transform, "lever", "ui.map.legend.lever");
            }
            yield return new WaitForSeconds(AfterExits);
            if (!open)
            {
                RaidNotice.Show(Loc.Get(nora != null ? "ui.raid.nora_lever" : "ui.raid.nora_lever_empty"), 8f);
            }
        }

        private void OpenDoor()
        {
            open = true;
            sign.gameObject.SetActive(false);
            Paint(lampOpen);
            if (map != null)
            {
                map.RemoveMark(lever.transform);
            }
            StartCoroutine(Free());
        }

        private IEnumerator Free()
        {
            SoundPlayer.PlayAt("switch_heavy", lever.transform.position);
            SoundPlayer.PlayAt("gate_metal", door.position, 1f, 0.8f);
            Vector3 from = door.position;
            for (float t = 0f; t < 1f; t += Time.deltaTime / DoorSeconds)
            {
                door.position = from + Vector3.down * (DoorDepth * t) + (Vector3)Random.insideUnitCircle * 0.02f;
                yield return null;
            }
            door.gameObject.SetActive(false);
            if (nora == null)
            {
                yield break;
            }
            yield return new WaitForSeconds(0.4f); // вырез двери уходит из карты ходьбы
            nora.Follow();
            while (Away() > TalkRadius)
            {
                yield return null;
            }
            yield return Say("ui.raid.nora_free_1");
            yield return Say("ui.raid.nora_free_2");
            if (HasRifle())
            {
                yield return Say("ui.raid.nora_free_has");
            }
            else
            {
                RaidNotice.Show(Loc.Get("ui.raid.nora_free_gun"), LineSeconds + 1f);
                yield return GiveRifle();
                yield return new WaitForSeconds(LineSeconds);
            }
            yield return Say("ui.raid.nora_free_3");
            RaidNotice.Show(Loc.Get("ui.raid.nora_follow"), 6f);
        }

        private static IEnumerator Say(string key)
        {
            RaidNotice.Show(Loc.Get(key), LineSeconds + 0.4f);
            yield return new WaitForSeconds(LineSeconds);
        }

        private float Away()
        {
            Vector3 d = hero.position - nora.transform.position;
            d.y = 0f;
            return d.magnitude;
        }

        private IEnumerator GiveRifle()
        {
            if (gun != null)
            {
                gun.SetParent(null, true);
                Vector3 from = gun.position;
                Quaternion turn = gun.rotation;
                for (float t = 0f; t < 1f; t += Time.deltaTime / 0.7f)
                {
                    float k = Mathf.SmoothStep(0f, 1f, t);
                    gun.position = Vector3.Lerp(from, hero.position + Vector3.up * 0.35f, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.7f);
                    gun.rotation = turn * Quaternion.Euler(0f, 0f, 180f * k);
                    yield return null;
                }
                Destroy(gun.gameObject);
            }
            GameSession.Instance.KeepRounds(rifle.weapon, rifle.weapon.magazineSize); // отдаёт заряженным
            SoundPlayer.PlayAt("pickup", hero.position);
            if (hero.TryGetComponent(out Inventory bag) && bag.Add(rifle, 1) > 0)
            {
                yield break;
            }
            // Рюкзак полный: кладёт к ногам
            ItemPickup dropped = Instantiate(pickup, new Vector3(hero.position.x, 0.4f, hero.position.z) + hero.forward * 1.2f, Quaternion.identity);
            dropped.Setup(rifle, 1);
            RaidNotice.Show(Loc.Get("ui.raid.nora_free_full"), LineSeconds);
        }

        /// <summary>Герой уходит из рейда живым: Нора с ним. Зовёт выход (<see cref="ExtractionZone"/>).</summary>
        public void Leave()
        {
            if (nora != null && nora.IsFollowing && !NoraAtHome.IsSaved)
            {
                nora.MarkRescued();
                Player.RaidXp.ReportXp(RescueXp);
                GameSession.Instance.AddStat(NoraAtHome.StatSaved);
            }
        }

        private void Update()
        {
            if (!ready || open)
            {
                return;
            }
            Paint(Mathf.Repeat(Time.time, 0.9f) < 0.55f ? lampReady : lampLocked);
            Vector3 p = sign.localPosition;
            p.y = signBase + Mathf.Sin(Time.time * 3f) * 0.18f;
            sign.localPosition = p;
            sign.Rotate(0f, 90f * Time.deltaTime, 0f, Space.World);
        }

        private void Paint(Material material)
        {
            foreach (Renderer lamp in lamps)
            {
                lamp.sharedMaterial = material;
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(HoldSpot handle, Transform gate, Renderer[] bulbs, Material locked, Material lit, Material opened, int group, Transform place,
            SurvivorSettings people, SurvivorLooks skins, ItemData gift, GameObject giftModel, ItemPickup ground, Transform mark)
        {
            lever = handle;
            door = gate;
            lamps = bulbs;
            lampLocked = locked;
            lampReady = lit;
            lampOpen = opened;
            lampGroup = group;
            stand = place;
            settings = people;
            looks = skins;
            rifle = gift;
            rifleModel = giftModel;
            pickup = ground;
            sign = mark;
        }
#endif
    }
}
