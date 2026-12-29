using System;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Волны «Последнего рубежа»: заданы заранее (<see cref="LastStandSettings.waves"/>), следующая ждёт, пока не перебьют эту,
    /// и между ними передышка — её можно закончить раньше. С последней волной выходит Таран (<see cref="StandBoss"/>).
    /// </summary>
    public partial class NightBattleView
    {
        private const float BossTurn = 0.6f; // сначала выходят сорок процентов волны, потом Таран

        private StandBoss boss;

        /// <summary>Волну перебили целиком; номер — сколько уже отбито.</summary>
        public event Action<int> WaveCleared;
        /// <summary>Вышел Таран.</summary>
        public event Action<StandBoss> BossCame;

        /// <summary>Таран на базе (null — ещё не вышел или уже убит).</summary>
        public StandBoss Boss => boss != null && boss.IsAlive ? boss : null;

        public bool IsStand => live && attacks.IsLastStand;

        /// <summary>Сколько секунд осталось до следующей волны «Последнего рубежа» (0 — волна идёт).</summary>
        public float BreatherLeft => live && attacks.IsLastStand && current == null && waves.Count > 0 ? Mathf.Max(0f, nextWave - Time.time) : 0f;

        /// <summary>Откуда пойдёт следующая волна.</summary>
        public int[] NextSides => attacks.IsLastStand && WaveNumber < attacks.Stand.waves.Count ? attacks.Stand.waves[WaveNumber].sides : new int[0];

        /// <summary>Готов — следующая волна сейчас.</summary>
        public void SkipBreather()
        {
            if (BreatherLeft > 1f)
            {
                nextWave = Time.time + 1f;
            }
        }

        private void PlanStand(LastStandSettings stand)
        {
            waves.Clear();
            WaveCount = stand.waves.Count;
            WaveNumber = attacks.StandWave;
            estimate = stand.supportSeconds;
            maxAlive = stand.maxAlive;
            nextWave = Time.time + stand.firstWaveDelay;
            for (int i = WaveNumber; i < WaveCount; i++)
            {
                LastStandWave data = stand.waves[i];
                int[] sides = data.sides != null && data.sides.Length > 0 ? data.sides : new[] { 0, 1, 2, 3 };
                var wave = new Wave { Side = SideOf(sides[0]), Sides = Array.ConvertAll(sides, SideOf) };
                float budget = data.strength;
                while (budget > 0.05f)
                {
                    GameObject prefab = PickMember(attacks.Numbers, data.heavy, budget, out float weight);
                    if (prefab == null)
                    {
                        break;
                    }
                    wave.Members.Add((prefab, Mathf.Min(weight, budget)));
                    budget -= weight;
                }
                if (data.boss && stand.boss != null)
                {
                    wave.Members.Insert(Mathf.RoundToInt(wave.Members.Count * BossTurn), (stand.boss, stand.BossStrength(attacks.Numbers.healthPerStrength)));
                }
                waves.Enqueue(wave);
            }
        }

        private void EndStandWave()
        {
            if (zombies.Count > 0)
            {
                return;
            }
            current = null;
            nextWave = Time.time + attacks.Stand.breatherSeconds;
            FlushDamage();
            WaveCleared?.Invoke(WaveNumber);
        }
    }
}
