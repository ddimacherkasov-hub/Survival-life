using SurvivalLife.Camp;
using SurvivalLife.Core;
using System.Collections.Generic;
using UnityEngine;

namespace SurvivalLife.Visual
{
    /// <summary>
    /// Вид базы по времени суток и сезону: ночью тени на моделях гаснут вместе с небом, осенью желтеют трава и кукуруза, зимой на земле
    /// и крышах снег; тени достают до дальнего края кадра при любом отдалении камеры. Значения глобальные для шейдеров SurvivalLife,
    /// при выходе из сцены сбрасываются — остальные локации не меняются.
    /// </summary>
    public class BaseLook : MonoBehaviour
    {
        [SerializeField] private DayCycle dayCycle;
        [SerializeField] private BaseCameraController cameraController;
        [SerializeField] private PlantField[] plants = new PlantField[0];
        [Tooltip("Растения дворов, которые видны из Дома и Палатки")]
        [SerializeField] private PlantField[] roomPlants = new PlantField[0];

        [Header("Заполняющий свет: сдвиг по каналам, −0.4 = на 40 % темнее")]
        [SerializeField] private Vector3 dayFill = new Vector3(-0.42f, -0.36f, -0.24f);
        [SerializeField] private Vector3 nightFill = new Vector3(-0.84f, -0.78f, -0.62f);
        [Range(0f, 1f)] [SerializeField] private float shadowDepth = 0.85f;

        [Header("Цвет по сезонам: весна, лето, осень, зима")]
        [SerializeField] private Color[] groundTint = { new Color(0.96f, 1.05f, 0.92f), Color.white, new Color(1.24f, 0.98f, 0.70f), new Color(0.95f, 0.97f, 1.02f) };
        [SerializeField] private Color[] plantTint = { new Color(0.80f, 1.06f, 0.95f), new Color(0.84f, 1f, 0.98f), new Color(1.5f, 1.12f, 0.72f), new Color(1.3f, 1.12f, 0.95f) };

        private Color shownTint = Color.clear;

        private void LateUpdate()
        {
            if (dayCycle == null)
            {
                return;
            }
            float ambient = RenderSettings.ambientIntensity / Mathf.Max(0.1f, dayCycle.SeasonAmbient);
            Vector3 fill = Vector3.Lerp(nightFill, dayFill, Mathf.InverseLerp(0.3f, 1f, ambient));
            Shader.SetGlobalVector("_SLFill", new Vector4(fill.x, fill.y, fill.z, shadowDepth));

            Color ground = Blend(groundTint);
            Shader.SetGlobalVector("_SLSeason", new Vector4(ground.r - 1f, ground.g - 1f, ground.b - 1f, dayCycle.WeatherAmount(SeasonWeather.Snow)));

            Color tint = Blend(plantTint);
            if (tint != shownTint)
            {
                shownTint = tint;
                foreach (PlantField field in plants)
                {
                    field.SetTint(tint);
                }
                foreach (PlantField field in roomPlants)
                {
                    field.SetTint(tint);
                }
            }

            // Камера смотрит под 35° издалека: дальний край кадра в 1,43 раза дальше от центра, чем полвысоты кадра
            if (cameraController != null)
            {
                GameSettings.SetSceneShadowDistance(cameraController.Distance + cameraController.Zoom * 1.45f + 3f);
            }
        }

        private void OnEnable()
        {
            camp = FindAnyObjectByType<CampController>();
            if (camp != null)
            {
                camp.YardChanged += ClearUnderBuildings;
            }
        }

        private CampController camp;

        /// <summary>Постройки двора стоят где угодно: трава под ними и у самых стен пропадает, на старом месте возвращается.</summary>
        private void ClearUnderBuildings()
        {
            var places = new List<Rect>();
            foreach (BuildingLot lot in camp.Lots)
            {
                if (CampController.IsYardLot(lot))
                {
                    places.Add(YardPlan.Grow(CampController.RectOf(lot), 0.25f));
                }
            }
            if (plants.Length > 0)
            {
                plants[0].SetCleared(places); // [1] — кукуруза за забором
            }
        }

        private void OnDisable()
        {
            if (camp != null)
            {
                camp.YardChanged -= ClearUnderBuildings;
            }
            Shader.SetGlobalVector("_SLFill", Vector4.zero);
            Shader.SetGlobalVector("_SLSeason", Vector4.zero);
            GameSettings.SetSceneShadowDistance(0f);
        }

        private Color Blend(Color[] bySeason)
        {
            float t = dayCycle.SeasonBlend(out SeasonData previous, out SeasonData current);
            return current == null ? Color.white : Color.Lerp(bySeason[(int)previous.season], bySeason[(int)current.season], t);
        }

#if UNITY_EDITOR
        public void SetupInEditor(DayCycle cycle, BaseCameraController cam, PlantField[] fields)
        {
            dayCycle = cycle;
            cameraController = cam;
            plants = fields;
        }

        public void SetRoomPlantsInEditor(PlantField[] fields) => roomPlants = fields;
#endif
    }
}
