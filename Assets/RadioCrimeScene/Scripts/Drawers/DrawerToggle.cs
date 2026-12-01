using UnityEngine;

/// <summary>
/// 클릭할 때마다 서랍을 앞으로 열고 / 닫는 컴포넌트.
/// DrawerAutoSetup 이 Play 시작 시 자동으로 붙여 준다. (수동으로 붙여도 동작함)
/// </summary>
public class DrawerToggle : Openable
{
    [Tooltip("서랍이 열리는 방향 (월드 좌표). 비워 두면 DrawerAutoSetup 이 자동 계산.")]
    public Vector3 openDirection = Vector3.forward;

    [Tooltip("열렸을 때 앞으로 빠지는 거리 (월드 단위, m)")]
    public float openDistance = 0.3f;

    [Tooltip("열고 닫히는 속도 (클수록 빠름)")]
    public float speed = 8f;

    public override string KindName => "서랍";

    Vector3 _closedLocalPos;
    Vector3 _openLocalPos;
    bool _initialized;

    void Start() => Init();

    void Init()
    {
        if (_initialized) return;
        _initialized = true;

        _closedLocalPos = transform.localPosition;
        Vector3 worldOffset = openDirection.normalized * openDistance;
        Vector3 localOffset = transform.parent != null
            ? transform.parent.InverseTransformVector(worldOffset)
            : worldOffset;
        _openLocalPos = _closedLocalPos + localOffset;
    }

    public override void Toggle()
    {
        Init();
        isOpen = !isOpen;

        var clip = Resources.Load<AudioClip>("DrawerOpen");
        if (clip != null)
            AudioSource.PlayClipAtPoint(clip, transform.position, TeamGameSoundSettings.EffectsGain);
    }

    void Update()
    {
        if (!_initialized) return;
        Vector3 target = isOpen ? _openLocalPos : _closedLocalPos;
        Vector3 current = transform.localPosition;
        if (current == target) return;   // 다 열렸거나 다 닫혔으면 매 프레임 위치를 다시 쓰지 않는다
        Vector3 next = Vector3.Lerp(current, target, 1f - Mathf.Exp(-speed * Time.deltaTime));
        if ((next - target).sqrMagnitude < 1e-8f) next = target;   // 0.1mm 안쪽이면 딱 맞춘다
        transform.localPosition = next;
    }
}
