using Unity.Scripting.LifecycleManagement;

namespace SurvivalLife.Core
{
    /// <summary>
    /// Условия рейда, который идёт сейчас. Ставит <c>RaidWeatherView</c> при загрузке сцены; вне рейда и в ясный день
    /// все множители равны 1, поэтому спрашивать можно откуда угодно (зомби на базе — те же, что в рейде).
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class RaidConditions
    {
        private static RaidRules rules;

        public static RaidCondition Current { get; private set; }

        public static float EnemySight => rules?.enemySight ?? 1f;
        public static float EnemyHearing => rules?.enemyHearing ?? 1f;
        public static float AutoAim => rules?.autoAim ?? 1f;
        public static float Zombies => rules?.zombies ?? 1f;
        public static float ExtraLoot => rules?.extraLoot ?? 0f;

        public static void Set(RaidCondition condition, RaidRules active)
        {
            Current = condition;
            rules = active;
        }

        public static void Clear() => Set(default, null);
    }
}
