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

        private void OnEnable() => Shader.SetGlobalVector("_SLFill", new Vector4(fillShift.x, fillShift.y, fillShift.z, shadowDepth));
        private void OnDisable() => Shader.SetGlobalVector("_SLFill", Vector4.zero);
    }
}
