using UnityEditor;
using UnityEditor.SceneManagement;

namespace SurvivalLife.Lab
{
    public static class LabBuilder
    {
        const string Root = "Assets/_Project/GraphicsLab/";
        const string ScenePath = Root + "GraphicsLab.unity";

        [MenuItem("Survival Life/Graphics/Open Graphics Lab")]
        public static void Open()
        {
            if (!EditorApplication.isPlaying && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
        }
    }
}
