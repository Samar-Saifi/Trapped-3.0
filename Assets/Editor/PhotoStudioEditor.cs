using System.IO;
using System.Runtime.InteropServices;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

[CustomEditor(typeof(PhotoStudio))]
public class PhotoStudioEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        if (GUILayout.Button("Bake Photo", GUILayout.Height(30f)))
            Bake((PhotoStudio)target);
    }

    [MenuItem("Tools/Trapped/Make Selected Sliceable")]
    private static void MakeSelectedSliceable()
    {
        foreach (var selected in Selection.gameObjects)
            AddSliceables(selected);
    }

    private static void AddSliceables(GameObject root)
    {
        foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
        {
            string mesh = filter.sharedMesh != null ? filter.sharedMesh.name : "";
            if (mesh == "" || mesh == "Plane" || mesh == "Quad")
            {
                Debug.LogWarning($"Skipped {filter.name}: it is not a solid. Use a thin cube instead.", filter);
                continue;
            }
            if (!filter.TryGetComponent<Sliceable>(out _))
                Undo.AddComponent<Sliceable>(filter.gameObject);
            filter.gameObject.isStatic = false;
        }
    }

    private static void Bake(PhotoStudio studio)
    {
        string folder = $"Assets/Photos/Viewfinder/{studio.photoName}";
        Directory.CreateDirectory(folder);
        AssetDatabase.Refresh();

        string imagePath = $"{folder}/{studio.photoName}.png";
        File.WriteAllBytes(imagePath, Render(studio));
        AssetDatabase.ImportAsset(imagePath);
        var importer = (TextureImporter)AssetImporter.GetAtPath(imagePath);
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.textureType = TextureImporterType.Sprite;
        importer.mipmapEnabled = false;
        importer.SaveAndReimport();

        var root = new GameObject(studio.photoName);
        root.transform.SetPositionAndRotation(studio.transform.position, studio.transform.rotation);
        foreach (Transform child in studio.transform)
            Instantiate(child.gameObject, root.transform, true).name = child.name;
        root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        AddSliceables(root);
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{folder}/{studio.photoName}.prefab");
        DestroyImmediate(root);

        string dataPath = $"{folder}/{studio.photoName}.asset";
        var data = AssetDatabase.LoadAssetAtPath<PhotoData>(dataPath);
        if (data == null)
        {
            data = CreateInstance<PhotoData>();
            AssetDatabase.CreateAsset(data, dataPath);
        }
        data.image = AssetDatabase.LoadAssetAtPath<Sprite>(imagePath);
        data.content = prefab;
        data.verticalFov = studio.verticalFov;
        data.aspect = studio.aspect;
        data.near = studio.near;
        data.far = studio.far;
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();
        EditorGUIUtility.PingObject(data);
    }

    private static byte[] Render(PhotoStudio studio)
{
    int height = studio.imageHeight;
    int width = Mathf.RoundToInt(height * studio.aspect);

    var cameraObject = new GameObject("BakeCamera") { hideFlags = HideFlags.HideAndDontSave };
    var camera = cameraObject.AddComponent<Camera>();
    camera.enabled = false;
    camera.transform.SetPositionAndRotation(studio.transform.position, studio.transform.rotation);
    camera.fieldOfView = studio.verticalFov;
    camera.aspect = studio.aspect;
    camera.nearClipPlane = studio.near;
    camera.farClipPlane = studio.far;
    camera.clearFlags = CameraClearFlags.SolidColor; // replaces the skybox

    var texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
    var image = new Texture2D(width, height, TextureFormat.RGBA32, false);

    Color[] onBlack = Capture(camera, texture, image, Color.black);
    Color[] onWhite = Capture(camera, texture, image, Color.white);

    var pixels = new Color[onBlack.Length];
    for (int i = 0; i < pixels.Length; i++)
    {
        Color black = onBlack[i].linear;
        Color white = onWhite[i].linear;

        // The more the background shows through, the lower the alpha.
        float alpha = Mathf.Clamp01(1f - (white.g - black.g));
        Color color = alpha > 0f ? (black / alpha).gamma : Color.black;
        color.a = alpha;
        pixels[i] = color;
    }

    image.SetPixels(pixels);
    image.Apply();
    byte[] png = image.EncodeToPNG();

    DestroyImmediate(image);
    DestroyImmediate(texture);
    DestroyImmediate(cameraObject);
    return png;
    }

    private static Color[] Capture(Camera camera, RenderTexture texture, Texture2D image, Color background)
    {
        camera.backgroundColor = background;
        var request = new RenderPipeline.StandardRequest { destination = texture };
        RenderPipeline.SubmitRenderRequest(camera, request);

        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = texture;
        image.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
        image.Apply();
        RenderTexture.active = previous;
        return image.GetPixels();
    }
}
