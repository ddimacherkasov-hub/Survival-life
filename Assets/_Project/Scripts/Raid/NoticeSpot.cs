using SurvivalLife.Localization;
using SurvivalLife.Save;
using SurvivalLife.UI;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Место, у которого герой что-то замечает: заваренная дверь, голос в рации. Подошёл — строки идут одна за другой.
    /// Со счётчиком (<see cref="stat"/>) — это шаг истории: засчитывается один раз за рейд, когда прозвучала последняя строка.
    /// </summary>
    public class NoticeSpot : MonoBehaviour
    {
        [SerializeField] private float reach = 4f;
        [Tooltip("Ключи строк по порядку")]
        [SerializeField] private string[] lines = new string[0];
        [SerializeField] private float seconds = 5f;
        [Tooltip("Счётчик сохранения (пусто — просто подсказка)")]
        [SerializeField] private string stat = "";
        [Tooltip("Звук при первой строке (пусто — тихо)")]
        [SerializeField] private string sound = "";

        private Transform hero;
        private int next;
        private float nextAt;
        private bool noticed;

        private void Start()
        {
            GameObject player = GameObject.FindWithTag("Player");
            hero = player != null ? player.transform : null;
        }

        private void Update()
        {
            if (hero == null || next > lines.Length || Time.time < nextAt)
            {
                return;
            }
            if (next == 0)
            {
                Vector3 away = hero.position - transform.position;
                away.y = 0f;
                noticed |= away.sqrMagnitude <= reach * reach;
                if (!noticed || RaidNotice.IsOpening) // у самого входа — после надписи о погоде и уровне опасности
                {
                    return;
                }
                if (sound.Length > 0)
                {
                    Audio.SoundPlayer.PlayAt(sound, transform.position);
                }
            }
            if (next < lines.Length)
            {
                RaidNotice.Show(Loc.Get(lines[next]), seconds);
            }
            else if (stat.Length > 0)
            {
                GameSession.Instance.AddStat(stat);
            }
            next++;
            nextAt = Time.time + seconds;
        }

#if UNITY_EDITOR
        public void SetupInEditor(float near, float time, string counter, string cue, params string[] keys)
        {
            reach = near;
            seconds = time;
            stat = counter;
            sound = cue;
            lines = keys;
        }
#endif
    }
}
