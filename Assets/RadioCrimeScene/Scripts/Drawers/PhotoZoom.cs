using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// 액자(사진)를 클릭하면 사진을 화면 가득 확대해서 보여준다. 씬에 배치할 필요 없음.
///  - Play 시 재질 이름이 "Photo_" 로 시작하는 렌더러(예: C_FamilyPhoto 의 Photo_C_Family)를 찾아 자동으로 붙는다
///  - FirstPersonDetective 가 조준점으로 클릭하면 Open() 을 호출한다
///  - 보는 동안에는 이동/시점이 멈추고, 왼쪽 클릭 · Esc · E 로 닫는다
/// </summary>
public class PhotoZoom : MonoBehaviour
{
    static readonly Regex PhotoMaterialName = new Regex(@"^Photo_", RegexOptions.IgnoreCase);
    const string WetHandkerchiefName = "Soheui_WetHandkerchief";
    const string OnAirSignName = "Studio_OnAirSign";
    internal bool IsWetHandkerchief => gameObject.name == WetHandkerchiefName;
    internal bool IsOnAirSign => gameObject.name == OnAirSignName;

    public static PhotoZoom Current { get; private set; }      // 지금 확대해서 보고 있는 사진 (없으면 null)
    public static bool IsOpen => Current != null;
    public static int LastCloseFrame { get; private set; } = -1; // 닫은 그 클릭/Esc 로 다시 열리거나 커서가 풀리지 않게

    /// <summary>방금(이번 또는 지난 프레임) 닫았는지. 이 클릭/Esc 는 다른 동작에 쓰지 않는다.</summary>
    public static bool JustClosed
    {
        get { int d = Time.frameCount - LastCloseFrame; return d >= 0 && d <= 1; }
    }

    // 프로젝트가 Domain Reload 를 끈 상태라 static 값이 이전 Play 에서 그대로 남는다 → Play 시작마다 초기화
    // (안 하면 이전 Play 의 LastCloseFrame 이 새 Play 의 프레임 번호보다 커서 클릭이 전부 막혔음)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Current = null;
        LastCloseFrame = -1;
    }

    [Tooltip("확대해서 보여줄 사진 텍스처 (비어 있으면 Photo_ 재질의 텍스처를 쓴다)")]
    public Texture photo;

    [Tooltip("화면 높이 대비 사진 최대 크기")]
    [Range(0.3f, 1f)] public float screenFill = 0.8f;

    const float AnimTime = 0.22f;

    Renderer _renderer;
    RenderTexture _handkerchiefPreview;
    float _openTime;
    int _openFrame;
    Rect _startRect;
    GUIStyle _hintStyle;

    // ───────────────────────── 자동 세팅 ─────────────────────────

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        // 씬이 여러 개 열려 있으면 모델이 있는 씬이 나중에 로드될 수 있으므로, 로드될 때마다 다시 찾는다
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var scene = SceneManager.GetSceneAt(i);
            if (scene.isLoaded) SetupScene(scene);
        }
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => SetupScene(scene);

    static void SetupScene(Scene scene)
    {
        var roots = scene.GetRootGameObjects();
        foreach (var root in roots)
        {
            if (root.name != OnAirSignName || root.GetComponent<PhotoZoom>()) continue;
            var closeup = Resources.Load<Texture2D>("OnAirEvidence/Studio_OnAirCloseup");
            if (!closeup) continue;
            var collider = root.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, .035f, 0f);
            collider.size = new Vector3(.45f, .075f, .18f);
            root.AddComponent<PhotoZoom>().photo = closeup;
        }

        foreach (var root in roots)
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (r.GetComponent<PhotoZoom>() != null) continue;
            if (r.name == WetHandkerchiefName)
            {
                r.gameObject.AddComponent<PhotoZoom>();
                continue;
            }
            if (scene.path == OpeningSequence.TeamGameScenePath) continue;
            var tex = FindPhotoTexture(r);
            if (tex == null) continue;
            var pz = r.gameObject.AddComponent<PhotoZoom>();
            pz.photo = tex;
            Debug.Log($"[PhotoZoom] '{r.name}' 을(를) 클릭하면 사진 '{tex.name}' 이(가) 확대됩니다.", r);
        }
    }

    static Texture FindPhotoTexture(Renderer r)
    {
        foreach (var m in r.sharedMaterials)
        {
            if (m == null || !PhotoMaterialName.IsMatch(m.name)) continue;
            Texture t = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
            if (t == null) t = m.mainTexture;
            if (t != null) return t;
        }
        return null;
    }

    void Awake() => _renderer = GetComponent<Renderer>();

    void Start()
    {
        // 클릭을 받으려면 콜라이더가 필요하다 (보통 FirstPersonDetective 가 MeshCollider 를 붙여 준다)
        if (GetComponentInChildren<Collider>() == null) gameObject.AddComponent<BoxCollider>();
    }

    void OnDestroy()
    {
        if (Current == this) Current = null;
        if (_handkerchiefPreview != null) Destroy(_handkerchiefPreview);
    }

    // ───────────────────────── 열기 / 닫기 ─────────────────────────

    public void Open()
    {
        if (IsOpen) return;
        if (IsWetHandkerchief && photo == null) CaptureHandkerchief();
        if (photo == null) return;
        FirstPersonDetective.PlayInteractionSound("ItemPickup");
        Current = this;
        string evidenceTitle = gameObject.name switch
        {
            WetHandkerchiefName => "젖은 손수건",
            OnAirSignName => "방송 중 표시등",
            _ => "현장 사진"
        };
        DetectiveNotebook.Record("zoom:" + name, evidenceTitle, images: new[] { photo });
        _openTime = Time.unscaledTime;
        _openFrame = Time.frameCount;
        _startRect = ScreenRectOfObject();
        if (FirstPersonDetective.Instance != null) FirstPersonDetective.Instance.enabled = false; // 보는 동안 이동/시점 정지
    }

    void CaptureHandkerchief()
    {
        Bounds bounds = _renderer.bounds;
        var previewCamera = new GameObject("Handkerchief preview camera").AddComponent<Camera>();
        previewCamera.enabled = false;
        previewCamera.clearFlags = CameraClearFlags.SolidColor;
        previewCamera.backgroundColor = new Color32(40, 36, 32, 255);
        previewCamera.orthographic = true;
        previewCamera.aspect = 1f;
        previewCamera.orthographicSize = Mathf.Max(bounds.extents.x, bounds.extents.z, .025f) * 1.35f;
        previewCamera.nearClipPlane = .01f;
        previewCamera.farClipPlane = bounds.size.y + .25f;
        previewCamera.transform.SetPositionAndRotation(
            new Vector3(bounds.center.x, bounds.max.y + .15f, bounds.center.z),
            Quaternion.Euler(90f, 0f, 0f));

        var preview = new RenderTexture(768, 768, 24) { name = "Wet handkerchief close-up" };
        var request = new UniversalRenderPipeline.SingleCameraRequest { destination = preview };
        if (RenderPipeline.SupportsRenderRequest(previewCamera, request))
        {
            RenderPipeline.SubmitRenderRequest(previewCamera, request);
            _handkerchiefPreview = preview;
            photo = preview;
        }
        else
        {
            Destroy(preview);
        }
        Destroy(previewCamera.gameObject);
    }

    public void Close()
    {
        if (Current != this) return;
        Current = null;
        LastCloseFrame = Time.frameCount;
        if (FirstPersonDetective.Instance != null) FirstPersonDetective.Instance.enabled = true;
    }

    void Update()
    {
        if (Current != this || Time.frameCount == _openFrame) return; // 연 그 클릭으로 바로 닫히지 않게
        if (PhoneInput.ClickDown() || PhoneInput.EscDown() || EKeyDown()) Close();
    }

    static bool EKeyDown()
    {
#if ENABLE_INPUT_SYSTEM
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null) return kb.eKey.wasPressedThisFrame;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.E);
#else
        return false;
#endif
    }

    // 확대 애니메이션 시작점: 액자가 화면에 보이던 자리 (GUI 좌표, 위가 0)
    Rect ScreenRectOfObject()
    {
        var cam = Camera.main;
        Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        if (cam != null)
        {
            Vector3 worldCenter = _renderer ? _renderer.bounds.center : transform.position;
            Vector3 sp = cam.WorldToScreenPoint(worldCenter);
            if (sp.z > 0f) center = new Vector2(sp.x, Screen.height - sp.y);
        }
        return new Rect(center.x - 20f, center.y - 15f, 40f, 30f);
    }

    // ───────────────────────── 화면 ─────────────────────────

    void OnGUI()
    {
        if (Current != this) return;

        float t = Mathf.Clamp01((Time.unscaledTime - _openTime) / AnimTime);
        float e = 1f - (1f - t) * (1f - t) * (1f - t); // ease-out

        // 어두운 배경
        GUI.depth = -100;
        GUI.color = new Color(0f, 0f, 0f, 0.8f * e);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);

        // 사진 비율을 유지한 최종 크기
        float aspect = photo.height > 0 ? (float)photo.width / photo.height : 1f;
        float h = Screen.height * screenFill;
        float w = h * aspect;
        float maxW = Screen.width * 0.92f;
        if (w > maxW) { w = maxW; h = w / aspect; }
        var target = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);

        var rect = new Rect(
            Mathf.Lerp(_startRect.x, target.x, e), Mathf.Lerp(_startRect.y, target.y, e),
            Mathf.Lerp(_startRect.width, target.width, e), Mathf.Lerp(_startRect.height, target.height, e));

        // 흰 테두리 (인화지 느낌) + 사진
        float border = Mathf.Max(4f, rect.height * 0.025f);
        GUI.color = new Color(0.95f, 0.94f, 0.9f, e);
        GUI.DrawTexture(new Rect(rect.x - border, rect.y - border, rect.width + border * 2, rect.height + border * 2), Texture2D.whiteTexture);
        GUI.color = new Color(1f, 1f, 1f, Mathf.Max(e, 0.3f));
        GUI.DrawTexture(rect, photo, ScaleMode.StretchToFill);

        GUI.color = new Color(1f, 1f, 1f, 0.75f * e);
        _hintStyle ??= new GUIStyle(GUI.skin.label) { font = GameFonts.Korean, alignment = TextAnchor.MiddleCenter };
        _hintStyle.fontSize = Mathf.Max(14, Screen.height / 45);
        float hintH = _hintStyle.fontSize * 2f;
        GUI.Label(new Rect(0, Screen.height - hintH * 1.5f, Screen.width, hintH), MobileTouchControls.Active ? "화면을 탭하면 닫힙니다" : "클릭 · Esc · E 로 닫기", _hintStyle);
        GUI.color = Color.white;
    }
}
