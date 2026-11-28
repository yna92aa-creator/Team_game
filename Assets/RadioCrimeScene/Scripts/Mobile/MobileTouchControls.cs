using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

/// <summary>
/// 휴대폰(터치 화면)용 조작. 기존 PC 조작(키보드·마우스)은 그대로 두고 터치 조작을 더한다.
/// FirstPersonDetective 가 자동으로 붙인다.
///  - 왼쪽 아래 고정 조이스틱: 누르고 끌어서 이동 (끝까지 밀면 달리기)
///  - 화면 오른쪽 드래그: 1인칭 시점 회전
///  - 짧게 터치: 그 자리의 서랍·액자·휴대폰 조사 (드래그로 회전한 손가락은 조사하지 않음)
///  - 멀티터치: 이동 · 회전 · 조사를 서로 다른 손가락으로 동시에 할 수 있다
///  - UI(휴대폰 화면 등) 위에서 시작한 터치는 무시한다 → UI 를 만질 때 카메라가 돌지 않음
/// 켜지는 때: 휴대폰·태블릿(또는 Device Simulator)에서는 항상.
/// 에디터에서는 F2 로 "터치 미리보기"를 켜고 끈다 (마우스가 손가락처럼 동작, 다음 Play 에도 유지).
/// </summary>
[DefaultExecutionOrder(-50)] // FirstPersonDetective.Update 보다 먼저 입력을 모아 둔다
public class MobileTouchControls : MonoBehaviour
{
    public static MobileTouchControls Instance { get; private set; }

    /// <summary>터치 조작을 쓰는 중인지 (휴대폰이거나, 에디터 미리보기를 켰을 때)</summary>
    public static bool Active => Instance != null && Instance._active;

    const string PreviewPrefKey = "MobileTouchControls.EditorPreview";

    [Tooltip("에디터에서 마우스를 손가락처럼 써서 터치 조작을 미리 본다 (F2 로도 켜고 끔, 다음 Play 에도 유지)")]
    public bool simulateInEditor;

    [Header("조이스틱 (왼쪽 아래)")]
    [Tooltip("조이스틱 크기 (화면 높이 대비 반지름)")]
    [Range(0.06f, 0.2f)] public float joystickSize = 0.12f;
    [Tooltip("화면 왼쪽·아래 가장자리에서 떨어진 정도 (화면 높이 대비)")]
    [Range(0f, 0.2f)] public float joystickMargin = 0.07f;
    [Tooltip("조이스틱을 이 비율 이상 밀면 달리기")]
    [Range(0.5f, 1f)] public float runThreshold = 0.9f;

    [Header("시점 회전")]
    [Tooltip("이 비율보다 오른쪽에서 끌어야 시점이 돈다 (0.5 = 화면 오른쪽 절반)")]
    [Range(0.2f, 0.8f)] public float lookAreaStart = 0.4f;
    [Tooltip("1080p 화면 기준, 손가락 1픽셀당 회전 각도")]
    public float lookSensitivity = 0.15f;

    // FirstPersonDetective 가 매 프레임 읽어 가는 값
    public Vector2 MoveInput { get; private set; }   // -1 ~ 1 (y = 앞)
    public bool Run => MoveInput.magnitude >= runThreshold;

    // 조이스틱이 아닌 손가락 하나하나 (탭인지 드래그인지 판단)
    class Finger
    {
        public Vector2 start;
        public float startTime;
        public bool moved;    // 탭 허용 범위를 넘게 움직였으면 드래그 → 조사하지 않음
        public bool overUI;   // UI 위에서 시작한 터치 → 아무것도 하지 않음
    }

    readonly Dictionary<int, Finger> _fingers = new Dictionary<int, Finger>();
    readonly List<Vector2> _taps = new List<Vector2>();
    bool _active, _simulating, _wasControlling;
    int _moveId = -1, _lookId = -1;
    Vector2 _moveCurrent, _lookDelta;
    double _controlSince;   // 1인칭 조작이 (다시) 켜진 시각. 그 전에 시작된 터치는 무시
    Texture2D _circle;
    GUIStyle _hintStyle;
    float _hintUntil;
    static readonly List<RaycastResult> _uiHits = new List<RaycastResult>();

    const float TapMaxTime = 0.35f;
    float TapSlop => Screen.height * 0.025f;   // 이만큼 이상 움직이면 탭이 아니라 드래그
    float JoystickRadius => Screen.height * joystickSize;

    // 조이스틱 가운데 (화면 좌표, 아래가 0): 왼쪽 아래에 고정
    Vector2 JoystickCenter
    {
        get
        {
            float m = Screen.height * joystickMargin, r = JoystickRadius;
            return new Vector2(m + r, m + r);
        }
    }

    // 이 안을 누르면 조이스틱 (테두리보다 조금 넓게 잡아 손가락이 살짝 빗나가도 되게)
    bool InJoystick(Vector2 pos) => (pos - JoystickCenter).magnitude <= JoystickRadius * 1.25f;

    void Awake()
    {
        Instance = this;
        if (Application.isEditor) simulateInEditor = PlayerPrefs.GetInt(PreviewPrefKey, 0) == 1;
        if (Application.isMobilePlatform)
        {
            // 가로 화면으로만 돌아가게, 30fps 기본값 대신 60fps
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.orientation = ScreenOrientation.AutoRotation;
            Application.targetFrameRate = 60;
        }
    }

    void OnEnable() => EnhancedTouchSupport.Enable();

    void OnDisable()
    {
        SetSimulation(false);
        EnhancedTouchSupport.Disable();
        ResetTouches();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void SetSimulation(bool on)
    {
        if (on == _simulating) return;
        _simulating = on;
        if (on) TouchSimulation.Enable(); else TouchSimulation.Disable();
    }

    void ResetTouches()
    {
        _fingers.Clear();
        _taps.Clear();
        _moveId = _lookId = -1;
        MoveInput = Vector2.zero;
        _lookDelta = Vector2.zero;
    }

    // ───────────────────────── FirstPersonDetective 가 쓰는 함수 ─────────────────────────

    /// <summary>이번 프레임에 회전용 손가락으로 끈 만큼 (마우스 delta 와 같은 단위로 맞춰 줌)</summary>
    public Vector2 ConsumeLook()
    {
        var d = _lookDelta * (lookSensitivity / 0.1f) * (1080f / Mathf.Max(1, Screen.height));
        _lookDelta = Vector2.zero;
        return d;
    }

    /// <summary>짧게 터치한 위치를 하나씩 꺼낸다 (여러 손가락으로 동시에 탭했을 수 있음)</summary>
    public bool ConsumeTap(out Vector2 screenPos)
    {
        if (_taps.Count == 0) { screenPos = default; return false; }
        screenPos = _taps[0];
        _taps.RemoveAt(0);
        return true;
    }

    // ───────────────────────── 터치 읽기 ─────────────────────────

    void Update()
    {
        if (Application.isEditor && WasF2Pressed())
        {
            simulateInEditor = !simulateInEditor;
            PlayerPrefs.SetInt(PreviewPrefKey, simulateInEditor ? 1 : 0);
            _hintUntil = Time.unscaledTime + 2f;
            Debug.Log($"[MobileTouchControls] 에디터 터치 미리보기 {(simulateInEditor ? "켬 — 마우스가 손가락처럼 동작" : "끔 — PC 조작")} (F2)");
        }
        SetSimulation(Application.isEditor && simulateInEditor);
        _active = Application.isMobilePlatform || _simulating;

        // 휴대폰 화면·확대 사진이 열려 있으면 1인칭 조작이 꺼져 있다 → 터치는 그쪽 UI 가 받는다
        var det = FirstPersonDetective.Instance;
        bool controlling = _active && det != null && det.isActiveAndEnabled && !det.IsDeductionOpen;
        if (controlling && !_wasControlling) _controlSince = Time.realtimeSinceStartupAsDouble;
        _wasControlling = controlling;
        if (!controlling) { ResetTouches(); return; }

        foreach (var t in Touch.activeTouches)
        {
            int id = t.touchId;
            Vector2 pos = t.screenPosition;
            bool known = id == _moveId || _fingers.ContainsKey(id);

            if (!known)
            {
                // 1인칭 조작이 켜지기 전에 시작된 터치 (예: 휴대폰 화면을 닫은 손가락) 는 끝까지 무시
                if (t.startTime < _controlSince) continue;
                if (IsOverUI(pos)) { _fingers[id] = new Finger { overUI = true }; continue; }
                if (InJoystick(pos) && _moveId < 0)
                {
                    _moveId = id;
                    _moveCurrent = pos;
                }
                else
                {
                    _fingers[id] = new Finger { start = pos, startTime = Time.unscaledTime };
                }
                // 누르고 같은 프레임에 뗀 아주 짧은 탭은 아래 Ended 처리로 바로 이어진다
            }

            if (id == _moveId)
            {
                _moveCurrent = pos;
                MoveInput = Vector2.ClampMagnitude((pos - JoystickCenter) / JoystickRadius, 1f);
                if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
                {
                    _moveId = -1;
                    MoveInput = Vector2.zero;
                }
                continue;
            }

            var f = _fingers[id];
            if (f.overUI)
            {
                if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) _fingers.Remove(id);
                continue;
            }

            if (!f.moved && (pos - f.start).magnitude > TapSlop)
            {
                f.moved = true;
                // 화면 오른쪽에서 끌기 시작했고 회전 중인 손가락이 없으면 이 손가락이 시점을 돌린다
                if (_lookId < 0 && f.start.x >= Screen.width * lookAreaStart) _lookId = id;
            }
            if (id == _lookId && t.phase == TouchPhase.Moved) _lookDelta += t.delta;

            if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
            {
                // 움직이지 않고 짧게 뗀 손가락만 조사 (회전하던 손가락은 조사하지 않음)
                if (t.phase == TouchPhase.Ended && !f.moved && Time.unscaledTime - f.startTime <= TapMaxTime)
                    _taps.Add(pos);
                if (id == _lookId) _lookId = -1;
                _fingers.Remove(id);
            }
        }
    }

    // UI(휴대폰 화면 등 uGUI) 위를 눌렀는지
    static bool IsOverUI(Vector2 screenPos)
    {
        var es = EventSystem.current;
        if (es == null) return false;
        var data = new PointerEventData(es) { position = screenPos };
        _uiHits.Clear();
        es.RaycastAll(data, _uiHits);
        return _uiHits.Count > 0;
    }

    static bool WasF2Pressed()
    {
        var kb = UnityEngine.InputSystem.Keyboard.current;
        return kb != null && kb.f2Key.wasPressedThisFrame;
    }

    // ───────────────────────── 조이스틱 그리기 ─────────────────────────

    void OnGUI()
    {
        if (Time.unscaledTime < _hintUntil)
        {
            _hintStyle ??= new GUIStyle(GUI.skin.label) { font = GameFonts.Korean, alignment = TextAnchor.UpperCenter };
            _hintStyle.fontSize = Mathf.Max(14, Screen.height / 40);
            GUI.Label(new Rect(0, Screen.height * 0.04f, Screen.width, Screen.height * 0.1f),
                      simulateInEditor ? "터치 미리보기 켬 (F2)" : "터치 미리보기 끔 — PC 조작 (F2)", _hintStyle);
        }

        var det = FirstPersonDetective.Instance;
        if (!_active || det == null || !det.isActiveAndEnabled || det.IsRoomPromptOpen || det.IsDeductionOpen) return;
        _circle ??= MakeCircle(128);

        float r = JoystickRadius;
        Vector2 origin = JoystickCenter;
        bool pressed = _moveId >= 0;
        Vector2 knob = pressed ? origin + Vector2.ClampMagnitude(_moveCurrent - origin, r) : origin;

        // GUI 좌표는 위가 0 이라 y 를 뒤집는다
        Vector2 o = new Vector2(origin.x, Screen.height - origin.y);
        Vector2 k = new Vector2(knob.x, Screen.height - knob.y);
        float outline = Mathf.Max(2f, r * 0.04f);
        // 바깥 원: 어두운 테두리 + 반투명 흰 판 (밝은 배경·어두운 배경 어디서나 보이게)
        GUI.color = new Color(0f, 0f, 0f, 0.35f);
        GUI.DrawTexture(new Rect(o.x - r - outline, o.y - r - outline, (r + outline) * 2, (r + outline) * 2), _circle);
        GUI.color = new Color(1f, 1f, 1f, pressed ? 0.35f : 0.25f);
        GUI.DrawTexture(new Rect(o.x - r, o.y - r, r * 2, r * 2), _circle);
        // 손잡이
        float kr = r * 0.45f;
        GUI.color = new Color(0f, 0f, 0f, 0.4f);
        GUI.DrawTexture(new Rect(k.x - kr - outline, k.y - kr - outline, (kr + outline) * 2, (kr + outline) * 2), _circle);
        GUI.color = new Color(1f, 1f, 1f, pressed ? 0.9f : 0.7f);
        GUI.DrawTexture(new Rect(k.x - kr, k.y - kr, kr * 2, kr * 2), _circle);
        GUI.color = Color.white;
    }

    static Texture2D MakeCircle(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[size * size];
        float c = size * 0.5f, rad = c - 1f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(c, c));
                px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(rad - d + 0.5f) * 255));
            }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }
}
