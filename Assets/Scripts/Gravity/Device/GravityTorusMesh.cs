
using UnityEngine;

[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class GravityTorusMesh : MonoBehaviour
{
    [Header("Torus Dimensions")]
    [SerializeField, Min(0.01f)]
    private float majorRadius = 0.52f;

    [SerializeField, Min(0.005f)]
    private float tubeRadius = 0.025f;

    [Header("Mesh Quality")]
    [SerializeField, Range(12, 128)]
    private int segments = 64;

    [SerializeField, Range(6, 32)]
    private int tubeSegments = 12;

    private Mesh generatedMesh;

    private void Awake()
    {
        GenerateTorus();
    }

    private void GenerateTorus()
    {
        MeshFilter meshFilter = GetComponent<MeshFilter>();

        if (meshFilter == null)
        {
            Debug.LogError("MeshFilter is missing!", this);
            return;
        }

        Mesh mesh = new Mesh();
        mesh.name = "Gravity Energy Torus";

        int vertexCount = (segments + 1) * (tubeSegments + 1);

        Vector3[] vertices = new Vector3[vertexCount];
        Vector2[] uv = new Vector2[vertexCount];

        int[] triangles = new int[segments * tubeSegments * 6];

        for (int i = 0; i <= segments; i++)
        {
            float theta = i * Mathf.PI * 2f / segments;

            for (int j = 0; j <= tubeSegments; j++)
            {
                float phi = j * Mathf.PI * 2f / tubeSegments;

                float ringRadius =
                    majorRadius + tubeRadius * Mathf.Cos(phi);

                float x = ringRadius * Mathf.Cos(theta);
                float y = tubeRadius * Mathf.Sin(phi);
                float z = ringRadius * Mathf.Sin(theta);

                int index = i * (tubeSegments + 1) + j;

                vertices[index] = new Vector3(x, y, z);

                uv[index] = new Vector2(
                    (float)i / segments,
                    (float)j / tubeSegments
                );
            }
        }

        int triangleIndex = 0;

        for (int i = 0; i < segments; i++)
        {
            for (int j = 0; j < tubeSegments; j++)
            {
                int a = i * (tubeSegments + 1) + j;
                int b = (i + 1) * (tubeSegments + 1) + j;
                int c = a + 1;
                int d = b + 1;

                triangles[triangleIndex++] = a;
                triangles[triangleIndex++] = c;
                triangles[triangleIndex++] = b;

                triangles[triangleIndex++] = c;
                triangles[triangleIndex++] = d;
                triangles[triangleIndex++] = b;
            }
        }

        mesh.vertices = vertices;
        mesh.uv = uv;
        mesh.triangles = triangles;

        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        generatedMesh = mesh;
        meshFilter.sharedMesh = generatedMesh;
    }

    private void OnDestroy()
    {
        if (generatedMesh != null && Application.isPlaying)
        {
            Destroy(generatedMesh);
            generatedMesh = null;
        }
    }
}
