using UnityEngine;

public class PhotoData : ScriptableObject
{
    public Texture2D image;
    public GameObject content;
    public float verticalFov = 50f;
    public float aspect = 4f / 3f;
    public float near = 1f;
    public float far = 15f;

    public Plane[] GetPlanes(Vector3 position, Quaternion rotation)
    {
        float h = Mathf.Tan(verticalFov * 0.5f * Mathf.Deg2Rad);
        float w = h * aspect;

        Plane Make(Vector3 normal, float depth) =>
            new Plane(rotation * normal.normalized, position + rotation * (Vector3.forward * depth));

        return new[]
        {
            Make(new Vector3( 1f, 0f, -w), 0f),
            Make(new Vector3(-1f, 0f, -w), 0f),
            Make(new Vector3(0f,  1f, -h), 0f),
            Make(new Vector3(0f, -1f, -h), 0f),
            Make(Vector3.back, near),
            Make(Vector3.forward, far)
        };
    }
}