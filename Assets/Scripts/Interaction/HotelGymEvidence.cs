using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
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
    [SerializeField] Texture2D floorShotImage;
    [SerializeField] Transform cafe;
    [SerializeField] FirstPersonWalker walker;
    [SerializeField] TapInteractor interactor;
    [SerializeField] GameObject touchControls;

    Font font;
    int selected = -1;
    RenderTexture renderedCloseUp;
    bool floorShotOpen;
    bool showFloorPrompt;
    bool EvidenceOpen => selected >= 0 || floorShotOpen;
    Renderer interviewMagazine;
    Renderer lipstick;
    readonly List<Renderer> floorClueProps = new();
    const float ScreenFill = 0.9f;
    const float AnimationSeconds = 0.22f;
    float openedAt;
    int openedFrame;
    GUIStyle hintStyle;
    GUIStyle floorPromptStyle;
    static readonly GUIContent FloorPromptLabel = new("가까이 보기  [클릭]");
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
        MeshCollider walkableGround = null;
        foreach (var filter in cafe.GetComponentsInChildren<MeshFilter>())
        {
            // Ground_Out is scenery outside the player's walkable surface.
            if (!filter.sharedMesh || filter.name == "Ground_Out") continue;

            var collider = filter.GetComponent<MeshCollider>();
            if (!collider) collider = filter.gameObject.AddComponent<MeshCollider>();
            collider.sharedMesh = filter.sharedMesh;

            switch (filter.name)
            {
                case "Phone_Cafe":
                    ConnectPhone(filter.gameObject, "Cafe", "wallpaper_cafe");
                    break;
                case "Phone_Actor":
                    ConnectPhone(filter.gameObject, "Actor", "wallpaper_actor", CaptureDrugPhoto);
                    break;
                case "Magazine_Interview": interviewMagazine = filter.GetComponent<Renderer>(); break;
                case "Lipstick": lipstick = filter.GetComponent<Renderer>(); break;
                case "Note":
                case "Note_Note":
                case "DrugCase_1":
                case "DrugCase_2":
                case "CoffeCup_Clue":
                case "CoffeCupCap_Clue":
                    if (filter.TryGetComponent<Renderer>(out var prop)) floorClueProps.Add(prop);
                    break;
                case "MainFloor": floor = collider; break;
                case "MainDoorFrame": entrance = filter.transform; break;
                case "SubDoorFrame": annex = filter.transform; break;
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

        walker.SetWalkableSurface(walkableGround);
        if (!floor || !entrance || !walkableGround)
        {
            Debug.LogWarning("The hotel entrance spawn requires MainFloor, MainDoorFrame, and Ground_Walk.", this);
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
        Bounds groundBounds = walkableGround.bounds;
        for (int step = 0; step <= 4; step++)
        {
            Vector3 spawn = Vector3.Lerp(viewpoint, groundBounds.center, step * .25f);
            var ray = new Ray(new Vector3(spawn.x, groundBounds.max.y + 2f, spawn.z), Vector3.down);
            if (!walkableGround.Raycast(ray, out var hit, groundBounds.size.y + 4f)) continue;

            Vector3 facing = Vector3.ProjectOnPlane(facadeTarget - hit.point, Vector3.up);
            walker.transform.SetPositionAndRotation(hit.point + Vector3.up * .05f, Quaternion.LookRotation(facing));
            return;
        }

        Debug.LogWarning("No Ground_Walk surface was found at the hotel entrance viewpoint.", this);
    }

    static void AddDoor(Transform panel)
    {
        var hinge = new GameObject(panel.name + " Hinge").transform;
        hinge.SetParent(panel.parent, false);
        hinge.SetPositionAndRotation(panel.position, Quaternion.identity);
        panel.SetParent(hinge, true);
        var door = hinge.gameObject.AddComponent<HingedDoor>();
        if (panel.name == "StorageDoor")
            door.ReverseOpeningDirection();
    }

    void Start()
    {
        deduction = GetComponent<DeductionManager>() ?? gameObject.AddComponent<DeductionManager>();
        caseMenu = new DeductionEntryUI(transform, ToggleDeduction, null, OpenCaseBriefings);
        TeamGameSoundSettings.BuildForEpisode(this, () => !EvidenceOpen && !deduction.IsOpen);
        walker.IsOverSceneMenu = caseMenu.Contains;
    }

    internal void Open(int index, Renderer subject)
    {
        if (EvidenceOpen || index < 0 || index >= clues.Length) return;
        if (!clues[index].image)
        {
            renderedCloseUp = CaptureCloseUp(subject, clues[index].objectName);
            if (!renderedCloseUp) return;
        }

        selected = index;
        BeginViewing();
    }

    void BeginViewing()
    {
        showFloorPrompt = false;
        caseMenu.SetVisible(false, false);
        openedAt = Time.unscaledTime;
        openedFrame = Time.frameCount;
        interactor.enabled = false;
        walker.enabled = false;
        touchControls.SetActive(false);
    }

    void Close()
    {
        selected = -1;
        floorShotOpen = false;
        if (renderedCloseUp)
        {
            Destroy(renderedCloseUp);
            renderedCloseUp = null;
        }
        touchControls.SetActive(!FirstPersonWalker.UsesDesktopMouse);
        interactor.enabled = true;
        walker.enabled = true;
    }

    RenderTexture CaptureCloseUp(Renderer subject, string objectName)
    {
        Camera playerCamera = Camera.main;
        if (!subject || !playerCamera) return null;

        Renderer companion = objectName == "Cup_Lip" ? interviewMagazine : null;
        bool floorShot = objectName == "Lipstick";
        bool groupShot = floorShot || companion != null;
        Bounds bounds = floorShot ? FloorClueBounds() : subject.bounds;
        if (companion) bounds.Encapsulate(companion.bounds);

        Vector3 direction = (bounds.center - playerCamera.transform.position).normalized;
        Vector3 cameraUp = playerCamera.transform.up;
        if (direction == Vector3.zero) direction = playerCamera.transform.forward;
        if (companion)
        {
            // Face the table from the cup side so the magazine sits to the left and slightly behind it.
            Vector3 towardMagazine = Vector3.ProjectOnPlane(companion.bounds.center - subject.bounds.center, Vector3.up).normalized;
            Vector3 acrossTable = Vector3.Cross(Vector3.up, towardMagazine);
            direction = (acrossTable + towardMagazine * .25f + Vector3.down * .95f).normalized;
            cameraUp = Vector3.up;
        }
        else if (floorShot)
        {
            // Frame the evidence from above, with the player's viewing side at the bottom.
            Vector3 acrossFloor = Vector3.ProjectOnPlane(direction, Vector3.up).normalized;
            if (acrossFloor == Vector3.zero) acrossFloor = Vector3.forward;
            direction = (Vector3.down + acrossFloor * .3f).normalized;
            cameraUp = acrossFloor;
        }
        Quaternion rotation = Quaternion.LookRotation(direction, cameraUp);
        float radius = Mathf.Max(bounds.extents.magnitude, .015f);
        float distance = groupShot ? radius * 2f :
            Mathf.Min(radius * 2f, Vector3.Distance(bounds.center, playerCamera.transform.position));
        var camera = new GameObject("Hotel clue close-up camera").AddComponent<Camera>();
        camera.enabled = false;
        camera.transform.SetPositionAndRotation(bounds.center - direction * distance, rotation);
        camera.cullingMask = playerCamera.cullingMask;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color32(39, 34, 31, 255);
        camera.orthographic = true;
        camera.orthographicSize = radius * 1.15f;
        camera.nearClipPlane = .005f;
        camera.farClipPlane = distance + radius * 4f;

        var destination = new RenderTexture(groupShot ? 1024 : 768, 768, 24) { name = subject.name + " close-up" };
        camera.aspect = (float)destination.width / destination.height;
        if (groupShot)
        {
            Vector3 right = camera.transform.right;
            Vector3 up = camera.transform.up;
            float halfWidth = Vector3.Dot(bounds.extents, new Vector3(Mathf.Abs(right.x), Mathf.Abs(right.y), Mathf.Abs(right.z)));
            float halfHeight = Vector3.Dot(bounds.extents, new Vector3(Mathf.Abs(up.x), Mathf.Abs(up.y), Mathf.Abs(up.z)));
            camera.orthographicSize = Mathf.Max(halfWidth / camera.aspect, halfHeight) * 1.15f;
        }
        try
        {
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = destination };
            if (RenderPipeline.SupportsRenderRequest(camera, request))
            {
                RenderPipeline.SubmitRenderRequest(camera, request);
                return destination;
            }
        }
        catch
        {
            Destroy(destination);
            throw;
        }
        finally
        {
            Destroy(camera.gameObject);
        }

        Destroy(destination);
        return null;
    }

    Bounds FloorClueBounds()
    {
        Bounds bounds = lipstick.bounds;
        foreach (var prop in floorClueProps)
            if (prop && prop.gameObject.activeInHierarchy) bounds.Encapsulate(prop.bounds);
        return bounds;
    }

    bool PointsAtFloorClues(Ray ray)
    {
        const float reach = 2.5f;
        Bounds area = FloorClueBounds();
        area.Expand(new Vector3(.5f, .18f, .5f));
        return area.IntersectRay(ray, out float distance) && distance <= reach &&
            (!Physics.Raycast(ray, out var hit, distance, ~0, QueryTriggerInteraction.Ignore) ||
             area.Contains(hit.point));
    }

    void OpenFloorShot()
    {
        if (!floorShotImage)
        {
            renderedCloseUp = CaptureCloseUp(lipstick, "Lipstick");
            if (!renderedCloseUp) return;
        }
        floorShotOpen = true;
        BeginViewing();
    }

    void OnEnable() => TapInput.Tapped += OnFloorTap;

    void OnFloorTap(Vector2 screenPosition)
    {
        if (FirstPersonWalker.UsesDesktopMouse || EvidenceOpen || menuPaused || !lipstick) return;
        Camera camera = Camera.main;
        if (camera && PointsAtFloorClues(camera.ScreenPointToRay(screenPosition))) OpenFloorShot();
    }

#if ENABLE_INPUT_SYSTEM
    void UpdateFloorPrompt()
    {
        showFloorPrompt = false;
        if (!FirstPersonWalker.UsesDesktopMouse) return;
        Camera camera = Camera.main;
        var mouse = Mouse.current;
        if (!camera || mouse == null || !lipstick || menuPaused || !Application.isFocused) return;

        Vector2 pointer = mouse.position.ReadValue();
        bool locked = Cursor.lockState == CursorLockMode.Locked;
        Ray ray = locked ? camera.ViewportPointToRay(new Vector3(.5f, .5f, 0f)) : camera.ScreenPointToRay(pointer);
        showFloorPrompt = (locked || !caseMenu.Contains(pointer)) && PointsAtFloorClues(ray);
        if (showFloorPrompt && mouse.leftButton.wasPressedThisFrame) OpenFloorShot();
    }

    void Update()
    {
        if (TeamGameSoundSettings.IsOpen) return;
        if (PortablePhone.PhoneUI.IsOpen)
        {
            caseMenu.SetVisible(false, false);
            return;
        }

        if (!EvidenceOpen)
        {
            if (Keyboard.current?.f8Key.wasPressedThisFrame == true)
                OpenDeduction();
            SetMenuPaused(deduction.IsOpen);
            caseMenu.SetVisible(true, !FirstPersonWalker.UsesDesktopMouse,
                deduction.IsOpen);
            UpdateFloorPrompt();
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

    RenderTexture CaptureDrugPhoto()
    {
        var drug = floorClueProps.Find(prop => prop != null && prop.name == "DrugCase_1");
        return drug != null ? CaptureCloseUp(drug, drug.name) : null;
    }

    static void ConnectPhone(GameObject phone, string dataName, string wallpaper, Func<RenderTexture> capturePhoto = null)
    {
        if (!phone.TryGetComponent<PortablePhone.PortablePhoneTarget>(out var target))
        {
            target = phone.AddComponent<PortablePhone.PortablePhoneTarget>();
            target.Configure("PortablePhoneData/" + dataName, wallpaper, capturePhoto);
        }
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
        if (paused) showFloorPrompt = false;
        interactor.enabled = !paused;
        walker.enabled = !paused;
        touchControls.SetActive(!paused && !FirstPersonWalker.UsesDesktopMouse);
    }

    void OnDisable()
    {
        TapInput.Tapped -= OnFloorTap;
        showFloorPrompt = false;
        if (EvidenceOpen) Close();
        caseMenu?.SetVisible(false, false);
        deduction?.Close();
        SetMenuPaused(false);
    }

    void OnGUI()
    {
        if (!EvidenceOpen && !showFloorPrompt) return;
        var previousFont = GUI.skin.font;
        if (font) GUI.skin.font = font;
        try
        {
            if (EvidenceOpen) DrawEvidence();
            else DrawFloorPrompt();
        }
        finally
        {
            GUI.skin.font = previousFont;
        }
    }

    void DrawEvidence()
    {
        float progress = Mathf.Clamp01((Time.unscaledTime - openedAt) / AnimationSeconds);
        float eased = 1f - Mathf.Pow(1f - progress, 3f);

        GUI.depth = -100;
        GUI.color = new Color(0f, 0f, 0f, 0.8f * eased);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);

        if (renderedCloseUp)
            DrawSingleImage(renderedCloseUp, eased);
        else if (floorShotOpen)
            DrawSingleImage(floorShotImage, eased);
        else if (clues[selected].image2)
            DrawImageGrid(clues[selected], eased);
        else
            DrawSingleImage(clues[selected].image, eased);

        DrawCloseHint(eased);
        GUI.color = Color.white;
    }

    void DrawFloorPrompt()
    {
        floorPromptStyle ??= new GUIStyle(GUI.skin.box) { font = font, alignment = TextAnchor.MiddleCenter };
        floorPromptStyle.fontSize = Mathf.Max(16, Screen.height / 48);
        Vector2 size = floorPromptStyle.CalcSize(FloorPromptLabel) + new Vector2(16f, 8f);
        GUI.Box(new Rect((Screen.width - size.x) * .5f, Screen.height * .5f + 42f, size.x, size.y), FloorPromptLabel, floorPromptStyle);
    }

    static void DrawSingleImage(Texture image, float scale)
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

    static void DrawFramedImage(Texture image, Rect rect, float alpha)
    {
        float border = Mathf.Max(4f, rect.height * 0.025f);
        GUI.color = new Color(0.95f, 0.94f, 0.9f, alpha);
        GUI.DrawTexture(new Rect(rect.x - border, rect.y - border,
            rect.width + border * 2f, rect.height + border * 2f), Texture2D.whiteTexture);
        GUI.color = new Color(1f, 1f, 1f, alpha);
        GUI.DrawTexture(rect, image, ScaleMode.ScaleToFit);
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
