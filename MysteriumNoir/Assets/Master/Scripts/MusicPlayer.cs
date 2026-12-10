using UnityEngine;

public static class MusicPlayer
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CreateMusicPlayer()
    {
        GameObject prefab = Resources.Load<GameObject>("MusicPlayer");
        if (prefab == null)
        {
            Debug.LogError("Music player prefab was not found in Resources.");
            return;
        }

        GameObject player = Object.Instantiate(prefab);
        Object.DontDestroyOnLoad(player);
    }
}
