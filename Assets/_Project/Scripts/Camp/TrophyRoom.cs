using System;
using SurvivalLife.Audio;
using SurvivalLife.Quests;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Стена трофеев в доме деда: вешает модель в комнату Дома, показывает трофеи побеждённых боссов и пишет счёт на доске.
    /// Ставит себя сам при загрузке базы, сцену пересоздавать не нужно. Касание стены или доски — <see cref="Touched"/>.
    /// </summary>
    public class TrophyRoom : MonoBehaviour
    {
        /// <summary>Надписи на доске в префабе: сколько убито и сколько трофеев.</summary>
        public const string KillsText = "Score/Kills";
        public const string WonText = "Score/Won";
        /// <summary>Журнал Элиаса на камине: стоит там, когда получена награда за «Вечерний рейс». Имя детали префаба.</summary>
        public const string LogModel = "elias_log";
        public const string LogQuest = "city_evening";
        /// <summary>Семь бирок с именами под каминной полкой: висят, когда получена награда за «Перекличку». Имя детали префаба.</summary>
        public const string TagsModel = "seven_tags";

        private LivingRooms rooms;
        private CampController camp;
        private Core.BaseCameraController view;
        private GameObject wall;
        private QuestController quests;

        public TrophySet Set { get; private set; }

        /// <summary>Модель стены сейчас в доме (для проверок).</summary>
        public GameObject Wall => wall;

        public bool HeroInHouse => rooms != null && rooms.HeroInside && camp != null && camp.HasInterior(rooms.InsideLot);

        /// <summary>Кнопка «Выйти на улицу»: рядом с ней стоит кнопка трофеев.</summary>
        public Button ExitButton => rooms != null ? rooms.ExitButton : null;

        /// <summary>Герой вошёл в Дом (true) или вышел из него.</summary>
        public event Action<bool> HouseEntered;

        /// <summary>Игрок ткнул в стену трофеев или в доску.</summary>
        public event Action Touched;

        /// <summary>Игрок ткнул в журнал Элиаса или в бирки: id задания, чью запись открыть.</summary>
        public event Action<string> RecordTouched;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Begin()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            var rooms = FindAnyObjectByType<LivingRooms>();
            TrophySet set = rooms != null ? TrophySet.Load() : null;
            if (set == null)
            {
                return;
            }
            var room = new GameObject("TrophyRoom").AddComponent<TrophyRoom>();
            room.Set = set;
            room.rooms = rooms;
            room.camp = FindAnyObjectByType<CampController>();
            room.view = FindAnyObjectByType<Core.BaseCameraController>();
            rooms.RoomsChanged += room.Hang;
            rooms.InsideChanged += room.OnInsideChanged;
            if (room.view != null)
            {
                room.view.Tapped += room.OnTapped;
            }
            room.gameObject.AddComponent<UI.TrophyWindow>();
        }

        private void Start()
        {
            quests = FindAnyObjectByType<QuestController>();
            if (quests != null)
            {
                quests.Claimed += OnClaimed;
            }
            Hang();
        }

        private void OnDestroy()
        {
            if (quests != null)
            {
                quests.Claimed -= OnClaimed;
            }
            if (rooms != null)
            {
                rooms.RoomsChanged -= Hang;
                rooms.InsideChanged -= OnInsideChanged;
            }
            if (view != null)
            {
                view.Tapped -= OnTapped;
            }
        }

        private void OnClaimed(QuestData quest) => Refresh(); // награду можно забрать, не выходя из дома

        private void OnInsideChanged(bool inside)
        {
            if (inside)
            {
                Refresh(); // боссы и убийства могли прибавиться
            }
            HouseEntered?.Invoke(inside && HeroInHouse);
        }

        /// <summary>Комнаты построены заново — стена вешается в новую.</summary>
        private void Hang()
        {
            Transform house = rooms.HouseRoot;
            if (house == null || Set.wall == null)
            {
                return; // Дом из коробок: вешать не на что
            }
            if (wall == null || wall.transform.parent != house)
            {
                wall = Instantiate(Set.wall, house, false);
            }
            Refresh();
        }

        /// <summary>Показать трофеи, которые есть, и переписать счёт.</summary>
        public void Refresh()
        {
            if (wall == null)
            {
                return;
            }
            foreach (Trophy trophy in Set.trophies)
            {
                Transform model = wall.transform.Find(trophy.locationId);
                if (model != null)
                {
                    model.gameObject.SetActive(TrophySet.IsWon(trophy.locationId));
                }
            }
            ShowKeepsake(LogModel, LastingGifts.FlareGun); // дают вместе с ракетницей
            ShowKeepsake(TagsModel, LastingGifts.Apc);     // а бирки — вместе с броневиком
            Write(KillsText, GameSession.Instance.GetStat(Raid.RaidStats.Kills).ToString());
            Write(WonText, Set.WonCount + "/" + Set.trophies.Count);
        }

        /// <summary>Память о большом задании: не трофей, в счёт не идёт.</summary>
        private void ShowKeepsake(string model, string gift)
        {
            Transform thing = wall.transform.Find(model);
            if (thing != null)
            {
                thing.gameObject.SetActive(LastingGifts.Has(gift));
            }
        }

        private void Write(string path, string text)
        {
            Transform line = wall.transform.Find(path);
            if (line != null && line.TryGetComponent(out Text label))
            {
                label.text = text;
            }
        }

        private void OnTapped(Vector2 screen)
        {
            if (!HeroInHouse || wall == null || view == null || !view.TryGetComponent(out Camera eye) ||
                (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()))
            {
                return;
            }
            // Коллайдеры есть только у стены и доски; герой на слое Ignore Raycast лучу не мешает
            if (Physics.Raycast(eye.ScreenPointToRay(screen), out RaycastHit hit, 200f) && hit.transform.IsChildOf(wall.transform))
            {
                string record = hit.transform.name == LogModel ? LogQuest : hit.transform.name == TagsModel ? Raid.SevenNames.CallQuest : null;
                if (record != null)
                {
                    if (hit.transform.name == TagsModel)
                    {
                        SoundPlayer.Play("tag_chain");
                    }
                    RecordTouched?.Invoke(record);
                    return;
                }
                Touched?.Invoke();
            }
        }
    }
}
