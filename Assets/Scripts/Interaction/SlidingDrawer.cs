using UnityEngine;

/// <summary>
/// 탭하면 열리고, 다시 탭하면 닫히는 서랍.
/// 서랍 오브젝트에 붙이고 openOffset(월드 기준 이동 거리)을 정해 주세요.
/// 서랍 안 물건은 서랍의 자식이면 함께 움직입니다.
/// ※ 움직이는 물건이라 Static 체크가 꺼져 있어야 합니다.
/// </summary>
public class SlidingDrawer : MonoBehaviour, IInteractable
{
    [Tooltip("열렸을 때 이동할 거리와 방향 (월드 좌표 기준, m)")]
    [SerializeField] Vector3 openOffset = new Vector3(-0.4f, 0f, 0f);
    [Tooltip("열리고 닫히는 데 걸리는 시간(초)")]
    [SerializeField] float duration = 0.35f;
    [SerializeField] bool startOpen = false;

    [Header("소리 (선택)")]
    [SerializeField] AudioClip openSound;
    [SerializeField] AudioClip closeSound;

    public bool IsOpen { get; private set; }

    Vector3 closedPos;
    float t;          // 0 = 닫힘, 1 = 열림
    AudioSource audioSource;

    void Awake()
    {
        closedPos = transform.position;
        IsOpen = startOpen;
        t = startOpen ? 1f : 0f;
        Apply();
        if (openSound != null || closeSound != null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 1f;
            TeamGameSoundSettings.Register(audioSource);
        }
    }

    public void Interact() => Toggle();

    public void Toggle()
    {
        IsOpen = !IsOpen;
        var clip = IsOpen ? openSound : closeSound;
        if (audioSource != null && clip != null) audioSource.PlayOneShot(clip);
    }

    void Update()
    {
        float target = IsOpen ? 1f : 0f;
        if (Mathf.Approximately(t, target)) return;
        t = Mathf.MoveTowards(t, target, Time.deltaTime / Mathf.Max(0.01f, duration));
        Apply();
    }

    void Apply()
    {
        // 부드럽게 출발해서 부드럽게 멈추는 곡선
        float eased = t * t * (3f - 2f * t);
        transform.position = closedPos + openOffset * eased;
    }

#if UNITY_EDITOR
    void OnDrawGizmosSelected()
    {
        Vector3 from = Application.isPlaying ? closedPos : transform.position;
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(from, from + openOffset);
        Gizmos.DrawWireSphere(from + openOffset, 0.02f);
    }
#endif
}
