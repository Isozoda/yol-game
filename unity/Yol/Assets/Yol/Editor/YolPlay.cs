using UnityEditor;
using UnityEditor.SceneManagement;

namespace Yol.EditorTools
{
    // unity-editor -projectPath <p> -executeMethod Yol.EditorTools.YolPlay.Run   (with YOL_CAPTURE_DIR set)
    public static class YolPlay
    {
        [InitializeOnLoadMethod]
        static void Auto()
        {
            if (string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("YOL_CAPTURE_DIR"))) return;
            EditorApplication.delayCall += Run;
        }

        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            EditorSettings.asyncShaderCompilation = false;   // otherwise the editor draws cyan placeholders for the first seconds
            EditorSceneManager.OpenScene(YolSetup.ScenePath);
            PlayModeWindow.SetViewType(PlayModeWindow.PlayModeViewTypes.GameView);
            PlayModeWindow.SetCustomRenderingResolution(1600, 720, "Phone 20:9");     // screenshots in the shape of a phone
            EditorApplication.EnterPlaymode();
        }
    }
}
