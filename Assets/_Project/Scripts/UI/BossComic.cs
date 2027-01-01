using System.Collections;
using SurvivalLife.Core;
using SurvivalLife.Enemies;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Комикс после победы над боссом локации, один раз за прохождение: Resources/Comics/&lt;id локации&gt;. Нет такого — ничего не происходит.
    /// Ставит себя сам при загрузке рейда, сцены пересоздавать не нужно. Рейд на время показа стоит на паузе и идёт дальше после него.
    /// Бой на базе («Последний рубеж») зовёт <see cref="Play"/> сам.
    /// </summary>
    public class BossComic : MonoBehaviour
    {
        /// <summary>Дать боссу упасть, а игроку — увидеть «ПОВЕРЖЕН».</summary>
        private const float Delay = 2.6f;

        private const string ShownPrefix = "comic:";
        private const string FinaleLocation = "amusement_park";
        /// <summary>Комикс о Таране, после победы в «Последнем рубеже».</summary>
        public const string LastStand = "last_stand";

        private BossBase boss;
        private string locationId;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Begin()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            foreach (BossBase found in FindObjectsByType<BossBase>())
            {
                if (IsDue(found.LocationId))
                {
                    var comic = new GameObject("BossComic").AddComponent<BossComic>();
                    comic.boss = found;
                    comic.locationId = found.LocationId;
                    found.Defeated += comic.OnDefeated;
                }
            }
        }

        /// <summary>
        /// Комикс этой локации в прохождении ещё не показан. Отметка — счётчик <c>comic:&lt;id локации&gt;</c>: по «босс побеждён»
        /// судить нельзя, Сорванца можно только ранить. В старых сохранениях счётчика нет, и комикс покажется при следующей победе;
        /// но после победы над Конферансье дед уже найден, и комиксы о дороге к нему (все, кроме Сорванца) больше не нужны.
        /// </summary>
        public static bool IsDue(string locationId)
        {
            GameSession session = GameSession.Instance;
            return !string.IsNullOrEmpty(locationId) && session.GetStat(ShownPrefix + locationId) == 0 &&
                   (locationId == GameSession.RaiderCampId || IsAfterFinale(session, locationId) || !session.IsBossDefeated(FinaleLocation));
        }

        /// <summary>Завод, военная база, город: туда попадают уже после деда, их комиксы опоздать не могут.</summary>
        private static bool IsAfterFinale(GameSession session, string locationId)
        {
            LocationData location = session.Locations != null ? session.Locations.GetById(locationId) : null;
            return location != null && location.hiddenUntilOpen;
        }

        private void OnDestroy()
        {
            if (boss != null)
            {
                boss.Defeated -= OnDefeated;
            }
        }

        private void OnDefeated() => StartCoroutine(Show());

        private IEnumerator Show()
        {
            // Картинки подгружаются, пока босс падает: держать их в памяти весь рейд незачем
            ResourceRequest load = Resources.LoadAsync<ComicData>(ComicData.Folder + locationId);
            yield return new WaitForSeconds(Delay); // игровое время: пауза, рюкзак и карта его держат
            yield return Play(locationId, transform, load);
        }

        /// <summary>Этот комикс в прохождении ещё не показывали.</summary>
        public static bool IsNew(string id) => GameSession.Instance.GetStat(ShownPrefix + id) == 0;

        /// <summary>Показать комикс и отметить, что его видели. Игра на это время стоит.</summary>
        public static IEnumerator Play(string id, Transform parent, ResourceRequest load = null)
        {
            load ??= Resources.LoadAsync<ComicData>(ComicData.Folder + id);
            yield return load;
            var data = load.asset as ComicData;
            if (data == null || data.pages.Count == 0)
            {
                yield break;
            }

            GameSession.Instance.AddStat(ShownPrefix + id);
            var pause = FindAnyObjectByType<PauseMenu>();
            if (pause != null)
            {
                pause.enabled = false; // Esc здесь — «Пропустить»
            }
            float timeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            Behaviour[] hero = PauseMenu.DisableHero();
            Canvas canvas = MenuUi.CreateCanvas(parent, "ComicCanvas", 90);
            yield return null; // размеры холста известны со следующего кадра
            bool done = false;
            ComicScreen.Play(canvas.transform, data, () => done = true);
            while (!done)
            {
                yield return null;
            }

            Destroy(canvas.gameObject);
            Time.timeScale = timeScale;
            AudioListener.pause = false;
            PauseMenu.EnableHero(hero);
            yield return null; // тем же нажатием Esc паузу не открыть
            if (pause != null)
            {
                pause.enabled = true;
            }
            load = null;
            data = null;
            Resources.UnloadUnusedAssets();
        }
    }
}
