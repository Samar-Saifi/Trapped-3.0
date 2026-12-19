using System.IO;
using UnityEditor;
using UnityEngine;

namespace Trapped.Gameplay.Editor
{
    public static class Maze15PrintBaker
    {
        public const int PrintWidth = 640;
        public const int PrintHeight = 480;

        public static float ComputePrintFov(float liveCamFovDeg, float uiHeightFraction)
        {
            float halfRad = 0.5f * liveCamFovDeg * Mathf.Deg2Rad;
            float printHalf = Mathf.Atan(uiHeightFraction * Mathf.Tan(halfRad));
            return 2f * printHalf * Mathf.Rad2Deg;
        }

        public static void BakeStationPrint(
            PhotoAnchorStation station,
            PhotoPrintData printAsset,
            float liveCamFovDeg,
            float uiHeightFraction,
            string texturesDir,
            bool isDecoyVariant)
        {
            if (station == null || printAsset == null || station.authoredReferencePose == null)
                return;

            Directory.CreateDirectory(texturesDir);
            string texPath = $"{texturesDir}/Print_{printAsset.printId}.png";

            var camGo = new GameObject("TempPrintCaptureCam");
            var cam = camGo.AddComponent<Camera>();
            cam.enabled = false;
            cam.transform.position = station.authoredReferencePose.position;
            cam.transform.rotation = station.authoredReferencePose.rotation;
            cam.fieldOfView = ComputePrintFov(liveCamFovDeg, uiHeightFraction);
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 120f;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.aspect = (float)PrintWidth / PrintHeight;

            var rt = new RenderTexture(PrintWidth, PrintHeight, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(PrintWidth, PrintHeight, TextureFormat.RGB24, false);

            RenderTexture prevActive = RenderTexture.active;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, PrintWidth, PrintHeight), 0, 0);
            tex.Apply();

            if (station.landmarkTransforms != null && station.landmarkTransforms.Length > 0)
            {
                var uvs = new Vector2[station.landmarkTransforms.Length];
                for (int i = 0; i < station.landmarkTransforms.Length; i++)
                {
                    Transform lm = station.landmarkTransforms[i];
                    if (lm == null) continue;
                    Vector3 vp = cam.WorldToViewportPoint(lm.position);
                    uvs[i] = new Vector2(vp.x, vp.y);
                }
                printAsset.landmarkUVs = uvs;
            }

            RenderTexture.active = prevActive;
            cam.targetTexture = null;

            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(camGo);

            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(texPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }

            printAsset.printTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            printAsset.aspectRatio = (float)PrintWidth / PrintHeight;
            printAsset.isDecoy = isDecoyVariant;
            EditorUtility.SetDirty(printAsset);
        }
    }
}
