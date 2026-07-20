using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Estimation.EditorTools
{
    /// <summary>
    /// Auto-configures every PNG under Assets/Art/Generated as a UI Sprite on
    /// import — no manual "Texture Type: Sprite" clicking needed for the
    /// generated placeholder art (panels, icons, avatar, card faces).
    /// Panel-style sprites get a 9-slice border so they scale cleanly to
    /// different seat/bid-panel/modal sizes without corner distortion.
    /// </summary>
    public sealed class EstimationArtPostprocessor : AssetPostprocessor
    {
        private static readonly Dictionary<string, Vector4> SlicedBorders = new Dictionary<string, Vector4>
        {
            { "panel_navy.png", new Vector4(32, 32, 32, 32) },
            { "button_gold.png", new Vector4(48, 48, 48, 48) },
            { "dropdown_bg.png", new Vector4(32, 32, 32, 32) },
            { "modal_box.png", new Vector4(40, 40, 40, 40) },
        };

        private void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').Contains("Assets/Art/Generated/")) return;

            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;

            var fileName = Path.GetFileName(assetPath);
            if (SlicedBorders.TryGetValue(fileName, out var border))
                importer.spriteBorder = border;
        }
    }
}
