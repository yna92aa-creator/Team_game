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
    [SerializeField] float runSpeed = 3.8f;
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
    TapInteractor interactor;
    bool captureMouse = true;
    bool restoreMouseCapture;
    GUIStyle mouseHint;
    GUIStyle interactionHint;
    bool isHotelGym;
    AudioSource walkingAudio;
    bool walkingThisFrame, walkingAudioStarted;
    Collider walkableSurface;
    internal System.Func<Vector2, bool> IsOverSceneMenu { get; set; }

    internal static bool UsesDesktopMouse
    {
        get
        {
#if ENABLE_INPUT_SYSTEM
            return !Application.isMobilePlatform && Mouse.current != null;
#else
            return false;
#endif
        }
    }

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        isHotelGym = gameObject.scene.path == OpeningSequence.HotelGymScenePath;
        if (gameObject.scene.path == OpeningSequence.TeamGameScenePath || isHotelGym)
            walkingAudio = FirstPersonDetective.CreateFootstepAudio(gameObject);
        interactor = GetComponent<TapInteractor>();
        if (cameraRoot == null && Camera.main != null) cameraRoot = Camera.main.transform.parent;
        yaw = transform.eulerAngles.y;
        if (cameraRoot != null) pitch = NormalizeAngle(cameraRoot.localEulerAngles.x);
        targetYaw = yaw; targetPitch = pitch;
    }

    void OnEnable() => restoreMouseCapture = true;

    internal void ResumeAfterEvidence()
    {
        enabled = true;
        captureMouse = true;
        restoreMouseCapture = true;
        if (UsesDesktopMouse) SetMouseCapture(true);
    }

    void OnDisable()
    {
        walkingThisFrame = false;
        if (walkingAudio) walkingAudio.Pause();
        if (UsesDesktopMouse) SetMouseCapture(false);
    }

    static void SetMouseCapture(bool captured)
    {
        Cursor.lockState = captured ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !captured;
    }

    Collider entryWalkableSurface;
    Vector3 entryPosition;
    Vector3 entryDirection;
    float entryFieldOfView;

    internal void SetEntryView(Vector3 position, Vector3 direction, float height, float fieldOfView, Collider approach)
    {
        entryWalkableSurface = approach;
        entryPosition = position;
        entryDirection = direction;
        entryFieldOfView = fieldOfView;
        verticalVelocity = 0f;
        targetYaw = yaw = Quaternion.LookRotation(Vector3.ProjectOnPlane(direction, Vector3.up)).eulerAngles.y;
        eyeHeight = height;
        var character = GetComponent<CharacterController>();
        bool wasEnabled = character.enabled;
        character.enabled = false;
        transform.SetPositionAndRotation(position, Quaternion.LookRotation(Vector3.ProjectOnPlane(direction, Vector3.up)));
        character.enabled = wasEnabled;
        Physics.SyncTransforms();
        if (!cameraRoot) return;

        float entryPitch = -Mathf.Asin(direction.normalized.y) * Mathf.Rad2Deg;
        targetPitch = pitch = entryPitch;
        cameraRoot.SetLocalPositionAndRotation(Vector3.up * height, Quaternion.Euler(entryPitch, 0f, 0f));
        var camera = cameraRoot.GetComponentInChildren<Camera>();
        if (camera) camera.fieldOfView = fieldOfView;
    }

    internal void SetWalkableSurface(Collider surface) => walkableSurface = surface;

    void LateUpdate()
    {
        FirstPersonDetective.UpdateWalkingAudio(walkingAudio, walkingThisFrame, ref walkingAudioStarted);
        DrawInvestigationOutline();
    }

    void Update()
    {
        walkingThisFrame = false;
        if (isHotelGym && entryWalkableSurface && transform.position.y < entryPosition.y - 5f)
            SetEntryView(entryPosition, entryDirection, eyeHeight, entryFieldOfView, entryWalkableSurface);
        Vector2 lookDelta = lookArea != null ? lookArea.ConsumeDelta() : Vector2.zero;
        if (PortablePhone.PhoneUI.IsOpen || TeamGameSoundSettings.IsOpen || DetectiveNotebook.BlocksInput) return;
        bool clicked = false;
        bool run = false;
#if ENABLE_INPUT_SYSTEM
        if (UsesDesktopMouse)
        {
            var mouse = Mouse.current;
            var keyboard = Keyboard.current;
            bool restoring = restoreMouseCapture || PortablePhone.PhoneUI.JustClosed;
            if (restoring)
            {
                restoreMouseCapture = false;
                SetMouseCapture(captureMouse);
            }
            else if (keyboard?.escapeKey.wasPressedThisFrame == true || Cursor.lockState != CursorLockMode.Locked)
            {
                captureMouse = false;
                SetMouseCapture(false);
            }

            clicked = !restoring && mouse.leftButton.wasPressedThisFrame;
            Vector2 pointer = mouse.position.ReadValue();
            if (!captureMouse && clicked && !CaseReportHUD.ContainsFolder(pointer) && !TeamGameSoundSettings.Contains(pointer) &&
                IsOverSceneMenu?.Invoke(pointer) != true)
            {
                captureMouse = true;
                SetMouseCapture(true);
                return;
            }

            if (!captureMouse || Cursor.lockState != CursorLockMode.Locked)
            {
                Move(false, false);
                HeadBob();
                return;
            }

            lookDelta = restoring ? Vector2.zero : mouse.delta.ReadValue();
            run = keyboard != null && (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed);
        }
#endif
        Look(lookDelta);
        Move(true, run);
        HeadBob();
        if (clicked && interactor) interactor.InteractAtCenter();
    }

    void Look(Vector2 delta)
    {
        float scale = lookSensitivity * 1080f / Mathf.Max(1f, Screen.height);
        targetYaw += delta.x * scale;
        targetPitch = Mathf.Clamp(targetPitch - delta.y * scale, minPitch, maxPitch);

        float t = lookSmoothing <= 0f ? 1f : 1f - Mathf.Exp(-Time.deltaTime / lookSmoothing);
        yaw = Mathf.Lerp(yaw, targetYaw, t);
        pitch = Mathf.Lerp(pitch, targetPitch, t);
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
    }

    void Move(bool allowInput, bool run)
    {
        bool desktop = UsesDesktopMouse;
        Vector2 input = allowInput && !desktop && joystick != null ? joystick.Direction : Vector2.zero;
#if ENABLE_INPUT_SYSTEM
        // 에디터 테스트용: WASD / 방향키
        var kb = Keyboard.current;
        if (allowInput && input == Vector2.zero && kb != null)
        {
            input.x = (kb.dKey.isPressed || (!desktop && kb.rightArrowKey.isPressed) ? 1 : 0) - (kb.aKey.isPressed || (!desktop && kb.leftArrowKey.isPressed) ? 1 : 0);
            input.y = (kb.wKey.isPressed || (!desktop && kb.upArrowKey.isPressed) ? 1 : 0) - (kb.sKey.isPressed || (!desktop && kb.downArrowKey.isPressed) ? 1 : 0);
            input = Vector2.ClampMagnitude(input, 1f);
        }
#endif
        if (!desktop && input.y < 0f) input.y *= backwardMultiplier;
        Vector3 target = (transform.right * input.x + transform.forward * input.y) * (run ? runSpeed : walkSpeed);
        velocity = Vector3.Lerp(velocity, target, 1f - Mathf.Exp(-acceleration * Time.deltaTime));

        if (controller.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
        verticalVelocity += gravity * Time.deltaTime;

        Vector3 horizontalStep = velocity * Time.deltaTime;
        if (walkableSurface != null && horizontalStep.sqrMagnitude > 0f)
            horizontalStep = ConstrainToWalkable(horizontalStep);

        Vector3 previousPosition = transform.position;
        controller.Move(horizontalStep + Vector3.up * (verticalVelocity * Time.deltaTime));
        Vector3 displacement = transform.position - previousPosition;
        displacement.y = 0f;
        walkingThisFrame = controller.isGrounded && Vector3.Dot(displacement, target.normalized) > .00001f;
    }

    Vector3 ConstrainToWalkable(Vector3 step)
    {
        Vector3 allowed = Vector3.zero;
        Vector3 alongX = new Vector3(step.x, 0f, 0f);
        Vector3 alongZ = new Vector3(0f, 0f, step.z);
        if (CanStandOnWalkable(transform.position + alongX)) allowed += alongX;
        if (CanStandOnWalkable(transform.position + allowed + alongZ)) allowed += alongZ;
        return allowed;
    }

    bool CanStandOnWalkable(Vector3 position)
    {
        float radius = controller.radius * 0.85f;
        return IsWalkableAt(position) &&
               IsWalkableAt(position + Vector3.right * radius) &&
               IsWalkableAt(position - Vector3.right * radius) &&
               IsWalkableAt(position + Vector3.forward * radius) &&
               IsWalkableAt(position - Vector3.forward * radius);
    }

    bool IsWalkableAt(Vector3 position)
    {
        var ray = new Ray(position + Vector3.up * 2f, Vector3.down);
        return walkableSurface.Raycast(ray, out _, 5f) ||
               (entryWalkableSurface && entryWalkableSurface.Raycast(ray, out _, 5f));
    }

    void OnGUI()
    {
        bool desktop = UsesDesktopMouse;
        if ((!desktop && !isHotelGym) || PortablePhone.PhoneUI.IsOpen ||
            CaseReportHUD.IsOpen || TeamGameSoundSettings.IsOpen || DetectiveNotebook.BlocksInput) return;

        if (!desktop)
        {
            FirstPersonDetective.DrawInteractionReticle(interactor && interactor.GetTargetAtCenter() != null);
            return;
        }

        mouseHint ??= new GUIStyle(GUI.skin.label)
        {
            font = GameFonts.Korean,
            alignment = TextAnchor.MiddleCenter,
            fontSize = 18
        };
        if (Cursor.lockState != CursorLockMode.Locked)
        {
            GUI.Label(new Rect(0, Screen.height * 0.5f - 20, Screen.width, 40), "화면을 클릭하면 다시 조작합니다", mouseHint);
            return;
        }

        var target = interactor ? interactor.GetTargetAtCenter() : null;
        bool canInteract = target != null;
        var center = FirstPersonDetective.DrawInteractionReticle(canInteract);
        if (gameObject.scene.path == OpeningSequence.TeamGameScenePath &&
            (target is PhotoViewer || target is SlidingDrawer))
        {
            string caption = target is SlidingDrawer drawer
                ? (drawer.IsOpen ? "서랍 닫기" : "서랍 열기")
                : "증거 조사";
            FirstPersonDetective.DrawInteractionLabel(center, caption, ref interactionHint);
        }
        else if (target is HingedDoor door)
            FirstPersonDetective.DrawInteractionLabel(center, door.IsOpen ? "문닫기" : "문열기", ref interactionHint);
        else if (isHotelGym && target is Component item && interactor.ViewCamera is Camera camera && camera)
        {
            Vector3 position = item.TryGetComponent<Renderer>(out var renderer) ? renderer.bounds.center
                : item.TryGetComponent<Collider>(out var collider) ? collider.bounds.center : item.transform.position;
            if (item is HotelGymClue clue)
                position = clue.PromptPosition(position);
            FirstPersonDetective.DrawInvestigationLabel(camera, position, ref interactionHint);
        }
        else if (canInteract && !isHotelGym)
            GUI.Label(new Rect(0, center.yMax + 8, Screen.width, 30), "조사  [클릭]", mouseHint);
        GUI.Label(new Rect(0, Screen.height - 40, Screen.width, 30),
            "WASD 이동   Shift 달리기   마우스 시점   Esc 커서 표시", mouseHint);
    }

    readonly InvestigationOutline outline = new();

    void DrawInvestigationOutline()
    {
        if (!UsesDesktopMouse || Cursor.lockState != CursorLockMode.Locked ||
            (gameObject.scene.path != OpeningSequence.TeamGameScenePath && !isHotelGym) ||
            PortablePhone.PhoneUI.IsOpen || CaseReportHUD.IsOpen || TeamGameSoundSettings.IsOpen || DetectiveNotebook.BlocksInput ||
            PhotoViewer.IsShowing || DialogueTarget.IsTalking || MailApp.IsOpen || InspectTarget.Active != null ||
            !interactor || !interactor.ViewCamera)
            return;

        var target = interactor.GetTargetAtCenter();
        if (!(target is Component item) || !item || target is DialogueTarget ||
            (target is HingedDoor && item.name == "Office_Door_Hinge"))
            return;

        if (item is HotelGymClue clue)
            clue.DrawOutline(interactor.ViewCamera);
        else
            outline.Draw(interactor.ViewCamera, item);
    }

    internal void DrawClueOutline(Camera camera, Component clue) => outline.Draw(camera, clue);

    void OnDestroy() => outline.Release();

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
