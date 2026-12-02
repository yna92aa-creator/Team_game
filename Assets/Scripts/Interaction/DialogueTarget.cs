using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 사람을 누르면 카메라가 그 사람 쪽으로 다가가 바라보고, 화면 아래에 대화 상자가 뜹니다.
/// 대화 상자(또는 확인 버튼)를 누르면 원래 시점으로 돌아갑니다.
/// </summary>
public class DialogueTarget : MonoBehaviour, IInteractable
{
    [SerializeField] string speaker = "학생";
    [TextArea(2, 6)] [SerializeField] string line = "";
    [Tooltip("카메라가 바라볼 높이 (사람 발밑 기준, m)")]
    [SerializeField] float lookHeight = 0.9f;
    [Tooltip("사람에게서 카메라까지 거리 (m)")]
    [SerializeField] float viewDistance = 1.5f;
    [SerializeField] float moveTime = 0.45f;

    public static bool IsTalking { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { IsTalking = false; }

    GameObject ui;
    Transform cam, camParent;
    Vector3 camLocalPos; Quaternion camLocalRot;
    FirstPersonWalker walker; Canvas controls;
    bool busy;

    public void Interact()
    {
        if (IsTalking || busy || PhotoViewer.IsShowing || MailApp.IsOpen) return;
        var c = Camera.main; if (c == null) return;
        StartCoroutine(Talk(c.transform));
    }

    IEnumerator Talk(Transform c)
    {
        busy = true; IsTalking = true;
        cam = c; camParent = c.parent; camLocalPos = c.localPosition; camLocalRot = c.localRotation;
        walker = FindFirstObjectByType<FirstPersonWalker>(); if (walker != null) walker.enabled = false;
        var joy = FindFirstObjectByType<VirtualJoystick>(FindObjectsInactive.Include);
        controls = joy != null ? joy.GetComponentInParent<Canvas>(true)?.rootCanvas : null;
        if (controls != null) controls.enabled = false;

        // 사람 쪽 목표 위치: 지금 카메라가 있는 방향에서 viewDistance 만큼 떨어진 눈높이
        var b = GetBounds();
        Vector3 focus = new Vector3(b.center.x, b.min.y + lookHeight, b.center.z);
        Vector3 dir = cam.position - focus; dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) dir = -transform.forward;
        Vector3 targetPos = focus + dir.normalized * viewDistance + Vector3.up * 0.25f;
        Quaternion targetRot = Quaternion.LookRotation(focus - targetPos);

        Vector3 p0 = cam.position; Quaternion r0 = cam.rotation;
        cam.SetParent(null, true);
        yield return Move(p0, r0, targetPos, targetRot);
        ShowUI();
        DetectiveNotebook.RecordTestimony("testimony:" + name, speaker, line, c.GetComponent<Camera>());
        PlayDialogueSound();
        busy = false;
    }

    Bounds GetBounds()
    {
        var rs = GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(transform.position, Vector3.one);
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b;
    }

    IEnumerator Move(Vector3 p0, Quaternion r0, Vector3 p1, Quaternion r1)
    {
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / Mathf.Max(0.01f, moveTime))
        {
            float k = Mathf.SmoothStep(0f, 1f, t);
            cam.SetPositionAndRotation(Vector3.Lerp(p0, p1, k), Quaternion.Slerp(r0, r1, k));
            yield return null;
        }
        cam.SetPositionAndRotation(p1, r1);
    }

    void Close()
    {
        if (busy || !IsTalking) return;
        PlayDialogueSound();
        StartCoroutine(Back());
    }

    void PlayDialogueSound()
    {
        if (gameObject.scene.path == OpeningSequence.TeamGameScenePath)
            FirstPersonDetective.PlayInteractionSound(OpeningSequence.DialogueButtonPath);
    }

    IEnumerator Back()
    {
        busy = true;
        if (ui != null) Destroy(ui);
        Vector3 p0 = cam.position; Quaternion r0 = cam.rotation;
        Vector3 p1 = camParent != null ? camParent.TransformPoint(camLocalPos) : camLocalPos;
        Quaternion r1 = camParent != null ? camParent.rotation * camLocalRot : camLocalRot;
        yield return Move(p0, r0, p1, r1);
        cam.SetParent(camParent, true);
        cam.localPosition = camLocalPos; cam.localRotation = camLocalRot;
        var look = FindFirstObjectByType<TouchLookArea>(); if (look != null) look.ConsumeDelta();
        if (controls != null) controls.enabled = true;
        if (walker != null) walker.enabled = true;
        busy = false; IsTalking = false;
    }

    // ── 대화 상자 (참고 그림: 검은 반투명 상자 + 금색 얇은 테두리, 위에 금색 이름, 흰 대사, 오른쪽 아래 [확인]) ──
    void ShowUI()
    {
        ui = new GameObject("DialogueUI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = ui.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 400; canvas.pixelPerfect = true;
        var sc = ui.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 1f;
        if (FindFirstObjectByType<EventSystem>() == null) new GameObject("EventSystem", typeof(EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));

        Font font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR", "NanumGothic" }, 32);
        Color gold = new Color32(201, 162, 98, 255);

        // 화면 전체 클릭 막기(투명) → 아무 데나 눌러도 닫힘
        var block = Rect(ui.transform, "Block", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var bimg = block.gameObject.AddComponent<Image>(); bimg.color = new Color(0, 0, 0, 0);
        block.gameObject.AddComponent<Button>().onClick.AddListener(Close);

        const float w = 1640f, h = 250f;
        var box = Rect(ui.transform, "Box", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-w / 2f, 36f), new Vector2(w / 2f, 36f + h));
        box.gameObject.AddComponent<Image>().color = gold;   // 테두리
        var inner = Rect(box, "Inner", Vector2.zero, Vector2.one, new Vector2(2f, 2f), new Vector2(-2f, -2f));
        inner.gameObject.AddComponent<Image>().color = new Color32(14, 13, 14, 238);
        box.gameObject.AddComponent<Button>().onClick.AddListener(Close);

        Label(inner, speaker, font, 24, gold, new Vector2(30f, -16f), new Vector2(600f, 34f), TextAnchor.MiddleLeft);
        Label(inner, line, font, 34, new Color32(240, 238, 232, 255), new Vector2(30f, -60f), new Vector2(w - 60f, 120f), TextAnchor.UpperLeft);

        var btn = Rect(inner, "OK", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-230f, 22f), new Vector2(-30f, 72f));
        btn.gameObject.AddComponent<Image>().color = gold;
        var bin = Rect(btn, "In", Vector2.zero, Vector2.one, new Vector2(2f, 2f), new Vector2(-2f, -2f));
        bin.gameObject.AddComponent<Image>().color = new Color32(14, 13, 14, 255);
        btn.gameObject.AddComponent<Button>().onClick.AddListener(Close);
        var ok = Label(bin, "확인", font, 26, gold, Vector2.zero, Vector2.zero, TextAnchor.MiddleCenter);
        var okr = ok.rectTransform; okr.anchorMin = Vector2.zero; okr.anchorMax = Vector2.one; okr.pivot = new Vector2(0.5f, 0.5f); okr.offsetMin = okr.offsetMax = Vector2.zero;
        ok.alignByGeometry = true;   // 글자 실제 모양 기준으로 칸 정중앙에
    }

    static RectTransform Rect(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false); rt.anchorMin = aMin; rt.anchorMax = aMax; rt.offsetMin = oMin; rt.offsetMax = oMax;
        return rt;
    }

    static Text Label(Transform parent, string s, Font f, int size, Color c, Vector2 pos, Vector2 sz, TextAnchor a)
    {
        var rt = new GameObject("Text", typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false); rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = pos; rt.sizeDelta = sz;
        var t = rt.gameObject.AddComponent<Text>();
        t.font = f; t.text = s; t.fontSize = size; t.color = c; t.alignment = a; t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; t.lineSpacing = 1.45f;
        return t;
    }
}
