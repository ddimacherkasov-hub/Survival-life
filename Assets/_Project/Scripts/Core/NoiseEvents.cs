using System;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SurvivalLife.Core
{
    /// <summary>
    /// Шум в мире (выстрел, взрыв, приманка). Зомби подписываются на <see cref="NoiseMade"/>
    /// и реагируют, если оказались внутри радиуса.
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class NoiseEvents
    {
        /// <summary>(позиция, радиус слышимости в метрах)</summary>
        public static event Action<Vector3, float> NoiseMade;

        public static void Emit(Vector3 position, float radius)
        {
            NoiseMade?.Invoke(position, radius);
        }

        /// <summary>
        /// Тревога, которая выдаёт героя (сигнализация машины): (откуда слышно, радиус, сколько секунд гнаться).
        /// Кто услышал — бежит к герою, где бы он ни был, а не к источнику.
        /// </summary>
        public static event Action<Vector3, float, float> AlarmRaised;

        /// <summary>Тревога и обычный шум разом: зомби бегут к герою, остальные (рейдеры) слышат шум как всегда.</summary>
        public static void RaiseAlarm(Vector3 position, float radius, float huntSeconds)
        {
            AlarmRaised?.Invoke(position, radius, huntSeconds); // сначала тревога: занятые погоней на шум не отвлекутся
            Emit(position, radius);
        }
    }
}
