using System.IO;
using UnityEditor;
using UnityEngine;

namespace CCGD.Editor
{
    /// <summary>
    /// Imports the studio's generated and PBR library textures (Assets/Game/Textures) the way tiled surfaces need:
    /// Repeat wrap, mipmaps with trilinear and 8x anisotropic filtering, tangent-space NormalMap for *_normal maps,
    /// linear (sRGB off) for *_roughness / *_metallic / *_ao / *_orm maps, and 1024 px max size for WebGL VRAM.
    /// This folder belongs to the studio: it is kept current at the start of every build, so changes made here are replaced.
    /// </summary>
    public class GameTextureImport : AssetPostprocessor
    {
        public const string Folder = "Assets/Game/Textures/";

        // a new number reimports the textures with these settings
        public override uint GetVersion() => 2;

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var t = (TextureImporter)assetImporter;
            string f = Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
            bool normal = f.EndsWith("_normal") || f.EndsWith("_nor") || f.EndsWith("_n");
            bool linear = f.EndsWith("_roughness") || f.EndsWith("_rough") || f.EndsWith("_metallic") || f.EndsWith("_ao") || f.EndsWith("_orm") || f.EndsWith("_arm") || f.EndsWith("_mask");
            t.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (!normal) t.sRGBTexture = !linear;
            t.wrapMode = TextureWrapMode.Repeat;
            t.mipmapEnabled = true;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 8;
            t.maxTextureSize = 1024;
            t.textureCompression = TextureImporterCompression.Compressed;
        }
    }
}
