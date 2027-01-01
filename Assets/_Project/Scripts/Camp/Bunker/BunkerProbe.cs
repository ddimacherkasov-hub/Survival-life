using System;
using System.Collections.Generic;
using SurvivalLife.Save;
using SurvivalLife.Visual;
using UnityEngine;

namespace SurvivalLife.Camp
{
    public enum BunkerPose { Stand, Sleep, Dig, Repair, Heal }

    /// <summary>Место в комнате бункера: где стоять и что делать.</summary>
    [Serializable]
    public class BunkerSpot
    {
        public Vector3 At;
        public float Yaw;
        public int Floor;
        public BunkerPose Pose;
        public string RoomKey, DoingKey;
        [Tooltip("Чьё это дело: id постройки, как trade в SurvivorLooks")]
        public string Trade;
        [NonSerialized] public BunkerWalker Taken;
    }

    /// <summary>
    /// Проба базы в «Карьере-4»: вид сбоку, комнаты в разрезе, лифт, пять жителей. Отдельная сцена, игра о ней не знает: сохранение
    /// только читается (кто живёт в лагере), ничего не пишется. «Вся база» показывает 18 комнат и 17 человек — проверить телефон.
    /// Сцену собирает Survival Life → Bunker → Build Probe Scene, план — Docs/05_Roadmap/Bunker_Base_Proposal.md.
    /// </summary>
    public class BunkerProbe : MonoBehaviour
    {
        private const int Few = 5, Many = 17;

        [Serializable]
        public class Stage
        {
            public GameObject root;
            public Rect view;
            public List<BunkerSpot> spots = new List<BunkerSpot>();
            public List<Sign> signs = new List<Sign>();
        }

        [Serializable]
        public class Sign
        {
            public string key;
            public Vector3 at;
        }

        [Serializable]
        private class Roster
        {
            public CampPeople camp = new CampPeople();
        }

        [Serializable]
        private class CampPeople
        {
            public List<SurvivorState> survivors = new List<SurvivorState>();
        }

        [SerializeField] private SurvivorLooks looks;
        [SerializeField] private CharacterSkin grandpa;
        [SerializeField] private BunkerLift lift;
        [SerializeField] private GameObject blob;
        [SerializeField] private float storey = 4.2f;
        [SerializeField] private Stage few = new Stage(), whole = new Stage();
        [Tooltip("Если сохранения нет (проба на телефоне)")]
        [SerializeField] private string[] names = { "Walter", "Annie", "Eddie", "Helen", "Jack" };

        private static readonly int DarkId = Shader.PropertyToID("_SLDark"), FillId = Shader.PropertyToID("_SLFill"), SeasonId = Shader.PropertyToID("_SLSeason"),
            HazeId = Shader.PropertyToID("_SLHazeColor"), LampId = Shader.PropertyToID("_SLLampPos"), NightId = Shader.PropertyToID("_SLNightCount"), ShadeId = Shader.PropertyToID("_SLShadeCount");

        private readonly List<BunkerWalker> people = new List<BunkerWalker>();
        private Transform crowd;

        public bool Whole { get; private set; }
        public Stage Now => Whole ? whole : few;
        public IReadOnlyList<BunkerWalker> People => people;
        public event Action Changed;

        public float Level(int floor) => -floor * storey;

        private void Awake()
        {
            Shader.SetGlobalVector(DarkId, new Vector4(0.52f, 0.50f, 0.46f, 0f));
            Shader.SetGlobalVector(FillId, new Vector4(-0.20f, -0.20f, -0.20f, 0f));
            Shader.SetGlobalVector(SeasonId, Vector4.zero);
            Shader.SetGlobalColor(HazeId, Color.clear);
            Shader.SetGlobalVector(LampId, Vector4.zero);
            Shader.SetGlobalFloat(NightId, 0f);
            Shader.SetGlobalFloat(ShadeId, 0f);
        }

        private void Start() => Show(false);

        private void OnDestroy()
        {
            Shader.SetGlobalVector(DarkId, Vector4.zero);
            Shader.SetGlobalVector(FillId, Vector4.zero);
        }

        public void Show(bool all)
        {
            Whole = all;
            few.root.SetActive(!all);
            whole.root.SetActive(all);
            if (crowd != null)
            {
                foreach (BunkerWalker walker in people)
                {
                    lift.Leave(walker);
                }
                Destroy(crowd.gameObject);
            }
            people.Clear();
            crowd = new GameObject("People").transform;
            foreach (BunkerSpot spot in Now.spots)
            {
                spot.Taken = null;
            }
            List<SurvivorState> list = Residents(all ? Many : Few);
            // Сначала те, у кого есть своё дело: им нужны свои места
            list.Sort((a, b) => string.IsNullOrEmpty(looks.TradeOf(a)).CompareTo(string.IsNullOrEmpty(looks.TradeOf(b))));
            for (int i = 0; i < list.Count; i++)
            {
                Settle(list[i], i);
            }
            Changed?.Invoke();
        }

        /// <summary>Жители из сохранения (только чтение); не хватает — добираем именами.</summary>
        private List<SurvivorState> Residents(int count)
        {
            var result = new List<SurvivorState>();
            try
            {
                string path = SaveSlots.CampPath(SaveSlots.Current);
                if (System.IO.File.Exists(path))
                {
                    // SaveFile.Read не зовём: он переименовывает испорченные файлы, а проба сохранений не трогает
                    result.AddRange(JsonUtility.FromJson<Roster>(System.IO.File.ReadAllText(path)).camp.survivors);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Bunker] Сохранение не прочитано, жители придуманы: " + e.Message);
            }
            result.RemoveAll(s => s == null || string.IsNullOrEmpty(s.name) && !s.IsGrandpa);
            for (int i = 0; result.Count < count && i < 60; i++)
            {
                string title = i < names.Length ? names[i] : Spare(i - names.Length);
                if (title != null && !result.Exists(s => SurvivorNames.Key(s.name) == title))
                {
                    result.Add(new SurvivorState { id = "probe_" + i, name = title });
                }
            }
            if (result.Count > count)
            {
                result.RemoveRange(count, result.Count - count);
            }
            return result;
        }

        private string Spare(int index)
        {
            foreach (SurvivorLooks.Look look in looks.looks)
            {
                if (look.personal)
                {
                    continue;
                }
                if (index < look.names.Count)
                {
                    return look.names[index];
                }
                index -= look.names.Count;
            }
            return null;
        }

        private void Settle(SurvivorState who, int number)
        {
            string trade = who.IsGrandpa ? null : looks.TradeOf(who);
            BunkerSpot spot = string.IsNullOrEmpty(trade) ? null : Now.spots.Find(s => s.Taken == null && s.Trade == trade);
            bool own = spot != null;
            spot ??= Now.spots.Find(s => s.Taken == null && string.IsNullOrEmpty(s.Trade)) ?? Now.spots.Find(s => s.Taken == null);
            CharacterSkin skin = who.IsGrandpa ? grandpa : looks.SkinFor(who);
            if (spot == null || skin == null)
            {
                return;
            }
            var body = new GameObject(who.name);
            body.transform.SetParent(crowd, false);
            body.transform.position = spot.At;
            ResidentFigure figure = ResidentFigure.Attach(body, skin);
            looks.Dress(figure, who);
            Transform shade = Instantiate(blob, crowd).transform;
            shade.gameObject.SetActive(true);
            var walker = body.AddComponent<BunkerWalker>();
            walker.Setup(this, lift, figure, shade, who.DisplayName, skin.height, spot, own, number);
            people.Add(walker);
        }

        /// <summary>Свободное место для прогулки: чужое рабочее не занимаем; каждый второй раз — рядом, без лифта.</summary>
        public BunkerSpot Free(BunkerWalker who, System.Random dice)
        {
            List<BunkerSpot> free = Now.spots.FindAll(s => s.Taken == null && string.IsNullOrEmpty(s.Trade));
            List<BunkerSpot> near = free.FindAll(s => s.Floor == who.Goal && s.At.x * who.transform.position.x > 0f);
            free = near.Count > 0 && dice.Next(2) == 0 ? near : free;
            return free.Count > 0 ? free[dice.Next(free.Count)] : null;
        }

#if UNITY_EDITOR
        public void SetupInEditor(SurvivorLooks people3d, CharacterSkin old, BunkerLift cab, GameObject shade, float height, Stage three, Stage all)
        {
            looks = people3d;
            grandpa = old;
            lift = cab;
            blob = shade;
            storey = height;
            few = three;
            whole = all;
        }
#endif
    }
}
