using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public sealed class WindowRain : MonoBehaviour
{
    const float FallSpeed = 2f;
    static readonly int RainBottom = Shader.PropertyToID("_RainBottom");
    static readonly int RainTop = Shader.PropertyToID("_RainTop");

    Transform falling, following;
    Vector3 origin;
    float height, distance;
    Material material;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register()
    {
        SceneManager.sceneLoaded -= AddRain;
        SceneManager.sceneLoaded += AddRain;
    }

    static void AddRain(Scene scene, LoadSceneMode mode)
    {
        var shader = Resources.Load<Shader>("WindowRain");
        if (shader == null) return;

        foreach (var root in scene.GetRootGameObjects())
        foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (!renderer.name.StartsWith("빗줄기", System.StringComparison.Ordinal) ||
                !renderer.TryGetComponent<MeshFilter>(out var filter) || filter.sharedMesh == null)
                continue;

            var bounds = renderer.bounds;
            if (bounds.size.y <= 0.001f) continue;
            renderer.gameObject.AddComponent<WindowRain>().Initialize(renderer, filter.sharedMesh, shader, bounds);
        }
    }

    void Initialize(MeshRenderer source, Mesh mesh, Shader shader, Bounds bounds)
    {
        origin = transform.position;
        height = bounds.size.y;
        material = new Material(shader);
        material.SetFloat(RainBottom, bounds.min.y);
        material.SetFloat(RainTop, bounds.max.y);
        if (source.sharedMaterial != null && source.sharedMaterial.HasProperty("_BaseColor"))
            material.color = source.sharedMaterial.color;
        falling = CreateLayer(mesh);
        following = CreateLayer(mesh);
        following.position = origin + Vector3.up * height;
        source.enabled = false;
    }

    Transform CreateLayer(Mesh mesh)
    {
        var layer = new GameObject("빗줄기 레이어", typeof(MeshFilter), typeof(MeshRenderer));
        layer.layer = gameObject.layer;
        layer.transform.SetParent(transform, false);
        layer.GetComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = layer.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return layer.transform;
    }

    void Update()
    {
        distance = Mathf.Repeat(distance + FallSpeed * Time.deltaTime, height);
        falling.position = origin - Vector3.up * distance;
        following.position = falling.position + Vector3.up * height;
    }

    void OnDestroy() => Destroy(material);
}
