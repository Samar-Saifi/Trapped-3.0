using UnityEngine;

public class PhotoStudio : MonoBehaviour
{
    public string photoName = "Bridge";
    [Range(20f, 70f)] public float verticalFov = 50f;
    public float aspect = 4f / 3f;
    public float near = 1f;
    public float far = 15f;
    public int imageHeight = 768;

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.yellow;
        Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
        Gizmos.DrawFrustum(Vector3.zero, verticalFov, far, near, aspect);
    }
}