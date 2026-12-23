using System;
using System.Collections.Generic;
using SurvivalLife.Visual;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Как выглядят выжившие: какая 3D-модель у кого. Модель выбирается по имени, поэтому человек всегда выглядит одинаково
    /// (у ворот, в лагере, после загрузки), а в сохранение ничего не пишется. Только вид.
    /// Ассет — Data/Survivors/SurvivorLooks.asset (создаёт генератор базы, если нет). Новое имя в SurvivorSettings — добавь его и сюда.
    /// </summary>
    [CreateAssetMenu(fileName = "SurvivorLooks", menuName = "Survival Life/Survivor Looks")]
    public class SurvivorLooks : ScriptableObject
    {
        [Serializable]
        public class Look
        {
            public CharacterSkin skin;
            [Tooltip("Имена из SurvivorSettings, которым идёт эта модель")]
            public List<string> names = new List<string>();
        }

        public List<Look> looks = new List<Look>();
        [Tooltip("Радистка у радиовышки (RadioOperator)")]
        public CharacterSkin radioOperator;

        /// <summary>Модель выжившего; null — моделей нет, остаётся капсула. Имени нет в списках — любая, но всегда одна и та же.</summary>
        public CharacterSkin SkinFor(SurvivorState survivor)
        {
            if (survivor == null || looks.Count == 0)
            {
                return null;
            }
            foreach (Look look in looks)
            {
                if (look.names.Contains(survivor.name))
                {
                    return look.skin;
                }
            }
            int sum = 0;
            foreach (char letter in survivor.id ?? survivor.name ?? string.Empty)
            {
                sum = (sum * 31 + letter) & 0xffff;
            }
            return looks[sum % looks.Count].skin;
        }
    }
}
