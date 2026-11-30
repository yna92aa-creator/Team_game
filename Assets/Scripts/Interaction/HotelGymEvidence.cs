using System;
using System.Text;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DefaultExecutionOrder(-100)]
public sealed class HotelGymEvidence : MonoBehaviour
{
    const string ResourceFolder = "HotelGymEvidence";
    static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
    static readonly (string ObjectName, string Label)[] Clues =
    {
        ("Note_Note", "메모"),
        ("Lipstick", "립스틱"),
        ("DrugCase_1", "약통"),
        ("Cup_Lip", "컵"),
        ("Magazine_Interview", "인터뷰 잡지")
    };

    [SerializeField] Transform cafe;
    [SerializeField] FirstPersonWalker walker;
    [SerializeField] TapInteractor interactor;
    [SerializeField] GameObject touchControls;

    Font font;
    int selected = -1;
    Texture2D photo;
    string document;
#if UNITY_EDITOR
    string status;
#endif
    Vector2 scroll;

    void Awake()
    {
        font = Resources.Load<Font>("Fonts/NotoSansKR-Regular");
        touchControls.SetActive(!FirstPersonWalker.UsesDesktopMouse);
        if (!cafe)
        {
            Debug.LogError("The hotel scene is missing its cafe model.", this);
            return;
        }

        MeshRenderer floor = null;
        Transform entrance = null;
        MeshCollider ground = null;
        foreach (var filter in cafe.GetComponentsInChildren<MeshFilter>())
        {
            if (!filter.sharedMesh) continue;
            var collider = filter.GetComponent<MeshCollider>();
            if (!collider) collider = filter.gameObject.AddComponent<MeshCollider>();
            collider.sharedMesh = filter.sharedMesh;

            switch (filter.name)
            {
                case "MainFloor": floor = filter.GetComponent<MeshRenderer>(); break;
                case "MainDoorFrame": entrance = filter.transform; break;
                case "Ground_Out": ground = collider; break;
                case "MainDoor_1":
                case "SubDoor_1":
                case "SubDoor_2":
                    AddDoor(filter.transform);
                    break;
            }

            string clueName = filter.name == "Note" ? "Note_Note" : filter.name;
            int index = Array.FindIndex(Clues, clue => clue.ObjectName == clueName);
            if (index >= 0)
                filter.gameObject.AddComponent<HotelGymClue>().Initialize(this, index);
        }

        if (!floor || !entrance) return;
        Vector3 outward = Vector3.ProjectOnPlane(entrance.position - floor.bounds.center, Vector3.up);
        if (outward.sqrMagnitude < .01f) return;
        // The door frame is offset along the facade. Approach it from straight ahead.
        outward = Mathf.Abs(outward.x) > Mathf.Abs(outward.z)
            ? Vector3.right * Mathf.Sign(outward.x)
            : Vector3.forward * Mathf.Sign(outward.z);
        Vector3 spawn = entrance.position + outward * 8f;
        spawn.y = .05f;
        Physics.SyncTransforms();
        if (ground && ground.Raycast(new Ray(spawn + Vector3.up * 5f, Vector3.down), out var hit, 10f))
            spawn.y = hit.point.y + .05f;
        walker.transform.SetPositionAndRotation(spawn, Quaternion.LookRotation(-outward));
    }

    static void AddDoor(Transform panel)
    {
        var hinge = new GameObject(panel.name + " Hinge").transform;
        hinge.SetParent(panel.parent, false);
        hinge.SetPositionAndRotation(panel.position, Quaternion.identity);
        panel.SetParent(hinge, true);
        hinge.gameObject.AddComponent<HingedDoor>();
    }

    internal void Open(int index)
    {
        if (selected >= 0) return;
        selected = index;
#if UNITY_EDITOR
        status = null;
#endif
        scroll = Vector2.zero;
        var asset = Resources.Load<TextAsset>(ResourcePath(index));
        Show(asset ? Decode(asset.bytes) : default);
        interactor.enabled = false;
        walker.enabled = false;
        touchControls.SetActive(false);
    }

    void Close()
    {
        selected = -1;
        Show(default);
        touchControls.SetActive(!FirstPersonWalker.UsesDesktopMouse);
        interactor.enabled = true;
        walker.enabled = true;
    }

#if ENABLE_INPUT_SYSTEM
    void Update()
    {
        if (selected >= 0 && Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            Close();
    }
#endif

    static string ResourcePath(int index) => $"{ResourceFolder}/{Clues[index].ObjectName}";

    static (Texture2D Photo, string Document) Decode(byte[] bytes)
    {
        bool image = bytes.Length >= 4 &&
            ((bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47) ||
             (bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF));
        if (!image)
            return (null, Utf8.GetString(bytes).TrimStart('\uFEFF'));

        var texture = new Texture2D(2, 2);
        if (ImageConversion.LoadImage(texture, bytes, true))
            return (texture, null);

        Destroy(texture);
        throw new FormatException("사진을 읽을 수 없습니다.");
    }

    void Show((Texture2D Photo, string Document) content)
    {
        if (photo) Destroy(photo);
        (photo, document) = content;
    }

    void OnDestroy()
    {
        if (photo) Destroy(photo);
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
        float width = Mathf.Min(Screen.width - 32, 720);
        float height = Mathf.Min(Screen.height - 32, 640);
        var area = new Rect((Screen.width - width) / 2, (Screen.height - height) / 2, width, height);
        GUILayout.BeginArea(area, GUI.skin.box);
        GUILayout.BeginHorizontal();
        GUILayout.Label(Clues[selected].Label);
        if (GUILayout.Button("닫기", GUILayout.Width(70)))
        {
            Close();
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
            return;
        }
        GUILayout.EndHorizontal();

        if (photo)
            GUI.DrawTexture(new Rect(12, 42, width - 24, height - 108), photo, ScaleMode.ScaleToFit);
        else if (document != null)
        {
            scroll = GUILayout.BeginScrollView(scroll);
            GUILayout.Label(document, new GUIStyle(GUI.skin.label) { wordWrap = true, richText = false });
            GUILayout.EndScrollView();
        }
        else
            GUILayout.Label("등록된 단서 자료가 없습니다.");

#if UNITY_EDITOR
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("단서 파일 업로드")) Upload();
        if (!string.IsNullOrEmpty(status)) GUILayout.Label(status);
#endif
        GUILayout.EndArea();
    }

#if UNITY_EDITOR
    void Upload()
    {
        string source = UnityEditor.EditorUtility.OpenFilePanelWithFilters(
            "단서 파일 선택", "", new[] { "사진 및 UTF-8 문서", "png,jpg,jpeg,txt,md" });
        if (string.IsNullOrEmpty(source)) return;

        (Texture2D Photo, string Document) content = default;
        try
        {
            byte[] bytes = System.IO.File.ReadAllBytes(source);
            content = Decode(bytes);
            string extension = System.IO.Path.GetExtension(source).ToLowerInvariant();
            bool expectsPhoto = extension == ".png" || extension == ".jpg" || extension == ".jpeg";
            if (expectsPhoto ? !content.Photo
                : (extension != ".txt" && extension != ".md") || content.Document == null)
                throw new FormatException("PNG, JPG, UTF-8 TXT 또는 MD 파일을 선택하세요.");

            string assetPath = $"Assets/Resources/{ResourcePath(selected)}.bytes";
            string destination = System.IO.Path.Combine(Application.dataPath, assetPath.Substring("Assets/".Length));
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(destination));
            System.IO.File.WriteAllBytes(destination, bytes);
            UnityEditor.AssetDatabase.ImportAsset(assetPath, UnityEditor.ImportAssetOptions.ForceSynchronousImport);
            Show(content);
            content = default;
            status = "프로젝트에 저장했습니다.";
        }
        catch (Exception error) when (error is System.IO.IOException || error is UnauthorizedAccessException ||
                                      error is FormatException || error is DecoderFallbackException)
        {
            status = $"저장 실패 — {error.Message}";
        }
        finally
        {
            if (content.Photo) Destroy(content.Photo);
        }
    }
#endif
}
