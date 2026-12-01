using UnityEditor;
using UnityEngine;

internal sealed class RadioStudioModelPostprocessor : AssetPostprocessor
{
    const string StudioModel = "Assets/RadioCrimeScene/Models/teamblendfinal_2_exterior.fbx";

    void OnPostprocessModel(GameObject model)
    {
        if (assetPath != StudioModel) return;

        foreach (var child in model.GetComponentsInChildren<Transform>(true))
        {
            if (child && child.name == "트로피")
                Object.DestroyImmediate(child.gameObject);
        }
    }
}
