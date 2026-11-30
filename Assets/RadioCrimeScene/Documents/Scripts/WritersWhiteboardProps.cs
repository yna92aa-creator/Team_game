using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
sealed class WritersWhiteboardProps : MonoBehaviour
{
    readonly List<Object> generatedAssets = new List<Object>();

    void Start()
    {
        var layout = WritersWhiteboardLayout.Load();
        var messages = DocumentViewer.LoadWritersNotes();
        var board = GetComponent<Renderer>();
        if (!board) board = GetComponentInChildren<Renderer>();
        if (layout == null || layout.Notes == null || messages == null || !board) return;

        Bounds bounds = board.bounds;
        // The writers' room faces the +Z side of this imported board.
        var surface = new GameObject("Writers' notes").transform;
        surface.SetPositionAndRotation(new Vector3(bounds.center.x, bounds.center.y, bounds.max.z + .002f),
                                       Quaternion.Euler(0, 180, 0));
        surface.SetParent(transform, true);
        float scale = Mathf.Min(bounds.size.x / WritersWhiteboardLayout.BoardWidth,
                                bounds.size.y / WritersWhiteboardLayout.BoardHeight);
        if (scale <= 0) return;

        var tape = CreateMaterial(new Color32(197, 178, 143, 255), .14f);
        var pin = CreateMaterial(new Color32(106, 111, 103, 255), .38f);
        for (int i = 0; i < Mathf.Min(layout.Notes.Length, messages.Length); i++)
        {
            var settings = layout.Notes[i];
            Vector2 size = Vector2.Scale(settings.size, new Vector2(WritersWhiteboardLayout.BoardWidth,
                                                                       WritersWhiteboardLayout.BoardHeight)) * scale;
            var note = new GameObject($"Note {i + 1}").transform;
            note.SetParent(surface, false);
            note.localPosition = new Vector3((settings.position.x - .5f) * WritersWhiteboardLayout.BoardWidth * scale,
                                             (.5f - settings.position.y) * WritersWhiteboardLayout.BoardHeight * scale);
            note.localRotation = Quaternion.Euler(0, 0, settings.rotation);

            AddMesh(note, "Paper", Sheet(size, settings.paper), CreateMaterial(settings.color, .08f));
            if (settings.fastener == WritersWhiteboardLayout.Fastener.Tape)
            {
                var fastener = AddMesh(note, "Masking tape",
                    Sheet(new Vector2(size.x * .35f, size.y * .15f), WritersWhiteboardLayout.Paper.Notebook, .001f), tape);
                fastener.localPosition = new Vector3(size.x * .31f, size.y * .062f, -.0015f);
                fastener.localRotation = Quaternion.Euler(0, 0, i % 2 == 0 ? 8 : -9);
            }
            else
            {
                var fastener = AddMesh(note, "Pushpin", Pushpin(Mathf.Min(size.x, size.y) * .04f), pin);
                fastener.localPosition = new Vector3(size.x * .5f, -size.y * .075f, -.0025f);
            }
            AddWriting(note, messages[i], size);
        }
    }

    void AddWriting(Transform parent, string message, Vector2 size)
    {
        var canvas = new GameObject("Ink", typeof(RectTransform), typeof(Canvas));
        var rect = canvas.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.localPosition = new Vector3(size.x * .5f, -size.y * .53f, -.006f);
        const float writingScale = .00025f;
        rect.localScale = Vector3.one * writingScale;
        rect.sizeDelta = Vector2.Scale(size, new Vector2(.81f, .69f)) / writingScale;
        canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        var obj = new GameObject("Handwriting", typeof(RectTransform), typeof(Text));
        var text = obj.GetComponent<Text>();
        text.rectTransform.SetParent(rect, false);
        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.one;
        text.rectTransform.offsetMin = text.rectTransform.offsetMax = Vector2.zero;
        text.font = WritersWhiteboardLayout.Handwriting;
        text.fontSize = Mathf.Max(12, Mathf.RoundToInt(size.y / writingScale * .17f));
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = 8;
        text.resizeTextMaxSize = text.fontSize;
        text.color = new Color32(51, 45, 38, 255);
        text.alignment = TextAnchor.MiddleLeft;
        text.raycastTarget = false;
        text.text = message;
    }

    static Mesh Sheet(Vector2 size, WritersWhiteboardLayout.Paper paper, float thickness = 0)
    {
        const int columns = 20, rows = 14;
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        for (int row = 0; row <= rows; row++)
        for (int col = 0; col <= columns; col++)
        {
            float u = col / (float)columns, v = row / (float)rows;
            float edge = Mathf.Sin(row * 2.5f) * .003f;
            if (paper == WritersWhiteboardLayout.Paper.Notebook)
                edge += row % 2 == 0 ? .004f : .014f;
            float x = size.x * (u + (1 - u) * edge);
            float y = -size.y * (v + Mathf.Sin(col * 2.7f) * v * .004f);
            float corner = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.70f, 1, u)) * v * v * v;
            float bow = Mathf.Sin(u * Mathf.PI) * Mathf.Sin(v * Mathf.PI) * .002f;
            if (paper == WritersWhiteboardLayout.Paper.StickyNote)
                bow += v * v * .0018f;
            vertices.Add(new Vector3(x, y, -.0008f - bow - corner * Mathf.Min(size.y * .06f, .016f)));
            if (row == 0 || col == 0) continue;
            int b = vertices.Count - 1, a = b - 1, d = b - columns - 1, c = d - 1;
            triangles.AddRange(new[] { c, d, a, a, d, b });
        }
        if (thickness > 0)
        {
            int stride = columns + 1;
            for (int col = 0; col < columns; col++)
            {
                AddEdge(col, col + 1);
                AddEdge(rows * stride + col + 1, rows * stride + col);
            }
            for (int row = 0; row < rows; row++)
            {
                AddEdge((row + 1) * stride, row * stride);
                AddEdge(row * stride + columns, (row + 1) * stride + columns);
            }
        }
        return MeshFrom(vertices, triangles);

        void AddEdge(int a, int b)
        {
            int start = vertices.Count;
            vertices.Add(vertices[a]);
            vertices.Add(vertices[b]);
            vertices.Add(vertices[a] + Vector3.forward * thickness);
            vertices.Add(vertices[b] + Vector3.forward * thickness);
            triangles.AddRange(new[] { start, start + 2, start + 1, start + 1, start + 2, start + 3 });
        }
    }

    static Mesh Pushpin(float radius)
    {
        const int sides = 16;
        float[] radii = { .32f, .32f, .80f, .96f, 1f, .85f, 0f };
        float[] depths = { 0f, .65f, .65f, .85f, 1.12f, 1.31f, 1.34f };
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        for (int ring = 0; ring < radii.Length; ring++)
        for (int side = 0; side < sides; side++)
        {
            float angle = side * Mathf.PI * 2 / sides;
            vertices.Add(radius * new Vector3(Mathf.Cos(angle) * radii[ring], Mathf.Sin(angle) * radii[ring], -depths[ring]));
            if (ring == 0) continue;
            int a = (ring - 1) * sides + side;
            int b = (ring - 1) * sides + (side + 1) % sides;
            triangles.AddRange(new[] { a, a + sides, b, b, a + sides, b + sides });
        }
        return MeshFrom(vertices, triangles);
    }

    static Mesh MeshFrom(List<Vector3> vertices, List<int> triangles)
    {
        var mesh = new Mesh();
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        return mesh;
    }

    Material CreateMaterial(Color color, float smoothness)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        var material = new Material(shader) { color = color };
        material.SetFloat("_Smoothness", smoothness);
        generatedAssets.Add(material);
        return material;
    }

    Transform AddMesh(Transform parent, string name, Mesh mesh, Material material)
    {
        var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        part.layer = parent.gameObject.layer;
        part.transform.SetParent(parent, false);
        part.GetComponent<MeshFilter>().sharedMesh = mesh;
        part.GetComponent<MeshRenderer>().sharedMaterial = material;
        generatedAssets.Add(mesh);
        return part.transform;
    }

    void OnDestroy()
    {
        foreach (var asset in generatedAssets) Destroy(asset);
    }
}
