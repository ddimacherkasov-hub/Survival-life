using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Ночные атаки и оборона (этап 6). Data/Defense/NightAttackSettings.asset.
    /// Шаг 6.1 — починка; шаг 6.2 добавит расписание и силу орды. Дизайн — Docs/02_Design/Night_Attacks.md.
    /// </summary>
    [CreateAssetMenu(fileName = "NightAttackSettings", menuName = "Survival Life/Night Attack Settings")]
    public class NightAttackSettings : ScriptableObject
    {
        [Header("Починка")]
        [Tooltip("Полная починка разрушенной постройки стоит эту долю цены её уровня (поломка наполовину — половину от этого)")]
        [Range(0f, 2f)] public float repairCostFactor = 0.5f;

        [Header("Отладка")]
        [Tooltip("Кнопка «Повредить (отладка)» снимает эту долю прочности")]
        [Range(0f, 1f)] public float debugDamageFraction = 0.4f;
    }
}
