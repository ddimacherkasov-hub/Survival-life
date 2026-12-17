using System.Collections.Generic;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Реплики выживших: ключи локализации по темам и как часто говорят.
    /// Ассет — Data/Survivors/SurvivorChatter.asset (меню генератора базы создаёт, если нет). Новые фразы:
    /// добавь ключ в Loc.cs и в нужный список здесь.
    /// </summary>
    [CreateAssetMenu(fileName = "SurvivorChatter", menuName = "Survival Life/Survivor Chatter")]
    public class SurvivorChatter : ScriptableObject
    {
        [Header("Ключи реплик (Loc)")]
        [Tooltip("За работой, когда рядом есть кто-то ещё: байки, переживания, тяготы")]
        public List<string> workKeys = new List<string>();
        [Tooltip("Ответ напарника")]
        public List<string> replyKeys = new List<string>();
        [Tooltip("Недовольный (плохое настроение) — вместо обычных")]
        public List<string> unhappyKeys = new List<string>();
        [Tooltip("Бормочут во сне")]
        public List<string> sleepKeys = new List<string>();
        [Tooltip("Охранник на посту ночью")]
        public List<string> guardKeys = new List<string>();

        [Header("Как часто (секунды реального времени)")]
        public Vector2 workInterval = new Vector2(7f, 14f);
        [Range(0f, 1f)] public float replyChance = 0.6f;
        public float replyDelay = 2.5f;
        public Vector2 sleepInterval = new Vector2(6f, 14f);
        public Vector2 guardInterval = new Vector2(18f, 35f);
        [Tooltip("Сколько секунд висит облачко")]
        public float bubbleSeconds = 4f;

        public static string Pick(List<string> keys) => keys.Count > 0 ? keys[Random.Range(0, keys.Count)] : null;
    }
}
