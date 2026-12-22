using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CCGD.Editor
{
    /// <summary>
    /// Import settings for the studio's models in Assets/Game/Models (GameModels copies them there): no cameras or
    /// lights, tangents for the normal maps, a Generic rig for a rigged model, clips named after their take (idle,
    /// walk ...) that loop unless they are one-off moves, and texture maps sized for the browser build. Only folders
    /// GameModels made are touched. This folder belongs to the studio: it is kept current at the start of every
    /// build, so changes made here are replaced.
    /// </summary>
    public class GameModelImport : AssetPostprocessor
    {
        // a new number reimports the models with these settings
        public override uint GetVersion() => 1;

        // one-off moves; everything else (idle, walk, run, swim ...) loops
        static readonly string[] Once = { "jump", "land", "attack", "hit", "die", "death", "shoot", "throw", "punch", "kick", "cast", "pick", "interact", "emote", "wave" };

        bool Ours => assetPath.StartsWith(GameModels.Root + "/") && File.Exists(Path.Combine(Path.GetDirectoryName(assetPath), GameModels.Stamp));

        void OnPreprocessModel()
        {
            if (!Ours) return;
            var mi = (ModelImporter)assetImporter;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importTangents = ModelImporterTangents.CalculateMikk;
            mi.isReadable = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
            bool animated = Path.GetFileNameWithoutExtension(assetPath).EndsWith("_animated");
            mi.importAnimation = animated;
            // a rigged model keeps its skeleton (Generic, an avatar of its own: imported without one, a skinned mesh
            // loses the armature's scale); the animated FBX also brings its clips
            bool rig = animated || Rigged(assetPath);
            mi.animationType = rig ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
            if (rig) mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        }

        /// <summary>Whether an FBX has bones: every exporter writes them as LimbNode nodes (binary and text FBX alike).</summary>
        public static bool Rigged(string path)
        {
            var bytes = File.ReadAllBytes(path);
            var word = System.Text.Encoding.ASCII.GetBytes("LimbNode");
            for (int i = 0, n = bytes.Length - word.Length; i <= n; i++)
            {
                if (bytes[i] != word[0]) continue;
                int j = 1;
                while (j < word.Length && bytes[i + j] == word[j]) j++;
                if (j == word.Length) return true;
            }
            return false;
        }

        void OnPreprocessAnimation()
        {
            if (!Ours || !Path.GetFileNameWithoutExtension(assetPath).EndsWith("_animated")) return;
            var mi = (ModelImporter)assetImporter;
            var clips = mi.defaultClipAnimations;
            var used = new HashSet<string>();
            foreach (var c in clips)
            {
                // takes come as "Armature|idle" or "Armature|Armature|preset:walk": keep the clip's own name
                string n = c.takeName.Split('|').Last().Split(':').Last().Trim().ToLowerInvariant().Replace(' ', '_');
                if (n.Length == 0) n = "clip";
                string unique = n;
                for (int i = 2; !used.Add(unique); i++) unique = $"{n}_{i}";
                c.name = unique;
                c.loopTime = !Once.Any(n.Contains);
            }
            mi.clipAnimations = clips;
        }

        void OnPreprocessTexture()
        {
            if (!Ours) return;
            var t = (TextureImporter)assetImporter;
            string f = Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
            bool normal = f.EndsWith("_normal"), gloss = f.EndsWith("_metallicgloss"), baseColor = f.EndsWith("_basecolor");
            t.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            t.sRGBTexture = !(normal || gloss);
            t.alphaSource = gloss || baseColor && assetPath.EndsWith(".png") ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            t.alphaIsTransparency = baseColor && assetPath.EndsWith(".png");
            t.mipmapEnabled = true;
            t.anisoLevel = 4;
            t.wrapMode = TextureWrapMode.Repeat;
            // browser builds download every texture: colour and normals at 1024, the rest at 512
            t.maxTextureSize = baseColor || normal ? 1024 : 512;
            t.textureCompression = TextureImporterCompression.Compressed;
        }
    }
}
