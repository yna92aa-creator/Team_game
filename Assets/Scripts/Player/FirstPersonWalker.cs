using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// 모습 없는 1인칭 플레이어. 마우스 이동 또는 터치 드래그로 둘러봅니다.
/// 걸을 때 머리가 살짝 위아래·좌우로 흔들려 걷는 느낌을 줍니다.
/// 구조: Player(CharacterController + 이 스크립트) > CameraRoot > Main Camera
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class FirstPersonWalker : MonoBehaviour
{
    [Header("연결")]
    [SerializeField] VirtualJoystick joystick;
    [SerializeField] TouchLookArea lookArea;
    [SerializeField] Transform cameraRoot;

    [Header("이동")]
    [SerializeField] float walkSpeed = 2.6f;
    [Tooltip("뒤로 걸을 때 속도 배율")]
    [SerializeField, Range(0.3f, 1f)] float backwardMultiplier = 0.7f;
    [Tooltip("걷기 시작/멈출 때 부드럽게 가속하는 정도 (클수록 즉각 반응)")]
    [SerializeField] float acceleration = 12f;
    [SerializeField] float gravity = -9.81f;

    [Header("시점")]
    [Tooltip("화면 높이 1080 기준, 드래그 1픽셀당 회전 각도 (기기 해상도와 상관없이 같은 느낌)")]
    [SerializeField] float lookSensitivity = 0.12f;
    [Tooltip("시점 회전을 부드럽게 (0 = 즉시)")]
    [SerializeField, Range(0f, 0.2f)] float lookSmoothing = 0.04f;
    [SerializeField] float minPitch = -60f;
    [SerializeField] float maxPitch = 60f;

    [Header("걷는 느낌 (머리 흔들림)")]
    [SerializeField] float eyeHeight = 1.6f;
    [Tooltip("1초에 몇 걸음 정도로 흔들릴지")]
    [SerializeField] float stepsPerSecond = 2.0f;
    [SerializeField] float bobVertical = 0.025f;
    [SerializeField] float bobHorizontal = 0.012f;
    [Tooltip("걸을 때 고개가 좌우로 살짝 기울어지는 각도")]
    [SerializeField] float bobRoll = 0.3f;

    CharacterController controller;
    Vector3 velocity;
    float verticalVelocity;
    float yaw, pitch;
    float targetYaw, targetPitch;
    float bobTimer, bobWeight;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        if (cameraRoot == null && Camera.main != null) cameraRoot = Camera.main.transform.parent;
        yaw = transform.eulerAngles.y;
        if (cameraRoot != null) pitch = NormalizeAngle(cameraRoot.localEulerAngles.x);
        targetYaw = yaw; targetPitch = pitch;
    }

    void Update()
    {
        Look();
        Move();
        HeadBob();
    }

    void Look()
    {
        Vector2 delta = lookArea != null ? lookArea.ConsumeDelta() : Vector2.zero;
#if ENABLE_INPUT_SYSTEM
        if (!Application.isMobilePlatform && Mouse.current != null)
            delta = Mouse.current.delta.ReadValue();
#endif
        float scale = lookSensitivity * 1080f / Mathf.Max(1f, Screen.height);
        targetYaw += delta.x * scale;
        targetPitch = Mathf.Clamp(targetPitch - delta.y * scale, minPitch, maxPitch);

        float t = lookSmoothing <= 0f ? 1f : 1f - Mathf.Exp(-Time.deltaTime / lookSmoothing);
        yaw = Mathf.Lerp(yaw, targetYaw, t);
        pitch = Mathf.Lerp(pitch, targetPitch, t);
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
    }

    void Move()
    {
        Vector2 input = joystick != null ? joystick.Direction : Vector2.zero;
#if ENABLE_INPUT_SYSTEM
        // 에디터 테스트용: WASD / 방향키
        var kb = Keyboard.current;
        if (input == Vector2.zero && kb != null)
        {
            input.x = (kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1 : 0) - (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1 : 0);
            input.y = (kb.wKey.isPressed || kb.upArrowKey.isPressed ? 1 : 0) - (kb.sKey.isPressed || kb.downArrowKey.isPressed ? 1 : 0);
            input = Vector2.ClampMagnitude(input, 1f);
        }
#endif
        if (input.y < 0f) input.y *= backwardMultiplier;
        Vector3 target = (transform.right * input.x + transform.forward * input.y) * walkSpeed;
        velocity = Vector3.Lerp(velocity, target, 1f - Mathf.Exp(-acceleration * Time.deltaTime));

        if (controller.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
        verticalVelocity += gravity * Time.deltaTime;

        controller.Move((velocity + Vector3.up * verticalVelocity) * Time.deltaTime);
    }

    void HeadBob()
    {
        if (cameraRoot == null) return;

        Vector3 flat = controller.velocity; flat.y = 0f;
        float speed01 = Mathf.Clamp01(flat.magnitude / Mathf.Max(0.01f, walkSpeed));
        bobWeight = Mathf.Lerp(bobWeight, controller.isGrounded ? speed01 : 0f, 1f - Mathf.Exp(-10f * Time.deltaTime));

        // 한 걸음 = 반주기. 위아래는 걸음마다, 좌우는 두 걸음마다 한 번.
        bobTimer += Time.deltaTime * stepsPerSecond * Mathf.PI * Mathf.Max(speed01, 0.0001f);
        float y = Mathf.Abs(Mathf.Sin(bobTimer)) * bobVertical * 2f - bobVertical;
        float x = Mathf.Sin(bobTimer * 0.5f) * bobHorizontal;
        float roll = Mathf.Sin(bobTimer * 0.5f) * bobRoll;

        cameraRoot.localPosition = new Vector3(x * bobWeight, eyeHeight + y * bobWeight, 0f);
        cameraRoot.localRotation = Quaternion.Euler(pitch, 0f, -roll * bobWeight);
    }

    static float NormalizeAngle(float a) => a > 180f ? a - 360f : a;
}
