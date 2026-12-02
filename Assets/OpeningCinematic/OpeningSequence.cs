using System;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;

[RequireComponent(typeof(PlayableDirector))]
public sealed class OpeningSequence : MonoBehaviour
{
    [Serializable]
    public struct Pose
    {
        [Range(0, 1)] public float time;
        public Vector3 feet;
        public Vector3 lookAt;
    }

    [Serializable]
    public sealed class Beat
    {
        public string name;
        [Min(.1f)] public float seconds;
        public Pose[] poses;
        public float[] footsteps;
    }

    [Tooltip("Positions in metres relative to the house centre. +Z is indoors and +X is to the right.")]
    public Beat[] beats;
    [Min(.1f)] public float eyeHeight = 1.6f;
    [Range(0, .06f)] public float headBob = .025f;
    [Tooltip("Controls how quickly the gaze turns between Look At targets. Does not change walking speed or clip length.")]
    [Range(.65f, 2.5f)] public float gazeTurnSpeed = 1f;
    [Range(40, 90)] public float walkingFieldOfView = 66;
    public Camera outputCamera;
    [Tooltip("Optional supplied title card. The opening dissolves into the footprint POV.")]
    public Texture2D titleCard;
    [SerializeField, Tooltip("Case photos in display order, after the detective briefing.")]
    Texture2D[] caseBriefingImages = new Texture2D[3];
    [SerializeField, Min(0), Tooltip("Extra space between lines in the radio case briefing at 1600 × 900.")]
    float radioBriefingLineSpacing = 8f;
    [Tooltip("Optional replacement. Put the origin at the grip and point +Z along the fingers.")]
    public GameObject rightHandPrefab;
    [Tooltip("Optional skinned first-person body with arm and finger bones.")]
    public GameObject firstPersonCharacterPrefab;
    [SerializeField] Mesh firstPersonWristMesh;
    [Tooltip("The full character used in the opening shot before the camera reaches eye height.")]
    public GameObject openingWalkPrefab;
    public AudioClip footstepClip, doorClip, paperClip;
    public UnityEvent onFootstep = new UnityEvent();
    public UnityEvent onDoor = new UnityEvent();
    public UnityEvent onPaper = new UnityEvent();

    PlayableDirector director;
    TimelineAsset runtimeTimeline;
    Transform eye, door, handle, letter, hand, footprintTrail;
    Transform coatBody, upperSleeve, lowerSleeve;
    Mesh coatMesh;
    OpeningBoyRig characterRig;
    OpeningWalkRig walkRig;
    CinemachineCamera virtualCamera;
    Renderer paperRenderer;
    AudioSource audioSource;
    AudioSource menuClickSource;
    AudioSource musicSource;
    double musicDspTime;
    [SerializeField] AudioClip openingMusic;
    [SerializeField, Range(0f, 1f)] float openingMusicVolume = .22f;
    VolumeProfile focusProfile;
    DepthOfField focus;
    Volume focusVolume;
    Vector3 origin, paperOnDesk, gripOffset, handleContact, plaqueCenter;
    Quaternion documentFrame;
    Quaternion frame, closedDoor, restingHandle, paperOnDeskRotation;
    float metres, footprintSurfaceHeight, streetStart, footprintStart, footprintSpacing;
    Vector3 plaqueViewingFeet, plaqueFacing;
    float plaqueAttention;
    float paperThickness;
    float titleZoomStartedAt = -1;
    bool startAfterTitleZoom, openingStarted, showingCaseBriefings;
    internal const string CaseNotebookPath = "OpeningCaseImages/NotebookBackground";
    internal const string CasePhotoEntryLabel = "클릭해서 현장조사";
    internal const string CasePhotoEntryFontPath = "Fonts/KCCBangJeongHwan";
    internal const string HotelGymScenePath = "Assets/Scenes/HotelGym.unity";
    internal const string TeamGameScenePath = "Assets/Scenes/TeamGame.unity";
    internal const string MenuClickPath = "MenuUiClick";
    internal const string DialogueButtonPath = "DialogueButton";
    internal const float MenuClickVolume = .45f;
    internal const float CasePhotoEntryCaptionGap = 40f;
    internal const float CasePhotoEntryCaptionHeight = 48f;
    internal const float CasePhotoEntryFontSize = 40f;
    internal static readonly Color CasePhotoEntryInk = new Color(.18f, .18f, .18f);
    const string RadioOpeningDescription =
        "2026년 11월 24일, 비가 내리던 밤. " +
        "이날 정규 라디오 방송을 진행한 DJ 강도윤이 방송국에서 숨진 채 발견되었다. " +
        "현장에 남겨진 증거와 관계자들의 진술을 토대로 사건의 진상을 밝혀내라.";

    internal static readonly (string Title, string Description, string Photo, string ScenePath)[] CaseBriefings =
    {
        ("01. 카페 살인사건",
            "촬영차 인근을 찾은 배우가 카페 밤구름에서 숨진 채 발견됐다. " +
            "카페에 남겨진 단서를 모아 사건의 진상을 밝혀내라.",
            "OpeningCaseImages/HotelGym", HotelGymScenePath),
        ("02. 비 오는 밤의 라디오",
        "2026년 11월 24일, 비가 내리던 밤. " +
        "이날 정규 라디오 방송을 진행한 DJ 강도윤이 방송국에서 숨진 채 발견되었다. " +
        "현장에 남겨진 증거와 관계자들의 진술을 토대로 사건의 진상을 밝혀내라.",
            "OpeningCaseImages/RadioStudio", FirstPersonDetective.RadioScenePath),
        ("03. 교수 살인사건",
            "9년 만의 신작으로 문단에 복귀한 소설가 한지석 교수가 대학 연구실에서 숨진 채 발견되었다. " +
            "용의자들의 증언과 현장에 남겨진 증거를 토대로 사건의 진상을 밝혀내라.",
            "OpeningCaseImages/TeamGame", TeamGameScenePath),
    };
    int caseBriefingIndex;
    Texture2D caseNotebookBackground;
    Texture2D[] casePhotos;
    AsyncOperation caseSceneLoad;
    AsyncOperation caseBriefingUnload;
    static AsyncOperation caseBriefingLoad;
    float dialogueStartedAt = -1;
    GUIStyle presentationButton, dialogueBody, dialogueSpeaker, caseTitle, caseDescription;
    Texture2D detectiveSilhouette, backArrow;
    const string DetectiveLine = "왔군. 오늘 자네가 맡을 사건들이네. 보고서부터 살펴보게.";
    const float TitleZoomSeconds = 1.32f;
    const double OpeningPlaybackSpeed = 1.25;
    const float DoorSwingStart = .33f;
    const float OpeningMusicFadeSeconds = 1f;
    const float FootstepMusicGain = .4f;
    const float FootstepMusicRecoverySeconds = .24f;
    const float PlaqueStopSeconds = 3.3345f;
    const float PlaqueLookSeconds = 2.125f;
    const int WalkSamples = 256;
    const int PlaqueStopSample = 192;
    float[][] walkDistances;
    float[] beatSeconds;
    const float PlaqueDepartureSpeedBoost = .40f;
    float walkSpeed, plaqueArrival, plaqueDepartureSeconds;
    const float PlaqueHandoffSeconds = .65f;
    const float PlaqueFirstPersonLookSeconds = 0f;
    const float PlaquePauseSeconds = PlaqueLookSeconds + PlaqueHandoffSeconds + PlaqueFirstPersonLookSeconds;
    double previousTime = -1;
    double lastFootstepDspTime = double.NegativeInfinity;
    bool ready, waitingForTitleClick;
    readonly List<Material> temporaryMaterials = new List<Material>();
    readonly List<GameObject> suspendedSceneRoots = new List<GameObject>();
    readonly List<(AudioSource Source, int Sample)> suspendedLoops = new();
    Scene previousActiveScene;

    void OnEnable()
    {
        if (musicSource)
        {
            musicDspTime = Math.Max(musicDspTime, AudioSettings.dspTime);
            musicSource.UnPause();
        }
        if (doorMusic)
            doorMusic.UnPause();
        if (ready)
            IsolateOpeningScene();
    }

    void OnDisable()
    {
        if (musicSource)
            musicSource.Pause();
        if (doorMusic)
            doorMusic.Pause();

        // The case loads in Single mode and unloads these scenes with the opening.
        if (caseSceneLoad == null)
        {
            if (previousActiveScene.IsValid() && previousActiveScene.isLoaded)
                SceneManager.SetActiveScene(previousActiveScene);

            foreach (var root in suspendedSceneRoots)
                if (root)
                    root.SetActive(true);

            foreach (var loop in suspendedLoops)
            {
                var source = loop.Source;
                if (!source || !source.isActiveAndEnabled || !source.clip || source.isPlaying)
                    continue;

                source.timeSamples = Mathf.Clamp(loop.Sample, 0, source.clip.samples - 1);
                source.Play();
            }
        }

        suspendedSceneRoots.Clear();
        suspendedLoops.Clear();
        previousActiveScene = default;
    }

    void IsolateOpeningScene()
    {
        var openingScene = gameObject.scene;
        var activeScene = SceneManager.GetActiveScene();
        if (activeScene != openingScene && SceneManager.SetActiveScene(openingScene))
            previousActiveScene = activeScene;

        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded || scene == openingScene)
                continue;

            foreach (var root in scene.GetRootGameObjects())
            {
                if (!root.activeSelf)
                    continue;

                foreach (var source in root.GetComponentsInChildren<AudioSource>())
                    if (source.loop && source.isPlaying && source.clip)
                        suspendedLoops.Add((source, source.timeSamples));

                suspendedSceneRoots.Add(root);
                root.SetActive(false);
            }
        }
    }

    internal static void LoadCaseBriefings()
    {
        const string openingScenePath = "Assets/Scenes/OpeningCinematic.unity";
        if ((caseBriefingLoad != null && !caseBriefingLoad.isDone) ||
            SceneManager.GetSceneByPath(openingScenePath).isLoaded)
            return;

        caseBriefingLoad = SceneManager.LoadSceneAsync(openingScenePath, LoadSceneMode.Additive);
    }

    void Start()
    {
        if (!outputCamera || beats == null || beats.Length != 8 || beats[0].poses == null ||
            beats[0].poses.Length == 0 || !PrepareHouse())
        {
            Debug.LogError("OpeningCinematic could not locate the house FBX landmarks in the scene.", this);
            return;
        }

        IsolateOpeningScene();
        PrepareWalkTiming();
        CreateCameraRig();
        CreateFocus();
        CreateFootprints();
        CreateHand();
        CreateWalkRig();
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0;
        // 클릭 순간 끊기지 않도록 효과음을 미리 불러와 메모리에 올려 둔다
        titleWhoosh = Resources.Load<AudioClip>("TitleZoomWhoosh");
        if (titleWhoosh)
            titleWhoosh.LoadAudioData();
        var menuClick = Resources.Load<AudioClip>(MenuClickPath);
        if (menuClick)
        {
            menuClickSource = gameObject.AddComponent<AudioSource>();
            menuClickSource.playOnAwake = false;
            menuClickSource.spatialBlend = 0;
            menuClickSource.clip = menuClick;
            menuClickSource.volume = MenuClickVolume;
        }
        var music = openingMusic ? openingMusic : Resources.Load<AudioClip>("OpeningMusic");
        if (music)
        {
            musicSource = gameObject.AddComponent<AudioSource>();
            musicSource.playOnAwake = false;
            musicSource.spatialBlend = 0;
            musicSource.clip = music;
            musicSource.volume = openingMusicVolume;
        }
        ready = true;
        // Keep a relaxed hand shape while reaching for and lifting the folder.
        characterRig?.HoldRelaxedFingers();
        Apply(0, 0, 0);

        director = GetComponent<PlayableDirector>();
        var source = director.playableAsset as TimelineAsset;
        var track = source ? FirstTrack(source) : null;
        if (!track || !MatchesInspector(track))
        {
            runtimeTimeline = ScriptableObject.CreateInstance<TimelineAsset>();
            runtimeTimeline.name = "Opening Cinematic (Inspector timings)";
            track = runtimeTimeline.CreateTrack<OpeningTrack>(null, "First-person one take");
            double start = 0;
            for (int i = 0; i < beats.Length; i++)
            {
                var clip = track.CreateClip<OpeningBeatClip>();
                ((OpeningBeatClip)clip.asset).stage = i;
                clip.displayName = beats[i].name;
                clip.start = start;
                clip.duration = Math.Max(.1f, beatSeconds[i]);
                start = clip.end;
            }
            director.playableAsset = runtimeTimeline;
        }
        director.SetGenericBinding(track, this);
        director.extrapolationMode = DirectorWrapMode.Hold;
        director.timeUpdateMode = DirectorUpdateMode.Manual;
        waitingForTitleClick = true;
        director.playOnAwake = false;
        director.time = 0;
        director.Evaluate();
        if (caseBriefingLoad != null)
        {
            caseBriefingLoad = null;
            SkipOpening();
            string previousScenePath = previousActiveScene.path;
            int currentCase = Array.FindIndex(CaseBriefings, briefing => briefing.ScenePath == previousScenePath);
            if (currentCase >= 0)
                caseBriefingIndex = currentCase;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
#if UNITY_EDITOR
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (!this || !Application.isPlaying)
                return;

            // A hidden Game view can leave the player loop on its first frame.
            var gameViewType = Type.GetType("UnityEditor.GameView, UnityEditor");
            if (gameViewType != null)
            {
                var gameView = UnityEditor.EditorWindow.GetWindow(gameViewType);
                gameView.Show();
                gameView.Focus();
                UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
            }
        };
#endif
    }

    static OpeningTrack FirstTrack(TimelineAsset timeline)
    {
        foreach (var track in timeline.GetOutputTracks())
            if (track is OpeningTrack openingTrack)
                return openingTrack;
        return null;
    }

    bool MatchesInspector(OpeningTrack track)
    {
        int count = 0;
        foreach (var clip in track.GetClips())
        {
            if (!(clip.asset is OpeningBeatClip asset) || asset.stage < 0 || asset.stage >= beats.Length ||
                Math.Abs(clip.duration - beatSeconds[asset.stage]) > .001)
                return false;
            count++;
        }
        return count == beats.Length;
    }

    bool PrepareHouse()
    {
        var parts = new Dictionary<string, Transform>(StringComparer.Ordinal);
        foreach (var root in gameObject.scene.GetRootGameObjects())
            foreach (var part in root.GetComponentsInChildren<Transform>(true))
                parts.TryAdd(part.name, part);

        if (!parts.TryGetValue("Ground floor", out var floor) ||
            !parts.TryGetValue("Sidewalk base", out var pavement) ||
            !parts.TryGetValue("Blank wooden plaque", out var sign) ||
            (!parts.TryGetValue("Request_File_Folder", out letter) &&
             !parts.TryGetValue("Blank_Request_Letter", out letter)) ||
            !parts.TryGetValue("EntranceDoor_Pivot_1", out door) ||
            !parts.TryGetValue("EntranceDoor_Pivot_-1", out var otherDoor))
            return false;

        var floorBounds = floor.GetComponent<Renderer>().bounds;
        var pavementBounds = pavement.GetComponent<Renderer>().bounds;
        Vector3 sidewalkAxis = Vector3.ProjectOnPlane(pavement.right, Vector3.up).normalized;
        Vector3 towardHouse = Vector3.ProjectOnPlane(floorBounds.center - pavementBounds.center, Vector3.up);
        Vector3 forward = Vector3.ProjectOnPlane(towardHouse, sidewalkAxis).normalized;
        frame = Quaternion.LookRotation(forward, Vector3.up);
        var right = frame * Vector3.right;
        metres = Vector3.Dot(floorBounds.size, new Vector3(Mathf.Abs(right.x), 0, Mathf.Abs(right.z))) / 10f;
        origin = new Vector3(floorBounds.center.x, pavementBounds.max.y, floorBounds.center.z);
        float sidewalkHalfWidth = Vector3.Dot(pavementBounds.extents,
            new Vector3(Mathf.Abs(right.x), 0, Mathf.Abs(right.z)));
        streetStart = (Vector3.Dot(pavementBounds.center - origin, right) - sidewalkHalfWidth) / metres;
        footprintSurfaceHeight = parts.TryGetValue("Sidewalk slab", out var slab)
            ? (slab.GetComponent<Renderer>().bounds.max.y - origin.y) / metres
            : 0;
        var plaqueBounds = sign.GetComponent<Renderer>().bounds;
        plaqueCenter = plaqueBounds.center;
        float stopProgress = PlaqueStopSeconds / (beats[0].seconds - PlaquePauseSeconds);
        Sample(beats[0].poses, stopProgress, true, out var sidewalkFeet, out _);
        // The model's thinner horizontal axis is perpendicular to the face of the plaque.
        Vector3 size = plaqueBounds.size;
        float across = Mathf.Abs(right.x) * size.x + Mathf.Abs(right.z) * size.z;
        float depth = Mathf.Abs(forward.x) * size.x + Mathf.Abs(forward.z) * size.z;
        Vector3 normal = across < depth ? right : forward;
        if (Vector3.Dot(World(sidewalkFeet) - plaqueCenter, normal) < 0)
            normal = -normal;
        plaqueFacing = -normal;
        Vector3 viewingPoint = plaqueCenter + normal * (1.15f * metres + Mathf.Min(across, depth) * .5f);
        plaqueViewingFeet = Quaternion.Inverse(frame) * (viewingPoint - origin) / metres;
        plaqueViewingFeet.y = sidewalkFeet.y;

        AlignDoor(door);
        AlignDoor(otherDoor);
        SealFrontDoor(door, otherDoor);
        if (parts.TryGetValue("Entrance step", out var landing))
            ExtendLanding(landing);
        closedDoor = door.rotation;
        foreach (var item in door.GetComponentsInChildren<Transform>())
            if (item.name.StartsWith("Door handle", StringComparison.Ordinal))
                handle = item;
        if (!handle)
            return false;

        restingHandle = handle.localRotation;
        var handleBounds = handle.GetComponent<Renderer>().bounds;
        // Rest the palm on the knob itself rather than in front of it.
        handleContact = handle.InverseTransformPoint(handleBounds.center -
            forward * (.005f * metres) + Vector3.up * (.040f * metres));
        paperOnDesk = letter.position;
        paperOnDeskRotation = letter.rotation;
        paperRenderer = letter.GetComponent<Renderer>();
        bool readsFromFarSide = Vector3.Dot(World(beats[7].poses[0].feet) - paperOnDesk, forward) > 0;
        documentFrame = readsFromFarSide ? frame * Quaternion.Euler(0, 180, 0) : frame;
        Bounds paperBounds = paperRenderer.bounds;
        paperThickness = paperBounds.size.y;
        Vector3 gripSide = documentFrame * new Vector3(1, 0, -1);
        Vector3 corner = new Vector3(
            paperBounds.center.x + gripSide.x * paperBounds.extents.x * .95f,
            paperBounds.max.y,
            paperBounds.center.z + gripSide.z * paperBounds.extents.z * .95f);
        gripOffset = letter.InverseTransformPoint(corner);
        DressLighting(floor.transform.root);
        return true;
    }

    void DressLighting(Transform house)
    {
        foreach (var light in house.GetComponentsInChildren<Light>())
        {
            // FBX stores Blender wattage on import. Set URP light levels for this shot.
            light.intensity = light.name switch
            {
                "Light" => .55f,
                "Street lamp light" => 1.65f,
                "Desk warm light" => 1.45f,
                "Basement dim light" => .45f,
                _ => 1.75f
            };
            light.range = (light.name == "Desk warm light" ? 2.2f : 4.8f) * metres;
        }
    }

    void AlignDoor(Transform pivot)
    {
        foreach (var leaf in pivot.GetComponentsInChildren<Renderer>())
        {
            if (!leaf.name.StartsWith("Door leaf", StringComparison.Ordinal))
                continue;
            Vector3 local = Quaternion.Inverse(frame) * (leaf.bounds.center - origin) / metres;
            float side = Mathf.Sign(Vector3.Dot(pivot.position - origin, frame * Vector3.right));
            Vector3 correction = World(new Vector3(side * .45f, local.y, -3.10f)) - leaf.bounds.center;
            foreach (Transform part in pivot)
                part.position += correction;
            return;
        }
    }

    static Renderer DoorLeaf(Transform pivot)
    {
        foreach (var leaf in pivot.GetComponentsInChildren<Renderer>())
            if (leaf.name.StartsWith("Door leaf", StringComparison.Ordinal))
                return leaf;
        return null;
    }

    // Cover the slits between the two leaves and around the frame so the lit hall doesn't show through.
    void SealFrontDoor(Transform pivot, Transform otherPivot)
    {
        var leaf = DoorLeaf(pivot);
        var otherLeaf = DoorLeaf(otherPivot);
        if (!leaf || !otherLeaf)
            return;

        Bounds both = leaf.bounds;
        both.Encapsulate(otherLeaf.bounds);
        Vector3 right = frame * Vector3.right;
        Vector3 outward = Vector3.ProjectOnPlane(both.center - origin, Vector3.up);
        outward = Vector3.Dot(outward, frame * Vector3.forward) >= 0 ? frame * Vector3.forward : frame * Vector3.back;
        float halfWidth = Mathf.Abs(Vector3.Dot(both.extents, new Vector3(Mathf.Abs(right.x), 0, Mathf.Abs(right.z))));
        float halfDepth = Mathf.Abs(Vector3.Dot(both.extents, new Vector3(Mathf.Abs(outward.x), 0, Mathf.Abs(outward.z))));
        Vector3 face = both.center + outward * halfDepth;
        float height = both.size.y;
        var rotation = Quaternion.LookRotation(outward, Vector3.up);
        var material = leaf.sharedMaterial;

        Transform Strip(string name, Vector3 centre, Vector3 size, Transform parent)
        {
            var strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
            strip.name = name;
            Destroy(strip.GetComponent<Collider>());
            strip.GetComponent<Renderer>().sharedMaterial = material;
            strip.transform.SetPositionAndRotation(centre, rotation);
            strip.transform.localScale = size;
            strip.transform.SetParent(parent, true);
            return strip.transform;
        }

        float m = metres;
        // Centre cover rides on one leaf so it swings open with it.
        // Fixed stops just outside the leaves on both sides and across the top.
        float stopWidth = .07f * m;
        Vector3 stopCentre = face + outward * (.01f * m) + Vector3.up * (.03f * m);
        foreach (float side in new[] { -1f, 1f })
            Strip("Front door stop", stopCentre + right * side * (halfWidth + stopWidth * .5f - .015f * m),
                new Vector3(stopWidth, height + .06f * m, .02f * m), pivot.parent);
        Strip("Front door head stop", face + outward * (.01f * m) + Vector3.up * (height * .5f + .02f * m),
            new Vector3(2 * halfWidth + 2 * stopWidth, .07f * m, .02f * m), pivot.parent);
    }

    void ExtendLanding(Transform landing)
    {
        var forward = frame * Vector3.forward;
        var bounds = landing.GetComponent<Renderer>().bounds;
        float depth = Vector3.Dot(bounds.size, new Vector3(Mathf.Abs(forward.x), 0, Mathf.Abs(forward.z)));
        float gap = Vector3.Dot(door.position - bounds.center, forward) + .115f * metres - depth * .5f;
        if (gap <= .01f * metres)
            return;

        var localForward = landing.InverseTransformDirection(forward);
        int depthAxis = Mathf.Abs(localForward.x) > Mathf.Abs(localForward.z) ? 0 : 2;
        if (Mathf.Abs(localForward.y) > Mathf.Abs(localForward[depthAxis]))
            depthAxis = 1;
        var scale = landing.localScale;
        scale[depthAxis] *= (depth + gap) / depth;
        landing.localScale = scale;
        landing.position += forward * (gap * .5f);
    }

    void CreateCameraRig()
    {
        outputCamera.fieldOfView = walkingFieldOfView;
        outputCamera.nearClipPlane = .035f * metres;
        outputCamera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        var rig = new GameObject("First Person | Cinemachine");
        rig.transform.SetParent(transform, false);
        eye = rig.transform;
        virtualCamera = rig.AddComponent<CinemachineCamera>();
        virtualCamera.Lens.FieldOfView = outputCamera.fieldOfView;
        virtualCamera.Lens.NearClipPlane = outputCamera.nearClipPlane;
        virtualCamera.Lens.FarClipPlane = outputCamera.farClipPlane;
        var brain = outputCamera.gameObject.AddComponent<CinemachineBrain>();
        brain.UpdateMethod = CinemachineBrain.UpdateMethods.LateUpdate;
    }

    void CreateFocus()
    {
        focusVolume = gameObject.AddComponent<Volume>();
        focusVolume.isGlobal = true;
        focusVolume.priority = 50;
        focusVolume.weight = 0;
        focusProfile = ScriptableObject.CreateInstance<VolumeProfile>();
        focusVolume.sharedProfile = focusProfile;
        focus = focusProfile.Add<DepthOfField>(true);
        focus.mode.value = DepthOfFieldMode.Bokeh;
        focus.aperture.value = 4.5f;
        focus.focalLength.value = 62;
    }

    void CreateHand()
    {
        if (firstPersonCharacterPrefab)
        {
            var character = Instantiate(firstPersonCharacterPrefab, transform).transform;
            character.name = "Opening first-person rig";
            character.localScale *= metres;
            var skin = character.GetComponentInChildren<SkinnedMeshRenderer>();
            // The arm moves far from its bind pose, so keep its bounds current or it gets culled.
            if (skin)
                skin.updateWhenOffscreen = true;
            if (firstPersonWristMesh && skin && firstPersonWristMesh.bindposes.Length == skin.bones.Length)
                skin.sharedMesh = firstPersonWristMesh;
            characterRig = OpeningBoyRig.Bind(character, metres);
            if (characterRig != null)
                return;
            Destroy(character.gameObject);
            Debug.LogWarning("The first-person FBX is missing arm, grip, or finger bones.", this);
        }

        if (rightHandPrefab)
        {
            hand = Instantiate(rightHandPrefab, transform).transform;
        }
        else
        {
            hand = new GameObject("Right hand | temporary glove").transform;
            hand.SetParent(transform, false);
            var leather = NewMaterial(new Color(.095f, .057f, .037f));
            Primitive("Palm", hand, new Vector3(.005f, 0, -.066f), new Vector3(.083f, .038f, .119f), leather);
            for (int i = 0; i < 4; i++)
                Primitive("Finger", hand, new Vector3(-.028f + i * .019f, -.007f, -.012f),
                    new Vector3(.019f, .021f, .057f - Mathf.Abs(i - 1) * .006f), leather);
            var thumb = Primitive("Thumb", hand, new Vector3(-.043f, -.007f, -.044f),
                new Vector3(.024f, .026f, .065f), leather);
            thumb.localRotation = Quaternion.Euler(0, -28, 0);
        }
        var coat = NewMaterial(new Color(.20f, .116f, .068f));
        coatBody = new GameObject("First-person coat and arm").transform;
        coatBody.SetParent(transform, false);
        coatBody.localScale = Vector3.one * metres;
        CreateCoatTorso(coat);
        upperSleeve = Primitive("Upper sleeve", coatBody, Vector3.zero, Vector3.one, coat);
        lowerSleeve = Primitive("Forearm sleeve", coatBody, Vector3.zero, Vector3.one, coat);
        coatBody.gameObject.SetActive(false);
        hand.localScale *= metres;
        hand.gameObject.SetActive(false);
    }

    void CreateWalkRig()
    {
        if (!openingWalkPrefab)
            return;

        var character = Instantiate(openingWalkPrefab, transform).transform;
        character.name = "Opening walk rig";
        character.localScale *= metres;
        walkRig = OpeningWalkRig.Bind(character);
        if (walkRig == null)
        {
            Destroy(character.gameObject);
            Debug.LogWarning("The walk FBX is missing leg bones or its skinned mesh.", this);
        }
    }

    void CreateCoatTorso(Material coat)
    {
        var torso = new GameObject("Tailored coat torso");
        torso.transform.SetParent(coatBody, false);
        // A broad shoulder and flat chest panel, tapering inward at the waist.
        var outline = new[]
        {
            new Vector2(-.73f, 1), new Vector2(.73f, 1), new Vector2(1, .55f), new Vector2(1, -.55f),
            new Vector2(.73f, -1), new Vector2(-.73f, -1), new Vector2(-1, -.55f), new Vector2(-1, .55f)
        };
        var vertices = new Vector3[16];
        var triangles = new List<int>(84);
        for (int i = 0; i < 8; i++)
        {
            var p = outline[i];
            vertices[i] = new Vector3(p.x * .17f, -.78f, p.y * .13f + .08f);
            vertices[i + 8] = new Vector3(p.x * .225f, -.31f, p.y * .14f + .095f);
            int next = (i + 1) % 8;
            triangles.AddRange(new[] { i, next, i + 8, next, next + 8, i + 8 });
        }
        for (int i = 1; i < 7; i++)
            triangles.AddRange(new[] { 8, 8 + i, 9 + i, 0, i + 1, i });
        coatMesh = new Mesh { name = "Tailored coat torso", vertices = vertices, triangles = triangles.ToArray() };
        coatMesh.RecalculateNormals();
        torso.AddComponent<MeshFilter>().sharedMesh = coatMesh;
        torso.AddComponent<MeshRenderer>().sharedMaterial = coat;
    }

    Material NewMaterial(Color color)
    {
        var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = color };
        material.SetFloat("_Smoothness", .2f);
        temporaryMaterials.Add(material);
        return material;
    }

    static Transform Primitive(string name, Transform parent, Vector3 position, Vector3 scale, Material material)
    {
        var obj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        obj.name = name;
        Destroy(obj.GetComponent<Collider>());
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = position;
        obj.transform.localScale = scale;
        obj.GetComponent<Renderer>().sharedMaterial = material;
        return obj.transform;
    }

    void CreateFootprints()
    {
        var ink = NewMaterial(new Color(.018f, .014f, .012f));
        var prints = new GameObject("Footprints | POV match").transform;
        footprintTrail = prints;
        prints.SetParent(transform, false);
        var opening = beats[0].poses[0];
        footprintStart = Mathf.Max(streetStart + .24f, opening.feet.x - .46f);
        var trailStart = new Vector3(footprintStart, footprintSurfaceHeight + .004f, opening.feet.z);
        float trailLength = Mathf.Max(0, -3.12f - footprintStart);
        int printCount = Mathf.Max(1, Mathf.RoundToInt(trailLength / .55f) + 1);
        footprintSpacing = trailLength / Mathf.Max(1, printCount - 1);
        prints.SetPositionAndRotation(World(trailStart), frame * Quaternion.Euler(0, 90, 0));
        prints.localScale = Vector3.one * metres;
        for (int i = 0; i < printCount; i++)
        {
            bool left = i % 2 == 0;
            var pivot = new GameObject(left ? "Left print" : "Right print").transform;
            pivot.SetParent(prints, false);
            pivot.localPosition = new Vector3(left ? -.115f : .115f, 0, i * footprintSpacing);
            pivot.localRotation = Quaternion.Euler(0, left ? -9 : 11, 0);
            Primitive("Toe", pivot, new Vector3(0, 0, .086f), new Vector3(.155f, .006f, .23f), ink);
            Primitive("Heel", pivot, new Vector3(0, 0, -.067f), new Vector3(.111f, .006f, .15f), ink);
        }
    }

    Vector3 World(Vector3 point) => origin + frame * point * metres;

    static bool IsWalking(int stage) => stage != 3 && stage != 7;

    float PostPlaqueWalkSpeed => walkSpeed * (1f + PlaqueDepartureSpeedBoost);

    float AuthoredWalkSeconds(int stage) => beats[stage].seconds - (stage == 0 ? PlaquePauseSeconds : 0);

    float WalkSampleTime(int stage, int index)
    {
        if (stage != 0)
            return (float)index / WalkSamples;

        float stop = PlaqueStopSeconds / AuthoredWalkSeconds(stage);
        return index <= PlaqueStopSample
            ? Mathf.Lerp(0, stop, (float)index / PlaqueStopSample)
            : Mathf.Lerp(stop, 1, (float)(index - PlaqueStopSample) / (WalkSamples - PlaqueStopSample));
    }

    void SampleWalk(int stage, float progress, out Vector3 feet, out Vector3 target, out float atPlaque)
    {
        Sample(beats[stage].poses, progress, true, out feet, out target);
        float movementTime = progress * AuthoredWalkSeconds(stage);
        atPlaque = stage == 0
            ? Ease(PlaqueStopSeconds - .85f, PlaqueStopSeconds, movementTime) *
              (1 - Ease(PlaqueStopSeconds, AuthoredWalkSeconds(stage), movementTime))
            : 0;
        feet = Vector3.Lerp(feet, plaqueViewingFeet, atPlaque);
    }

    void PrepareWalkTiming()
    {
        walkDistances = new float[beats.Length][];
        beatSeconds = new float[beats.Length];
        var first = beats[0].poses;
        walkSpeed = Vector3.Distance(first[0].feet, first[1].feet) /
            ((first[1].time - first[0].time) * AuthoredWalkSeconds(0));

        for (int stage = 0; stage < beats.Length; stage++)
        {
            beatSeconds[stage] = beats[stage].seconds;
            if (!IsWalking(stage))
                continue;

            var distances = walkDistances[stage] = new float[WalkSamples + 1];
            SampleWalk(stage, 0, out var previous, out _, out _);
            for (int i = 1; i <= WalkSamples; i++)
            {
                SampleWalk(stage, WalkSampleTime(stage, i), out var feet, out _, out _);
                distances[i] = distances[i - 1] + Vector3.Distance(previous, feet);
                previous = feet;
            }
            beatSeconds[stage] = distances[WalkSamples] / (stage == 0 ? walkSpeed : PostPlaqueWalkSpeed);
        }
        plaqueArrival = walkDistances[0][PlaqueStopSample] / walkSpeed;
        float departureAtBaseSpeed = beatSeconds[0] - plaqueArrival;
        plaqueDepartureSeconds = departureAtBaseSpeed / (1f + PlaqueDepartureSpeedBoost * .5f);
        beatSeconds[0] = plaqueArrival + PlaquePauseSeconds + plaqueDepartureSeconds;
    }

    float OpeningWalkDistance(float elapsed)
    {
        if (elapsed <= plaqueArrival)
            return elapsed * walkSpeed;

        float stopDistance = walkDistances[0][PlaqueStopSample];
        float departureTime = elapsed - plaqueArrival - PlaquePauseSeconds;
        if (departureTime <= 0 || plaqueDepartureSeconds <= 0)
            return stopDistance;

        float u = Mathf.Clamp01(departureTime / plaqueDepartureSeconds);
        // Integrate the smooth acceleration, ending at the speed used for the remaining walk.
        float boostDistance = PlaqueDepartureSpeedBoost * u * u * u * (1f - .5f * u);
        return stopDistance + (u + boostDistance) * plaqueDepartureSeconds * walkSpeed;
    }

    float WalkProgress(int stage, float distance)
    {
        var distances = walkDistances[stage];
        int next = Array.BinarySearch(distances, distance);
        if (next >= 0)
            return WalkSampleTime(stage, next);

        next = ~next;
        if (next == 0 || next == distances.Length)
            return next == 0 ? 0 : 1;

        float fraction = Mathf.InverseLerp(distances[next - 1], distances[next], distance);
        return Mathf.Lerp(WalkSampleTime(stage, next - 1), WalkSampleTime(stage, next), fraction);
    }

    internal void Apply(int stage, float progress, double time)
    {
        if (!ready || walkDistances == null || stage < 0 || stage >= beats.Length || beats[stage].poses == null || beats[stage].poses.Length == 0)
            return;
        var beat = beats[stage];
        var poses = beat.poses;
        bool walks = IsWalking(stage);
        float elapsed = progress * beatSeconds[stage];
        float distance = stage == 0 ? OpeningWalkDistance(elapsed) : elapsed * PostPlaqueWalkSpeed;
        bool stoppedAtPlaque = stage == 0 && elapsed >= plaqueArrival && elapsed < plaqueArrival + PlaquePauseSeconds;
        Vector3 feet, target;
        float atPlaque = 0;
        if (walks)
            SampleWalk(stage, WalkProgress(stage, distance), out feet, out target, out atPlaque);
        else
            Sample(poses, progress, false, out feet, out target);
        for (int i = 0; i < footprintTrail.childCount; i++)
        {
            var print = footprintTrail.GetChild(i).gameObject;
            bool behind = stage != 0 || footprintStart + i * footprintSpacing <= feet.x - .29f;
            if (print.activeSelf != behind)
                print.SetActive(behind);
        }
        float stride = walks && !stoppedAtPlaque ? Mathf.Clamp01(walkSpeed / .8f) : 0;
        if (stage == 6)
            stride *= 1 - Ease(.72f, 1, progress);
        float walkedSeconds = walks ? distance / walkSpeed : 0;
        for (int i = 0; i < stage; i++)
            if (IsWalking(i))
                walkedSeconds += walkDistances[i][WalkSamples] / walkSpeed;
        float walkingPhase = walkedSeconds * 9f;
        // Hold the view still once the folder is being lifted and read.
        float idleBob = stage == 7 ? 1 - Ease(.20f, .40f, progress) : 1;
        float bob = Mathf.Sin(walkingPhase) * headBob * stride +
            Mathf.Sin((float)time * 2.2f) * .003f * (1f - stride) * idleBob;
        Vector3 position = World(feet + Vector3.up * (eyeHeight + bob * (1 - atPlaque)));
        Vector3 look = World(target) - position;
        Quaternion rotation = look.sqrMagnitude > .000001f ? Quaternion.LookRotation(look, Vector3.up) : frame;
        FrameOpeningWalk(stage, elapsed, feet, bob, atPlaque, distance, ref position, ref rotation);
        if (stage >= 6)
            FrameDeskGaze(stage, progress, elapsed, ref position, ref rotation);
        eye.SetPositionAndRotation(position, rotation);

        float opening = stage > 3 ? 1 : stage == 3 ? Ease(DoorSwingStart, .73f, progress) : 0;
        door.rotation = Quaternion.AngleAxis(99f * opening, Vector3.up) * closedDoor;
        float turning = stage == 3 ? Ease(.18f, .35f, progress) * (1 - Ease(.51f, .72f, progress)) : 0;
        handle.localRotation = restingHandle * Quaternion.AngleAxis(-16f * turning, Vector3.forward);

        float lifting = stage == 7 ? Ease(.24f, .60f, progress) : 0;
        var paperRead = position + rotation * new Vector3(0, -.044f, .61f) * metres;
        var paperReadRotation = rotation * Quaternion.Euler(-90, 0, 0) * Quaternion.Inverse(documentFrame) * paperOnDeskRotation;
        float edgeLift = stage == 7 ? Ease(.18f, .24f, progress) : 0;
        var deskPaperRotation = Quaternion.AngleAxis(16f * edgeLift, documentFrame * Vector3.right) * paperOnDeskRotation;
        Vector3 liftedPaper = Vector3.Lerp(paperOnDesk + Vector3.up * (.046f * edgeLift * metres), paperRead, lifting);
        liftedPaper += Vector3.up * (.10f * Mathf.Sin(lifting * Mathf.PI) * metres);
        letter.SetPositionAndRotation(liftedPaper, Quaternion.Slerp(deskPaperRotation, paperReadRotation, lifting));
        PoseHand(stage, progress, position, rotation, lifting);

        float focusWeight = plaqueAttention * .65f;
        Vector3 focusTarget = paperRenderer.bounds.center;
        if (plaqueAttention > 0)
            focusTarget = plaqueCenter;
        if (stage >= 6)
        {
            focusWeight = stage == 6 ? Ease(.53f, 1, progress) : 1;
        }
        focusVolume.weight = focusWeight;
        float blur = Mathf.Sqrt(focusWeight);
        focus.aperture.value = Mathf.Lerp(30, 5.6f, blur);
        focus.focalLength.value = Mathf.Lerp(22, 62, blur);
        focus.focusDistance.value = Mathf.Max(.1f, Vector3.Dot(focusTarget - position, rotation * Vector3.forward));
    }

    void FrameDeskGaze(int stage, float progress, float elapsed, ref Vector3 position, ref Quaternion rotation)
    {
        Pose approach = beats[6].poses[0];
        Pose stop = beats[7].poses[0];
        Vector3 initialView = World(approach.lookAt) - World(approach.feet + Vector3.up * eyeHeight);
        Vector3 finalView = paperOnDesk - World(stop.feet + Vector3.up * eyeHeight);
        Vector3 initialHeading = Vector3.ProjectOnPlane(initialView, Vector3.up);
        Vector3 finalHeading = Vector3.ProjectOnPlane(finalView, Vector3.up);

        // One turn spans the walking and inspection clips. Tilt down shortly after the head starts turning.
        float turnTime = stage == 6 ? elapsed : beatSeconds[6] + elapsed;
        float turnStart = beatSeconds[6] * .12f;
        float turnEnd = beatSeconds[6] + beatSeconds[7] * .15f;
        float yaw = Vector3.SignedAngle(initialHeading, finalHeading, Vector3.up);
        Vector3 heading = Quaternion.AngleAxis(yaw * Ease(turnStart, turnEnd, turnTime), Vector3.up) *
            initialHeading.normalized;
        float initialPitch = Mathf.Atan2(initialView.y, initialHeading.magnitude);
        float finalPitch = Mathf.Atan2(finalView.y, finalHeading.magnitude);
        float pitch = Mathf.Lerp(initialPitch, finalPitch,
            Ease(Mathf.Lerp(turnStart, turnEnd, .20f), turnEnd, turnTime));
        rotation = Quaternion.LookRotation(heading * Mathf.Cos(pitch) + Vector3.up * Mathf.Sin(pitch), Vector3.up);

        if (stage != 7)
            return;

        float reachView = Ease(.07f, .22f, progress) * (1 - Ease(.30f, .60f, progress));
        position += (finalHeading.normalized * .10f - Vector3.up * .13f) * (reachView * metres);
        float followPaper = Ease(.09f, .19f, progress);
        rotation = Quaternion.Slerp(rotation, Quaternion.LookRotation(paperOnDesk - position, Vector3.up), followPaper);

        var readingPose = beats[7].poses[^1];
        Quaternion readingView = Quaternion.LookRotation(World(readingPose.lookAt) - position, Vector3.up);
        rotation = Quaternion.Slerp(rotation, readingView, Ease(.29f, .64f, progress));
    }

    void FrameOpeningWalk(int stage, float elapsed, Vector3 feet, float bob, float atPlaque, float walked,
        ref Vector3 position, ref Quaternion rotation)
    {
        plaqueAttention = 0;
        virtualCamera.Lens.FieldOfView = walkingFieldOfView;
        if (stage != 0)
        {
            walkRig?.SetVisible(false);
            return;
        }

        float handoffStart = plaqueArrival + PlaqueLookSeconds;
        float handoffTime = Mathf.Clamp01((elapsed - handoffStart) / PlaqueHandoffSeconds);
        float handoff = handoffTime * handoffTime * handoffTime * (handoffTime * (handoffTime * 6f - 15f) + 10f);
        plaqueAttention = atPlaque;
        Vector3 eyePosition = position;
        Quaternion eyeRotation = Quaternion.Slerp(rotation,
            Quaternion.LookRotation(plaqueCenter - eyePosition, Vector3.up), atPlaque);
        if (handoffTime >= 1)
        {
            walkRig?.SetVisible(false);
            rotation = eyeRotation;
            return;
        }

        Vector3 walkerPosition = World(feet);
        Quaternion walkingDirection = frame * Quaternion.Euler(0, 90, 0);
        Quaternion facing = Quaternion.Slerp(walkingDirection, Quaternion.LookRotation(plaqueFacing), atPlaque);
        if (footprintSpacing > 0)
            walkRig?.Pose(walkerPosition, facing, walked + beats[0].poses[0].feet.x - footprintStart, footprintSpacing, metres, atPlaque, plaqueCenter);

        float pullBack = Ease(.36f, 2.85f, elapsed);
        var following = World(feet + new Vector3(Mathf.Lerp(-1.43f, -1.15f, pullBack),
            .62f + bob * .24f, -.18f));
        var footLevel = World(feet + new Vector3(Mathf.Lerp(-.64f, .04f, pullBack), .06f, .015f));
        // Frame the boy and the plaque together from behind and to one side.
        Vector3 cameraSide = Vector3.Cross(Vector3.up, plaqueFacing);
        Vector3 plaqueShot = World(plaqueViewingFeet) +
            (-1.55f * plaqueFacing + 1.35f * cameraSide + 1.5f * Vector3.up) * metres;
        Vector3 chest = walkerPosition + Vector3.up * (eyeHeight * .72f * metres);
        Vector3 shotTarget = Vector3.Lerp(chest, plaqueCenter, .5f);
        position = Vector3.Lerp(following, plaqueShot, atPlaque);
        rotation = Quaternion.LookRotation(Vector3.Lerp(footLevel, shotTarget, atPlaque) - position, Vector3.up);
        float shotFov = Mathf.Lerp(Mathf.Lerp(34, walkingFieldOfView, pullBack), 54, atPlaque);
        // Approach from beside the head so the camera clears the boy's shoulder.
        Vector3 besideHead = eyePosition + (.85f * cameraSide + .35f * plaqueFacing) * metres;
        position = Vector3.Lerp(Vector3.Lerp(position, besideHead, handoff),
            Vector3.Lerp(besideHead, eyePosition, handoff), handoff);
        rotation = Quaternion.Slerp(rotation, eyeRotation, handoff);
        virtualCamera.Lens.FieldOfView = Mathf.Lerp(shotFov, walkingFieldOfView, handoff);
        walkRig?.SetVisible(handoff == 0 || (position - eyePosition).sqrMagnitude > .16f * metres * metres);
    }

    void PoseHand(int stage, float progress, Vector3 position, Quaternion rotation, float lifting)
    {
        bool atDoor = stage == 3 && progress > .02f && progress < .66f;
        bool atPaper = stage == 7 && progress > .015f;
        if (characterRig != null)
            characterRig.SetVisible(atDoor || atPaper);
        else
        {
            hand.gameObject.SetActive(atDoor || atPaper);
            coatBody.gameObject.SetActive(atDoor || atPaper);
        }
        if (!atDoor && !atPaper)
            return;

        Vector3 contact = atDoor ? handle.TransformPoint(handleContact) : letter.TransformPoint(gripOffset);
        Vector3 parked = atDoor
            ? position + frame * new Vector3(.24f, -.64f, .26f) * metres
            : position + rotation * new Vector3(.30f, -.40f, .10f) * metres;
        float reach = atDoor
            ? Ease(.02f, .24f, progress) * (1 - Ease(.45f, .66f, progress))
            : Ease(.015f, .24f, progress);
        // Approach the paper from above until the fingers reach its corner.
        Vector3 grip = Vector3.Lerp(parked, contact, reach);
        if (atPaper)
            grip += Vector3.up * (Mathf.Sin(Mathf.PI * reach) * .17f * metres);
        Vector3 approach = atDoor
            ? Quaternion.Slerp(Quaternion.identity, door.rotation * Quaternion.Inverse(closedDoor), reach * .74f) *
              (frame * new Vector3(-.14f, .13f, 1)) :
            Vector3.Slerp(documentFrame * new Vector3(-.25f, -.18f, 1), rotation * new Vector3(-.32f, .05f, 1), lifting);
        Vector3 handUp = Vector3.up;
        Vector3 thumbContact = default, indexContact = default;
        Vector3 pageNormal = Vector3.up;
        float paperPinch = atPaper ? Ease(.21f, .30f, progress) : 0;
        if (atPaper)
        {
            pageNormal = letter.rotation * Quaternion.Inverse(paperOnDeskRotation) * Vector3.up;
            Vector3 towardPage = Vector3.ProjectOnPlane(paperRenderer.bounds.center - contact, pageNormal).normalized;

            // Thumb pad rests on the front cover; the index presses the back cover.
            thumbContact = contact + (towardPage * .028f + pageNormal * .012f) * metres;
            indexContact = contact + towardPage * (.075f * metres) -
                pageNormal * (paperThickness + .014f * metres);
            grip += (towardPage * .010f - pageNormal * .066f) * (metres * paperPinch);

            Quaternion initial = Quaternion.LookRotation(approach, Vector3.up);
            // The edge of this right hand on the thumb side is the negative X axis of its grip basis.
            Vector3 crossPage = Vector3.Cross(pageNormal, towardPage);
            Quaternion pinch = Quaternion.AngleAxis(35f * paperPinch, crossPage) *
                Quaternion.LookRotation(towardPage, crossPage);
            Quaternion handPose = Quaternion.Slerp(initial, pinch, Ease(.10f, .24f, progress));
            approach = handPose * Vector3.forward;
            handUp = handPose * Vector3.up;
        }
        if (characterRig != null)
        {
            float curl = atDoor
                ? Ease(.17f, .29f, progress) * (1 - Ease(.445f, .59f, progress))
                : .33f * Ease(.15f, .25f, progress);
            characterRig.Pose(position, atDoor ? frame : rotation, grip, approach, handUp,
                curl, atDoor ? .37f : 1 - lifting, atDoor, paperPinch,
                thumbContact, indexContact, pageNormal);
            return;
        }
        hand.SetPositionAndRotation(grip, Quaternion.LookRotation(approach, handUp));
        var upright = Quaternion.LookRotation(Vector3.ProjectOnPlane(rotation * Vector3.forward, Vector3.up));
        coatBody.SetPositionAndRotation(position, upright);
        Vector3 shoulder = new Vector3(.20f, -.345f, .105f);
        Vector3 wrist = coatBody.InverseTransformPoint(hand.TransformPoint(new Vector3(0, 0, -.13f)));
        Vector3 elbow = Vector3.Lerp(shoulder, wrist, .48f) + new Vector3(.075f, -.085f, -.025f);
        PoseSleeve(upperSleeve, shoulder, elbow, .128f);
        PoseSleeve(lowerSleeve, elbow, wrist, .095f);
    }

    static void PoseSleeve(Transform sleeve, Vector3 from, Vector3 to, float width)
    {
        Vector3 direction = to - from;
        sleeve.localPosition = (from + to) * .5f;
        sleeve.localRotation = Quaternion.FromToRotation(Vector3.forward, direction);
        sleeve.localScale = new Vector3(width, width, direction.magnitude + .1f);
    }

    void PlayCues(double time)
    {
        double start = 0;
        for (int i = 0; i < beats.Length; i++)
        {
            var beat = beats[i];
            if (beat.footsteps != null)
                foreach (float step in beat.footsteps)
                {
                    float stepTime = step * beatSeconds[i];
                    if (i == 0)
                    {
                        stepTime = step * walkDistances[0][WalkSamples] / walkSpeed;
                        if (stepTime >= plaqueArrival)
                            stepTime = plaqueArrival + PlaquePauseSeconds +
                                (stepTime - plaqueArrival) / (1f + PlaqueDepartureSpeedBoost * .5f);
                    }
                    if (Cue(start + stepTime, time, footstepClip, onFootstep) && footstepClip)
                        lastFootstepDspTime = AudioSettings.dspTime;
                }
            if (i == 3)
            {
                double doorTime = start + DoorSwingStart * beatSeconds[i];
                Cue(doorTime, time, doorClip, onDoor, .7f);   // 음악에 묻히지 않을 정도로만
                if (doorTime > previousTime && doorTime <= time)
                    StartDoorMusic();
            }
            if (i == 7)
                Cue(start + .24 * beat.seconds + .6, time, paperClip, onPaper);
            start += beatSeconds[i];
        }
    }

    // 남자가 문을 여는 순간부터 02 라디오 사건 배경음악으로 바꿔 오프닝 애니메이션 끝까지 튼다.
    const string DoorMusicPath = "RadioCaseMusic";
    const float DoorMusicCrossfadeSeconds = .6f;
    AudioSource doorMusic;
    float doorMusicStartedAt = -1f;

    void StartDoorMusic()
    {
        if (!doorMusic)
        {
            var clip = Resources.Load<AudioClip>(DoorMusicPath);
            if (!clip) return;
            doorMusic = gameObject.AddComponent<AudioSource>();
            doorMusic.clip = clip;
        }
        doorMusic.playOnAwake = false;
        doorMusic.spatialBlend = 0f;
        doorMusic.loop = true;
        doorMusic.volume = 0f;
        doorMusic.Play();
        doorMusicStartedAt = Time.unscaledTime;
    }

    bool Cue(double trigger, double time, AudioClip clip, UnityEvent callback, float volume = 1f)
    {
        if (trigger <= previousTime || trigger > time)
            return false;
        if (clip)
            audioSource.PlayOneShot(clip, volume);
        callback?.Invoke();
        return true;
    }

    static float Ease(float start, float end, float value)
    {
        float x = Mathf.InverseLerp(start, end, value);
        return x * x * (3 - 2 * x);
    }

    void Sample(Pose[] poses, float t, bool steadyWalk, out Vector3 feet, out Vector3 look)
    {
        int i = 0;
        while (i + 1 < poses.Length && t > poses[i + 1].time)
            i++;
        var a = poses[i];
        if (i + 1 == poses.Length)
        {
            feet = a.feet;
            look = a.lookAt;
            return;
        }

        var b = poses[i + 1];
        float duration = b.time - a.time;
        float u = Mathf.InverseLerp(a.time, b.time, t);
        float blend = Ease(0, 1, u);
        float easeIn = Mathf.Pow(u, gazeTurnSpeed);
        float easeOut = Mathf.Pow(1f - u, gazeTurnSpeed);
        look = Vector3.LerpUnclamped(a.lookAt, b.lookAt, Ease(0, 1, easeIn / (easeIn + easeOut)));
        if (steadyWalk)
        {
            feet = Vector3.LerpUnclamped(a.feet, b.feet, u);
            return;
        }
        feet = Vector3.LerpUnclamped(a.feet, b.feet, blend);
        if (i > 0)
            feet += duration * u * (1 - u) * (1 - u) * Tangent(poses[i - 1], a, b);
        if (i + 2 < poses.Length)
            feet -= duration * u * u * (1 - u) * Tangent(a, b, poses[i + 2]);
    }

    static Vector3 Tangent(Pose a, Pose b, Pose c)
    {
        Vector3 before = (b.feet - a.feet) / Mathf.Max(.001f, b.time - a.time);
        Vector3 after = (c.feet - b.feet) / Mathf.Max(.001f, c.time - b.time);
        return new Vector3(Monotone(before.x, after.x), Monotone(before.y, after.y), Monotone(before.z, after.z));
    }

    static float Monotone(float a, float b) => a * b > 0 ? 2 * a * b / (a + b) : 0;

    void OnGUI()
    {
        if (!director || !ready)
            return;

        var screen = new Rect(0, 0, Screen.width, Screen.height);
        float uiScale = Mathf.Clamp(screen.height / 720f, .55f, 2f);
        if (showingCaseBriefings)
        {
            DrawCaseBriefings(screen);
            return;
        }
        if (dialogueStartedAt >= 0)
        {
            DrawDetectiveDialogue(screen, uiScale);
            return;
        }

        float elapsed = waitingForTitleClick ? 0 : Time.unscaledTime - titleZoomStartedAt;
        bool showTitle = waitingForTitleClick || (titleZoomStartedAt >= 0 && elapsed < TitleZoomSeconds + .62f);
        if (showTitle && titleCard)
        {
            float zoom = Ease(0, TitleZoomSeconds, elapsed);
            float scale = Mathf.Lerp(1, 4.05f, zoom);
            float alpha = 1 - Ease(TitleZoomSeconds + .18f, TitleZoomSeconds + .62f, elapsed);
            DrawTitleZoom(screen, scale, zoom, alpha);
        }
        else if (waitingForTitleClick)
            FillScreenRect(screen, new Color(.06f, .06f, .07f));

        if (waitingForTitleClick)
        {
            PreparePresentationStyles();
            var quit = QuitButtonRect(screen, uiScale);
            var start = new Rect(quit.x, quit.y - quit.height - 10 * uiScale, quit.width, quit.height);
            DrawQuitButton(quit, uiScale);
            if (DrawPresentationButton(start, "게임 시작", uiScale, true))
                StartFromTitle();
        }

        PreparePresentationStyles();
        float skipWidth = Mathf.Min(184 * uiScale, screen.width - 32 * uiScale);
        var skip = new Rect(screen.xMax - skipWidth - 16 * uiScale, 16 * uiScale, skipWidth, 41 * uiScale);
        if (DrawSkipButton(skip, uiScale))
            SkipOpening();
    }

    static Rect QuitButtonRect(Rect screen, float scale)
    {
        float width = Mathf.Min(screen.width - 32 * scale, 240 * scale);
        return new Rect((screen.width - width) * .852f, screen.yMax - 106 * scale, width, 54 * scale);
    }

    void DrawQuitButton(Rect rect, float scale)
    {
        bool hover = rect.Contains(Event.current.mousePosition);
        FillScreenRect(rect, new Color(.85f, .67f, .40f));
        float rim = 2 * scale;
        FillScreenRect(new Rect(rect.x + rim, rect.y + rim, rect.width - 2 * rim, rect.height - 2 * rim),
            hover ? new Color(.24f, .21f, .17f) : new Color(.16f, .17f, .16f));
        presentationButton.normal.textColor = presentationButton.hover.textColor =
            presentationButton.active.textColor = new Color(.96f, .92f, .84f);
        presentationButton.fontSize = Mathf.RoundToInt(24 * scale);
        if (!GUI.Button(rect, "게임 종료", presentationButton))
            return;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
        GUIUtility.ExitGUI();
    }

    bool DrawBackButton(Rect rect, float scale, bool canSelectCase)
    {
        if (Event.current.type == EventType.Repaint)
        {
            bool hover = canSelectCase && rect.Contains(Event.current.mousePosition);
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0,
                hover ? new Color(.15f, .15f, .15f) : new Color(.075f, .075f, .075f),
                0f, 10 * scale);
            if (!backArrow)
                backArrow = Resources.Load<Texture2D>("OpeningCaseImages/ReturnArrow");
            GUI.DrawTexture(new Rect(rect.center.x - 17 * scale, rect.center.y - 17 * scale,
                34 * scale, 34 * scale), backArrow);
        }
        return canSelectCase && DrawMenuButton(rect, new GUIContent("", "시작 화면으로 돌아가기"), GUIStyle.none);
    }

    bool DrawSkipButton(Rect rect, float scale)
    {
        bool hover = rect.Contains(Event.current.mousePosition);
        var fill = hover ? DeductionSubmissionUI.Control : DeductionSubmissionUI.HudFill;
        FillScreenRect(rect, DeductionSubmissionUI.Rim);
        FillScreenRect(new Rect(rect.x + scale, rect.y + scale, rect.width - 2 * scale, rect.height - 2 * scale), fill);

        presentationButton.normal.textColor = DeductionSubmissionUI.Ink;
        presentationButton.hover.textColor = DeductionSubmissionUI.Ink;
        presentationButton.active.textColor = DeductionSubmissionUI.Accent;
        presentationButton.fontSize = Mathf.RoundToInt(17 * scale);
        return DrawMenuButton(rect, new GUIContent("오프닝 건너뛰기"), presentationButton);
    }

    void SkipOpening()
    {
        waitingForTitleClick = false;
        startAfterTitleZoom = false;
        openingStarted = false;
        titleZoomStartedAt = -1;
        if (director.state == PlayState.Playing)
            director.Pause();
        if (musicSource)
            musicSource.Stop();
        if (doorMusic)
            doorMusic.Stop();
        if (audioSource)
            audioSource.Stop();
        ShowCaseBriefings();
    }

    void ShowCaseBriefings()
    {
        caseBriefingIndex = 0;
        showingCaseBriefings = true;
    }

    void LoadCaseBriefingTextures()
    {
        caseNotebookBackground = Resources.Load<Texture2D>(CaseNotebookPath);
        casePhotos = new Texture2D[CaseBriefings.Length];
        for (int i = 0; i < casePhotos.Length; i++)
        {
            var assigned = caseBriefingImages != null && i < caseBriefingImages.Length ? caseBriefingImages[i] : null;
            casePhotos[i] = assigned ? assigned : Resources.Load<Texture2D>(CaseBriefings[i].Photo);
        }
    }

    void PreparePresentationStyles()
    {
        if (presentationButton != null)
            return;
        var fallback = Resources.Load<Font>("Fonts/NotoSansKR-Regular");
        var body = Resources.Load<Font>("Fonts/April16Promise");
        var titles = Resources.Load<Font>(CasePhotoEntryFontPath);
        presentationButton = new GUIStyle(GUIStyle.none)
        {
            font = titles ? titles : (body ? body : fallback),
            alignment = TextAnchor.MiddleCenter
        };
        dialogueBody = new GUIStyle(GUIStyle.none)
        {
            font = body ? body : fallback,
            wordWrap = true,
            alignment = TextAnchor.UpperLeft
        };
        dialogueBody.normal.textColor = new Color(.95f, .92f, .86f);
        dialogueSpeaker = new GUIStyle(dialogueBody) { font = titles ? titles : dialogueBody.font, wordWrap = false };
        dialogueSpeaker.normal.textColor = new Color(.91f, .73f, .43f);
        var caseTitleFont = Resources.Load<Font>("Fonts/HakgyoansimNamu");
        caseTitle = new GUIStyle(dialogueBody)
        {
            font = caseTitleFont ? caseTitleFont : dialogueBody.font,
            wordWrap = false
        };
        caseTitle.normal.textColor = new Color32(249, 237, 50, 255);
        caseDescription = new GUIStyle(dialogueBody);
        caseDescription.normal.textColor = Color.white;
    }

    static void FillScreenRect(Rect rect, Color tint)
    {
        Color previous = GUI.color;
        GUI.color = tint;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = previous;
    }

    bool DrawPresentationButton(Rect rect, string label, float scale, bool primary)
    {
        bool hover = rect.Contains(Event.current.mousePosition);
        var edge = new Color(.85f, .67f, .40f);
        var light = new Color(.97f, .79f, .48f);
        FillScreenRect(rect, edge);
        var inner = new Rect(rect.x + scale, rect.y + scale, rect.width - 2 * scale, rect.height - 2 * scale);
        FillScreenRect(inner, primary ? (hover ? light : edge) : new Color(.13f, .12f, .12f));
        Color ink = primary ? new Color(.12f, .09f, .07f) : light;
        presentationButton.normal.textColor = ink;
        presentationButton.hover.textColor = ink;
        presentationButton.active.textColor = ink;
        presentationButton.fontSize = Mathf.RoundToInt((primary ? 24 : 17) * scale);

        if (DrawMenuButton(rect, new GUIContent(label), presentationButton))
            return true;
        Event input = Event.current;
        if (input.type != EventType.KeyDown || (input.keyCode != KeyCode.Return && input.keyCode != KeyCode.KeypadEnter))
            return false;
        input.Use();
        PlayMenuClick();
        return true;
    }

    bool DrawMenuButton(Rect rect, GUIContent label, GUIStyle style)
    {
        if (!GUI.Button(rect, label, style))
            return false;
        PlayMenuClick();
        return true;
    }

    void PlayMenuClick()
    {
        if (menuClickSource)
            menuClickSource.Play();
    }

    void DrawDetectiveDialogue(Rect screen, float scale)
    {
        PreparePresentationStyles();
        if (!detectiveSilhouette)
            detectiveSilhouette = CreateDetectiveSilhouette();

        float fade = Ease(0, .28f, Time.unscaledTime - dialogueStartedAt);
        FillScreenRect(screen, new Color(.025f, .023f, .030f, .67f * fade));

        dialogueBody.fontSize = Mathf.RoundToInt(24 * scale);
        dialogueSpeaker.fontSize = Mathf.RoundToInt(20 * scale);
        float panelWidth = Mathf.Min(screen.width - 40 * scale, 900 * scale);
        float padding = 24 * scale;
        float textWidth = panelWidth - 2 * padding;
        // Wrap the line ourselves so the wrapped lines can have a little extra space between them.
        var sentences = new List<string>();
        var wrapped = new GUIContent();
        string current = "";
        foreach (string word in DetectiveLine.Split(' '))
        {
            wrapped.text = current.Length == 0 ? word : current + " " + word;
            if (current.Length > 0 && dialogueBody.CalcSize(wrapped).x > textWidth)
            {
                sentences.Add(current);
                current = word;
            }
            else
                current = wrapped.text;
        }
        sentences.Add(current);
        float sentenceGap = 8 * scale;
        float textHeight = -sentenceGap;
        foreach (string sentence in sentences)
            textHeight += dialogueBody.CalcHeight(new GUIContent(sentence), textWidth) + sentenceGap;
        float panelHeight = Mathf.Max(150 * scale, textHeight + 109 * scale);
        var panel = new Rect((screen.width - panelWidth) * .5f, screen.height - panelHeight - 30 * scale,
            panelWidth, panelHeight);
        float portraitHeight = Mathf.Max(0, Mathf.Min(screen.height * .63f, panel.y - 12 * scale));
        float portraitWidth = portraitHeight * .8f;
        var portrait = new Rect((screen.width - portraitWidth) * .5f, panel.y - portraitHeight + 3 * scale,
            portraitWidth, portraitHeight);

        var previous = GUI.color;
        GUI.color = new Color(.62f, .47f, .30f, fade);
        var rim = portrait;
        rim.x += 2 * scale;
        rim.y -= 2 * scale;
        GUI.DrawTexture(rim, detectiveSilhouette);
        GUI.color = new Color(.045f, .041f, .054f, fade);
        GUI.DrawTexture(portrait, detectiveSilhouette);
        GUI.color = previous;

        FillScreenRect(panel, new Color(.07f, .065f, .073f, .98f));
        FillScreenRect(new Rect(panel.x, panel.y, panel.width, 2 * scale), new Color(.75f, .58f, .34f));
        GUI.Label(new Rect(panel.x + padding, panel.y + 14 * scale, textWidth, 30 * scale), "탐정", dialogueSpeaker);
        float lineY = panel.y + 47 * scale;
        foreach (string sentence in sentences)
        {
            var content = new GUIContent(sentence);
            float lineHeight = dialogueBody.CalcHeight(content, textWidth);
            GUI.Label(new Rect(panel.x + padding, lineY, textWidth, lineHeight), content, dialogueBody);
            lineY += lineHeight + sentenceGap;
        }
        var close = new Rect(panel.xMax - padding - 112 * scale, panel.yMax - 43 * scale, 112 * scale, 30 * scale);
        if (DrawPresentationButton(close, "확인", scale, false))
            ShowCaseBriefings();
    }

    void DrawCaseBriefings(Rect screen)
    {
        PreparePresentationStyles();
        if (casePhotos == null || casePhotos.Length != CaseBriefings.Length)
            LoadCaseBriefingTextures();

        FillScreenRect(screen, new Color(.075f, .074f, .078f));
        float fit = Mathf.Min(screen.width / 1600f, screen.height / 900f);
        var page = new Rect(screen.center.x - 800 * fit, screen.center.y - 450 * fit, 1600 * fit, 900 * fit);
        Rect Area(float x, float y, float width, float height) =>
            new Rect(page.x + x * fit, page.y + y * fit, width * fit, height * fit);

        var briefing = CaseBriefings[caseBriefingIndex];
        var image = casePhotos[caseBriefingIndex];
        if (caseNotebookBackground)
            GUI.DrawTexture(page, caseNotebookBackground);
        var photo = Area(100, 183, 600, 338);
        if (image)
            GUI.DrawTexture(photo, image, ScaleMode.ScaleAndCrop);
        else
            FillScreenRect(photo, new Color(.13f, .13f, .14f));

        var title = Area(814, 212, 688, 94);
        var body = Area(816, 322, 688, 254);
        caseTitle.fontSize = Mathf.Max(1, Mathf.RoundToInt(55 * fit));
        caseDescription.fontSize = Mathf.Max(1, Mathf.RoundToInt(30 * fit));
        DrawCaseText(title, briefing.Title, caseTitle, new Vector2(5, 7) * fit);
        // Long single-paragraph descriptions are wrapped word by word to the card width.
        if (!briefing.Description.Contains('\n'))
        {
            if (Event.current.type == EventType.Repaint)
                DrawRadioBriefingDescription(body, fit, briefing.Description);
        }
        else
        {
            foreach (string line in briefing.Description.Split('\n'))
            {
                var content = new GUIContent(line);
                body.height = caseDescription.CalcHeight(content, body.width);
                GUI.Label(body, content, caseDescription);
                body.y += body.height + 8 * fit;
            }
        }

        bool canSelectCase = caseSceneLoad == null && caseBriefingUnload == null;
        if (DrawBackButton(Area(32, 28, 50, 50), fit, canSelectCase))
        {
            ReturnToTitle();
            return;
        }
        bool next = canSelectCase && DrawNextCaseButton(Area(1406, 780, 164, 110), fit);
        if (briefing.ScenePath != null && canSelectCase &&
            DrawCasePhotoEntry(photo, fit))
        {
            if (previousActiveScene.isLoaded && briefing.ScenePath == previousActiveScene.path)
            {
                caseBriefingUnload = SceneManager.UnloadSceneAsync(gameObject.scene);
                return;
            }

            int sceneIndex = SceneUtility.GetBuildIndexByScenePath(briefing.ScenePath);
            if (sceneIndex >= 0)
                caseSceneLoad = SceneManager.LoadSceneAsync(sceneIndex, LoadSceneMode.Single);
            else
                Debug.LogError($"The case scene '{briefing.ScenePath}' is missing from the build settings.", this);
        }

        if (next)
            caseBriefingIndex = (caseBriefingIndex + 1) % CaseBriefings.Length;
    }

    void DrawRadioBriefingDescription(Rect body, float fit, string description)
    {
        var content = new GUIContent();
        var line = "";
        float spacing = radioBriefingLineSpacing * fit;
        foreach (string word in description.Split(' '))
        {
            content.text = line.Length == 0 ? word : line + " " + word;
            if (line.Length > 0 && caseDescription.CalcSize(content).x > body.width)
            {
                content.text = line;
                body.height = caseDescription.CalcHeight(content, body.width);
                GUI.Label(body, content, caseDescription);
                body.y += body.height + spacing;
                line = word;
            }
            else
                line = content.text;
        }

        content.text = line;
        body.height = caseDescription.CalcHeight(content, body.width);
        GUI.Label(body, content, caseDescription);
    }

    static void DrawCaseText(Rect rect, string text, GUIStyle style, Vector2 shadowOffset)
    {
        var ink = style.normal.textColor;
        style.normal.textColor = new Color(0, 0, 0, .85f);
        var shadow = rect;
        shadow.position += shadowOffset;
        GUI.Label(shadow, text, style);
        style.normal.textColor = ink;
        GUI.Label(rect, text, style);
    }

    bool DrawCasePhotoEntry(Rect photo, float fit)
    {
        var caption = new Rect(photo.x, photo.yMax + CasePhotoEntryCaptionGap * fit,
            photo.width, CasePhotoEntryCaptionHeight * fit);
        var hitArea = photo;
        hitArea.yMax = caption.yMax;
        bool hover = hitArea.Contains(Event.current.mousePosition);
        presentationButton.normal.textColor = hover ? Color.black : CasePhotoEntryInk;
        presentationButton.fontSize = Mathf.Max(1, Mathf.RoundToInt(CasePhotoEntryFontSize * fit));
        GUI.Label(caption, CasePhotoEntryLabel, presentationButton);
        return DrawMenuButton(hitArea, GUIContent.none, GUIStyle.none);
    }

    bool DrawNextCaseButton(Rect rect, float fit)
    {
        presentationButton.normal.textColor = Color.white;
        presentationButton.hover.textColor = Color.white;
        presentationButton.active.textColor = Color.white;
        presentationButton.focused.textColor = Color.white;
        presentationButton.fontSize = Mathf.Max(1, Mathf.RoundToInt(30 * fit));
        return DrawMenuButton(rect, new GUIContent("다른 사건 보기"), presentationButton);
    }


    static Texture2D CreateDetectiveSilhouette()
    {
        // The continuous outline includes the hat, turned-up collar and coat shoulders.
        Vector2[] outline =
        {
            new(.03f, 0), new(.04f, .16f), new(.10f, .27f), new(.21f, .34f),
            new(.34f, .40f), new(.38f, .49f), new(.39f, .54f), new(.34f, .64f),
            new(.34f, .72f), new(.16f, .74f), new(.11f, .77f), new(.15f, .80f),
            new(.29f, .81f), new(.34f, .92f), new(.41f, .96f), new(.48f, .94f),
            new(.54f, .97f), new(.65f, .94f), new(.70f, .82f), new(.86f, .80f),
            new(.89f, .77f), new(.82f, .74f), new(.66f, .73f), new(.66f, .65f),
            new(.61f, .54f), new(.62f, .49f), new(.67f, .40f), new(.80f, .34f),
            new(.91f, .26f), new(.96f, .14f), new(.97f, 0)
        };
        const int width = 256;
        const int height = 320;
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { name = "Detective silhouette" };
        var pixels = new Color32[width * height];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                var point = new Vector2((x + .5f) / width, (y + .5f) / height);
                bool inside = false;
                for (int i = 0, j = outline.Length - 1; i < outline.Length; j = i++)
                {
                    Vector2 a = outline[j], b = outline[i];
                    if ((a.y > point.y) != (b.y > point.y) &&
                        point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x)
                        inside = !inside;
                }
                pixels[y * width + x] = new Color32(255, 255, 255, inside ? (byte)255 : (byte)0);
            }
        }
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }

    void DrawTitleZoom(Rect screen, float scale, float zoom, float alpha)
    {
        float screenAspect = screen.width / screen.height;
        float textureAspect = (float)titleCard.width / titleCard.height;
        float width = Mathf.Min(1, screenAspect / textureAspect) / scale;
        float height = Mathf.Min(1, textureAspect / screenAspect) / scale;
        var center = Vector2.Lerp(new Vector2(.5f, .5f), new Vector2(.245f, .128f), zoom);
        var crop = new Rect(Mathf.Clamp(center.x - width * .5f, 0, 1 - width),
            Mathf.Clamp(center.y - height * .5f, 0, 1 - height), width, height);
        var color = GUI.color;
        GUI.color = new Color(1, 1, 1, alpha);
        GUI.DrawTextureWithTexCoords(screen, titleCard, crop, true);
        GUI.color = color;
    }

    void ReturnToTitle()
    {
        showingCaseBriefings = false;
        waitingForTitleClick = true;
        startAfterTitleZoom = false;
        openingStarted = false;
        titleZoomStartedAt = -1;
        dialogueStartedAt = -1;
        previousTime = 0;
        lastFootstepDspTime = double.NegativeInfinity;
        if (doorMusic)
        {
            Destroy(doorMusic);
            doorMusic = null;
        }
        foreach (var renderer in letter.GetComponentsInChildren<Renderer>(true))
            renderer.forceRenderingOff = false;
        director.time = 0;
        director.Evaluate();
    }

    void StartFromTitle()
    {
        waitingForTitleClick = false;
        titleZoomStartedAt = Time.unscaledTime;
        startAfterTitleZoom = true;
        // 발자국 쪽으로 확대될 때 '슈우욱' 효과음
        if (titleWhoosh && audioSource)
            audioSource.PlayOneShot(titleWhoosh, .55f);
    }

    AudioClip titleWhoosh;

    void Update()
    {
        if (startAfterTitleZoom && Time.unscaledTime - titleZoomStartedAt >= (titleCard ? TitleZoomSeconds : 0))
        {
            startAfterTitleZoom = false;
            openingStarted = true;
            director.time = 0;
            director.Play();
            if (musicSource)
            {
                musicDspTime = AudioSettings.dspTime + .1;
                musicSource.PlayScheduled(musicDspTime);
            }
            return;
        }

        if (!openingStarted || dialogueStartedAt >= 0 || director.state != PlayState.Playing)
            return;

        double duration = director.duration;
        double elapsed = Time.deltaTime;
        if (musicSource)
        {
            double now = AudioSettings.dspTime;
            elapsed = Math.Max(0, now - musicDspTime);
            musicDspTime = Math.Max(now, musicDspTime);
        }
        director.time = Math.Min(duration, director.time + elapsed * OpeningPlaybackSpeed);
        director.Evaluate();
        double cueTime = director.time;
        if (cueTime > previousTime)
            PlayCues(cueTime);
        previousTime = cueTime;

        float sinceFootstep = (float)(AudioSettings.dspTime - lastFootstepDspTime);
        float musicGain = Mathf.SmoothStep(FootstepMusicGain, 1f, sinceFootstep / FootstepMusicRecoverySeconds);
        if (musicSource)
        {
            double playedSeconds = director.time / OpeningPlaybackSpeed;
            float remaining = (float)(Math.Min(duration / OpeningPlaybackSpeed, musicSource.clip.length) - playedSeconds);
            musicSource.volume = openingMusicVolume * musicGain * Mathf.Clamp01(remaining / OpeningMusicFadeSeconds);
        }
        if (doorMusic)
        {
            float x = Mathf.Clamp01((Time.unscaledTime - doorMusicStartedAt) / DoorMusicCrossfadeSeconds);
            float left = (float)((duration - director.time) / OpeningPlaybackSpeed);
            doorMusic.volume = openingMusicVolume * musicGain * x * Mathf.Clamp01(left / OpeningMusicFadeSeconds);
            if (musicSource)
                musicSource.volume *= 1f - x;
        }
        if (director.time >= duration)
        {
            if (musicSource)
                musicSource.Stop();
            if (doorMusic)
                doorMusic.Stop();
            director.Pause();
            foreach (var renderer in letter.GetComponentsInChildren<Renderer>(true))
                renderer.forceRenderingOff = true;
            dialogueStartedAt = Time.unscaledTime;
            var dialogueSound = Resources.Load<AudioClip>(DialogueButtonPath);
            if (dialogueSound && audioSource)
                audioSource.PlayOneShot(dialogueSound);
        }
    }

    void OnDestroy()
    {
        if (musicSource)
            Destroy(musicSource);
        if (doorMusic)
            Destroy(doorMusic);
        if (runtimeTimeline)
        {
            foreach (var track in runtimeTimeline.GetOutputTracks())
            {
                foreach (var clip in track.GetClips())
                    Destroy(clip.asset);
                Destroy(track);
            }
            Destroy(runtimeTimeline);
        }
        if (focusProfile)
            Destroy(focusProfile);
        if (coatMesh)
            Destroy(coatMesh);
        foreach (var material in temporaryMaterials)
            Destroy(material);
        if (detectiveSilhouette)
            Destroy(detectiveSilhouette);

    }
}
