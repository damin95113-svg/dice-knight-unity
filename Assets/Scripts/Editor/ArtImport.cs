using UnityEditor;
// Resources/Art 그림: 부드러운 벡터 래스터 → 빌리니어, 무압축, 밉 없음, 원래 크기. Art/px/ 픽셀 아트는 포인트 필터 (design/pixel-art.md)
public class ArtImport : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!assetPath.Contains("Resources/Art")) return;
        var t = (TextureImporter)assetImporter;
        t.textureType = TextureImporterType.Default; t.npotScale = TextureImporterNPOTScale.None; t.mipmapEnabled = false; t.maxTextureSize = 4096;
        t.filterMode = assetPath.Contains("Resources/Art/px/") || assetPath.Contains("Resources/Art/ui/atlas/") ? UnityEngine.FilterMode.Point : UnityEngine.FilterMode.Bilinear; t.textureCompression = TextureImporterCompression.Uncompressed; t.alphaIsTransparency = true; t.wrapMode = UnityEngine.TextureWrapMode.Clamp;
    }
}
