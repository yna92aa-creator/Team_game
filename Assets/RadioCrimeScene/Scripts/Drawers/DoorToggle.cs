using UnityEngine;

/// <summary>
/// 클릭할 때마다 여닫이 문(수납장 문 등)을 경첩 기준으로 회전시켜 열고 / 닫는 컴포넌트.
/// DrawerAutoSetup 이 Play 시작 시 경첩 위치와 회전 방향을 자동으로 계산해 붙여 준다.
/// </summary>
public class DoorToggle : Openable
{
    [Tooltip("경첩 위치 (월드 좌표)")]
    public Vector3 hingePoint;

    [Tooltip("경첩 회전축 (월드 좌표)")]
    public Vector3 hingeAxis = Vector3.up;

    [Tooltip("열렸을 때 회전 각도. 부호가 여는 방향을 정한다.")]
    public float openAngle = 90f;

    [Tooltip("열고 닫히는 속도 (클수록 빠름)")]
    public float speed = 8f;

    public override string KindName => "여닫이 문";

    Vector3 _closedPos;
    Quaternion _closedRot;
    float _angle;
    bool _initialized;
    CharacterController _passagePlayer;
    Collider _passageDoor;
    AudioSource _passageAudio;

    public void ConfigurePassageCollision(CharacterController player, Collider door)
    {
        _passagePlayer = player;
        _passageDoor = door;
        var clip = Resources.Load<AudioClip>("StorageRoomDoorOpen");
        if (clip != null)
        {
            _passageAudio = gameObject.AddComponent<AudioSource>();
            _passageAudio.playOnAwake = false;
            _passageAudio.spatialBlend = 0f;
            _passageAudio.clip = clip;
            _passageAudio.volume = 0.65f;
            TeamGameSoundSettings.Register(_passageAudio);
        }
    }

    void Start() => Init();

    void Init()
    {
        if (_initialized) return;
        _initialized = true;
        _closedPos = transform.position;
        _closedRot = transform.rotation;
    }

    public override void Toggle()
    {
        Init();
        isOpen = !isOpen;
        var detective = FirstPersonDetective.Instance;
        if (_passageAudio != null)
            _passageAudio.Play();
        else if (isOpen && detective && detective.gameObject.scene == gameObject.scene)
            detective.PlayCaseDoorOpen();
    }

    void Update()
    {
        if (!_initialized) return;
        if (_passagePlayer != null && _passagePlayer.enabled)
        {
            // Keep the open door clickable while allowing the player to pass it.
            bool clear = Mathf.Abs(_angle) >= 80f;
            if (Physics.GetIgnoreCollision(_passagePlayer, _passageDoor) != clear)
                Physics.IgnoreCollision(_passagePlayer, _passageDoor, clear);
        }

        float target = isOpen ? openAngle : 0f;
        if (_angle == target) return;   // 다 열렸거나 다 닫혔으면 매 프레임 위치를 다시 쓰지 않는다
        _angle = Mathf.Lerp(_angle, target, 1f - Mathf.Exp(-speed * Time.deltaTime));
        if (Mathf.Abs(_angle - target) < 0.01f) _angle = target;
        Quaternion q = Quaternion.AngleAxis(_angle, hingeAxis);
        transform.SetPositionAndRotation(hingePoint + q * (_closedPos - hingePoint), q * _closedRot);
    }
}
