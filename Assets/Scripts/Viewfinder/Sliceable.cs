using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class Sliceable : MonoBehaviour
{
    private const float MinVolume = 0.001f;
    private Mesh generatedMesh;

    private void Reset() => gameObject.isStatic = false;

    public void Carve(Plane[] planes)
    {
        ConvexSolid remaining = ReadSolid();
        var outside = new List<ConvexSolid>();

        foreach (var plane in planes)
        {
            remaining.Split(plane, out var front, out var back);
            if (front != null) outside.Add(front);
            remaining = back;
            if (remaining == null) return;
        }

        if (remaining.Volume() < MinVolume) return;
        Replace(outside);
    }

    public void Trim(Plane[] planes)
    {
        ConvexSolid remaining = ReadSolid();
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
        if (remaining != null) keep.Add(remaining);
        Replace(keep);
    }

    private ConvexSolid ReadSolid() =>
        ConvexSolid.FromMesh(GetComponent<MeshFilter>().sharedMesh, transform.localToWorldMatrix);

    private void Replace(List<ConvexSolid> solids)
    {
        Material material = GetComponent<MeshRenderer>().sharedMaterial;

        foreach (var solid in solids)
        {
            if (solid.Volume() < MinVolume) continue; // drop slivers

            var piece = new GameObject(name) { layer = gameObject.layer, tag = tag };
            piece.transform.position = solid.Center();
            piece.transform.SetParent(transform.parent, true);

            Mesh mesh = solid.ToMesh(solid.Center());
            piece.AddComponent<MeshFilter>().sharedMesh = mesh;
            piece.AddComponent<MeshRenderer>().sharedMaterial = material;

            var meshCollider = piece.AddComponent<MeshCollider>();
            meshCollider.convex = true;
            meshCollider.sharedMesh = mesh;

            piece.AddComponent<Sliceable>().generatedMesh = mesh;
        }

        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (generatedMesh != null) Destroy(generatedMesh);
    }
}
