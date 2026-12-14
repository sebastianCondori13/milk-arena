using UnityEditor;
using UnityEngine;

namespace MilkArena.EditorTools
{
    /// <summary>
    /// Importa el kit de interfaz v2 (Resources/UI/v2, hecho con Tools/ui/build_ui_kit.py) como sprites,
    /// con los bordes 9-slice de cada panel y botón para que se estiren sin deformar las esquinas.
    /// </summary>
    public class MilkUiImport : AssetPostprocessor
    {
        static Vector4 Border(string name)
        {
            // izquierda, abajo, derecha, arriba (en píxeles del png)
            if (name.StartsWith("btn_")) return new Vector4(42, 44, 42, 38);
            switch (name)
            {
                case "panel":
                case "panel_glass":
                case "panel_dark": return new Vector4(44, 44, 44, 44);
                case "slot":
                case "slot_locked":
                case "ring_teal":
                case "ring_white": return new Vector4(36, 36, 36, 36);
                case "field": return new Vector4(36, 34, 36, 34);
                case "pill_dark":
                case "pill_teal":
                case "pill_cream":
                case "pill_coral": return new Vector4(30, 30, 30, 30);
                case "bar_bg":
                case "bar_fill": return new Vector4(19, 19, 19, 19);
                case "topbar": return new Vector4(46, 46, 46, 46);
            }
            return Vector4.zero;
        }

        void OnPreprocessTexture()
        {
            string path = assetPath.Replace('\\', '/');
            if (!path.Contains("/Resources/UI/v2/") && !path.Contains("/Art/Icons/wear/")) return;
            var ti = (TextureImporter)assetImporter;
            string name = System.IO.Path.GetFileNameWithoutExtension(path);
            bool background = name.StartsWith("bg_");
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = !background;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            ti.maxTextureSize = background ? 2048 : 512;
            ti.textureCompression = background ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Uncompressed;
            var settings = new TextureImporterSettings();
            ti.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteBorder = Border(name);
            settings.spritePixelsPerUnit = 100f;
            ti.SetTextureSettings(settings);
        }
    }
}
