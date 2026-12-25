using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Облако пыли, когда постройка достроена (18.12): выбивается из-под стен по краю основания, расползается и тает, летят щепки.
    /// Частицы — Resources/Effects/FX_BuildDust (меню Survival Life → Effects → Create Build Dust); живёт пару секунд.
    /// </summary>
    public static class BuildDust
    {
        private const string PrefabPath = "Effects/FX_BuildDust";
        private const float Life = 3f;
        private const float BaseEdge = 12f; // периметр в метрах, на который рассчитано число частиц

        public static void Spawn(Vector3 position, Vector2 footprint)
        {
            var prefab = Resources.Load<GameObject>(PrefabPath);
            if (prefab == null)
            {
                return;
            }
            GameObject dust = Object.Instantiate(prefab, position, Quaternion.identity);
            float edge = (footprint.x + footprint.y) * 2f;
            foreach (ParticleSystem ps in dust.GetComponentsInChildren<ParticleSystem>())
            {
                ParticleSystem.ShapeModule shape = ps.shape;
                shape.scale = new Vector3(footprint.x * 0.95f, footprint.y * 0.95f, 0.1f); // рамка основания, лежит на земле
                ParticleSystem.EmissionModule emission = ps.emission;
                ParticleSystem.Burst burst = emission.GetBurst(0);
                burst.count = Mathf.Round(burst.count.constant * Mathf.Clamp(edge / BaseEdge, 0.6f, 3f));
                emission.SetBurst(0, burst);
                ps.Play();
            }
            Object.Destroy(dust, Life);
        }
    }
}
