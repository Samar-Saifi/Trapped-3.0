
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class Sliceable : MonoBehaviour
{
    public static event System.Action<GameObject, List<GameObject>> OnSliced;

    private const float MinVolume = 0.001f;

    private Mesh generatedMesh;

    private void Reset()
    {
        gameObject.isStatic = false;
    }

    public void Carve(Plane[] planes)
    {
        ConvexSolid remaining = ReadSolid();

        if (remaining == null) return;

        var outside = new List<ConvexSolid>();

        foreach (var plane in planes)
        {
            remaining.Split(plane, out var front, out var back);

            if (front != null)
                outside.Add(front);

            remaining = back;

            if (remaining == null) return;
        }

        if (remaining.Volume() < MinVolume) return;

        Replace(outside);
    }

    public void Trim(Plane[] planes)
    {
        ConvexSolid remaining = ReadSolid();

        if (remaining == null) return;

        bool wasCut = false;

        foreach (var plane in planes)
        {
            remaining.Split(plane, out var front, out var back);

            wasCut |= front != null;
            remaining = back;

            if (remaining == null) break;
        }

        if (!wasCut) return;

        var keep = new List<ConvexSolid>();

        if (remaining != null)
            keep.Add(remaining);

        Replace(keep);
    }

    private ConvexSolid ReadSolid()
    {
        MeshFilter meshFilter = GetComponent<MeshFilter>();

        if (meshFilter == null)
        {
            Debug.LogError($"[{name}] Missing MeshFilter.", this);
            return null;
        }

        Mesh mesh = meshFilter.sharedMesh;

        if (mesh == null)
        {
            Debug.LogError($"[{name}] MeshFilter has no assigned mesh.", this);
            return null;
        }

        if (mesh.vertexCount == 0 || mesh.triangles.Length == 0)
        {
            Debug.LogError($"[{name}] Mesh is empty or has no triangles.", this);
            return null;
        }

        return ConvexSolid.FromMesh(
            mesh,
            transform.localToWorldMatrix
        );
    }

    private void Replace(List<ConvexSolid> solids)
    {
        MeshRenderer meshRenderer = GetComponent<MeshRenderer>();
        Material material = meshRenderer.sharedMaterial;

        var createdPieces = new List<GameObject>();

        foreach (var solid in solids)
        {
            if (solid == null || solid.Volume() < MinVolume)
                continue;

            Vector3 center = solid.Center();

            var piece = new GameObject(name)
            {
                layer = gameObject.layer,
                tag = tag
            };

            piece.transform.position = center;
            piece.transform.SetParent(transform.parent, true);

            Mesh mesh = solid.ToMesh(center);

            piece.AddComponent<MeshFilter>().sharedMesh = mesh;
            piece.AddComponent<MeshRenderer>().sharedMaterial = material;

            var meshCollider = piece.AddComponent<MeshCollider>();
            meshCollider.convex = true;
            meshCollider.sharedMesh = mesh;

            piece.AddComponent<Sliceable>().generatedMesh = mesh;
            createdPieces.Add(piece);
        }

        if (OnSliced != null)
        {
            gameObject.SetActive(false);
            OnSliced.Invoke(gameObject, createdPieces);
        }
        else
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
    }

    private void OnDestroy()
    {
        if (generatedMesh != null)
            Destroy(generatedMesh);
    }
}

// using System.Collections.Generic;
// using UnityEngine;
//
// [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
// public class Sliceable : MonoBehaviour
// {
//     public static event System.Action<GameObject, List<GameObject>> OnSliced;

    // private const float MinVolume = 0.001f;
//     private Mesh generatedMesh;
//
//     private void Reset() => gameObject.isStatic = false;
//
//     public void Carve(Plane[] planes)
//     {
//         ConvexSolid remaining = ReadSolid();
//         var outside = new List<ConvexSolid>();
//
//         foreach (var plane in planes)
//         {
//             remaining.Split(plane, out var front, out var back);
//             if (front != null) outside.Add(front);
//             remaining = back;
//             if (remaining == null) return;
//         }
//
//         if (remaining.Volume() < MinVolume) return;
//         Replace(outside);
//     }
//
//     public void Trim(Plane[] planes)
//     {
//         ConvexSolid remaining = ReadSolid();
//         bool wasCut = false;
//
//         foreach (var plane in planes)
//         {
//             remaining.Split(plane, out var front, out var back);
//             wasCut |= front != null;
//             remaining = back;
//             if (remaining == null) break;
//         }
//
//         if (!wasCut) return;
//         var keep = new List<ConvexSolid>();
//         if (remaining != null) keep.Add(remaining);
//         Replace(keep);
//     }
//
//     private ConvexSolid ReadSolid() =>
//         ConvexSolid.FromMesh(GetComponent<MeshFilter>().sharedMesh, transform.localToWorldMatrix);
//
//     private void Replace(List<ConvexSolid> solids)
//     {
//         Material material = GetComponent<MeshRenderer>().sharedMaterial;
//
//         foreach (var solid in solids)
//         {
//             if (solid.Volume() < MinVolume) continue; // drop slivers
//
//             var piece = new GameObject(name) { layer = gameObject.layer, tag = tag };
//             piece.transform.position = solid.Center();
//             piece.transform.SetParent(transform.parent, true);
//
//             Mesh mesh = solid.ToMesh(solid.Center());
//             piece.AddComponent<MeshFilter>().sharedMesh = mesh;
//             piece.AddComponent<MeshRenderer>().sharedMaterial = material;
//
//             var meshCollider = piece.AddComponent<MeshCollider>();
//             meshCollider.convex = true;
//             meshCollider.sharedMesh = mesh;
//
//             piece.AddComponent<Sliceable>().generatedMesh = mesh;
//         }
//
//         gameObject.SetActive(false);
//         Destroy(gameObject);
//     }
//
//     private void OnDestroy()
//     {
//         if (generatedMesh != null) Destroy(generatedMesh);
//     }
// }
