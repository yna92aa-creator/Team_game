using System;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DefaultExecutionOrder(-100)]
public sealed class HotelGymEvidence : MonoBehaviour
{
    [Serializable]
    struct Clue
    {
        public string objectName;
        public string label;
        public Texture2D image;
        public Texture2D image2;
        public Texture2D image3;
        public Texture2D image4;
    }

    [SerializeField] Clue[] clues;
    [SerializeField] Transform cafe;
    [SerializeField] FirstPersonWalker walker;
    [SerializeField] TapInteractor interactor;
    [SerializeField] GameObject touchControls;

    Font font;
    int selected = -1;
    const float ScreenFill = 0.9f;
    const float AnimationSeconds = 0.22f;
    float openedAt;
    int openedFrame;
    GUIStyle hintStyle;
    DeductionManager deduction;
    DeductionEntryUI caseMenu;
    bool menuPaused;

    void Awake()
    {
        font = Resources.Load<Font>("Fonts/NotoSansKR-Regular");
        touchControls.SetActive(!FirstPersonWalker.UsesDesktopMouse);
        if (!cafe)
        {
            Debug.LogError("The hotel scene is missing its cafe model.", this);
            return;
        }

        // Tune the imported lights only on this scene instance.
        foreach (var light in cafe.GetComponentsInChildren<Light>(true))
            light.intensity *= .02f;

        // Imported scene cameras can draw over the player's first-person view.
        foreach (var camera in cafe.GetComponentsInChildren<Camera>(true))
        {
            if (camera.targetTexture == null)
                camera.enabled = false;
        }

        MeshCollider floor = null;
        Transform entrance = null;
        Transform annex = null;
        MeshCollider entranceGround = null;
        MeshCollider walkableGround = null;
        foreach (var filter in cafe.GetComponentsInChildren<MeshFilter>())
        {
            if (!filter.sharedMesh) continue;
            var collider = filter.GetComponent<MeshCollider>();
            if (!collider) collider = filter.gameObject.AddComponent<MeshCollider>();
            collider.sharedMesh = filter.sharedMesh;

            switch (filter.name)
            {
                case "MainFloor": floor = collider; break;
                case "MainDoorFrame": entrance = filter.transform; break;
                case "SubDoorFrame": annex = filter.transform; break;
                case "Ground_In": entranceGround = collider; break;
                case "Ground_Walk": walkableGround = collider; break;
                case "MainDoor_1":
                case "SubDoor_1":
                case "SubDoor_2":
                case "StorageDoor":
                    AddDoor(filter.transform);
                    break;
            }

            string clueName = filter.name == "Note" ? "Note_Note" : filter.name;
            int index = Array.FindIndex(clues, clue => clue.objectName == clueName);
            if (index >= 0)
                filter.gameObject.AddComponent<HotelGymClue>().Initialize(this, index);
        }

        walker.SetWalkableSurface(walkableGround ? walkableGround : entranceGround);
        MeshCollider spawnGround = entranceGround ? entranceGround : walkableGround;
        if (!floor || !entrance || !spawnGround)
        {
            Debug.LogWarning("The hotel entrance spawn is missing its floor, door frame, or ground mesh.", this);
            return;
        }

        Physics.SyncTransforms();

        Vector3 outward = Vector3.ProjectOnPlane(entrance.position - floor.bounds.center, Vector3.up);
        if (outward.sqrMagnitude < .01f) return;

        // Follow the facade normal, then move toward the annex for a wider view.
        outward = Mathf.Abs(outward.x) > Mathf.Abs(outward.z)
            ? Vector3.right * Mathf.Sign(outward.x)
            : Vector3.forward * Mathf.Sign(outward.z);
        Vector3 facadeTarget = entrance.position;
        Vector3 side = Vector3.zero;
        if (annex)
        {
            facadeTarget = Vector3.Lerp(entrance.position, annex.position, .35f);
            Vector3 alongFacade = Vector3.ProjectOnPlane(annex.position - entrance.position, Vector3.up);
            side = Vector3.ProjectOnPlane(alongFacade, outward).normalized;
        }

        Vector3 viewpoint = entrance.position + outward * 6f + side * 2.5f;
        Vector3 groundCenter = spawnGround.bounds.center;
        for (int step = 0; step <= 4; step++)
        {
            Vector3 spawn = Vector3.Lerp(viewpoint, groundCenter, step * .25f);
            var ray = new Ray(new Vector3(spawn.x, spawnGround.bounds.max.y + 2f, spawn.z), Vector3.down);
            if (!spawnGround.Raycast(ray, out var hit, spawnGround.bounds.size.y + 4f)) continue;

            Vector3 facing = Vector3.ProjectOnPlane(facadeTarget - hit.point, Vector3.up);
            walker.transform.SetPositionAndRotation(hit.point + Vector3.up * .05f, Quaternion.LookRotation(facing));
            return;
        }

        Debug.LogWarning("No ground was found at the hotel entrance viewpoint.", this);
    }

    static void AddDoor(Transform panel)
    {
        var hinge = new GameObject(panel.name + " Hinge").transform;
        hinge.SetParent(panel.parent, false);
        hinge.SetPositionAndRotation(panel.position, Quaternion.identity);
        panel.SetParent(hinge, true);
        hinge.gameObject.AddComponent<HingedDoor>();
    }

    void Start()
    {
        deduction = GetComponent<DeductionManager>() ?? gameObject.AddComponent<DeductionManager>();
        caseMenu = new DeductionEntryUI(transform, ToggleDeduction, null, OpenCaseBriefings);
        walker.IsOverSceneMenu = caseMenu.Contains;
    }

    internal void Open(int index)
    {
        if (selected >= 0 || index < 0 || index >= clues.Length || !clues[index].image) return;
        selected = index;
        openedAt = Time.unscaledTime;
        openedFrame = Time.frameCount;
        interactor.enabled = false;
        walker.enabled = false;
        touchControls.SetActive(false);
    }

    void Close()
    {
        selected = -1;
        touchControls.SetActive(!FirstPersonWalker.UsesDesktopMouse);
        interactor.enabled = true;
        walker.enabled = true;
    }

#if ENABLE_INPUT_SYSTEM
    void Update()
    {
        if (selected < 0)
        {
            if (Keyboard.current?.f8Key.wasPressedThisFrame == true)
                OpenDeduction();
            SetMenuPaused(deduction.IsOpen);
            caseMenu.SetVisible(true, !FirstPersonWalker.UsesDesktopMouse,
                deduction.IsOpen);
            return;
        }

        caseMenu.SetVisible(false, false);
        if (Time.frameCount == openedFrame) return;
        var keyboard = Keyboard.current;
        bool keyboardClose = keyboard != null &&
            (keyboard.escapeKey.wasPressedThisFrame || keyboard.eKey.wasPressedThisFrame);
        bool pointerClose = Mouse.current?.leftButton.wasPressedThisFrame == true ||
                            Touchscreen.current?.primaryTouch.press.wasPressedThisFrame == true;
        if (keyboardClose || pointerClose) Close();
    }
#endif

    void ToggleDeduction()
    {
        if (deduction.IsDeductionPageOpen)
        {
            deduction.Close();
            SetMenuPaused(false);
            return;
        }
        OpenDeduction();
    }

    void OpenDeduction()
    {
        deduction.Open();
        deduction.ShowDeduction();
        SetMenuPaused(true);
    }

    void OpenCaseBriefings() => OpeningSequence.LoadCaseBriefings();

    void SetMenuPaused(bool paused)
    {
        if (menuPaused == paused) return;
        menuPaused = paused;
        interactor.enabled = !paused;
        walker.enabled = !paused;
        touchControls.SetActive(!paused && !FirstPersonWalker.UsesDesktopMouse);
    }

    void OnDisable()
    {
        caseMenu?.SetVisible(false, false);
        deduction?.Close();
        SetMenuPaused(false);
    }

    void OnGUI()
    {
        if (selected < 0) return;
        var previousFont = GUI.skin.font;
        if (font) GUI.skin.font = font;
        try
        {
            DrawEvidence();
        }
        finally
        {
            GUI.skin.font = previousFont;
        }
    }

    void DrawEvidence()
    {
        Clue clue = clues[selected];
        if (!clue.image) return;

        float progress = Mathf.Clamp01((Time.unscaledTime - openedAt) / AnimationSeconds);
        float eased = 1f - Mathf.Pow(1f - progress, 3f);

        GUI.depth = -100;
        GUI.color = new Color(0f, 0f, 0f, 0.8f * eased);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);

        if (clue.image2)
            DrawImageGrid(clue, eased);
        else
            DrawSingleImage(clue.image, eased);

        DrawCloseHint(eased);
        GUI.color = Color.white;
    }

    static void DrawSingleImage(Texture2D image, float scale)
    {
        float aspect = image.width / (float)Mathf.Max(1, image.height);
        float height = Screen.height * ScreenFill;
        float width = height * aspect;
        float maxWidth = Screen.width * 0.96f;
        if (width > maxWidth)
        {
            width = maxWidth;
            height = width / aspect;
        }

        width *= scale;
        height *= scale;
        var imageRect = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
        DrawFramedImage(image, imageRect, scale);
    }

    static void DrawImageGrid(Clue clue, float scale)
    {
        Texture2D[] images = { clue.image, clue.image2, clue.image3, clue.image4 };
        float gridWidth = Screen.width * 0.88f;
        float gridHeight = Screen.height * 0.75f;
        float gap = Mathf.Max(10f, Screen.height * 0.018f);
        float cellWidth = (gridWidth - gap) * 0.5f;
        float cellHeight = (gridHeight - gap) * 0.5f;
        float left = (Screen.width - gridWidth) * 0.5f;
        float top = (Screen.height - gridHeight) * 0.5f;

        for (int i = 0; i < images.Length; i++)
        {
            Texture2D image = images[i];
            if (!image) continue;
            float aspect = image.width / (float)Mathf.Max(1, image.height);
            float width = cellWidth;
            float height = width / aspect;
            if (height > cellHeight)
            {
                height = cellHeight;
                width = height * aspect;
            }

            float cellX = left + (i % 2) * (cellWidth + gap);
            float cellY = top + (i / 2) * (cellHeight + gap);
            var target = new Rect(cellX + (cellWidth - width) * 0.5f,
                cellY + (cellHeight - height) * 0.5f, width, height);
            var animated = new Rect(
                Mathf.Lerp(Screen.width * 0.5f, target.x, scale),
                Mathf.Lerp(Screen.height * 0.5f, target.y, scale),
                target.width * scale, target.height * scale);
            DrawFramedImage(image, animated, scale);
        }
    }

    static void DrawFramedImage(Texture2D image, Rect rect, float alpha)
    {
        float border = Mathf.Max(4f, rect.height * 0.025f);
        GUI.color = new Color(0.95f, 0.94f, 0.9f, alpha);
        GUI.DrawTexture(new Rect(rect.x - border, rect.y - border,
            rect.width + border * 2f, rect.height + border * 2f), Texture2D.whiteTexture);
        GUI.color = new Color(1f, 1f, 1f, alpha);
        GUI.DrawTexture(rect, image, ScaleMode.StretchToFill);
    }

    void DrawCloseHint(float alpha)
    {
        hintStyle ??= new GUIStyle(GUI.skin.label)
        {
            font = font,
            alignment = TextAnchor.MiddleCenter
        };
        hintStyle.fontSize = Mathf.Max(14, Screen.height / 45);
        GUI.color = new Color(1f, 1f, 1f, 0.75f * alpha);
        float hintHeight = hintStyle.fontSize * 2f;
        GUI.Label(new Rect(0f, Screen.height - hintHeight * 1.5f, Screen.width, hintHeight),
            FirstPersonWalker.UsesDesktopMouse ? "클릭 · Esc · E 로 닫기" : "화면을 탭하면 닫힙니다", hintStyle);
    }
}
