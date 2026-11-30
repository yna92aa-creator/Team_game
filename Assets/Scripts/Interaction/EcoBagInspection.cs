using UnityEngine;
using UnityEngine.SceneManagement;

internal static class EcoBagInspection
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register()
    {
        SceneManager.sceneLoaded -= Connect;
        SceneManager.sceneLoaded += Connect;
    }

    static void Connect(Scene scene, LoadSceneMode mode)
    {
        foreach (var root in scene.GetRootGameObjects())
        foreach (var meshFilter in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (meshFilter.name != "EcoBag" || meshFilter.GetComponent<PhotoViewer>() != null)
                continue;

            var texture = Resources.Load<Texture2D>("EcoBag_Contents");
            if (texture == null) return;

            if (!meshFilter.TryGetComponent<Collider>(out var collider) || !collider.enabled || collider.isTrigger)
            {
                if (meshFilter.sharedMesh == null) continue;
                meshFilter.gameObject.AddComponent<MeshCollider>().sharedMesh = meshFilter.sharedMesh;
            }

            var penShader = Resources.Load<Shader>("DiaryPen");
            meshFilter.gameObject.AddComponent<PhotoViewer>().SetInspectionTexture(texture, penShader);
        }
    }
}
