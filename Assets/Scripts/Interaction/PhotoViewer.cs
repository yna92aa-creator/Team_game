using System.Collections;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// 액자·앨범 같은 물건을 누르면 안에 있는 사진을 화면 가운데에 크게 보여 줍니다.
/// 사진 바깥을 누르면(또는 ESC/뒤로가기) 닫히고 원래 시점으로 돌아갑니다.
/// 콜라이더가 있는 물건에 붙이세요. 사진을 비워 두면 물건의 재질에서 사진을 자동으로 찾습니다.
/// </summary>
public partial class PhotoViewer : MonoBehaviour, IInteractable
{
    [Tooltip("보여 줄 사진. 비워 두면 아래 재질 이름으로 이 물건에서 찾아 씁니다")]
    [SerializeField] Texture photo;
    [SerializeField] Texture secondPhoto;
    [SerializeField] bool overlapPhotos;
    [Tooltip("겹친 두 사진을 같은 크기로, 뒤 사진은 위 오른쪽에 시계 반대 방향으로 기울여 배치 (CCTV)")]
    [SerializeField] bool tiltedOverlap;
    [Tooltip("사진에 곱할 색. 회색으로 낮추면 사진이 어두워짐 (흰색 = 원본)")]
    [SerializeField] Color photoTint = Color.white;
    [SerializeField] SlidingDrawer sourceDrawer;
    [SerializeField] bool unfoldCover;
    [Tooltip("멀리서도 눌러 볼 수 있는 벽 안내문 등에 사용")]
    [SerializeField] bool allowDistantTap;
    public bool AllowDistantTap => allowDistantTap;
    internal string HintPlace => tiltedOverlap ? "CCTV 사진이 놓인 곳" :
        sourceDrawer ? "서랍 안" : allowDistantTap ? "벽" : "주변";
    internal string HintDescription => tiltedOverlap ? "비교해 볼 만한 사진이" :
        captureFromCamera || isolatedFlat ? "날짜를 확인할 만한 달력이" :
        inspectionMaterial != null ? "살펴볼 만한 가방이" :
        allowDistantTap ? "읽어 볼 만한 안내문이" : "살펴볼 만한 사진이";
    [Tooltip("사진을 찾을 재질 이름 (앞부분만 같아도 됨)")]
    [SerializeField] string photoMaterial = "Desk_Photo_Mat";
    [Tooltip("사진이 화면에서 차지할 최대 비율")]
    [SerializeField, Range(0.3f, 0.95f)] float maxScreenFraction = 0.8f;
    [Tooltip("사진 둘레 흰 테두리 두께 (사진 크기 대비)")]
    [SerializeField, Range(0f, 0.1f)] float borderFraction = 0.035f;
    [SerializeField] float fadeTime = 0.15f;

    [Header("촬영해서 보여 주기 (달력처럼 이미지 한 장이 아닌 물건)")]
    [Tooltip("켜면 누르는 순간 물건 앞면을 카메라로 찍어서 그 사진을 보여 줍니다")]
    [SerializeField] bool captureFromCamera = false;
    [Tooltip("물건 가운데에서 촬영 카메라까지의 위치 (월드 기준, m)")]
    [SerializeField] Vector3 captureCameraOffset = new Vector3(-0.5f, 0.15f, 0f);
    [Tooltip("촬영 화각 (작을수록 크게 찍힘)")]
    [SerializeField] float captureFov = 30f;
    [Tooltip("촬영 해상도 (가로, 세로)")]
    [SerializeField] Vector2Int captureSize = new Vector2Int(1500, 1000);
    RenderTexture captured;

    [Header("물건만 정면 2D로 (달력 등)")]
    [Tooltip("켜면 배경 없이 이 물건만, 앞면에 수직인 방향에서 원근 없이 평평하게 찍고 테두리에 딱 맞게 자릅니다")]
    [SerializeField] bool isolatedFlat = false;
    [Tooltip("앞면을 알아낼 재질 이름 (그 면이 향하는 쪽에서 찍음)")]
    [SerializeField] string faceMaterial = "Calendar_Handwriting_Ink";
    [Tooltip("그림의 세로 해상도 (가로는 물건 비율에 맞춰 자동)")]
    [SerializeField] int flatHeight = 1400;
    [Tooltip("흰 테두리 카드 없이 그림만 보여 줄지")]
    [SerializeField] bool showCard = true;
    [SerializeField] string hiddenMaterial;
    [SerializeField] bool angleFromCover;
    [Tooltip("확대 화면에서만 정면을 비추는 보조 조명 밝기")]
    [SerializeField, Min(0f)] float previewFillIntensity;
    [SerializeField] bool limitToTextureSize;
    const int CaptureLayer = 31;   // 촬영할 때만 잠깐 쓰는 빈 레이어

    public static bool IsShowing { get; private set; }

    GameObject root;
    CanvasGroup group;
    RectTransform card, photoRt;
    RectTransform secondPhotoRt;
    FirstPersonWalker lockedWalker;
    Canvas lockedControls;
    bool busy;
    bool secondPhotoInFront;
    Material inspectionMaterial;

    internal void SetInspectionTexture(Texture texture, Shader shader = null)
    {
        photo = texture;
        if (shader != null) inspectionMaterial = new Material(shader);
        showCard = false;
        borderFraction = 0f;
    }

    public void Interact()
    {
        if (!Application.isPlaying || IsShowing || busy || MailApp.IsOpen) return;
        if (sourceDrawer != null && !sourceDrawer.IsOpen)
        {
            sourceDrawer.Interact();
            return;
        }
        OpenPhoto();
    }

    void OpenPhoto()
    {
        if (!isActiveAndEnabled || IsShowing || busy || MailApp.IsOpen) return;
        if (isolatedFlat) photo = CaptureFlat();
        else if (captureFromCamera) photo = Capture();
        else if (photo == null) photo = FindPhoto();
        if (photo == null) return;
        if (gameObject.scene.path == OpeningSequence.TeamGameScenePath)
            FirstPersonDetective.PlayInteractionSound("ItemPickup");
        if (root == null) Build();
        photoRt.GetComponent<RawImage>().texture = photo;
        secondPhotoInFront = false;
        StartCoroutine(Show(true));
    }

    /// <summary>
    /// 이 물건만, 앞면에 수직인 방향에서 원근 없이(직교 카메라) 찍어 2D 그림처럼 만듦.
    /// 배경은 투명, 물건 테두리에 딱 맞게 잘림.
    /// </summary>
    Texture CaptureFlat()
    {
        var mr = GetComponent<MeshRenderer>();
        var col = GetComponent<MeshCollider>();
        Mesh mesh = col != null ? col.sharedMesh : null;                 // 원본 메시 (정적 합치기와 무관)
        if (mr == null || mesh == null || !mesh.isReadable) return Capture();
        var l2w = transform.localToWorldMatrix;
        var verts = mesh.vertices;
        var uv = angleFromCover ? mesh.uv : null;
        Vector3 coverUp = Vector3.zero, coverRight = Vector3.zero;

        // 1) 앞면 방향: 지정 재질 면들의 평균 법선
        Vector3 normal = Vector3.zero;
        var mats = mr.sharedMaterials;
        for (int s = 0; s < Mathf.Min(mats.Length, mesh.subMeshCount); s++)
        {
            if (mats[s] == null || !mats[s].name.StartsWith(faceMaterial)) continue;
            var idx = mesh.GetIndices(s);
            for (int i = 0; i + 2 < idx.Length; i += 3)
            {
                Vector3 a = l2w.MultiplyPoint3x4(verts[idx[i]]), b = l2w.MultiplyPoint3x4(verts[idx[i + 1]]), c = l2w.MultiplyPoint3x4(verts[idx[i + 2]]);
                normal += Vector3.Cross(b - a, c - a);   // 넓이만큼 가중
                if (!angleFromCover || uv.Length != verts.Length) continue;
                Vector2 ab = uv[idx[i + 1]] - uv[idx[i]], ac = uv[idx[i + 2]] - uv[idx[i]];
                float determinant = ab.x * ac.y - ab.y * ac.x;
                if (Mathf.Abs(determinant) < 1e-6f) continue;
                coverRight += ((b - a) * ac.y - (c - a) * ab.y) / determinant;
                coverUp += ((c - a) * ab.x - (b - a) * ac.x) / determinant;
            }
        }
        if (normal.sqrMagnitude < 1e-10f) normal = -captureCameraOffset;   // 못 찾으면 설정한 방향 사용
        normal.Normalize();
        if (Vector3.Dot(normal, captureCameraOffset) < 0f) normal = -normal;   // 사람이 보는 쪽을 향하게

        Vector3 up = Vector3.ProjectOnPlane(Vector3.up, normal);
        if (up.sqrMagnitude < 1e-6f) up = Vector3.ProjectOnPlane(Vector3.forward, normal);
        if (coverUp.sqrMagnitude > 1e-8f && coverRight.sqrMagnitude > 1e-8f)
        {
            up = coverUp.normalized;
            normal = (normal - up * 0.32f - coverRight.normalized * 0.23f).normalized;
            up = Quaternion.AngleAxis(9f, normal) * up;
        }
        var rot = Quaternion.LookRotation(-normal, up.normalized);

        // 2) 물건 전체를 카메라 평면에 투영해 딱 맞는 범위 계산
        var inv = Quaternion.Inverse(rot);
        Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
        Vector3 center = mr.bounds.center;
        Mesh previewMesh = Instantiate(mesh);
        for (int slot = 0; slot < mesh.subMeshCount; slot++)
        {
            if (!string.IsNullOrEmpty(hiddenMaterial) && slot < mats.Length &&
                mats[slot] != null && mats[slot].name == hiddenMaterial)
            {
                previewMesh.SetIndices(System.Array.Empty<int>(), mesh.GetTopology(slot), slot, false);
                continue;
            }
            foreach (int vertex in mesh.GetIndices(slot))
            {
                Vector3 p = inv * (l2w.MultiplyPoint3x4(verts[vertex]) - center);
                min = Vector2.Min(min, p); max = Vector2.Max(max, p);
            }
        }
        Vector2 size = (max - min) * 1.03f;                                  // 가장자리 살짝 여유
        Vector2 mid = (max + min) * 0.5f;
        float aspect = size.x / Mathf.Max(0.0001f, size.y);
        int h = Mathf.Clamp(flatHeight, 256, 4096), w = Mathf.Clamp(Mathf.RoundToInt(h * aspect), 64, 4096);

        if (captured == null || captured.width != w || captured.height != h)
        {
            if (captured != null) captured.Release();
            captured = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1, name = "FlatCapture_" + name };   // URP에서 다중 샘플 캔버스는 렌더 오류를 일으켜 끈다
        }

        // 3) 이 물건만 보이게 잠깐 다른 레이어로 옮겨 촬영
        var preview = new GameObject("IsolatedPreview", typeof(MeshFilter), typeof(MeshRenderer));
        preview.layer = CaptureLayer;
        preview.transform.SetPositionAndRotation(transform.position, transform.rotation);
        preview.transform.localScale = transform.lossyScale;
        preview.GetComponent<MeshFilter>().sharedMesh = previewMesh;
        preview.GetComponent<MeshRenderer>().sharedMaterials = mats;

        var go = new GameObject("FlatCaptureCamera");
        var cam = go.AddComponent<Camera>();
        cam.enabled = false;
        cam.orthographic = true;
        cam.orthographicSize = size.y * 0.5f;
        cam.aspect = aspect;
        cam.transform.rotation = rot;
        cam.transform.position = center + rot * new Vector3(mid.x, mid.y, 0f) + normal * 1f;
        cam.nearClipPlane = 0.01f; cam.farClipPlane = 3f;
        cam.cullingMask = 1 << CaptureLayer;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0f, 0f, 0f, 0f);                     // 배경 투명
        cam.allowHDR = false; cam.allowMSAA = false;
        cam.targetTexture = captured;
        Light fill = null;
        if (previewFillIntensity > 0f)
        {
            var fillObject = new GameObject("Preview Fill");
            fillObject.transform.SetParent(go.transform, false);
            fillObject.transform.localPosition = Vector3.forward * 0.4f;
            fill = fillObject.AddComponent<Light>();
            fill.type = LightType.Point;
            fill.intensity = previewFillIntensity;
            fill.range = 2f;
            fill.cullingMask = 1 << CaptureLayer;
        }
        try { cam.Render(); }
        finally
        {
            if (fill != null) fill.enabled = false;
            cam.targetTexture = null;
            preview.SetActive(false);
            Destroy(preview);
            Destroy(previewMesh);
            Destroy(go);
        }
        return captured;
    }

    /// <summary>물건 앞에 임시 카메라를 놓고 한 장 찍음 (지금 모습 그대로)</summary>
    Texture Capture()
    {
        var rends = GetComponentsInChildren<Renderer>();
        if (rends.Length == 0) return null;
        Bounds b = rends[0].bounds; foreach (var r in rends) b.Encapsulate(r.bounds);

        if (captured == null || captured.width != captureSize.x || captured.height != captureSize.y)
        {
            if (captured != null) captured.Release();
            captured = new RenderTexture(captureSize.x, captureSize.y, 24) { antiAliasing = 1, name = "PhotoCapture_" + name };
        }

        var go = new GameObject("PhotoCaptureCamera");
        var cam = go.AddComponent<Camera>();
        cam.enabled = false;
        cam.transform.position = b.center + captureCameraOffset;
        cam.transform.LookAt(b.center);
        cam.fieldOfView = captureFov;
        cam.aspect = captureSize.x / (float)captureSize.y;
        cam.nearClipPlane = 0.02f; cam.farClipPlane = 20f;
        cam.clearFlags = CameraClearFlags.Skybox;
        cam.targetTexture = captured;
        cam.Render();
        cam.targetTexture = null;
        Destroy(go);
        return captured;
    }

    Texture FindPhoto()
    {
        if (string.IsNullOrEmpty(photoMaterial)) return null;   // 사진을 직접 지정하는 경우 (예: CCTV)
        foreach (var r in GetComponentsInChildren<Renderer>())
            foreach (var m in r.sharedMaterials)
                if (m != null && m.name.StartsWith(photoMaterial))
                    return m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : m.mainTexture;
        return null;
    }

    void Build()
    {
        root = new GameObject("PhotoViewerCanvas", typeof(RectTransform));
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 110;
        root.AddComponent<CanvasScaler>();          // 화면 픽셀 그대로 (사진을 또렷하게)
        root.AddComponent<GraphicRaycaster>();
        group = root.AddComponent<CanvasGroup>();

        // 어두운 배경 = 누르면 닫히는 버튼
        var dim = new GameObject("Dim", typeof(RectTransform)).GetComponent<RectTransform>();
        dim.SetParent(root.transform, false);
        dim.anchorMin = Vector2.zero; dim.anchorMax = Vector2.one; dim.offsetMin = dim.offsetMax = Vector2.zero;
        var dimImg = dim.gameObject.AddComponent<Image>(); dimImg.color = new Color(0f, 0f, 0f, 0.78f);
        var close = dim.gameObject.AddComponent<Button>(); close.targetGraphic = dimImg; close.transition = Selectable.Transition.None;
        close.onClick.AddListener(Hide);

        // 흰 테두리 카드 + 사진
        card = new GameObject("Card", typeof(RectTransform)).GetComponent<RectTransform>();
        card.SetParent(root.transform, false);
        card.anchorMin = card.anchorMax = card.pivot = new Vector2(0.5f, 0.5f);
        // 사진(카드)을 눌렀을 때는 닫히지 않고, 사진 바깥(어두운 부분)을 눌러야 닫힘
        var cardImg = card.gameObject.AddComponent<Image>(); cardImg.raycastTarget = true;
        cardImg.color = showCard ? new Color(0.97f, 0.97f, 0.95f, 1f) : new Color(0f, 0f, 0f, 0f);   // 카드 없이: 투명 (누르면 안 닫히는 영역만)
        if (showCard) { var shadow = card.gameObject.AddComponent<Shadow>(); shadow.effectColor = new Color(0f, 0f, 0f, 0.5f); shadow.effectDistance = new Vector2(6f, -6f); }

        photoRt = new GameObject("Photo", typeof(RectTransform)).GetComponent<RectTransform>();
        photoRt.SetParent(card, false);
        photoRt.anchorMin = photoRt.anchorMax = photoRt.pivot = new Vector2(0.5f, 0.5f);
        var raw = CreatePhotoImage(photoRt.gameObject, photo);
        if (inspectionMaterial != null) raw.material = inspectionMaterial;
        raw.raycastTarget = false;
        if (unfoldCover)
        {
            cardImg.raycastTarget = false;
            BuildFolder();
        }
        if (secondPhoto != null)
        {
            cardImg.raycastTarget = false;
            raw.raycastTarget = true;
            var secondImage = new GameObject("SecondPhoto", typeof(RectTransform));
            secondPhotoRt = secondImage.GetComponent<RectTransform>();
            secondPhotoRt.SetParent(card, false);
            secondPhotoRt.anchorMin = secondPhotoRt.anchorMax = secondPhotoRt.pivot = new Vector2(0.5f, 0.5f);
            CreatePhotoImage(secondImage, secondPhoto);
            if (overlapPhotos)
            {
                AddPhotoButton(photoRt, false);
                AddPhotoButton(secondPhotoRt, true);
            }
        }
    }

    RawImage CreatePhotoImage(GameObject target, Texture texture)
    {
        RawImage image = overlapPhotos && secondPhoto != null
            ? target.AddComponent<FeatheredPaperImage>()
            : target.AddComponent<RawImage>();
        image.texture = texture;
        image.color = photoTint;   // 사진 색감(어둡게 등)
        return image;
    }

    void AddPhotoButton(RectTransform image, bool second)
    {
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image.GetComponent<RawImage>();
        button.transition = Selectable.Transition.None;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() =>
        {
            if (busy || secondPhotoInFront == second) return;
            secondPhotoInFront = second;
            Layout();
        });
    }

    /// <summary>화면 크기에 맞춰 사진 비율 그대로 최대한 크게</summary>
    void Layout()
    {
        float aspect = photo.width / (float)Mathf.Max(1, photo.height);
        float maxW = Screen.width * maxScreenFraction, maxH = Screen.height * maxScreenFraction;
        if (unfoldCover)
        {
            LayoutFolder(aspect, maxW, maxH);
            return;
        }
        if (secondPhotoRt != null)
        {
            if (overlapPhotos) LayoutOverlap(aspect, maxW, maxH);
            else LayoutPair(aspect, maxW, maxH);
            return;
        }
        float border = Mathf.Min(maxW, maxH) * borderFraction;
        float w = maxW - border * 2f, h = w / aspect;
        if (h > maxH - border * 2f) { h = maxH - border * 2f; w = h * aspect; }
        if (limitToTextureSize && w > photo.width) { w = photo.width; h = w / aspect; }
        w = Mathf.Round(w); h = Mathf.Round(h); border = Mathf.Round(border);
        photoRt.sizeDelta = new Vector2(w, h);
        card.sizeDelta = new Vector2(w + border * 2f, h + border * 2f);
    }

    void LayoutOverlap(float aspect, float maxW, float maxH)
    {
        float secondAspect = secondPhoto.width / (float)secondPhoto.height;
        if (!tiltedOverlap)
        {
            float h0 = Mathf.Min(maxH / 1.17f, maxW / (Mathf.Max(aspect, secondAspect) + 0.26f));
            photoRt.sizeDelta = new Vector2(h0 * aspect, h0);
            secondPhotoRt.sizeDelta = new Vector2(h0 * secondAspect, h0);
            photoRt.anchoredPosition = new Vector2(-0.06f, -0.035f) * h0;
            secondPhotoRt.anchoredPosition = new Vector2(0.06f, 0.035f) * h0;
            secondPhotoRt.localRotation = Quaternion.Euler(0f, 0f, -7f);
            var f0 = secondPhotoInFront ? secondPhotoRt : photoRt;
            if (f0.GetSiblingIndex() == 0) f0.SetAsLastSibling();
            return;
        }
        // 참고 그림: 아래 왼쪽은 반듯한 사진, 위 오른쪽은 시계 반대 방향으로 기울어진 같은 크기 사진
        float height = Mathf.Min(maxH / 1.45f, maxW / (aspect + 0.45f));
        photoRt.sizeDelta = new Vector2(height * aspect, height);
        secondPhotoRt.sizeDelta = photoRt.sizeDelta;   // 두 사진 크기를 똑같이
        photoRt.anchoredPosition = new Vector2(-0.08f, -0.12f) * height;
        photoRt.localRotation = Quaternion.identity;
        secondPhotoRt.anchoredPosition = new Vector2(0.08f, 0.12f) * height;
        secondPhotoRt.localRotation = Quaternion.Euler(0f, 0f, 8f);
        var front = secondPhotoInFront ? secondPhotoRt : photoRt;
        if (front.GetSiblingIndex() == 0) front.SetAsLastSibling();
    }

    void LayoutPair(float aspect, float maxW, float maxH)
    {
        float secondAspect = secondPhoto.width / (float)secondPhoto.height;
        float gap = Mathf.Min(maxW, maxH) * 0.025f;
        float rowHeight = Mathf.Min(maxH, (maxW - gap) / (aspect + secondAspect));
        float columnWidth = Mathf.Min(maxW, (maxH - gap) / (1f / aspect + 1f / secondAspect));
        if (rowHeight * rowHeight * aspect >= columnWidth * columnWidth / aspect)
        {
            float leftWidth = rowHeight * aspect, rightWidth = rowHeight * secondAspect;
            photoRt.sizeDelta = new Vector2(leftWidth, rowHeight);
            secondPhotoRt.sizeDelta = new Vector2(rightWidth, rowHeight);
            photoRt.anchoredPosition = new Vector2(-(rightWidth + gap) * 0.5f, 0f);
            secondPhotoRt.anchoredPosition = new Vector2((leftWidth + gap) * 0.5f, 0f);
            card.sizeDelta = new Vector2(leftWidth + rightWidth + gap, rowHeight);
        }
        else
        {
            float topHeight = columnWidth / aspect, bottomHeight = columnWidth / secondAspect;
            photoRt.sizeDelta = new Vector2(columnWidth, topHeight);
            secondPhotoRt.sizeDelta = new Vector2(columnWidth, bottomHeight);
            photoRt.anchoredPosition = new Vector2(0f, (bottomHeight + gap) * 0.5f);
            secondPhotoRt.anchoredPosition = new Vector2(0f, -(topHeight + gap) * 0.5f);
            card.sizeDelta = new Vector2(columnWidth, topHeight + bottomHeight + gap);
        }
    }

    static System.Action ReopenNotebookPhoto(string objectName) => () =>
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        foreach (var viewer in FindObjectsByType<PhotoViewer>(FindObjectsSortMode.None))
        {
            if (viewer.name != objectName || viewer.gameObject.scene != scene) continue;
            viewer.OpenPhoto();
            return;
        }
    };

    public void Hide()
    {
        if (!IsShowing || busy || !root || !root.activeSelf) return;
        StartCoroutine(Show(false));
    }

    IEnumerator Show(bool show)
    {
        busy = true;
        if (show)
        {
            IsShowing = true;
            string title = tiltedOverlap ? "CCTV 사진" :
                captureFromCamera || isolatedFlat ? "달력" :
                inspectionMaterial != null ? "가방" :
                allowDistantTap ? "벽 안내문" : "현장 사진";
            DetectiveNotebook.Record("photo:" + name, title, images: new Texture[] { photo, secondPhoto },
                reopen: overlapPhotos && secondPhoto && gameObject.scene.path == OpeningSequence.TeamGameScenePath
                    ? ReopenNotebookPhoto(name) : null);
            LockPlayer(true);
            root.SetActive(true);
            folderTurn = 1f;   // show the folder already open, no cover or page-turn
            Layout();
        }
        float from = show ? 0f : 1f, to = show ? 1f : 0f;
        float duration = Mathf.Max(0.01f, fadeTime);
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / duration)
        {
            float a = Mathf.Lerp(from, to, t);
            group.alpha = a;
            card.localScale = Vector3.one * Mathf.Lerp(0.94f, 1f, a);
            yield return null;
        }
        group.alpha = to; card.localScale = Vector3.one;
        if (!show)
        {
            root.SetActive(false);
            LockPlayer(false);
            IsShowing = false;
        }
        busy = false;
    }

    void Update()
    {
        if (!IsShowing || busy || !root || !root.activeSelf) return;
        Layout();   // 화면 회전 등 크기가 바뀌어도 맞춤
#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame) Hide();
#endif
    }

    void LockPlayer(bool locked)
    {
        if (locked)
        {
            lockedWalker = FindFirstObjectByType<FirstPersonWalker>();
            if (lockedWalker != null) lockedWalker.enabled = false;
            var joy = FindFirstObjectByType<VirtualJoystick>(FindObjectsInactive.Include);
            lockedControls = joy != null ? joy.GetComponentInParent<Canvas>(true)?.rootCanvas : null;
            if (lockedControls != null) lockedControls.enabled = false;
        }
        else
        {
            var look = FindFirstObjectByType<TouchLookArea>();
            if (look != null) look.ConsumeDelta();
            if (lockedControls != null) lockedControls.enabled = true;
            if (lockedWalker != null) lockedWalker.ResumeAfterEvidence();
        }
    }

    void OnDisable()
    {
        if (root == null || !root.activeSelf) return;
        StopAllCoroutines();
        root.SetActive(false);
        LockPlayer(false);
        IsShowing = false;
        busy = false;
    }

    void OnDestroy()
    {
        if (inspectionMaterial != null) Destroy(inspectionMaterial);
        if (root != null) Destroy(root);
        if (captured != null) Destroy(captured);
    }
}
