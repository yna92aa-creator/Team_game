using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 호텔 헬스장과 교수 살인사건 씬에서 Resources/TeamGameMusic을 반복 재생한다.
/// 씬에 따로 배치할 필요 없이 자동으로 붙는다.
/// </summary>
public sealed class TeamGameMusic : MonoBehaviour
{
    const string ClipPath = "TeamGameMusic";
    const float Volume = .22f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.path != OpeningSequence.TeamGameScenePath && scene.path != OpeningSequence.HotelGymScenePath) return;
        foreach (var music in FindObjectsByType<TeamGameMusic>(FindObjectsSortMode.None))
            if (music.gameObject.scene == scene) return;
        var clip = Resources.Load<AudioClip>(ClipPath);
        if (!clip) return;

        var go = new GameObject("[TeamGameMusic]");
        SceneManager.MoveGameObjectToScene(go, scene);   // 씬이 바뀌면 같이 사라진다
        go.AddComponent<TeamGameMusic>();
        var source = go.AddComponent<AudioSource>();
        source.clip = clip;
        source.loop = true;
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.volume = Volume;
        TeamGameSoundSettings.Register(source, music: true);
        source.Play();
    }
}
