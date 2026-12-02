using UnityEngine;

internal sealed class InvestigationOutline
{
    Material investigationOutline, investigationEdge, investigationMask;
    MaterialPropertyBlock investigationOffset;

    internal void Draw(Camera camera, Component item)
    {
        if (!camera || !item) return;
        if (!investigationOutline)
        {
            var shader = Resources.Load<Shader>("InvestigationOutline");
            if (!shader) return;
            investigationOutline = new Material(shader) { renderQueue = 2982 };
            investigationOutline.SetColor("_OutlineTint", new Color32(255, 230, 70, 255));
            investigationEdge = new Material(shader) { renderQueue = 2981 };
            investigationEdge.SetColor("_OutlineTint", new Color32(22, 45, 74, 255));
            investigationMask = new Material(shader) { renderQueue = 2980 };
            investigationMask.SetFloat("_ColorMask", 0);
            investigationMask.SetFloat("_StencilComp", (float)UnityEngine.Rendering.CompareFunction.Always);
            investigationMask.SetFloat("_StencilPass", (float)UnityEngine.Rendering.StencilOp.Replace);
            investigationOffset = new MaterialPropertyBlock();
        }

        var filter = item.GetComponent<MeshFilter>();
        bool newspaper = !filter && item.transform.parent && item.name == "Newspaper Interaction";
        if (newspaper)
            filter = item.transform.parent.GetComponent<MeshFilter>();

        if (!filter && !newspaper && (item is PhotoZoom || item is PhoneClickTarget || item is RFIDUsbTarget))
        {
            foreach (var child in item.GetComponentsInChildren<MeshFilter>())
                if (child.GetComponentInParent(item.GetType()) == item)
                    DrawMeshOutline(camera, child, false);
            return;
        }

        if (item is DrawerToggle || item is SlidingDrawer || item.GetComponent<WritersWhiteboardProps>())
            MaskChildMeshes(camera, item.transform);

        DrawMeshOutline(camera, filter, newspaper);
    }

    void MaskChildMeshes(Camera camera, Transform root)
    {
        foreach (var content in root.GetComponentsInChildren<MeshFilter>())
        {
            if (content.transform == root || !content.sharedMesh ||
                !content.TryGetComponent<MeshRenderer>(out var renderer) ||
                !renderer.enabled || renderer.forceRenderingOff || renderer.isPartOfStaticBatch)
                continue;

            var mesh = content.sharedMesh;
            for (int i = 0; i < mesh.subMeshCount; i++)
                Graphics.DrawMesh(mesh, content.transform.localToWorldMatrix, investigationMask,
                    content.gameObject.layer, camera, i, null,
                    UnityEngine.Rendering.ShadowCastingMode.Off, false);
        }
    }

    void DrawMeshOutline(Camera camera, MeshFilter filter, bool newspaper)
    {
        if (!filter || !filter.sharedMesh || !filter.TryGetComponent<MeshRenderer>(out var renderer) ||
            !renderer.enabled || renderer.forceRenderingOff || renderer.isPartOfStaticBatch)
            return;

        var mesh = filter.sharedMesh;
        var matrix = filter.transform.localToWorldMatrix;
        int layer = filter.gameObject.layer;
        var materials = newspaper ? renderer.sharedMaterials : null;
        for (int i = 0; i < mesh.subMeshCount; i++)
        {
            if (newspaper && (i >= materials.Length || !materials[i] ||
                materials[i].name != "Office_Newspaper_HanJiSeok"))
                continue;

            Graphics.DrawMesh(mesh, matrix, investigationMask, layer, camera, i, null,
                UnityEngine.Rendering.ShadowCastingMode.Off, false);
            for (int direction = 0; direction < 8; direction++)
            {
                float angle = direction * Mathf.PI / 4f;
                var offset = new Vector4(Mathf.Cos(angle), Mathf.Sin(angle), 0, 0);
                investigationOffset.SetVector("_PixelOffset", 3.3f * offset);
                Graphics.DrawMesh(mesh, matrix, investigationEdge, layer, camera, i,
                    investigationOffset, UnityEngine.Rendering.ShadowCastingMode.Off, false);
                investigationOffset.SetVector("_PixelOffset", 2.2f * offset);
                Graphics.DrawMesh(mesh, matrix, investigationOutline, layer, camera, i,
                    investigationOffset, UnityEngine.Rendering.ShadowCastingMode.Off, false);
            }
        }
    }

    internal void Release()
    {
        if (investigationOutline)
            Object.Destroy(investigationOutline);
        if (investigationMask)
            Object.Destroy(investigationMask);
        if (investigationEdge)
            Object.Destroy(investigationEdge);
    }

}
