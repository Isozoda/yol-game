using UnityEngine;

namespace Yol.Game
{
    // Starts the game in whatever scene is loaded: the scene file itself stays empty.
    public static class GameBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Start()
        {
            if (Object.FindFirstObjectByType<YolGame>() != null) return;
            new GameObject("Yol").AddComponent<YolGame>();
        }
    }
}
