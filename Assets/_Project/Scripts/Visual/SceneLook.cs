using UnityEngine;

namespace SurvivalLife.Visual
{
    /// <summary>
    /// Свет одной локации: насколько темнее и холоднее тени на моделях. Без этого компонента в сцене шейдеры работают как раньше,
    /// поэтому на другие локации он не влияет.
    /// </summary>
    [ExecuteAlways]
    public class SceneLook : MonoBehaviour
    {
        [Tooltip("Сдвиг заполняющего света по каналам: −0.3 = на 30 % темнее")]
        [SerializeField] private Vector3 fillShift = new Vector3(-0.42f, -0.36f, -0.24f);
        [Tooltip("Глубина падающих теней: 0 — как раньше, 1 — солнце в тени не светит совсем")]
        [Range(0f, 1f)] [SerializeField] private float shadowDepth = 0.85f;

        [Header("Дымка за краем карты")]
        [Tooltip("x, y — центр карты (X, Z), z, w — половина размера")]
        [SerializeField] private Vector4 hazeArea;
        [Tooltip("Цвет воздуха, альфа — самая большая густота; 0 = дымки нет")]
        [SerializeField] private Color hazeColor = Color.clear;
        [Tooltip("От ограды до начала дымки и до самой густой, м")]
        [SerializeField] private Vector2 hazeRange = new Vector2(3f, 24f);

        public void SetHaze(Vector4 area, Color color, Vector2 range)
        {
            hazeArea = area;
            hazeColor = color;
            hazeRange = range;
            OnEnable();
        }

        private void OnEnable()
        {
            Shader.SetGlobalVector("_SLFill", new Vector4(fillShift.x, fillShift.y, fillShift.z, shadowDepth));
            Shader.SetGlobalVector("_SLHazeArea", hazeArea);
            Shader.SetGlobalColor("_SLHazeColor", hazeColor);
            Shader.SetGlobalVector("_SLHazeRange", hazeRange);
        }

        private void OnDisable()
        {
            Shader.SetGlobalVector("_SLFill", Vector4.zero);
            Shader.SetGlobalColor("_SLHazeColor", Color.clear);
        }
    }
}
