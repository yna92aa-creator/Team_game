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
    Renderer lipstick;
    internal Renderer LipstickHintTarget => lipstick;
    internal string ClueNotebookId(int index) => "gym:" + clues[index].objectName;
    internal string ClueNotebookTitle(int index) => clues[index].label;
    readonly List<Renderer> floorClueProps = new();
    readonly List<Renderer> floorOutlineProps = new();
    readonly List<Renderer> magazineProps = new();
    static bool IsMagazineProp(string name) =>
        name is "Magazine_Interview" or "Ad" or "book" or "bookcover" or "left" or "right" or "Cup_Lip" or "Check_Ccke";
    const float ScreenFill = 0.9f;
    const float AnimationSeconds = 0.22f;
    float openedAt;
    int openedFrame;
    GUIStyle hintStyle;
    GUIStyle floorPromptStyle;
    DeductionManager deduction;
    DeductionEntryUI caseMenu;
    bool menuPaused;

    void SetupScene()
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

            // 테이블 위 장식용 약 3개(약병, 유리 약병, 약 상자)는 숨긴다. 단서용 DrugCase_1/2 는 그대로.
            if (filter.name is "Jam_Clue.005" or "Jam_Clue.006" or "drug" or "DrugCase_1.001" or "DrugCase_1.002"
                or "DrugCase_2.001" or "DrugCase_2.002")
            {
                filter.gameObject.SetActive(false);
                continue;
            }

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
                case "StorageDoor":
                    AddDoor(filter.transform);
                    break;
            }

            if ((filter.name is "Note" or "Note_Note" or "DrugCase_1" or "DrugCase_2") &&
                filter.TryGetComponent<Renderer>(out var floorProp))
                floorOutlineProps.Add(floorProp);

            bool magazineProp = IsMagazineProp(filter.name);
            if (magazineProp && filter.TryGetComponent<Renderer>(out var magazineRenderer))
                magazineProps.Add(magazineRenderer);
            string clueName = magazineProp ? "Magazine_Interview" :
                filter.name == "Note" ? "Note_Note" : filter.name;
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

        if (!annex) return;

        // Recover Blender's horizontal axes from the imported cafe landmarks.
        Vector3 outward = Vector3.ProjectOnPlane(entrance.position - floor.bounds.center, Vector3.up);
        outward = Mathf.Abs(outward.x) > Mathf.Abs(outward.z)
            ? Vector3.right * Mathf.Sign(outward.x)
            : Vector3.forward * Mathf.Sign(outward.z);
        Vector3 side = Vector3.ProjectOnPlane(
            Vector3.ProjectOnPlane(annex.position - entrance.position, Vector3.up), outward).normalized;
        Vector3 origin = entrance.position - outward * 2.4f + side * .3f;
        origin.y = walkableGround.bounds.max.y;

        StudioSceneEvidence.EnsureBodyMarker(cafe,
            origin + outward * 3.58f + side * .35f + Vector3.up * .304f, side, .07f);

        // Match the close entrance framing used in the case polaroid.
        Vector3 spawn = origin + outward * 10.47f + side * 5.55f;
        Vector3 direction = -outward * .7884f - side * .6100f + Vector3.up * .0801f;
        Vector3 approachEnd = origin + outward * 8f + side * 3.64f;
        Vector3 approachDirection = (approachEnd - spawn).normalized;
        var approach = new GameObject("Cafe entrance walkable approach", typeof(BoxCollider));
        approach.transform.SetParent(cafe, true);
        approach.transform.SetPositionAndRotation((spawn + approachEnd) * .5f - Vector3.up * .1f,
            Quaternion.LookRotation(approachDirection));
        var approachCollider = approach.GetComponent<BoxCollider>();
        approachCollider.size = new Vector3(2.4f, .2f, Vector3.Distance(spawn, approachEnd) + 2f);
        walker.SetEntryView(spawn + Vector3.up * .02f, direction, 1.38f, 28.25f, approachCollider);
    }

    static void AddDoor(Transform panel)
    {
        var hinge = new GameObject(panel.name + " Hinge").transform;
        hinge.SetParent(panel.parent, false);
        hinge.SetPositionAndRotation(panel.position, Quaternion.identity);
        panel.SetParent(hinge, true);
        var door = hinge.gameObject.AddComponent<HingedDoor>();
        if (panel.name == "StorageDoor")
        {
            door.ReverseOpeningDirection();
            door.SetOpeningSound("StorageRoomDoorOpen");
        }
        else
            door.SetOpeningSound("RadioCaseDoorOpen");
    }

    void Start()
    {
        SetupScene();
        deduction = GetComponent<DeductionManager>() ?? gameObject.AddComponent<DeductionManager>();
        caseMenu = new DeductionEntryUI(transform, ToggleDeduction, OpenCaseReport, OpenCaseBriefings);
        TeamGameSoundSettings.BuildForEpisode(this, () => !EvidenceOpen && !deduction.IsOpen);
        walker.IsOverSceneMenu = caseMenu.Contains;
    }

    internal Vector3 GetPromptPosition(int index, Vector3 fallback)
    {
        if (clues[index].objectName != "Magazine_Interview" || magazineProps.Count == 0)
            return fallback;

        Bounds bounds = magazineProps[0].bounds;
        foreach (var prop in magazineProps)
            bounds.Encapsulate(prop.bounds);
        return bounds.center;
    }

    internal void DrawClueOutline(Camera camera, int index, HotelGymClue clue)
    {
        if (clues[index].objectName == "Magazine_Interview")
        {
            foreach (var prop in magazineProps)
                walker.DrawClueOutline(camera, prop);
        }
        else
            walker.DrawClueOutline(camera, clue);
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
        var clue = clues[index];
        DetectiveNotebook.Record(ClueNotebookId(index), ClueNotebookTitle(index),
            images: new Texture[] { renderedCloseUp, clue.image, clue.image2, clue.image3, clue.image4 });
        BeginViewing();
    }

    void BeginViewing()
    {
        FirstPersonDetective.PlayInteractionSound("ItemPickup");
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

        bool floorShot = objectName == "Lipstick";
        Bounds bounds = floorShot ? FloorClueBounds() : subject.bounds;

        Vector3 direction = (bounds.center - playerCamera.transform.position).normalized;
        Vector3 cameraUp = playerCamera.transform.up;
        if (direction == Vector3.zero) direction = playerCamera.transform.forward;
        if (floorShot)
        {
            // Frame the evidence from above, with the player's viewing side at the bottom.
            Vector3 acrossFloor = Vector3.ProjectOnPlane(direction, Vector3.up).normalized;
            if (acrossFloor == Vector3.zero) acrossFloor = Vector3.forward;
            direction = (Vector3.down + acrossFloor * .3f).normalized;
            cameraUp = acrossFloor;
        }
        Quaternion rotation = Quaternion.LookRotation(direction, cameraUp);
        float radius = Mathf.Max(bounds.extents.magnitude, .015f);
        float distance = floorShot ? radius * 2f :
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

        var destination = new RenderTexture(floorShot ? 1024 : 768, 768, 24) { name = subject.name + " close-up" };
        camera.aspect = (float)destination.width / destination.height;
        if (floorShot)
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
        DetectiveNotebook.Record("gym:lipstick", "바닥에 떨어진 립스틱",
            images: new Texture[] { renderedCloseUp, floorShotImage });
        BeginViewing();
    }

    void OnEnable() => TapInput.Tapped += OnFloorTap;

    void OnFloorTap(Vector2 screenPosition)
    {
        if (FirstPersonWalker.UsesDesktopMouse || DetectiveNotebook.BlocksInput || EvidenceOpen || menuPaused || !lipstick ||
            PortablePhone.PhoneUI.IsOpen || PortablePhone.PhoneUI.JustClosed ||
            TeamGameSoundSettings.IsOpen || TeamGameSoundSettings.Contains(screenPosition) ||
            caseMenu?.Contains(screenPosition) == true) return;
        Camera camera = Camera.main;
        if (!camera) return;
        Physics.SyncTransforms();
        Ray ray = camera.ScreenPointToRay(screenPosition);
        if (!(interactor.FindTarget(ray) is PortablePhone.PortablePhoneTarget) && PointsAtFloorClues(ray))
            OpenFloorShot();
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
        if (!locked && (caseMenu.Contains(pointer) || TeamGameSoundSettings.Contains(pointer))) return;
        if (PortablePhone.PhoneUI.JustClosed) return;

        if (interactor.FindTarget(ray) is PortablePhone.PortablePhoneTarget phone)
        {
            // The walker dispatches the click while the cursor is locked.
            if (!locked && mouse.leftButton.wasPressedThisFrame) phone.Inspect();
            return;
        }

        showFloorPrompt = PointsAtFloorClues(ray);
        if (showFloorPrompt && mouse.leftButton.wasPressedThisFrame) OpenFloorShot();
        else if (showFloorPrompt && (!locked || interactor.GetTargetAtCenter() == null))
        {
            walker.DrawClueOutline(camera, lipstick);
            foreach (var prop in floorOutlineProps)
                walker.DrawClueOutline(camera, prop);
        }
    }

    void Update()
    {
        if (TeamGameSoundSettings.IsOpen || DetectiveNotebook.BlocksInput) return;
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
            caseMenu.SetVisible(!deduction.IsReportOpen, !FirstPersonWalker.UsesDesktopMouse,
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
        if (deduction.IsReportOpen) return;
        deduction.Open();
        deduction.ShowDeduction();
        SetMenuPaused(true);
    }

    void OpenCaseReport()
    {
        deduction.Open();
        deduction.ShowReport();
        caseMenu.SetVisible(false, false);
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
        if (Cursor.lockState == CursorLockMode.Locked && interactor.GetTargetAtCenter() != null) return;

        Camera camera = Camera.main;
        if (camera && lipstick)
            FirstPersonDetective.DrawInvestigationLabel(camera, FloorClueBounds().center, ref floorPromptStyle);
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
        float gap = Mathf.Max(10f, Screen.height * 0.018f);
        float gridSize = Mathf.Min(Screen.width * 0.88f, Screen.height * 0.82f);
        float frameSize = (gridSize - gap) * 0.5f;
        float border = Mathf.Max(4f, frameSize * 0.025f);
        float imageSize = frameSize - border * 2f;
        float left = (Screen.width - gridSize) * 0.5f + border;
        float top = (Screen.height - gridSize) * 0.5f + border;

        for (int i = 0; i < images.Length; i++)
        {
            Texture2D image = images[i];
            if (!image) continue;
            float aspect = image.width / (float)Mathf.Max(1, image.height);
            float width = Mathf.Min(imageSize, imageSize * aspect);
            float height = width / aspect;
            float cellX = left + (i % 2) * (frameSize + gap);
            float cellY = top + (i / 2) * (frameSize + gap);
            var target = new Rect(cellX + (imageSize - width) * 0.5f,
                cellY + (imageSize - height) * 0.5f, width, height);
            var animated = new Rect(
                Mathf.Lerp(Screen.width * 0.5f, target.x, scale),
                Mathf.Lerp(Screen.height * 0.5f, target.y, scale),
                target.width * scale, target.height * scale);
            DrawFramedImage(image, animated, scale, border * scale);
        }
    }

    static void DrawFramedImage(Texture image, Rect rect, float alpha, float? frameBorder = null)
    {
        float border = frameBorder ?? Mathf.Max(4f, rect.height * 0.025f);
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
