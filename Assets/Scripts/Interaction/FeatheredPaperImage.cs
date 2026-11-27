using UnityEngine;
using UnityEngine.UI;

// The overlay canvas is rendered after camera anti-aliasing.
public sealed class FeatheredPaperImage : RawImage
{
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        var rect = GetPixelAdjustedRect();
        if (rect.width <= 0f || rect.height <= 0f)
        {
            mesh.Clear();
            return;
        }

        float edge = 1.25f / Mathf.Max(.01f, canvas != null ? canvas.scaleFactor : 1f);
        float insetX = Mathf.Min(edge, rect.width * .25f);
        float insetY = Mathf.Min(edge, rect.height * .25f);
        mesh.Clear();
        for (int row = 0; row < 4; row++)
        {
            float y = GridPosition(row, rect.yMin, rect.yMax, insetY);
            for (int column = 0; column < 4; column++)
            {
                float x = GridPosition(column, rect.xMin, rect.xMax, insetX);
                Color32 tint = color;
                if (row == 0 || row == 3 || column == 0 || column == 3) tint.a = 0;
                float u = Mathf.Lerp(uvRect.xMin, uvRect.xMax, (x - rect.xMin) / rect.width);
                float v = Mathf.Lerp(uvRect.yMin, uvRect.yMax, (y - rect.yMin) / rect.height);
                mesh.AddVert(new Vector3(x, y), tint, new Vector2(u, v));
            }
        }

        for (int row = 0; row < 3; row++)
        for (int column = 0; column < 3; column++)
        {
            int index = row * 4 + column;
            mesh.AddTriangle(index, index + 4, index + 5);
            mesh.AddTriangle(index, index + 5, index + 1);
        }
    }

    static float GridPosition(int index, float min, float max, float inset)
    {
        if (index == 0) return min;
        if (index == 1) return min + inset;
        return index == 2 ? max - inset : max;
    }
}
