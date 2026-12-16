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
    }
}
