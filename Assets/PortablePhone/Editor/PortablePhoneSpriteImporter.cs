using UnityEditor;

// Assets/Resources/PhoneUI 폴더에 들어오는 이미지를 자동으로 UI용 Sprite로 설정한다.
public class PortablePhoneSpriteImporter : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!assetPath.Replace('\\', '/').Contains("/Resources/PortablePhoneUI/")) return;
        var ti = (TextureImporter)assetImporter;
        ti.textureType = TextureImporterType.Sprite;
        ti.textureShape = TextureImporterShape.Texture2D;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.npotScale = TextureImporterNPOTScale.None;
        bool statusIcon = System.IO.Path.GetFileName(assetPath).StartsWith("ref_icon_", System.StringComparison.Ordinal);
        ti.mipmapEnabled = !statusIcon;
        ti.filterMode = statusIcon ? UnityEngine.FilterMode.Bilinear : UnityEngine.FilterMode.Trilinear;
        ti.wrapMode = UnityEngine.TextureWrapMode.Clamp;
        ti.alphaIsTransparency = true;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
    }
}
