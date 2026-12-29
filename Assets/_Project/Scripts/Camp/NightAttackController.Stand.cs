using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// «Последний рубеж»: тот же бой за базу, но начинает его игрок, а волны и передышки заданы в <see cref="LastStandSettings"/>.
    /// Ход боя лежит отдельно (<see cref="LastStandState.battle"/>), поэтому обычная орда ему не мешает: закрыл игру посреди —
    /// никто сам не нападёт, бой продолжится с той же волны, когда игрок снова скажет «К бою».
    /// </summary>
    public partial class NightAttackController
    {
        private LastStandSettings stand;

        private LastStandState StandState => Session.Camp.legacy.stand;

        /// <summary>Счёт боя, который идёт сейчас: у «Последнего рубежа» он свой.</summary>
        private NightAttackState Fight => stand != null ? StandState.battle : State;

        /// <summary>Идёт «Последний рубеж»: его правила. null — обычная орда.</summary>
        public LastStandSettings Stand => stand;
        public bool IsLastStand => stand != null;

        /// <summary>С какой волны начинать (0 — с первой).</summary>
        public int StandWave => StandState.wave;

        /// <summary>Почему сейчас нельзя начать (ключ Loc); null — можно.</summary>
        public string CheckStand()
        {
            if (Phase != NightPhase.Quiet)
            {
                return "ui.stand.busy_horde";
            }
            // Налёт считается по часам, даже пока Вилли дерётся: сначала он, потом рубеж
            return raiders != null && raiders.RaidPending && raiders.SecondsToRaid < StandNeeds ? "ui.stand.busy_raiders" : null;
        }

        private const float StandNeeds = 900f; // столько секунд с запасом идёт весь бой

        public bool StartLastStand(LastStandSettings settings)
        {
            if (settings == null || settings.waves.Count == 0 || Settings == null || CheckStand() != null)
            {
                return false;
            }
            stand = settings;
            LastStandState own = StandState;
            NightAttackState fight = own.battle;
            if (!fight.fighting)
            {
                own.wave = 0;
                own.tries++;
                fight.fighting = true;
                fight.battleHarm = 0f;
                fight.battleSilent.Clear();
                fight.draft = new NightAttackReport
                {
                    utcTicks = Now, live = true, stand = true, fire = camp.NightFirePower,
                    ammoSpent = camp.SpendDefenseAmmo(fight.battleSilent), mines = camp.SpendMines(),
                };
            }
            own.wave = Mathf.Min(own.wave, stand.waves.Count - 1); // закрыл игру, не дождавшись итога, — ещё раз последняя волна
            fight.battleStrength = stand.StrengthOfFirst(stand.waves.Count, Settings.healthPerStrength);
            fight.battleSlain = stand.StrengthOfFirst(own.wave, Settings.healthPerStrength);
            fight.draft.strength = Mathf.RoundToInt(fight.battleStrength);
            Schedule(Now + HoursToTicks(Settings.hoursBetweenAttacks)); // обычная орда в этот бой не вмешается
            BeginFight();
            return true;
        }

        /// <summary>Волну перебили: закрой игру сейчас — продолжишь со следующей.</summary>
        public void ReportWaveCleared(int wave)
        {
            if (stand != null)
            {
                StandState.wave = wave;
                Fight.battleSlain = stand.StrengthOfFirst(wave, Settings.healthPerStrength);
                Session.Save();
            }
        }

        private NightAttackReport FinishStand(NightBattleResult result)
        {
            NightAttackReport report = Fight.draft;
            bool won = !result.HeroFell;
            float harm = won ? Fight.battleHarm : Mathf.Max(Fight.battleHarm, stand.lossHarm);
            Tally(report, result, harm);
            Consequences(report, harm);

            LastStandState own = StandState;
            own.battle = new NightAttackState();
            own.wave = 0;
            if (won)
            {
                own.won = true;
                Session.AddStat(GameSession.StatLastStand, 1, false);
                Session.AddStat(GameSession.StatAttacksRepelled, 1, false);
            }
            Debug.Log($"[Camp] Последний рубеж: {(won ? "победа" : "поражение")}, попытка {own.tries}, Вилли {report.heroKills}, лагерь " +
                      $"{report.campKills}, забор {report.fenceBroken}, пролезло {report.inside}, ущерб {harm:0.00}");
            stand = null;
            Close(report);
            return report;
        }

        /// <summary>Строки отчёта, которых нет у обычной ночи.</summary>
        private static string StandText(NightAttackReport report) => Loc.Get(report.heroFell ? "ui.stand.report_fell" : "ui.stand.report_win");
    }
}
