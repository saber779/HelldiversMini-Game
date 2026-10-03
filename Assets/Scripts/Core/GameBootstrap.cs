using UnityEngine;

namespace MiniHelldivers
{
    public static class GameBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void CreateGame()
        {
            if (Object.FindObjectOfType<GameManager>() != null)
            {
                return;
            }

            GameObject root = new GameObject("Mini Helldivers");
            Object.DontDestroyOnLoad(root);
            root.AddComponent<GameManager>();
        }
    }
}
