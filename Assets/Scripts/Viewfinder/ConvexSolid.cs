using System.Collections.Generic;
using UnityEngine;

public struct SolidVertex
{
    public Vector3 position;
    public Vector3 normal;
    public Vector2 uv;

    public static SolidVertex Lerp(SolidVertex a, SolidVertex b, float t) => new SolidVertex
    {
        position = Vector3.Lerp(a.position, b.position, t),
        normal = Vector3.Lerp(a.normal, b.normal, t).normalized,
        uv = Vector2.Lerp(a.uv, b.uv, t)
    };
}

public class ConvexSolid
{
    private const float Epsilon = 0.0001f;

    private readonly List<SolidVertex[]> faces = new List<SolidVertex[]>();

    public static ConvexSolid FromMesh(Mesh mesh, Matrix4x4 localToWorld)
    {
        Vector3[] positions = mesh.vertices;
        Vector3[] normals = mesh.normals;
        Vector2[] uvs = mesh.uv;
        int[] triangles = mesh.triangles;

        Matrix4x4 normalMatrix = localToWorld.inverse.transpose;
        bool mirrored = localToWorld.determinant < 0f;
        var solid = new ConvexSolid();

        for (int i = 0; i < triangles.Length; i += 3)
        {
            var face = new SolidVertex[3];
            for (int k = 0; k < 3; k++)
            {
                int index = triangles[i + (mirrored ? 2 - k : k)];
                face[k] = new SolidVertex
                {
                    position = localToWorld.MultiplyPoint3x4(positions[index]),
                    normal = normals.Length > 0 ? normalMatrix.MultiplyVector(normals[index]).normalized : Vector3.up,
                    uv = uvs.Length > 0 ? uvs[index] : Vector2.zero
                };
            }
            solid.faces.Add(face);
        }
        return solid;
    }

    public void Split(Plane plane, out ConvexSolid front, out ConvexSolid back)
    {
        float min = float.MaxValue, max = float.MinValue;
        foreach (var face in faces)
            foreach (var v in face)
            {
                float d = plane.GetDistanceToPoint(v.position);
                min = Mathf.Min(min, d);
                max = Mathf.Max(max, d);
            }

        if (max <= Epsilon) { front = null; back = this; return; }
        if (min >= -Epsilon) { front = this; back = null; return; }

        front = Clip(plane, 1f);
        back = Clip(plane, -1f);
    }

    private ConvexSolid Clip(Plane plane, float side)
    {
        var result = new ConvexSolid();
        var cut = new List<Vector3>();
        var polygon = new List<SolidVertex>();

        foreach (var face in faces)
        {
            polygon.Clear();
            for (int i = 0; i < face.Length; i++)
            {
                SolidVertex a = face[i];
                SolidVertex b = face[(i + 1) % face.Length];
                float da = Distance(plane, a.position) * side;
                float db = Distance(plane, b.position) * side;

                if (da >= 0f) polygon.Add(a);
                if (da == 0f) AddUnique(cut, a.position);

                if ((da > 0f && db < 0f) || (da < 0f && db > 0f))
                {
                    SolidVertex hit = SolidVertex.Lerp(a, b, da / (da - db));
                    polygon.Add(hit);
                    AddUnique(cut, hit.position);
                }
            }
            if (polygon.Count >= 3) result.faces.Add(polygon.ToArray());
        }

        if (cut.Count >= 3) result.faces.Add(BuildCap(cut, plane.normal * -side));
        return result;
    }

    private static float Distance(Plane plane, Vector3 point)
    {
        float d = plane.GetDistanceToPoint(point);
        return Mathf.Abs(d) < Epsilon ? 0f : d;
    }

    private static void AddUnique(List<Vector3> points, Vector3 point)
    {
        foreach (var p in points)
            if ((p - point).sqrMagnitude < 0.000001f) return;
        points.Add(point);
    }

    private static SolidVertex[] BuildCap(List<Vector3> points, Vector3 normal)
    {
        Vector3 center = Vector3.zero;
        foreach (var p in points) center += p;
        center /= points.Count;

        Vector3 u = Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
        Vector3 v = Vector3.Cross(normal, u);

        points.Sort((a, b) => Angle(a).CompareTo(Angle(b)));
        float Angle(Vector3 p) => Mathf.Atan2(Vector3.Dot(p - center, v), Vector3.Dot(p - center, u));

        var cap = new SolidVertex[points.Count];
        for (int i = 0; i < points.Count; i++)
            cap[i] = new SolidVertex
            {
                position = points[i],
                normal = normal,
                uv = new Vector2(Vector3.Dot(points[i], u), Vector3.Dot(points[i], v))
            };
        return cap;
    }

    public float Volume()
    {
        if (faces.Count == 0) return 0f;
        Vector3 origin = faces[0][0].position;
        float volume = 0f;
        foreach (var face in faces)
            for (int i = 1; i < face.Length - 1; i++)
                volume += Vector3.Dot(face[0].position - origin,
                    Vector3.Cross(face[i].position - origin, face[i + 1].position - origin));
        return Mathf.Abs(volume) / 6f;
    }

    public Vector3 Center()
    {
        var bounds = new Bounds(faces[0][0].position, Vector3.zero);
        foreach (var face in faces)
            foreach (var v in face) bounds.Encapsulate(v.position);
        return bounds.center;
    }

    public Mesh ToMesh(Vector3 origin)
    {
        var positions = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var triangles = new List<int>();

        foreach (var face in faces)
        {
            int start = positions.Count;
            foreach (var v in face)
            {
                positions.Add(v.position - origin);
                normals.Add(v.normal);
                uvs.Add(v.uv);
            }
            for (int i = 1; i < face.Length - 1; i++)
            {
                triangles.Add(start);
                triangles.Add(start + i);
                triangles.Add(start + i + 1);
            }
        }

        var mesh = new Mesh { name = "CutMesh" };
        if (positions.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(positions);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return mesh;
    }
}
