using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// 1인칭 탐정 컨트롤러. Play 를 누르면 자동으로 생성된다 (씬에 배치할 필요 없음).
///  - WASD 이동, Shift 달리기, 마우스로 둘러보기
///  - 화면 가운데 조준점이 가리키는 서랍을 왼쪽 클릭하면 열기/닫기 (가리키면 조준점이 노랗게 변함)
///  - 액자를 왼쪽 클릭하면 사진을 확대해서 보기 (PhotoZoom)
///  - 단서 서류(영수증·계약서·결재서·사직서)를 클릭하면 크게 보기 (DocumentViewer)
///  - 휴대폰·모니터 클릭도 여기서 한 번에 처리 (마우스·터치 공통)
///  - 조준점 아래에 지금 누르면 무엇을 하는지 안내 (예: "서랍 열기")
///  - Esc: 마우스 커서 표시 / 게임 화면을 다시 클릭하면 조작으로 복귀
///  - 모델의 벽·책상 등에 콜라이더를 자동으로 붙여 통과하지 못하게 함 + 바닥 가장자리에 보이지 않는 벽
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class FirstPersonDetective : MonoBehaviour
{
    public static FirstPersonDetective Instance { get; private set; }

    internal const string RadioScenePath = "Assets/RadioCrimeScene/Scenes/RadioCrimeScene.unity";
    static readonly Vector3 RadioEntryPosition = new(29.53f, .02f, -23.97f);
    const float RadioEntryYaw = 123.7f;
    const float RadioEntryPitch = 6.8f;
    const float RadioEntryFieldOfView = 60f;
    const float DeadManPhoneReach = 1.3f;

    [Header("이동")]
    public float walkSpeed = 2.0f;
    public float runSpeed = 3.8f;
    public float gravity = -15f;

    [Header("시점")]
    public float lookSensitivity = 0.1f; // 마우스 1픽셀당 회전 각도
    public float eyeHeight = 1.6f;

    [Header("상호작용")]
    public float interactDistance = 2.5f;

    [Header("자동 세팅")]
    [Tooltip("이 이름의 오브젝트 위를 걸어다닐 바닥으로 보고, 시작 위치와 보이지 않는 벽을 정한다.")]
    public string floorObjectName = "바닥 받침";

    // 콜라이더를 붙이지 않을 연출용 오브젝트 (빗줄기, 그림자 판, 빛 효과 등)
    static readonly Regex NoColliderName = new Regex(@"빗줄기|그림자|_빛");

    Camera _cam;
    CharacterController _cc;
    DocumentClickTarget _trashContact;
    DocumentClickTarget _previousTrashContact;
    float _yaw, _pitch, _verticalVelocity;
    Vector3 _spawnPos;
    float _spawnYaw;
    string _aimLabel;   // 조준점이 가리키는 것을 누르면 할 일 (없으면 null)
    RoomPassage _passage;
    Renderer _destinationFloor;
    Transform _destinationDoor;
    string _roomPrompt;
    bool _aimAtRoomDoor;   // 방 사이 출입문 가까이 있어서 지금 클릭하면 문을 연다
    public bool IsRoomPromptOpen => _destinationDoor != null;

    // 화면을 덮는 창(휴대폰·사진·PC·서류)을 방금 닫았는지 / 열려 있는지
    static bool AnyJustClosed => PhoneUI.JustClosed || PhotoZoom.JustClosed || PCMessageUI.JustClosed || DocumentViewer.JustClosed;
    static bool AnyOpen => PhoneUI.IsOpen || PhotoZoom.IsOpen || PCMessageUI.IsOpen || DocumentViewer.IsOpen ||
        DetectiveNotebook.BlocksInput;

    static readonly RaycastHit[] _hits = new RaycastHit[16];
    static readonly HitDistanceComparer _byDistance = new HitDistanceComparer();

    class HitDistanceComparer : IComparer<RaycastHit>
    {
        public int Compare(RaycastHit a, RaycastHit b) => a.distance.CompareTo(b.distance);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        SceneManager.sceneLoaded -= CreateRadioPlayer;
        SceneManager.sceneLoaded += CreateRadioPlayer;
        CreateRadioPlayer(SceneManager.GetSceneByPath(RadioScenePath), LoadSceneMode.Single);
    }

    static void CreateRadioPlayer(Scene scene, LoadSceneMode mode)
    {
        if (!scene.isLoaded || scene.path != RadioScenePath)
            return;

        bool hasPlayer = false;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            hasPlayer |= root.GetComponentInChildren<FirstPersonDetective>(true) != null;
            foreach (Transform part in root.GetComponentsInChildren<Transform>(true))
                if (part.name is "뒷벽 걸레받이" or "왼쪽 걸레받이")
                    part.gameObject.SetActive(false);
        }
        if (hasPlayer)
            return;

        var player = new GameObject("Detective (Player)");
        SceneManager.MoveGameObjectToScene(player, scene);
        player.AddComponent<FirstPersonDetective>();
    }

    void Awake()
    {
        Instance = this;
        _cc = GetComponent<CharacterController>();
        _cc.height = 1.8f;
        _cc.radius = 0.3f;
        _cc.center = new Vector3(0f, 0.9f, 0f);
        _cc.stepOffset = 0.3f;
        _cc.slopeLimit = 50f;
        _cc.skinWidth = 0.02f;

        // 휴대폰에서 플레이할 때 쓰는 터치 조작 (휴대폰이 아니면 아무것도 하지 않음)
        if (GetComponent<MobileTouchControls>() == null) gameObject.AddComponent<MobileTouchControls>();
    }

    readonly InvestigationOutline outline = new();

    void OnDestroy()
    {
        outline.Release();
        if (Instance == this) Instance = null;
    }

    void Start()
    {
        _passage = FindAnyObjectByType<RoomPassage>();
        if (_passage != null) _passage.Initialize(floorObjectName, _cc);
        int colliders = AddSceneColliders();
        Renderer studioFloor = _passage?.StudioFloor;
        Renderer startingFloor = _passage?.WritersFloor;
        if (startingFloor == null) startingFloor = studioFloor;
        if (startingFloor == null) startingFloor = FindFloorRenderer();

        // The studio boundary must include the control room even when the writers' room is missing.
        if (startingFloor != null && startingFloor != studioFloor) AddBoundaryWalls(startingFloor.bounds);
        if (studioFloor != null) AddBoundaryWalls(_passage.StudioWalkableBounds);
        Physics.SyncTransforms();

        bool radioEntry = gameObject.scene.path == RadioScenePath;
        if (radioEntry)
        {
            Vector3 heading = Quaternion.Euler(0, RadioEntryYaw, 0) * Vector3.forward;
            SetSpawn(RadioEntryPosition, RadioEntryPosition + heading);
            _pitch = RadioEntryPitch;
        }
        else
            PlaceAtSpawn(startingFloor != null ? startingFloor.bounds : (Bounds?)null);
        SetupCamera();
        _roomPromptAudio = CreateCaseAudio("RoomConfirmationPopup", .65f, false);
        if (radioEntry)
        {
            _cam.fieldOfView = RadioEntryFieldOfView;
            PlayRadioCaseAmbience();
            SetupRadioCaseEffects();
        }
        SetCursorLocked(true);
        _deductionEntry = new DeductionEntryUI(transform, ToggleDeduction, OpenCaseReport, OpenCaseBriefings);
        if (radioEntry)
            TeamGameSoundSettings.BuildForEpisode(this, () => CanOpenDeduction && !IsDeductionOpen);

        Debug.Log($"[Detective] 1인칭 시작 — 콜라이더 {colliders}개 추가, 시작 위치 {transform.position:F2}. " +
                  "WASD 이동 / Shift 달리기 / 마우스 둘러보기 / 왼쪽 클릭 서랍 열기 / Esc 커서 표시");
    }

    // ───────────────────────── 세팅 ─────────────────────────

    void PlayRadioCaseAmbience()
    {
        var music = CreateCaseAudio(gameObject, "RadioCaseMusic", .22f, true, music: true);
        // Keep the rain about 10 dB below the music in source gain.
        var rain = CreateCaseAudio("RadioCaseRain", .07f, true);
        if (music)
            music.Play();
        if (rain)
            rain.Play();
    }

    AudioSource _walkingAudio, _doorAudio, _roomPromptAudio;
    bool _walkingThisFrame, _walkingAudioStarted;

    void SetupRadioCaseEffects()
    {
        _walkingAudio = CreateFootstepAudio(gameObject);
        _doorAudio = CreateCaseAudio("RadioCaseDoorOpen", .28f, false);
    }

    internal static AudioSource CreateFootstepAudio(GameObject owner) =>
        CreateCaseAudio(owner, "RadioCaseFootsteps", .24f, true);

    AudioSource CreateCaseAudio(string resource, float volume, bool loop) =>
        CreateCaseAudio(gameObject, resource, volume, loop);

    internal static AudioSource CreateCaseAudio(GameObject owner, string resource, float volume, bool loop, bool music = false)
    {
        var clip = Resources.Load<AudioClip>(resource);
        if (!clip)
            return null;

        var source = owner.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.loop = loop;
        source.volume = volume;
        source.clip = clip;
        TeamGameSoundSettings.Register(source, music);
        return source;
    }

    internal void PlayCaseDoorOpen()
    {
        if (_doorAudio)
            _doorAudio.Play();
    }

    internal static void UpdateWalkingAudio(AudioSource source, bool moved, ref bool started)
    {
        if (!source)
            return;

        if (!moved)
            source.Pause();
        else if (!started)
        {
            source.Play();
            started = true;
        }
        else
            source.UnPause();
    }

    int AddSceneColliders()
    {
        int added = 0;
        // 활성 씬만이 아니라 열려 있는 모든 씬을 훑는다.
        // (Hierarchy 에 씬이 2개 열려 있고 모델이 없는 쪽이 활성 씬이면 콜라이더가 0개가 되어 바닥으로 떨어졌음)
        var roots = new List<GameObject>();
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var scene = SceneManager.GetSceneAt(i);
            if (scene.isLoaded) roots.AddRange(scene.GetRootGameObjects());
        }
        foreach (var root in roots)
        {
            foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (mr.GetComponent<Collider>() != null) continue;
                if (IsOpenableOrInside(mr.transform)) continue; // 서랍·문은 움직이므로 DrawerAutoSetup 이 BoxCollider 로 처리
                if (NoColliderName.IsMatch(mr.name)) continue;

                var mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;

                // 메시가 읽기 가능하고 너무 무겁지 않으면 정확한 MeshCollider, 아니면 BoxCollider
                if (mf.sharedMesh.isReadable && mf.sharedMesh.vertexCount <= 60000)
                    mr.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                else
                    mr.gameObject.AddComponent<BoxCollider>();
                added++;
            }
        }
        return added;
    }

    static bool IsOpenableOrInside(Transform t)
    {
        for (var p = t; p != null; p = p.parent)
            if (p.GetComponent<Openable>() != null || DrawerAutoSetup.IsOpenableName(p.name)) return true;
        return false;
    }

    Renderer FindFloorRenderer()
    {
        var go = GameObject.Find(floorObjectName);
        if (go == null)
        {
            foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
                if (t.name == floorObjectName) { go = t.gameObject; break; }
        }
        if (go == null || !go.TryGetComponent<Renderer>(out var r))
        {
            Debug.LogWarning($"[Detective] 바닥 오브젝트 '{floorObjectName}' 를 찾지 못해 보이지 않는 벽을 만들지 않았습니다.");
            return null;
        }
        return r;
    }

    static void AddBoundaryWalls(Bounds floor)
    {
        const float thickness = 0.5f, height = 4f;
        var parent = new GameObject("[Detective] 보이지 않는 벽").transform;
        Vector3 c = floor.center, s = floor.size;
        float y = floor.max.y + height * 0.5f;

        void Wall(Vector3 pos, Vector3 size)
        {
            var w = new GameObject("Wall").AddComponent<BoxCollider>();
            w.transform.SetParent(parent, false);
            w.transform.position = pos;
            w.size = size;
        }

        Wall(new Vector3(floor.min.x - thickness * 0.5f, y, c.z), new Vector3(thickness, height, s.z + thickness * 2));
        Wall(new Vector3(floor.max.x + thickness * 0.5f, y, c.z), new Vector3(thickness, height, s.z + thickness * 2));
        Wall(new Vector3(c.x, y, floor.min.z - thickness * 0.5f), new Vector3(s.x + thickness * 2, height, thickness));
        Wall(new Vector3(c.x, y, floor.max.z + thickness * 0.5f), new Vector3(s.x + thickness * 2, height, thickness));
    }

    void PlaceAtSpawn(Bounds? floorBounds)
    {
        Vector3 lookTarget;
        Vector3 spawn;

        if (floorBounds.HasValue)
        {
            Bounds f = floorBounds.Value;
            lookTarget = f.center;
            float top = f.max.y + 0.05f, m = 0.8f;
            // 바닥 위의 후보 위치 중, 가구와 겹치지 않는 첫 번째 위치
            Vector3[] candidates =
            {
                new Vector3(f.min.x + m, top, f.max.z - m),
                new Vector3(f.max.x - m, top, f.max.z - m),
                new Vector3(f.min.x + m, top, f.min.z + m),
                new Vector3(f.center.x, top, f.max.z - m),
                new Vector3(f.center.x, top, f.center.z),
            };
            spawn = candidates[0];
            foreach (var cand in candidates)
            {
                if (CanStandAt(cand)) { spawn = cand; break; }
            }
        }
        else
        {
            var main = Camera.main;
            spawn = main != null ? main.transform.position - Vector3.up * eyeHeight : Vector3.zero;
            lookTarget = spawn + Vector3.forward;
        }

        SetSpawn(spawn, lookTarget);
    }

    bool CanStandAt(Vector3 position)
    {
        Vector3 bottom = position + Vector3.up * (_cc.radius + 0.05f);
        Vector3 top = position + Vector3.up * (_cc.height - _cc.radius);
        return !Physics.CheckCapsule(bottom, top, _cc.radius, ~0, QueryTriggerInteraction.Ignore);
    }

    void SetSpawn(Vector3 spawn, Vector3 lookTarget)
    {
        Vector3 flat = lookTarget - spawn;
        flat.y = 0f;
        _yaw = flat.sqrMagnitude > 0.001f ? Quaternion.LookRotation(flat).eulerAngles.y : 0f;
        _pitch = 10f;
        _verticalVelocity = 0f;
        _cc.enabled = false;
        transform.SetPositionAndRotation(spawn, Quaternion.Euler(0f, _yaw, 0f));
        _cc.enabled = true;
        if (_cam != null) _cam.transform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        _spawnPos = spawn;
        _spawnYaw = _yaw;
    }

    void EnterRoom(Bounds floor, Transform door)
    {
        Vector3 doorway = door.GetComponentInChildren<Renderer>() is Renderer renderer
            ? renderer.bounds.center : door.position;
        doorway.y = floor.max.y + 0.05f;
        Vector3 inward = floor.center - doorway;
        inward.y = 0f;
        inward.Normalize();
        for (float distance = 0.9f; distance <= 2.5f; distance += 0.4f)
        {
            Vector3 candidate = doorway + inward * distance;
            if (candidate.x < floor.min.x + _cc.radius || candidate.x > floor.max.x - _cc.radius ||
                candidate.z < floor.min.z + _cc.radius || candidate.z > floor.max.z - _cc.radius) continue;
            if (!CanStandAt(candidate)) continue;
            SetSpawn(candidate, floor.center);
            return;
        }
        PlaceAtSpawn(floor);
    }

    // 바닥을 뚫고 떨어지면 시작 위치로 되돌린다 (안전장치)
    void RespawnIfFallen()
    {
        if (transform.position.y > _spawnPos.y - 5f) return;
        Debug.LogWarning("[Detective] 바닥 아래로 떨어져서 시작 위치로 되돌렸습니다.");
        _cc.enabled = false;
        transform.position = _spawnPos;
        _cc.enabled = true;
        _verticalVelocity = 0f;
        _yaw = _spawnYaw;
        transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
    }

    void SetupCamera()
    {
        // 기존 Main Camera 를 재사용해 URP 설정(포스트 프로세싱 등)을 유지한다.
        _cam = Camera.main;
        if (_cam == null)
        {
            _cam = new GameObject("Detective Camera").AddComponent<Camera>();
            _cam.gameObject.AddComponent<AudioListener>();
            _cam.tag = "MainCamera";
        }

        // 다른 카메라(FBX 에서 들어온 Camera 등)는 끈다 — 화면을 덮어쓰지 않도록
        foreach (var other in FindObjectsByType<Camera>(FindObjectsInactive.Exclude))
        {
            if (other == _cam || other.targetTexture != null) continue;
            other.enabled = false;
            if (other.TryGetComponent<AudioListener>(out var al)) al.enabled = false;
        }

        _cam.transform.SetParent(transform, false);
        _cam.transform.localPosition = new Vector3(0f, eyeHeight, 0f);
        _cam.transform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        _cam.nearClipPlane = 0.05f; // 서랍에 가까이 다가가도 잘리지 않게
        _cam.enabled = true;
    }

    static void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    // ───────────────────────── 매 프레임 ─────────────────────────

    DeductionManager _deduction;
    DeductionEntryUI _deductionEntry;

    public bool IsDeductionOpen => _deduction != null && _deduction.IsOpen;

    bool CanOpenDeduction => !AnyOpen && !IsRoomPromptOpen;

    void ToggleDeduction()
    {
        if (_deduction != null && _deduction.IsDeductionPageOpen)
            _deduction.Close();
        else
            OpenDeduction();
    }

    void OpenDeduction()
    {
        if (_deduction != null && _deduction.IsReportOpen) return;
        if (IsDeductionOpen)
        {
            _deduction.ShowDeduction();
            return;
        }
        if (!CanOpenDeduction) return;
        if (_deduction == null)
            _deduction = FindAnyObjectByType<DeductionManager>() ?? gameObject.AddComponent<DeductionManager>();
        _deduction.Open();
        _deductionEntry?.SetVisible(true, MobileTouchControls.Active, true);
    }

    void OpenCaseReport()
    {
        if (!IsDeductionOpen) OpenDeduction();
        _deduction?.ShowReport();
        if (_deduction != null && _deduction.IsReportOpen)
            _deductionEntry?.SetVisible(false, false);
    }

    void OpenCaseBriefings() => OpeningSequence.LoadCaseBriefings();

    void LateUpdate()
    {
        UpdateWalkingAudio(_walkingAudio, _walkingThisFrame, ref _walkingAudioStarted);
        if (gameObject.scene.path == RadioScenePath && _cam && !MobileTouchControls.Active &&
            Cursor.lockState == CursorLockMode.Locked && !AnyOpen && !IsRoomPromptOpen &&
            !IsDeductionOpen && !TeamGameSoundSettings.IsOpen &&
            RaycastInteractable(_cam.ViewportPointToRay(new Vector3(.5f, .5f, 0)), out var hit) &&
            DescribeTarget(hit.collider) != null)
        {
            var collider = hit.collider;
            Component item = collider.GetComponentInParent<PhoneClickTarget>();
            if (!item) item = collider.GetComponentInParent<DocumentClickTarget>();
            if (!item) item = collider.GetComponentInParent<PCClickTarget>();
            if (!item) item = collider.GetComponentInParent<PhotoZoom>();
            if (!item) item = collider.GetComponentInParent<RFIDUsbTarget>();
            if (!item && collider.GetComponentInParent<DrawerToggle>() is { } drawer &&
                DrawerAutoSetup.IsDrawerName(drawer.name))
                item = drawer;
            if (item) outline.Draw(_cam, item);
        }
        _deductionEntry?.SetVisible(_deduction == null || !_deduction.IsReportOpen,
            MobileTouchControls.Active, IsDeductionOpen);
    }

    void OnDisable()
    {
        if (_walkingAudio)
            _walkingAudio.Pause();
        _deductionEntry?.SetVisible(false, false);
    }

    void Update()
    {
        _walkingThisFrame = false;
        if (TeamGameSoundSettings.IsOpen || DetectiveNotebook.BlocksInput) return;
        if (IsDeductionOpen && Keyboard.current?.f8Key.wasPressedThisFrame == true)
            _deduction.ShowDeduction();
        if (IsDeductionOpen) return;
        if (CanOpenDeduction && Keyboard.current?.f8Key.wasPressedThisFrame == true)
        {
            OpenDeduction();
            return;
        }

        if (IsRoomPromptOpen)
        {
            if (MobileTouchControls.Active) HandleRoomPromptTap(MobileTouchControls.Instance);
            else if (PhoneInput.EscDown()) CloseRoomPrompt(false);
            else if (ConfirmKeyDown()) CloseRoomPrompt(true);
            return;
        }

        if (MobileTouchControls.Active)
        {
            UpdateTouch(MobileTouchControls.Instance);
            return;
        }

        var kb = Keyboard.current;
        var mouse = Mouse.current;

        // 휴대폰 화면·확대 사진·PC 문자 화면·서류를 Esc/클릭으로 닫은 바로 그 프레임에는 커서를 풀거나 다시 클릭하지 않는다
        bool justClosed = AnyJustClosed;
        if (kb != null && kb.escapeKey.wasPressedThisFrame && !justClosed)
            SetCursorLocked(false);

        bool locked = Cursor.lockState == CursorLockMode.Locked;
        bool clicked = mouse != null && mouse.leftButton.wasPressedThisFrame && !justClosed;

        if (!locked && clicked && (_deductionEntry?.Contains(mouse.position.ReadValue()) == true ||
            TeamGameSoundSettings.Contains(mouse.position.ReadValue()))) return;

        if (!AnyOpen && !justClosed)
        {
            var deadManPhone = DeadManPhoneSetup.Target;
            if (deadManPhone && kb?.eKey.wasPressedThisFrame == true)
            {
                var phoneRay = locked
                    ? _cam.ViewportPointToRay(new Vector3(.5f, .5f, 0))
                    : _cam.ScreenPointToRay(mouse?.position.ReadValue() ?? new Vector2(Screen.width * .5f, Screen.height * .5f));
                if (TryHitDeadManPhone(phoneRay, deadManPhone, out _))
                {
                    deadManPhone.PickUp();
                    return;
                }
            }

            if (deadManPhone && !locked && clicked &&
                TryHitDeadManPhone(_cam.ScreenPointToRay(mouse.position.ReadValue()), deadManPhone, out _))
            {
                deadManPhone.PickUp();
                return;
            }
        }

        if (!locked && clicked)
        {
            // 커서가 보이는 상태에서의 클릭은 "조작으로 복귀" 용도로만 쓰고 서랍은 건드리지 않는다
            SetCursorLocked(true);
            clicked = false;
        }

        if (locked && mouse != null) Look(mouse.delta.ReadValue());
        Move(kb);
        if (!isActiveAndEnabled) return;
        RespawnIfFallen();
        Aim();

        if (locked && clicked)
        {
            if (_aimAtRoomDoor) TryOpenRoomPrompt();
            else Interact(_cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f)), "클릭");
        }
    }

    bool NearRoomDoor() => _passage != null && _passage.TryGetDestination(transform.position, out _, out _, out _);

    // 출입문을 클릭했을 때만 이동 확인 창을 연다 (가까이 가는 것만으로는 열리지 않는다)
    bool TryOpenRoomPrompt()
    {
        if (_passage == null) return false;
        if (!_passage.TryGetDestination(transform.position, out var floor, out var door, out var direction))
            return false;

        _aimAtRoomDoor = false;
        _aimLabel = null;
        _destinationFloor = floor;
        _destinationDoor = door;
        _roomPrompt = $"{direction} 이동하시겠습니까?";
        SetCursorLocked(false);
        if (_roomPromptAudio != null) _roomPromptAudio.Play();
        return true;
    }

    void CloseRoomPrompt(bool move)
    {
        if (move)
        {
            PlayCaseDoorOpen();
            EnterRoom(_destinationFloor.bounds, _destinationDoor);
        }
        _destinationFloor = null;
        _destinationDoor = null;
        _roomPrompt = null;
        SetCursorLocked(!MobileTouchControls.Active);
    }

    void HandleRoomPromptTap(MobileTouchControls touch)
    {
        touch.ConsumeLook();
        GetRoomPromptLayout(out _, out var cancel, out var move);
        while (touch.ConsumeTap(out var point))
        {
            point.y = Screen.height - point.y;
            if (!cancel.Contains(point) && !move.Contains(point)) continue;
            CloseRoomPrompt(move.Contains(point));
            return;
        }
    }

    // 휴대폰: 왼쪽 조이스틱으로 이동, 오른쪽 드래그로 둘러보기, 탭한 자리를 조사
    void UpdateTouch(MobileTouchControls touch)
    {
        // 에디터 미리보기에서 마우스로 탭할 수 있게 커서를 풀어 둔다 (휴대폰에서는 의미 없음)
        if (Cursor.lockState != CursorLockMode.None) SetCursorLocked(false);

        Look(touch.ConsumeLook());

        // 조이스틱 + (에디터 테스트용) 키보드 WASD 도 같이 받는다
        Vector2 input = touch.MoveInput;
        bool run = touch.Run;
        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.wKey.isPressed) input.y += 1;
            if (kb.sKey.isPressed) input.y -= 1;
            if (kb.dKey.isPressed) input.x += 1;
            if (kb.aKey.isPressed) input.x -= 1;
            run |= kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
        }
        Move(Vector2.ClampMagnitude(input, 1f), run);
        if (!isActiveAndEnabled) return;
        RespawnIfFallen();
        Aim();

        // 짧게 터치한 자리마다 조사 (여러 손가락이 동시에 탭했을 수 있음). 휴대폰·사진·PC·서류 화면이 열리면 그만
        bool justClosed = AnyJustClosed;
        while (touch.ConsumeTap(out var tapPos))
        {
            if (justClosed || !isActiveAndEnabled || AnyOpen) continue;
            var ray = _cam.ScreenPointToRay(tapPos);
            // 조사할 물건을 탭한 게 아니고 출입문 가까이 있으면 문을 연다
            bool onTarget = RaycastInteractable(ray, out var tapHit) && DescribeTarget(tapHit.collider) != null;
            if (!onTarget && NearRoomDoor()) { TryOpenRoomPrompt(); return; }
            Interact(ray, "탭");
        }
    }

    void Look(Vector2 delta)
    {
        _yaw += delta.x * lookSensitivity;
        _pitch = Mathf.Clamp(_pitch - delta.y * lookSensitivity, -85f, 85f);
        transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
        _cam.transform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
    }

    void Move(Keyboard kb)
    {
        Vector2 input = Vector2.zero;
        bool run = false;
        if (kb != null && Cursor.lockState == CursorLockMode.Locked)
        {
            if (kb.wKey.isPressed) input.y += 1;
            if (kb.sKey.isPressed) input.y -= 1;
            if (kb.dKey.isPressed) input.x += 1;
            if (kb.aKey.isPressed) input.x -= 1;
            run = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
        }
        Move(input, run);
    }

    // input: x = 오른쪽, y = 앞 (-1 ~ 1)
    void Move(Vector2 input, bool run)
    {
        Vector3 dir = transform.right * input.x + transform.forward * input.y;
        if (dir.sqrMagnitude > 1f) dir.Normalize();

        if (_cc.isGrounded && _verticalVelocity < 0f) _verticalVelocity = -2f;
        _verticalVelocity += gravity * Time.deltaTime;

        Vector3 velocity = dir * (run ? runSpeed : walkSpeed) + Vector3.up * _verticalVelocity;
        Vector3 previousPosition = transform.position;
        _trashContact = null;
        _cc.Move(velocity * Time.deltaTime);
        Vector3 displacement = transform.position - previousPosition;
        displacement.y = 0f;
        _walkingThisFrame = _cc.isGrounded && Vector3.Dot(displacement, dir) > .00001f;

        var previousContact = _previousTrashContact;
        _previousTrashContact = _trashContact;
        if (_trashContact != null && _trashContact != previousContact && !AnyOpen && !AnyJustClosed)
            _trashContact.Open();
    }

    void OnControllerColliderHit(ControllerColliderHit hit)
    {
        var target = hit.collider.GetComponentInParent<DocumentClickTarget>();
        if (target != null && target.OpenOnPlayerContact)
            _trashContact = target;
    }

    static bool ConfirmKeyDown()
    {
        var kb = Keyboard.current;
        return kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame ||
                              kb.eKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame);
    }

    // 조사할 수 있는 물건 (휴대폰·서류·모니터·액자). 서랍·문(Openable)은 따로 본다.
    static bool IsInspectable(Collider c) =>
        c.GetComponentInParent<PhoneClickTarget>() != null || c.GetComponentInParent<DocumentClickTarget>() != null ||
        c.GetComponentInParent<PCClickTarget>() != null || c.GetComponentInParent<PhotoZoom>() != null ||
        c.GetComponentInParent<RFIDUsbTarget>() != null;

    /// <summary>
    /// ray 에 처음 맞은 것을 돌려준다. 단, 열린 서랍의 상자 콜라이더가 먼저 맞았으면
    /// 그 뒤에 있는 서랍 속 물건(서류·휴대폰)을 고른다 — 상자 콜라이더가 서랍 안쪽까지 덮고 있어서
    /// 그냥 두면 서랍 속 서류를 누를 때마다 서랍이 닫혀 버린다.
    /// </summary>
    bool RaycastInteractable(Ray ray, out RaycastHit best)
    {
        int n = Physics.RaycastNonAlloc(ray, _hits, interactDistance, ~0, QueryTriggerInteraction.Ignore);
        if (n == 0) { best = default; return false; }
        System.Array.Sort(_hits, 0, n, _byDistance);
        best = _hits[0];

        var owner = best.collider.GetComponentInParent<Openable>();
        if (owner == null || !owner.isOpen || IsInspectable(best.collider)) return true;
        for (int i = 1; i < n; i++)
        {
            var c = _hits[i].collider;
            if (!c.transform.IsChildOf(owner.transform)) break;   // 서랍 밖의 다른 물체에 가려졌으면 그만
            if (IsInspectable(c)) { best = _hits[i]; break; }
        }
        return true;
    }


    bool IsWithinDeadManPhoneReach(PhoneClickTarget phone)
    {
        Vector3 offset = phone.InteractionPoint - transform.position;
        return offset.x * offset.x + offset.z * offset.z <= DeadManPhoneReach * DeadManPhoneReach;
    }

    bool TryHitDeadManPhone(Ray ray, PhoneClickTarget phone, out RaycastHit hit)
    {
        hit = default;
        return phone && phone.isActiveAndEnabled && IsWithinDeadManPhoneReach(phone) &&
            Physics.Raycast(ray, out hit, interactDistance, ~0, QueryTriggerInteraction.Ignore) &&
            hit.collider.GetComponentInParent<PhoneClickTarget>() == phone;
    }

    string DescribeTarget(Collider c)
    {
        var phone = c.GetComponentInParent<PhoneClickTarget>();
        if (phone)
        {
            if (phone != DeadManPhoneSetup.Target)
                return "휴대폰 보기";
            if (!IsWithinDeadManPhoneReach(phone))
                return null;
            return MobileTouchControls.Active ? "휴대폰 보기" : "휴대폰 보기 [E]";
        }
        if (c.GetComponentInParent<DocumentClickTarget>() != null) return "조사하기";
        var pc = c.GetComponentInParent<PCClickTarget>();
        if (pc != null) return pc.CanPlugUsb ? "USB 꽂기" : "모니터 보기";
        var photo = c.GetComponentInParent<PhotoZoom>();
        if (photo != null && photo.IsOnAirSign) return "방송 표시등 살펴보기";
        if (photo != null) return photo.IsWetHandkerchief ? "젖은 손수건 살펴보기" : "사진 보기";
        if (c.GetComponentInParent<RFIDUsbTarget>() != null) return "USB 챙기기";
        var o = c.GetComponentInParent<Openable>();
        if (o != null) return $"{o.KindName} {(o.isOpen ? "닫기" : "열기")}";
        return null;
    }

    void Aim()
    {
        bool hasAimHit = RaycastInteractable(_cam.ViewportPointToRay(new Vector3(.5f, .5f, 0)), out var hit);
        _aimLabel = hasAimHit ? DescribeTarget(hit.collider) : null;
        var phone = DeadManPhoneSetup.Target;
        var mouse = Mouse.current;
        if (phone && mouse != null && Cursor.lockState != CursorLockMode.Locked && !MobileTouchControls.Active)
        {
            if (TryHitDeadManPhone(_cam.ScreenPointToRay(mouse.position.ReadValue()), phone, out _))
                _aimLabel = "휴대폰 보기 [E]";
            else if (hasAimHit && hit.collider.GetComponentInParent<PhoneClickTarget>() == phone)
                _aimLabel = null;
        }
        _aimAtRoomDoor = false;

        if (_aimLabel == null && _passage != null &&
            _passage.TryGetDestination(transform.position, out _, out _, out var direction))
        {
            _aimAtRoomDoor = true;
            _aimLabel = $"{direction} 이동하기";
        }
    }

    // ray: 마우스는 화면 가운데 조준점, 터치는 탭한 자리
    internal static void PlayInteractionSound(string resource)
    {
        var camera = Camera.main;
        if (camera == null) return;

        var clip = Resources.Load<AudioClip>(resource);
        if (clip != null) AudioSource.PlayClipAtPoint(clip, camera.transform.position, TeamGameSoundSettings.EffectsGain);
    }

    void Interact(Ray ray, string how)
    {
        if (!RaycastInteractable(ray, out var hit))
        {
            Debug.Log($"[Detective] {how} → {interactDistance}m 안에 아무것도 없음");
            return;
        }

        // 휴대폰은 서랍 안(자식)에 있지만 서랍을 여닫지 않고 휴대폰 화면을 연다
        var phone = hit.collider.GetComponentInParent<PhoneClickTarget>();
        if (phone != null)
        {
            if (phone == DeadManPhoneSetup.Target && !IsWithinDeadManPhoneReach(phone))
                return;
            phone.PickUp();
            Debug.Log($"[Detective] {how} → 휴대폰 '{hit.collider.name}' ({hit.distance:F2}m) — 휴대폰 화면을 엽니다", hit.collider);
            return;
        }

        // 단서 서류: 서랍 안에 있어도 서랍을 여닫지 않고 서류를 크게 보여준다
        var doc = hit.collider.GetComponentInParent<DocumentClickTarget>();
        if (doc != null)
        {
            doc.Open();
            Debug.Log($"[Detective] {how} → 서류 '{doc.name}' ({hit.distance:F2}m) — 크게 봅니다", doc);
            return;
        }

        // 공용 PC 모니터: 문자 관리 시스템
        var pc = hit.collider.GetComponentInParent<PCClickTarget>();
        if (pc != null)
        {
            pc.Open();
            Debug.Log($"[Detective] {how} → 모니터 '{pc.name}' ({hit.distance:F2}m) — 문자 관리 시스템을 엽니다", pc);
            return;
        }

        // 액자: 사진을 화면 가득 확대해서 보여준다
        var photo = hit.collider.GetComponentInParent<PhotoZoom>();
        if (photo != null)
        {
            photo.Open();
            Debug.Log($"[Detective] {how} → 액자 '{photo.name}' ({hit.distance:F2}m) — 사진을 확대합니다", photo);
            return;
        }

        // 출입 리더기의 USB: 챙기면 지원되는 PC에서 이동식 디스크로 열어 볼 수 있다
        var usb = hit.collider.GetComponentInParent<RFIDUsbTarget>();
        if (usb != null)
        {
            Debug.Log($"[Detective] {how} → 리더기 USB '{usb.name}' ({hit.distance:F2}m) — {usb.Info.PickupMessage}", usb);
            usb.PickUp();
            return;
        }

        var target = hit.collider.GetComponentInParent<Openable>();
        if (target == null)
        {
            Debug.Log($"[Detective] {how} → '{hit.collider.name}' ({hit.distance:F2}m, 열 수 없음)", hit.collider);
            return;
        }

        target.Toggle();
        Debug.Log($"[Detective] {how} → '{target.name}' ({target.KindName}) {(target.isOpen ? "열림" : "닫힘")} ({hit.distance:F2}m)", target);
    }

    // ───────────────────────── 조준점 ─────────────────────────

    GUIStyle _hintStyle;
    GUIStyle _aimStyle;
    GUIStyle _roomPromptStyle;
    GUIStyle _roomButtonStyle;

    void OnGUI()
    {
        if (AnyOpen || IsDeductionOpen) return;
        if (IsRoomPromptOpen)
        {
            DrawRoomPrompt();
            return;
        }

        if (Cursor.lockState == CursorLockMode.Locked || MobileTouchControls.Active)
        {
            bool onDrawer = _aimLabel != null;
            var rect = DrawInteractionReticle(onDrawer);

            // 조준점 아래 안내 (PC 에서만: 터치는 조준점이 아니라 탭한 자리를 조사하므로 생략)
            // 단, 출입문 안내는 어디를 탭해도 되므로 터치에서도 보여 준다
            if (onDrawer && (!MobileTouchControls.Active || _aimAtRoomDoor))
                DrawInteractionLabel(rect, $"{_aimLabel}  [{(MobileTouchControls.Active ? "탭" : "클릭")}]", ref _aimStyle);
        }
        else
        {
            _hintStyle ??= new GUIStyle(GUI.skin.label) { font = GameFonts.Korean, alignment = TextAnchor.MiddleCenter, fontSize = 18 };
            GUI.Label(new Rect(0, Screen.height * 0.5f - 20, Screen.width, 40), "화면을 클릭하면 다시 조작합니다", _hintStyle);
        }
    }

    internal static Rect DrawInteractionReticle(bool canInteract)
    {
        float size = canInteract ? 8f : 5f;
        var rect = new Rect((Screen.width - size) * .5f, (Screen.height - size) * .5f, size, size);
        Color previousColor = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, .6f);
        GUI.DrawTexture(new Rect(rect.x - 1, rect.y - 1, size + 2, size + 2), Texture2D.whiteTexture);
        GUI.color = canInteract ? new Color(1f, .85f, .2f) : Color.white;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = previousColor;
        return rect;
    }

    internal static void DrawInvestigationLabel(Camera camera, Vector3 position, ref GUIStyle style)
    {
        Vector3 screen = camera.WorldToScreenPoint(position);
        if (screen.z <= 0f) return;

        DrawInteractionLabel(new Rect(screen.x, Screen.height - screen.y, 0f, 0f), "조사[클릭]", ref style, centered: true);
    }

    internal static void DrawInteractionLabel(Rect anchor, string text, ref GUIStyle style, bool centered = false)
    {
        style ??= new GUIStyle(GUI.skin.label) { font = GameFonts.Korean, fontStyle = FontStyle.Bold };
        style.fontSize = Mathf.Max(14, Screen.height / 48);
        style.alignment = centered ? TextAnchor.MiddleCenter : TextAnchor.UpperCenter;
        float top = centered ? anchor.center.y - style.fontSize : anchor.yMax + style.fontSize * .9f;
        var area = new Rect(anchor.center.x - Screen.width * .5f, top, Screen.width, style.fontSize * 2f);
        // 밝은 벽 앞에서도 읽히도록 그림자 먼저
        style.normal.textColor = new Color(0f, 0f, 0f, .8f);
        GUI.Label(new Rect(area.x + 1.5f, area.y + 1.5f, area.width, area.height), text, style);
        style.normal.textColor = new Color(1f, .92f, .6f);
        GUI.Label(area, text, style);
    }

    void DrawRoomPrompt()
    {
        GetRoomPromptLayout(out var panel, out var cancel, out var move);
        Color color = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.75f);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = color;
        GUI.Box(panel, GUIContent.none);

        _roomPromptStyle ??= new GUIStyle(GUI.skin.label)
            { font = GameFonts.Korean, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = true };
        _roomButtonStyle ??= new GUIStyle(GUI.skin.button) { font = GameFonts.Korean };
        _roomPromptStyle.fontSize = Mathf.RoundToInt(panel.width * 0.073f);
        _roomButtonStyle.fontSize = Mathf.RoundToInt(panel.width * 0.046f);
        GUI.Label(new Rect(panel.x, panel.y, panel.width, panel.height * 0.6f), _roomPrompt, _roomPromptStyle);
        bool touch = MobileTouchControls.Active;
        bool cancelClicked = GUI.Button(cancel, touch ? "취소" : "취소 (Esc)", _roomButtonStyle);
        bool moveClicked = GUI.Button(move, touch ? "이동" : "이동 (Enter)", _roomButtonStyle);
        if (!MobileTouchControls.Active && (cancelClicked || moveClicked)) CloseRoomPrompt(moveClicked);
    }

    static void GetRoomPromptLayout(out Rect panel, out Rect cancel, out Rect move)
    {
        float width = Mathf.Min(Screen.width * 0.92f, Mathf.Max(460f, Screen.height * 0.56f));
        float height = Mathf.Min(width * 0.42f, Screen.height * 0.7f);
        panel = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
        float y = panel.y + height * 0.63f;
        cancel = new Rect(panel.x + width * 0.09f, y, width * 0.38f, height * 0.27f);
        move = new Rect(panel.x + width * 0.53f, y, width * 0.38f, height * 0.27f);
    }
}
