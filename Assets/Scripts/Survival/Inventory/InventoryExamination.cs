using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Survival.Fuses;

namespace Survival
{
    public sealed partial class InventorySession
    {
        private struct PreviewPart
        {
            public Mesh mesh;
            public Matrix4x4 local;
            public Color tint;
        }

        private readonly List<PreviewPart> previewParts = new();
        private RenderTexture preview;
        private Material previewMaterial;
        private Bounds previewBounds;
        private Vector2 angles;
        private float zoom;
        private bool dragging;
        private bool redraw;
        private static Rect ExamineButton => new Rect(350, 383, 148, 38);
        private static Rect PreviewArea => new Rect(28, 65, 392, 292);
        public bool Examining => preview != null;

        public void Examine()
        {
            if (!IsOpen || IsContextual || showingDocuments || combining != null || Selected == null || Examining) return;
            var id = Selected.Definition.Id;
            if (Selected is Fuse)
            {
                foreach (var pickup in FindObjectsByType<FusePickup>(FindObjectsInactive.Include))
                    if (pickup.Token == Selected) AddParts(pickup.transform, Vector3.zero);
            }
            else
            {
                foreach (var pickup in FindObjectsByType<ItemPickup>(FindObjectsInactive.Include))
                {
                    if (pickup.Token == Selected) AddParts(pickup.transform, Vector3.zero);
                    else if (id == ItemId.DriveAssembly && pickup.Token != null)
                    {
                        if (pickup.Token.Definition.Id == ItemId.DriveGear) AddParts(pickup.transform, Vector3.zero);
                        if (pickup.Token.Definition.Id == ItemId.ControlCoupling) AddParts(pickup.transform, Vector3.up * .2f);
                    }
                }
            }
            var shader = Shader.Find("Hidden/Internal-Colored");
            if (previewParts.Count == 0 || !shader)
            {
                previewParts.Clear();
                Reject("Preview unavailable.");
                return;
            }
            previewMaterial = new Material(shader);
            previewMaterial.SetInt("_ZWrite", 1);
            previewMaterial.SetInt("_Cull", 0);
            preview = new RenderTexture(384, 384, 24, RenderTextureFormat.ARGB32);
            ResetPreview();
        }

        private void AddParts(Transform root, Vector3 offset)
        {
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = filter.sharedMesh;
                var renderer = filter.GetComponent<Renderer>();
                if (!mesh || !renderer || !renderer.sharedMaterial) continue;
                var material = renderer.sharedMaterial;
                var local = Matrix4x4.Translate(offset) * root.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                var tint = material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : Color.white;
                var bounds = mesh.bounds;
                if (previewParts.Count == 0) previewBounds = new Bounds(local.MultiplyPoint3x4(bounds.center), Vector3.zero);
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1);
                    previewBounds.Encapsulate(local.MultiplyPoint3x4(bounds.center + Vector3.Scale(bounds.extents, corner)));
                }
                previewParts.Add(new PreviewPart { mesh = mesh, local = local, tint = tint });
            }
        }

        private void ResetPreview()
        {
            angles = new Vector2(15, -25);
            zoom = 1;
            redraw = true;
        }

        private void EndPreview()
        {
            if (!Examining) return;
            preview.Release();
            Destroy(preview);
            Destroy(previewMaterial);
            preview = null;
            previewMaterial = null;
            previewParts.Clear();
            dragging = false;
        }

        private void UpdatePreview(Keyboard keys)
        {
            MovePointer();
            if (keys?.backspaceKey.wasPressedThisFrame == true || Clicked && ActionButton(false).Contains(LocalPointer))
            {
                EndPreview();
                return;
            }
            if (keys?.rKey.wasPressedThisFrame == true || Clicked && ActionButton(true).Contains(LocalPointer)) ResetPreview();
            if (Clicked) dragging = PreviewArea.Contains(LocalPointer);
            if (!Pressed) dragging = false;
            var mouse = Mouse.current;
            if (mouse == null) return;
            var delta = mouse.delta.ReadValue();
            float scroll = mouse.scroll.ReadValue().y;
            if (dragging && delta != Vector2.zero)
            {
                angles += new Vector2(-delta.y, delta.x) * .6f;
                redraw = true;
            }
            if (scroll != 0)
            {
                zoom = Mathf.Clamp(zoom + Mathf.Sign(scroll) * .12f, .65f, 1.75f);
                redraw = true;
            }
        }

        private void RenderPreview()
        {
            var previous = RenderTexture.active;
            GL.PushMatrix();
            try
            {
                RenderTexture.active = preview;
                GL.Clear(true, true, Tile);
                GL.LoadProjectionMatrix(Matrix4x4.Ortho(-1, 1, -1, 1, .1f, 10f));
                var model = Matrix4x4.TRS(new Vector3(0, 0, -4), Quaternion.Euler(angles.x, angles.y, 0),
                    Vector3.one * (.9f * zoom / Mathf.Max(.01f, previewBounds.extents.magnitude))) *
                    Matrix4x4.Translate(-previewBounds.center);
                foreach (var part in previewParts)
                {
                    previewMaterial.color = part.tint;
                    if (previewMaterial.SetPass(0)) Graphics.DrawMeshNow(part.mesh, model * part.local);
                }
                redraw = false;
            }
            finally
            {
                GL.PopMatrix();
                RenderTexture.active = previous;
            }
        }

        private void DrawPreview()
        {
            if (redraw || !preview.IsCreated()) RenderPreview();
            GUI.color = Color.white;
            GUI.DrawTexture(Aligned(PreviewArea), preview, ScaleMode.ScaleToFit);
            Write(new Rect(450, 75, 328, 40), Selected.Name, Color.white, title);
            Write(new Rect(450, 130, 328, 145), Selected.Description, Muted, description);
            Write(new Rect(450, 290, 328, 50), "Drag to rotate   /   Scroll to zoom", Accent, label);
            Button(ActionButton(true), "R", "Reset");
            Button(ActionButton(false), "Back", "Close");
        }
    }
}
