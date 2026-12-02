using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Play 를 누르면 씬에서 열 수 있는 것들을 이름으로 찾아 자동으로 세팅한다. 씬에 아무것도 배치할 필요 없음.
///  - 서랍: 이름에 "서랍"(단, "서랍장" 제외) 또는 "drawer"      → DrawerToggle (앞으로 빠짐)
///  - 여닫이 문: "…수납장 N 문 L/R" 처럼 "수납장 … 문" 형식       → DoorToggle (바깥쪽 모서리 경첩으로 회전)
/// 각각 BoxCollider 를 붙이고, 세팅된 목록을 콘솔에 출력한다.
/// </summary>
public class DrawerAutoSetup : MonoBehaviour
{
    static readonly Regex DrawerName = new Regex(@"서랍(?!장)|drawer(?!\s*(unit|cabinet|chest))", RegexOptions.IgnoreCase);
    static readonly Regex DrawerIndexSuffix = new Regex(@"서랍\s*\d+$");
    static readonly Regex CabinetDoorName = new Regex(@"(?:수납장|협탁).*\s문(\s|$)");
    static readonly Regex CabinetDoorSuffix = new Regex(@"\s+문(\s.*)?$");

    /// <summary>
    /// Blender 에서 다른 물체와 합쳐져(Join) 이름이 바뀐 서랍을 원래 이름으로 되돌리는 표.
    /// 키: 씬에 있는 이름 → 값: 서랍으로 인식될 이름. 같은 일이 또 생기면 여기에 한 줄 추가하면 된다.
    /// </summary>
    static readonly Dictionary<string, string> NameAliases = new Dictionary<string, string>
    {
        { "TestPhone", "책상 2 서랍 3" }, // 책상 2 서랍 3 + 휴대폰을 Join 한 메시
    };

    /// <summary>
    /// 합쳐진(Join) 메시 안에서 특정 재질 부분만 서랍이 열리는 방향(앞)으로 옮기는 표.
    /// distance 는 m 단위. 휴대폰이 서랍 앞판을 뚫지 않으려면 0.17 이하로 둘 것.
    /// snapToFloor 가 true 면 옮긴 뒤 바로 아래 서랍 바닥 위에 내려놓는다 (떠 있지 않게).
    /// </summary>
    static readonly (string objectName, string[] materials, float distance, bool snapToFloor)[] SubmeshNudges =
    {
        ("책상 2 서랍 3", new[] { "Phone_Body", "Phone_Screen" }, 0.10f, true), // 휴대폰을 서랍 앞쪽으로, 바닥에 붙여서
    };

    /// <summary>
    /// 합쳐진(Join) 메시에서 특정 재질 부분을 떼어 서랍의 자식 오브젝트로 분리하는 표.
    /// 떼어낸 부분은 서랍과 함께 움직이지만 콜라이더가 따로 있어서 따로 클릭된다.
    /// component 가 있으면 떼어낸 오브젝트에 그 컴포넌트를 붙인다.
    /// </summary>
    static readonly (string objectName, string[] materials, string childName, System.Type component)[] SubmeshSplits =
    {
        ("책상 2 서랍 3", new[] { "Phone_Body", "Phone_Screen" }, "휴대폰", typeof(PhoneClickTarget)),
    };

    public static bool IsDrawerName(string name) => DrawerName.IsMatch(name) &&
        name is not ("콘솔 서랍 1" or "콘솔 서랍 2" or "콘솔 서랍 3");
    public static bool IsOpenableName(string name) =>
        IsDrawerName(name) || CabinetDoorName.IsMatch(name) ||
        (NameAliases.TryGetValue(name, out var alias) && IsOpenableName(alias));

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        // 이름 변경은 모든 Start() 보다 먼저 해야 FirstPersonDetective 가 고정 콜라이더를 붙이지 않는다
        ApplyNameAliases();
        var go = new GameObject("[DrawerAutoSetup]");
        DontDestroyOnLoad(go);
        go.AddComponent<DrawerAutoSetup>();
    }

    void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
    void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;
    void Start() => SetupAll();
    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.path != FirstPersonDetective.RadioScenePath) return;
        ApplyNameAliases();
        SetupAll();
    }

    static void ApplyNameAliases()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded || scene.path != FirstPersonDetective.RadioScenePath) continue;
            foreach (var root in scene.GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (!NameAliases.TryGetValue(t.name, out var newName)) continue;
                Debug.Log($"[DrawerAutoSetup] '{t.name}' 을(를) '{newName}' 으로 이름을 바꿔 서랍으로 처리합니다.", t);
                t.name = newName;
            }
        }
    }

    // ───────────────────────── 서랍 찾기 & 세팅 ─────────────────────────

    static void SetupAll()
    {
        if (!SceneManager.GetSceneByPath(FirstPersonDetective.RadioScenePath).isLoaded) return;

        var all = new List<Transform>();
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded || scene.path != FirstPersonDetective.RadioScenePath) continue;
            foreach (var root in scene.GetRootGameObjects())
                all.AddRange(root.GetComponentsInChildren<Transform>(true));
        }

        var byName = new Dictionary<string, Transform>();
        foreach (var t in all)
            if (!byName.ContainsKey(t.name)) byName[t.name] = t;

        var openables = new List<Openable>();
        foreach (var t in all)
        {
            bool isDrawer = IsDrawerName(t.name);
            bool isDoor = !isDrawer && CabinetDoorName.IsMatch(t.name);
            if (!isDrawer && !isDoor) continue;
            // 이미 처리된 부모 아래의 자식(손잡이 등)은 부모와 함께 움직이므로 건너뜀
            if (t.parent != null && t.parent.GetComponentInParent<Openable>() != null) continue;
            if (t.TryGetComponent<Openable>(out var existing)) { openables.Add(existing); continue; }
            if (!TryGetBounds(t, out Bounds bounds)) continue;

            if (isDrawer)
            {
                var drawer = t.gameObject.AddComponent<DrawerToggle>();
                ComputeOpenMotion(t, bounds, byName, out drawer.openDirection, out drawer.openDistance);
                ApplySubmeshNudges(drawer);
                ApplySubmeshSplits(drawer);
                openables.Add(drawer);
            }
            else
            {
                var door = t.gameObject.AddComponent<DoorToggle>();
                ComputeHinge(t, bounds, byName, out door.hingePoint, out door.openAngle);
                openables.Add(door);
            }
            AddColliders(t);
            // 책상 3 서랍은 모델에서 아래부터 번호가 붙는다.
            if (t.name == "책상 3 서랍 1" && t.TryGetComponent<DrawerToggle>(out var writerDrawer))
                DocumentClickTarget.PlaceWriterResignation(writerDrawer, bounds, FindDrawerFloor(t, bounds));
        }

        PlaceStudioScrapbook(byName);
        PlaceStudioBroadcastChecklist(byName);

        if (openables.Count == 0)
        {
            Debug.Log("[DrawerAutoSetup] 씬에서 열 수 있는 것을 찾지 못했습니다. 방 모델이 씬에 배치되어 있는지 확인하세요.");
            return;
        }

        openables.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"[DrawerAutoSetup] 열 수 있는 것 {openables.Count}개를 설정했습니다:");
        foreach (var o in openables) sb.AppendLine($"  - {o.name} ({o.KindName})");
        Debug.Log(sb.ToString());
    }

    static void AddPropPart(Transform parent, string name, PrimitiveType shape, Vector3 offset,
        Vector3 size, Color color, Quaternion? rotation = null)
    {
        var part = GameObject.CreatePrimitive(shape);
        part.name = name;
        part.layer = parent.gameObject.layer;
        part.transform.SetPositionAndRotation(parent.TransformPoint(offset), parent.rotation * (rotation ?? Quaternion.identity));
        part.transform.localScale = size;
        part.transform.SetParent(parent, true);

        var collider = part.GetComponent<Collider>();
        collider.enabled = false;
        Destroy(collider);

        var properties = new MaterialPropertyBlock();
        properties.SetColor("_BaseColor", color);
        properties.SetColor("_Color", color);
        part.GetComponent<Renderer>().SetPropertyBlock(properties);
    }

    static void PlaceStudioBroadcastChecklist(Dictionary<string, Transform> byName)
    {
        const string objectName = "Studio_BroadcastChecklist";
        if (!byName.TryGetValue("콘솔 상판", out var desk) ||
            !byName.TryGetValue("대본", out var script) ||
            !byName.TryGetValue("스크립트 묶음", out var scriptStack) ||
            desk.Find(objectName) != null ||
            !TryGetBounds(desk, out var deskBounds) ||
            !TryGetBounds(script, out var scriptBounds) ||
            !TryGetBounds(scriptStack, out var stackBounds))
            return;

        // 대본 옆, 콘솔 상판의 빈 공간에 놓는다.
        Vector3 betweenScripts = stackBounds.center - scriptBounds.center;
        Vector3 acrossDesk = SnapToAxis(betweenScripts);
        Vector3 position = scriptBounds.center + Vector3.Project(betweenScripts, acrossDesk) * 0.62f;
        position.y = deskBounds.max.y + 0.001f;
        var checklist = new GameObject(objectName);
        checklist.layer = desk.gameObject.layer;
        checklist.transform.SetPositionAndRotation(position, Quaternion.LookRotation(Vector3.Cross(acrossDesk, Vector3.up)));
        checklist.transform.SetParent(desk, true);

        var paperSize = new Vector3(.21f, .003f, .297f);
        var paperCenter = Vector3.up * (paperSize.y / 2f);
        var ink = new Color32(69, 83, 96, 255);
        AddPropPart(checklist.transform, "용지", PrimitiveType.Cube, paperCenter, paperSize,
            new Color32(249, 245, 229, 255));
        AddPropPart(checklist.transform, "제목", PrimitiveType.Cube, new Vector3(0, .0035f, .106f),
            new Vector3(.145f, .001f, .012f), ink);
        for (int row = 0; row < 5; row++)
        {
            float rowOffset = .054f - row * .027f;
            AddPropPart(checklist.transform, "체크란", PrimitiveType.Cube, new Vector3(-.077f, .0035f, rowOffset),
                new Vector3(.009f, .001f, .009f), ink);
            AddPropPart(checklist.transform, "항목", PrimitiveType.Cube, new Vector3(.012f, .0035f, rowOffset),
                new Vector3(.137f, .001f, .004f), ink);
        }

        var collider = checklist.AddComponent<BoxCollider>();
        collider.center = paperCenter;
        collider.size = paperSize;
        checklist.AddComponent<DocumentClickTarget>().docId = DocumentViewer.StudioBroadcastChecklist;
    }

    static void PlaceStudioScrapbook(Dictionary<string, Transform> byName)
    {
        const string cabinetName = "창 뒤쪽 협탁";
        if (!byName.TryGetValue("Studio_Scrapbook", out var book) ||
            !byName.TryGetValue(cabinetName, out var cabinet) ||
            !byName.TryGetValue(cabinetName + " 문", out var door) ||
            book.gameObject.scene != cabinet.gameObject.scene ||
            !door.TryGetComponent<DoorToggle>(out var toggle) ||
            book.TryGetComponent<ClickableWhenOpen>(out _) ||
            !TryGetBounds(cabinet, out var cabinetBounds) ||
            !TryGetBounds(door, out var doorBounds) ||
            !TryGetBounds(book, out var bookBounds))
            return;

        Vector3 front = SnapToAxis(doorBounds.center - cabinetBounds.center);
        Vector3 position = cabinetBounds.center + front * 0.045f;
        // Model shelf top is 0.469 m above the bottom of the 0.92 m cabinet.
        float shelfTop = cabinetBounds.min.y + cabinetBounds.size.y * (0.469f / 0.92f);
        position.y = shelfTop + (book.position.y - bookBounds.min.y) + 0.001f;
        book.position = position;
        book.gameObject.AddComponent<ClickableWhenOpen>().Bind(toggle);
    }

    // 합쳐진 메시의 일부(예: 서랍 속 휴대폰)만 앞쪽으로 옮긴다. 원본 메시는 건드리지 않고 복제본을 수정한다.
    static void ApplySubmeshNudges(DrawerToggle drawer)
    {
        foreach (var (objectName, materials, distance, snapToFloor) in SubmeshNudges)
        {
            if (drawer.name != objectName) continue;
            var mf = drawer.GetComponent<MeshFilter>();
            var mr = drawer.GetComponent<MeshRenderer>();
            if (mf == null || mr == null || mf.sharedMesh == null) continue;
            if (!mf.sharedMesh.isReadable)
            {
                Debug.LogWarning($"[DrawerAutoSetup] '{drawer.name}' 메시가 Read/Write 꺼짐이라 일부만 옮길 수 없습니다.", drawer);
                continue;
            }

            var mesh = Instantiate(mf.sharedMesh);
            mesh.name = mf.sharedMesh.name + " (nudged)";
            var verts = mesh.vertices;
            var moved = new bool[verts.Length];
            Vector3 localOffset = drawer.transform.InverseTransformVector(drawer.openDirection.normalized * distance);
            var mats = mr.sharedMaterials;
            int count = 0;
            for (int s = 0; s < mesh.subMeshCount && s < mats.Length; s++)
            {
                if (mats[s] == null || System.Array.IndexOf(materials, mats[s].name) < 0) continue;
                foreach (int i in mesh.GetIndices(s))
                {
                    if (moved[i]) continue;
                    moved[i] = true;
                    verts[i] += localOffset;
                    count++;
                }
            }
            if (count == 0)
            {
                Debug.LogWarning($"[DrawerAutoSetup] '{drawer.name}' 에서 재질 {string.Join(", ", materials)} 을 찾지 못했습니다.", drawer);
                Destroy(mesh);
                continue;
            }

            float drop = 0f;
            if (snapToFloor)
            {
                drop = FindDropToFloor(drawer.transform, mesh, verts, moved);
                if (drop > 0f)
                {
                    Vector3 localDown = drawer.transform.InverseTransformVector(Vector3.down * drop);
                    for (int i = 0; i < verts.Length; i++)
                        if (moved[i]) verts[i] += localDown;
                }
            }

            mesh.vertices = verts;
            mesh.RecalculateBounds();
            mf.sharedMesh = mesh;
            Debug.Log($"[DrawerAutoSetup] '{drawer.name}' 의 {string.Join(", ", materials)} 부분을 앞으로 {distance}m" +
                      (drop > 0f ? $", 아래로 {drop * 100f:F1}cm (서랍 바닥에 붙임)" : "") + " 옮겼습니다.", drawer);
        }
    }

    // 합쳐진 메시에서 지정한 재질 부분을 떼어 자식 오브젝트로 만든다 (예: 서랍 + 휴대폰 → 서랍 / 휴대폰).
    static void ApplySubmeshSplits(DrawerToggle drawer)
    {
        foreach (var (objectName, materials, childName, component) in SubmeshSplits)
        {
            if (drawer.name != objectName) continue;
            var mf = drawer.GetComponent<MeshFilter>();
            var mr = drawer.GetComponent<MeshRenderer>();
            if (mf == null || mr == null || mf.sharedMesh == null) continue;
            if (!mf.sharedMesh.isReadable)
            {
                Debug.LogWarning($"[DrawerAutoSetup] '{drawer.name}' 메시가 Read/Write 꺼짐이라 '{childName}' 을(를) 분리할 수 없습니다.", drawer);
                continue;
            }

            var mesh = mf.sharedMesh;
            var mats = mr.sharedMaterials;
            var take = new List<int>();
            var keep = new List<int>();
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                bool match = s < mats.Length && mats[s] != null && System.Array.IndexOf(materials, mats[s].name) >= 0;
                (match ? take : keep).Add(s);
            }
            if (take.Count == 0 || keep.Count == 0)
            {
                Debug.LogWarning($"[DrawerAutoSetup] '{drawer.name}' 에서 {string.Join(", ", materials)} 부분을 분리하지 못했습니다 (재질을 찾지 못함).", drawer);
                continue;
            }

            Mesh partMesh = ExtractSubmeshes(mesh, take, $"{mesh.name} ({childName})");
            Mesh restMesh = ExtractSubmeshes(mesh, keep, $"{mesh.name} (서랍)");

            // 서랍 본체: 떼어낸 부분을 뺀 메시. 상자 콜라이더는 서랍 속 휴대폰까지 덮어 버리므로 모양 그대로의 MeshCollider 를 쓴다.
            mf.sharedMesh = restMesh;
            mr.sharedMaterials = Pick(mats, keep).ToArray();
            drawer.gameObject.AddComponent<MeshCollider>().sharedMesh = restMesh;

            // 떼어낸 부분: 서랍의 자식이라 서랍과 함께 움직인다. 버텍스가 서랍 로컬 좌표이므로 위치/회전/크기는 그대로 둔다.
            var child = new GameObject(childName);
            child.layer = drawer.gameObject.layer;
            child.transform.SetParent(drawer.transform, false);
            child.AddComponent<MeshFilter>().sharedMesh = partMesh;
            var cmr = child.AddComponent<MeshRenderer>();
            cmr.sharedMaterials = Pick(mats, take).ToArray();
            cmr.shadowCastingMode = mr.shadowCastingMode;
            cmr.receiveShadows = mr.receiveShadows;
            child.AddComponent<BoxCollider>();
            child.AddComponent<ClickableWhenOpen>(); // 서랍이 열렸을 때만 클릭되게 (닫힌 서랍을 눌렀는데 휴대폰이 열리지 않도록)
            if (component != null)
            {
                var added = child.AddComponent(component);
                // 에디터에서 서랍(합쳐진 메시) 자체에 붙여 둔 컴포넌트가 있으면, 설정을 그대로 옮기고 서랍에서는 뗀다.
                // 그대로 두면 서랍을 누를 때마다 휴대폰 클릭으로 처리되어 서랍이 열리지 않고 통째로 숨겨진다.
                if (drawer.GetComponent(component) is MonoBehaviour onDrawer)
                {
                    JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(onDrawer), added);
                    onDrawer.enabled = false;
                    Destroy(onDrawer);
                    Debug.Log($"[DrawerAutoSetup] '{drawer.name}' 에 붙어 있던 {component.Name} 을(를) '{childName}' 으로 옮겼습니다.", child);
                }
            }

            Debug.Log($"[DrawerAutoSetup] '{drawer.name}' 에서 {string.Join(", ", materials)} 부분을 '{childName}' 오브젝트로 분리했습니다" +
                      (component != null ? $" ({component.Name} 연결)." : "."), child);
        }
    }

    // 메시에서 지정한 서브메시들만 골라, 쓰이는 버텍스만 남긴 새 메시를 만든다.
    static Mesh ExtractSubmeshes(Mesh src, List<int> subMeshes, string name)
    {
        var remap = new Dictionary<int, int>();
        var used = new List<int>();
        var indexLists = new List<int[]>();
        foreach (int s in subMeshes)
        {
            var idx = src.GetIndices(s);
            for (int k = 0; k < idx.Length; k++)
            {
                if (!remap.TryGetValue(idx[k], out int n))
                {
                    n = used.Count;
                    remap[idx[k]] = n;
                    used.Add(idx[k]);
                }
                idx[k] = n;
            }
            indexLists.Add(idx);
        }

        var m = new Mesh { name = name };
        if (used.Count > 65535) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.SetVertices(Pick(src.vertices, used));
        var normals = src.normals;
        if (normals.Length > 0) m.SetNormals(Pick(normals, used));
        var tangents = src.tangents;
        if (tangents.Length > 0) m.SetTangents(Pick(tangents, used));
        var colors = src.colors;
        if (colors.Length > 0) m.SetColors(Pick(colors, used));
        var uv = new List<Vector4>();
        for (int ch = 0; ch < 8; ch++)
        {
            src.GetUVs(ch, uv);
            if (uv.Count > 0) m.SetUVs(ch, Pick(uv, used));
        }
        m.subMeshCount = subMeshes.Count;
        for (int i = 0; i < subMeshes.Count; i++)
            m.SetIndices(indexLists[i], src.GetTopology(subMeshes[i]), i);
        m.RecalculateBounds();
        return m;
    }

    static List<T> Pick<T>(IList<T> src, List<int> indices)
    {
        var result = new List<T>(indices.Count);
        foreach (int i in indices) result.Add(src[i]);
        return result;
    }

    // 옮긴 부분(moved) 바로 아래에서 위를 향한 가장 높은 면(서랍 바닥)을 찾아, 내려야 할 거리(m)를 돌려준다.
    static float FindDropToFloor(Transform t, Mesh mesh, Vector3[] verts, bool[] moved)
    {
        // 옮긴 부분의 월드 기준 밑면 높이와 중심
        Bounds part = default;
        bool first = true;
        for (int i = 0; i < verts.Length; i++)
        {
            if (!moved[i]) continue;
            Vector3 w = t.TransformPoint(verts[i]);
            if (first) { part = new Bounds(w, Vector3.zero); first = false; }
            else part.Encapsulate(w);
        }
        if (first) return 0f;

        Vector2 p = new Vector2(part.center.x, part.center.z);
        float bottom = part.min.y;
        float best = float.NegativeInfinity;

        for (int s = 0; s < mesh.subMeshCount; s++)
        {
            var tris = mesh.GetTriangles(s);
            for (int k = 0; k < tris.Length; k += 3)
            {
                if (moved[tris[k]]) continue; // 옮긴 부분 자신은 제외
                Vector3 a = t.TransformPoint(verts[tris[k]]);
                Vector3 b = t.TransformPoint(verts[tris[k + 1]]);
                Vector3 c = t.TransformPoint(verts[tris[k + 2]]);
                Vector3 n = Vector3.Cross(b - a, c - a);
                if (n.sqrMagnitude < 1e-12f || n.normalized.y < 0.9f) continue; // 위를 향한 수평면만

                // 위에서 본 삼각형 안에 중심이 있는지 (무게중심 좌표)
                Vector2 A = new Vector2(a.x, a.z), B = new Vector2(b.x, b.z), C = new Vector2(c.x, c.z);
                float d = (B.y - C.y) * (A.x - C.x) + (C.x - B.x) * (A.y - C.y);
                if (Mathf.Abs(d) < 1e-12f) continue;
                float l1 = ((B.y - C.y) * (p.x - C.x) + (C.x - B.x) * (p.y - C.y)) / d;
                float l2 = ((C.y - A.y) * (p.x - C.x) + (A.x - C.x) * (p.y - C.y)) / d;
                float l3 = 1f - l1 - l2;
                if (l1 < 0f || l2 < 0f || l3 < 0f) continue;

                float y = l1 * a.y + l2 * b.y + l3 * c.y;
                if (y <= bottom + 0.001f && y > best) best = y;
            }
        }

        if (float.IsNegativeInfinity(best)) return 0f;
        const float contactGap = 0.0005f; // 바닥과 겹쳐 깜빡이지 않게 0.5mm 띄움
        return Mathf.Max(0f, bottom - best - contactGap);
    }

    // 여닫이 문: 바깥쪽 모서리(몸체 중심에서 먼 쪽)를 경첩으로 삼아 앞쪽으로 90° 열리게 한다.
    static void ComputeHinge(Transform door, Bounds doorBounds, Dictionary<string, Transform> byName,
                             out Vector3 hinge, out float angle)
    {
        // "창 아래 수납장 1 문 L" → "창 아래 수납장 1"
        Bounds cabinetBounds = default;
        bool hasCabinet = byName.TryGetValue(CabinetDoorSuffix.Replace(door.name, ""), out var cabinet)
                          && TryGetBounds(cabinet, out cabinetBounds);

        Vector3 front = Vector3.zero;
        if (hasCabinet)
        {
            Vector3 d = doorBounds.center - cabinetBounds.center;
            d.y = 0f;
            if (d.sqrMagnitude > 1e-6f) front = SnapToAxis(d);
        }
        if (front == Vector3.zero)
        {
            var cam = GetCamera();
            Vector3 d = cam != null ? cam.transform.position - doorBounds.center : Vector3.forward;
            d.y = 0f;
            front = SnapToAxis(d);
        }

        Vector3 width = Vector3.Cross(Vector3.up, front); // 문 폭 방향 (수평)
        float side = hasCabinet ? Vector3.Dot(doorBounds.center - cabinetBounds.center, width) : 1f;
        Vector3 outer = side >= 0f ? width : -width;      // 몸체 바깥쪽 모서리 방향

        float halfWidth = Vector3.Scale(doorBounds.extents, Abs(width)).magnitude;
        float halfThick = Vector3.Scale(doorBounds.extents, Abs(front)).magnitude;
        hinge = doorBounds.center + outer * halfWidth + front * halfThick;

        // 문 중심이 앞쪽으로 나오는 회전 방향을 고른다
        Vector3 offset = doorBounds.center - hinge;
        Vector3 rotated = Quaternion.AngleAxis(90f, Vector3.up) * offset;
        angle = Vector3.Dot(rotated - offset, front) > 0f ? 90f : -90f;
    }

    static void ComputeOpenMotion(Transform drawer, Bounds drawerBounds, Dictionary<string, Transform> byName,
                                  out Vector3 dir, out float distance)
    {
        // "책상 1 서랍 2" → "책상 1 서랍장" 처럼 같은 이름 규칙의 몸체(서랍장)를 찾는다
        Bounds cabinetBounds = default;
        bool hasCabinet = false;
        string cabinetName = DrawerIndexSuffix.Replace(drawer.name, "서랍장");
        if (cabinetName != drawer.name && byName.TryGetValue(cabinetName, out var cabinet))
            hasCabinet = TryGetBounds(cabinet, out cabinetBounds);

        dir = Vector3.zero;
        if (hasCabinet)
        {
            // 서랍은 몸체 앞면 쪽에 붙어 있으므로, 몸체 중심 → 서랍 중심 방향이 "앞"
            Vector3 d = drawerBounds.center - cabinetBounds.center;
            d.y = 0f;
            if (d.magnitude > 0.01f * cabinetBounds.size.magnitude) dir = SnapToAxis(d);
        }
        if (dir == Vector3.zero)
        {
            // 판단이 안 되면 카메라 쪽을 앞으로 본다
            var cam = GetCamera();
            Vector3 d = cam != null ? cam.transform.position - drawerBounds.center : Vector3.forward;
            d.y = 0f;
            dir = SnapToAxis(d);
        }

        float depth = hasCabinet ? Vector3.Scale(cabinetBounds.size, Abs(dir)).magnitude
                                 : Vector3.Scale(drawerBounds.size, Abs(dir)).magnitude;
        distance = depth * 0.6f;
        if (distance < 0.05f) distance = Mathf.Max(drawerBounds.size.x, drawerBounds.size.z) * 0.5f;
    }

    static void AddColliders(Transform drawer)
    {
        foreach (var r in drawer.GetComponentsInChildren<Renderer>(true))
        {
            if (r.GetComponent<Collider>() != null) continue;
            r.gameObject.AddComponent<BoxCollider>(); // MeshFilter 가 있으면 메시 크기에 자동으로 맞춰짐
        }
    }

    // 서랍 메시에서 가운데 바로 아래의 위를 향한 면(서랍 바닥) 높이. 못 찾으면 서랍 밑면 + 2cm
    internal static float FindDrawerFloor(Transform drawer, Bounds db)
    {
        float fallback = db.min.y + 0.02f;
        var mf = drawer.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) return fallback;

        var mesh = mf.sharedMesh;
        var verts = mesh.vertices;
        var tris = mesh.triangles;
        var p = new Vector2(db.center.x, db.center.z);
        float best = float.NegativeInfinity;
        for (int k = 0; k + 2 < tris.Length; k += 3)
        {
            Vector3 a = drawer.TransformPoint(verts[tris[k]]);
            Vector3 b = drawer.TransformPoint(verts[tris[k + 1]]);
            Vector3 c = drawer.TransformPoint(verts[tris[k + 2]]);
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-12f || Mathf.Abs(n.normalized.y) < 0.9f) continue;   // 수평면만
            Vector2 A = new Vector2(a.x, a.z), B = new Vector2(b.x, b.z), C = new Vector2(c.x, c.z);
            float d = (B.y - C.y) * (A.x - C.x) + (C.x - B.x) * (A.y - C.y);
            if (Mathf.Abs(d) < 1e-12f) continue;
            float l1 = ((B.y - C.y) * (p.x - C.x) + (C.x - B.x) * (p.y - C.y)) / d;
            float l2 = ((C.y - A.y) * (p.x - C.x) + (A.x - C.x) * (p.y - C.y)) / d;
            float l3 = 1f - l1 - l2;
            if (l1 < 0f || l2 < 0f || l3 < 0f) continue;
            float yy = l1 * a.y + l2 * b.y + l3 * c.y;
            if (yy < db.center.y && yy > best) best = yy;   // 서랍 높이의 아래쪽 절반에서 가장 높은 면 = 안쪽 바닥
        }
        return float.IsNegativeInfinity(best) ? fallback : best;
    }

    static bool TryGetBounds(Transform t, out Bounds bounds, Transform exclude = null)
    {
        bounds = default;
        bool found = false;
        foreach (var r in t.GetComponentsInChildren<Renderer>(true))
        {
            if (exclude != null && r.transform.IsChildOf(exclude)) continue;
            if (!found) { bounds = r.bounds; found = true; }
            else bounds.Encapsulate(r.bounds);
        }
        return found;
    }

    static Vector3 SnapToAxis(Vector3 v) =>
        Mathf.Abs(v.x) >= Mathf.Abs(v.z) ? new Vector3(Mathf.Sign(v.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(v.z));

    static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

    // 씬에 카메라가 여러 대일 수 있음 (FBX 에서 들어온 "Camera" 가 Main Camera 보다 depth 가 높아 실제 화면을 그림).
    // Camera.main 이 아니라, 해당 화면 좌표를 실제로 그리고 있는(depth 가 가장 높은) 카메라를 쓴다.
    static Camera GetCamera(Vector2? screenPos = null)
    {
        Camera best = null;
        foreach (var cam in Camera.allCameras) // 활성화된 카메라만
        {
            if (cam.targetTexture != null) continue;
            if (screenPos.HasValue && !cam.pixelRect.Contains(screenPos.Value)) continue;
            if (best == null || cam.depth > best.depth) best = cam;
        }
        return best != null ? best : Camera.main;
    }

    // ───────────────────────── 마우스 클릭 ─────────────────────────

    // 1인칭 모드(FirstPersonDetective)가 있으면 그쪽이 조준점 기준으로 클릭을 처리한다.
    // 아래는 1인칭 플레이어가 없을 때만 쓰는 "마우스 커서 위치 클릭" 방식.
    void Update()
    {
        if (SceneManager.GetActiveScene().path != FirstPersonDetective.RadioScenePath) return;
        if (FirstPersonDetective.Instance != null) return;

        var mouse = Mouse.current;
        if (mouse == null || !mouse.leftButton.wasPressedThisFrame) return;

        Vector2 screenPos = mouse.position.ReadValue();
        var cam = GetCamera(screenPos);
        if (cam == null)
        {
            Debug.LogWarning("[DrawerAutoSetup] 클릭 감지됨 — 하지만 레이를 쏠 카메라가 없습니다.");
            return;
        }

        Ray ray = cam.ScreenPointToRay(screenPos);
        if (!Physics.Raycast(ray, out RaycastHit hit, 1000f, ~0, QueryTriggerInteraction.Collide))
        {
            Debug.Log($"[DrawerAutoSetup] 클릭 {screenPos} (카메라: {cam.name}) → 아무것도 맞지 않음");
            return;
        }

        var target = hit.collider.GetComponentInParent<Openable>();
        if (target == null)
        {
            Debug.Log($"[DrawerAutoSetup] 클릭 {screenPos} (카메라: {cam.name}) → '{hit.collider.name}' (열 수 없음)", hit.collider);
            return;
        }

        target.Toggle();
        Debug.Log($"[DrawerAutoSetup] 클릭 (카메라: {cam.name}) → '{target.name}' {(target.isOpen ? "열림" : "닫힘")}", target);
    }
}
