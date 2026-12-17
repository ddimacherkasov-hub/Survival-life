using System;
using SurvivalLife.Core;
using UnityEngine;
using Random = UnityEngine.Random;

namespace SurvivalLife.Combat
{
    /// <summary>
    /// Многоразовый эффект (вспышка выстрела, гильзы): один экземпляр на стрелка, на каждый выстрел
    /// <see cref="Fire"/> переносит его к стволу и выпускает частицы (Emit) — без создания объектов на каждый выстрел.
    /// Частицы в мировых координатах, так что старые не дёргаются вслед за стволом.
    /// На низком качестве графики частиц вдвое меньше и без света.
    /// </summary>
    public class EffectBurst : MonoBehaviour
    {
        [Serializable]
        public struct Part
        {
            public ParticleSystem system;
            public int min;
            public int max;
            [Tooltip("Пропускать на низком качестве (дым и т. п.)")]
            public bool skipOnLow;
        }

        [SerializeField] private Part[] parts = new Part[0];
        [SerializeField] private Light flashLight;
        [SerializeField] private float lightTime = 0.045f;

        private float lightOff;

        public void Fire(Vector3 position, Quaternion rotation, float scale = 1f)
        {
            transform.SetPositionAndRotation(position, rotation);
            transform.localScale = Vector3.one * scale;
            bool low = GameSettings.Quality == 0;
            foreach (Part part in parts)
            {
                if (part.system == null || (low && part.skipOnLow))
                {
                    continue;
                }
                int count = Random.Range(part.min, part.max + 1);
                if (low)
                {
                    count = Mathf.Max(part.min > 0 ? 1 : 0, count / 2);
                }
                if (count > 0)
                {
                    part.system.Emit(count);
                }
            }
            if (flashLight != null && !low)
            {
                flashLight.enabled = true;
                lightOff = Time.time + lightTime;
            }
        }

        private void Update()
        {
            if (flashLight != null && flashLight.enabled && Time.time >= lightOff)
            {
                flashLight.enabled = false;
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(Part[] value, Light light)
        {
            parts = value;
            flashLight = light;
        }
#endif
    }
}
