using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Survival.Fuses;

namespace Survival
{
    public sealed partial class InventorySession
    {
        private readonly Queue<ItemChange> notifications = new();
        private float notificationStart;
        private float feedbackUntil;
        private GUIStyle label;
        private GUIStyle keycap;
        private readonly GUIContent keyText = new();
        private GUIStyle title;
        private GUIStyle description;
        private static readonly Color Panel = new(.055f, .075f, .09f, .97f);
        private static readonly Color Tile = new(.13f, .16f, .18f);
        private static readonly Color Accent = new(.95f, .7f, .31f);
        private static readonly Color Muted = new(.68f, .75f, .78f);

        private void Notify(ItemChange change)
        {
            if (notifications.Count >= 6)
            {
                notifications.Dequeue();
                notificationStart = Time.unscaledTime;
            }
            if (notifications.Count == 0) notificationStart = Time.unscaledTime;
            notifications.Enqueue(change);
        }

        private const float Width = 800;
        private const float Height = 440;
        internal static float Scale => Mathf.Max(.01f, Mathf.Min(1.5f, Screen.height / 720f, (Screen.width - 20) / Width, (Screen.height - 20) / Height));
        internal static Vector2 Origin => new Vector2(Mathf.Round((Screen.width - Width * Scale) * .5f),
            Mathf.Round((Screen.height - Height * Scale) * .5f));
        internal Vector2 LocalPointer => (pointer - Origin) / Scale;

        private int Columns => InStorage && withdrawing ? 4 : 3;

        private Rect Slot(int index)
        {
            int rows = InStorage && withdrawing ? 3 : 2;
            float height = 302f / rows;
            float width = 416f / Columns;
            return new Rect(22 + index % Columns * width, 66 + index / Columns * height, width - 8, height - 8);
        }

        private static Rect ActionButton(bool use) => new Rect(use ? 506 : 650, 383, 128, 38);

        private void MovePointer()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
            var delta = mouse.delta.ReadValue();
            pointer += new Vector2(delta.x, -delta.y);
            pointer.x = Mathf.Clamp(pointer.x, 0, Screen.width);
            pointer.y = Mathf.Clamp(pointer.y, 0, Screen.height);
        }

        private void ReadPointer()
        {
            MovePointer();
            if (!Clicked) return;
            if (!IsContextual && DocumentTab.Contains(LocalPointer))
            {
                ToggleDocuments();
                return;
            }
            if (showingDocuments)
            {
                if (ActionButton(false).Contains(LocalPointer)) Close();
                else if (reading)
                {
                    if (ActionButton(true).Contains(LocalPointer)) FlipDocument();
                    else if (BackButton.Contains(LocalPointer)) reading = false;
                }
                else
                {
                    for (int i = 0; i < documents.Count; i++)
                        if (DocumentRow(i).Contains(LocalPointer)) { documentIndex = i; ReadDocument(); return; }
                    if (ActionButton(true).Contains(LocalPointer)) ReadDocument();
                }
                return;
            }
            for (int i = 0; i < groups.Count; i++)
            {
                if (!Slot(i).Contains(LocalPointer)) continue;
                Select(i);
                return;
            }
            if (ExamineButton.Contains(LocalPointer)) Examine();
            else if (ActionButton(false).Contains(LocalPointer)) Close();
            else if (Selected != null && ActionButton(true).Contains(LocalPointer))
            {
                if (IsContextual) UseSelected();
                else CombineAction();
            }
            else if (combining != null && BackButton.Contains(LocalPointer))
            {
                combining = null;
                Feedback = null;
            }
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || !inventory.Owner) return;
            label ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, fontSize = 16 };
            title ??= new GUIStyle(label) { fontStyle = FontStyle.Bold, fontSize = 22 };
            description ??= new GUIStyle(label) { wordWrap = true, alignment = TextAnchor.UpperLeft };
            if (puzzle) return;
            var original = GUI.color;
            var matrix = GUI.matrix;
            if (IsOpen)
            {
                Box(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, .52f));
                GUI.matrix = Matrix4x4.TRS(Origin, Quaternion.identity, Vector3.one * Scale);
                DrawInventory();
                GUI.matrix = matrix;
                DrawPointer();
            }
            else DrawNotification();
            GUI.color = original;
        }

        internal void DrawPointer()
        {
            Box(new Rect(pointer.x - 6, pointer.y - 6, 13, 13), Panel);
            Box(new Rect(pointer.x - 4, pointer.y - 4, 9, 9), Color.white);
            Box(new Rect(pointer.x - 2, pointer.y - 2, 5, 5), Panel);
        }

        private void DrawInventory()
        {
            Box(new Rect(0, 0, Width, Height), Panel);
            if (!InStorage) Write(new Rect(20, 9, 260, 40), "Inventory", Color.white, title);
            if (Examining)
            {
                DrawPreview();
                return;
            }
            if (!IsContextual && !InStorage) Button(DocumentTab, "D", showingDocuments ? "Items" : "Documents");
            if (showingDocuments)
            {
                DrawDocuments();
                return;
            }
            if (IsContextual) Write(new Rect(450, 12, 330, 34), "Target   /   " + target.TargetName, Accent, label);
            Box(new Rect(22, 53, 756, 1), Tile);
            for (int i = 0; i < (withdrawing && InStorage ? Fuses.FuseInventory.StorageCapacity : inventory.SlotCapacity); i++)
            {
                var cell = Slot(i);
                bool occupied = i < groups.Count;
                bool chosen = occupied && selected == i;
                bool hover = occupied && cell.Contains(LocalPointer);
                if (chosen || hover)
                {
                    Box(cell, chosen ? Accent : Muted);
                    cell = new Rect(cell.x + 2, cell.y + 2, cell.width - 4, cell.height - 4);
                }
                Box(cell, hover ? new Color(.23f, .28f, .3f) : occupied ? Tile : new Color(.09f, .11f, .12f));
                if (!occupied) continue;
                var item = groups[i];
                DrawIcon(item, cell.center - Vector2.up * 8, Mathf.Min(cell.width * .78f, cell.height * .62f));
                Write(new Rect(cell.x + 6, cell.yMax - 26, cell.width - 8, 23), "×" + (InStorage && withdrawing ? inventory.StoredQuantity(item) : inventory.Quantity(item)), Color.white, label);
            }
            if (Selected != null)
            {
                Write(new Rect(450, 70, 328, 27), Selected.Definition.Category.ToString().ToUpperInvariant(), Accent, label);
                Write(new Rect(450, 104, 328, 42), Selected.Name, Color.white, title);
                Write(new Rect(450, 161, 328, 193), Selected.Description, Muted, description);
            }
            else Write(new Rect(450, 70, 328, 40), InStorage && withdrawing ? "Locker empty" : "No items carried", Muted, title);
            Box(new Rect(22, 372, 756, 1), Tile);
            if (InStorage)
            {
                DrawStorage();
                return;
            }
            if (combining != null)
            {
                Button(BackButton, "Back", "Cancel");
                Write(new Rect(182, 383, 320, 38), "With   /   " + combining.Name, Accent, label);
                Write(new Rect(450, 314, 328, 44), Feedback ?? "Choose a second item", Accent, label);
            }
            else Write(new Rect(22, 383, 310, 38), "Arrow keys or click to select", Muted, label);
            if (!IsContextual && combining == null)
                Button(ExamineButton, "X", "Examine", Selected != null);
            if (!IsContextual)
                Button(ActionButton(true), combining == null ? "C" : "Enter",
                    combining == null ? "Combine" : "Confirm", Selected != null && Selected is not Fuse);
            if (IsContextual) Button(ActionButton(true), "Enter", "Use", Selected != null);
            Button(ActionButton(false), inventoryKey.ToString(), "Close");
        }

        private static Rect DocumentTab => new Rect(230, 9, 164, 38);
        private static Rect BackButton => new Rect(22, 383, 150, 38);
        private static Rect DocumentRow(int index) => new Rect(22, 72 + index * 54, 370, 48);

        private void DrawDocuments()
        {
            Button(ActionButton(false), inventoryKey.ToString(), "Close");
            if (documents.Count == 0)
            {
                Write(new Rect(22, 76, 730, 40), "No documents collected", Muted, label);
                return;
            }
            var note = documents[documentIndex];
            if (!reading)
            {
                for (int i = 0; i < documents.Count; i++)
                {
                    var row = DocumentRow(i);
                    Box(row, i == documentIndex ? new Color(.24f, .3f, .33f) : Tile);
                    Write(new Rect(row.x + 12, row.y, row.width - 24, row.height), documents[i].Title,
                        i == documentIndex ? Accent : Color.white, label);
                }
                Write(new Rect(420, 76, 350, 36), "MAINTENANCE   /   FIELD NOTE", Accent, label);
                Write(new Rect(420, 124, 350, 105), "A shift handover note for the security terminal in the service wing.", Muted, description);
                Button(ActionButton(true), "Enter", "Read");
                return;
            }
            Color ink = new(.15f, .17f, .18f);
            Box(new Rect(86, 62, 628, 304), new Color(.91f, .87f, .76f));
            Write(new Rect(115, 86, 550, 40), note.Title, ink, title);
            Box(new Rect(115, 132, 570, 2), ink);
            Write(new Rect(115, 160, 550, 112), reverse
                ? "Service wing keypad   /   Enter all four digits, including any leading zeroes."
                : "Night shift handover. The security terminal has been reset. I wrote the new access code on the reverse of this sheet.", ink, description);
            if (reverse) Write(new Rect(115, 268, 550, 55), note.Code, ink, title);
            Button(BackButton, "Back", "Archive");
            Button(ActionButton(true), "F", "Flip");
        }

        internal void Button(Rect rect, string key, string action, bool enabled = true)
        {
            label ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, fontSize = 16 };
            bool hover = enabled && rect.Contains(LocalPointer);
            Color ink = enabled ? Color.white : new Color(.42f, .46f, .48f);
            Box(rect, hover && Pressed ? Panel : hover ? new Color(.28f, .33f, .35f) : Tile);
            if (hover) Box(new Rect(rect.x, rect.yMax - 2, rect.width, 2), Accent);
            float x = rect.x + 10;
            if (key != null)
            {
                keycap ??= new GUIStyle(label) { alignment = TextAnchor.MiddleCenter };
                keyText.text = key;
                float width = Mathf.Ceil(keycap.CalcSize(keyText).x) + 12;
                var cap = new Rect(x, rect.center.y - 13, width, 26);
                Box(cap, enabled ? Muted : ink);
                Box(new Rect(x + 1, cap.y + 1, width - 2, 24), Panel);
                Write(cap, key, ink, keycap);
                x += width + 8;
            }
            Write(new Rect(x, rect.y, rect.xMax - x, rect.height), action, ink, label);
        }

        private void DrawNotification()
        {
            float now = Time.unscaledTime;
            if (Feedback != null && now < feedbackUntil)
            {
                var rect = new Rect(Screen.width / 2f - 240, 18, 480, 38);
                Box(rect, Panel);
                Write(new Rect(rect.x + 10, rect.y, rect.width - 18, rect.height), Feedback, Accent, label);
                notificationStart = now;
                return;
            }
            if (notifications.Count == 0) return;
            float elapsed = now - notificationStart;
            if (elapsed >= notificationSeconds)
            {
                notifications.Dequeue();
                notificationStart = now;
                return;
            }
            var change = notifications.Peek();
            float fade = Mathf.Clamp01(Mathf.Min(elapsed, notificationSeconds - elapsed) * 5);
            float scale = Mathf.Min(1, Screen.width / 740f, Screen.height / 330f);
            var matrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(new Vector3(Screen.width - 324 * scale, 10 - 16 * (1 - fade), 0),
                Quaternion.identity, Vector3.one * scale);
            Box(new Rect(0, 0, 312, 100), new Color(Panel.r, Panel.g, Panel.b, fade * .95f));
            DrawIcon(change.Item, new Vector2(42, 50), 60, fade, change.Charged);
            string action = change.Action == ItemAction.Collected ? "ACQUIRED" : change.Action.ToString().ToUpperInvariant();
            Write(new Rect(82, 7, 222, 22), "ITEM " + action, new Color(Accent.r, Accent.g, Accent.b, fade), label);
            Write(new Rect(82, 28, 226, 33), change.Name, new Color(1, 1, 1, fade), title);
            int delta = change.After - change.Before;
            if (delta == 0)
                Write(new Rect(82, 63, 220, 24), change.Status, new Color(1, 1, 1, fade), label);
            else
            {
                float t = Mathf.SmoothStep(0, 1, Mathf.Clamp01((elapsed - .2f) / .3f));
                Write(new Rect(82, 62, 60, 26), $"{change.Before} →", new Color(1, 1, 1, fade), label);
                Write(new Rect(130, 62 + 7 * (1 - t), 30, 26), change.After.ToString(), new Color(1, 1, 1, fade * t), label);
                Write(new Rect(164, 62, 140, 26), $"{delta:+0;-0} carried", new Color(Muted.r, Muted.g, Muted.b, fade), label);
            }
            GUI.matrix = matrix;
        }

        private static void DrawIcon(SurvivalItem item, Vector2 center, float size, float alpha = 1, bool? charged = null)
        {
            if (item.Definition.Icon)
            {
                GUI.color = new Color(1, 1, 1, alpha);
                GUI.DrawTexture(Aligned(new Rect(center.x - size / 2, center.y - size / 2, size, size)), item.Definition.Icon);
                return;
            }
            Color gold = new(Accent.r, Accent.g, Accent.b, alpha);
            Color steel = new(.73f, .8f, .83f, alpha);
            float x = center.x, y = center.y;
            if (item is Fuse fuse)
            {
                Box(new Rect(x - size * .17f, y - size * .5f, size * .34f, size), steel);
                Box(new Rect(x - size * .14f, y - size * .32f, size * .28f, size * .64f),
                    (charged ?? fuse.IsCharged) ? new Color(.25f, .9f, .65f, alpha) : gold);
                for (int i = -1; i <= 1; i += 2)
                {
                    Box(new Rect(x - size * .22f, y + i * size * .39f - size * .06f, size * .44f, size * .12f), steel);
                    Box(new Rect(x - size * .09f, y + i * size * .46f - size * .04f, size * .18f, size * .08f), gold);
                }
                Box(new Rect(x - size * .1f, y - size * .24f, size * .2f, size * .48f), Panel);
                int bars = (charged ?? fuse.IsCharged) ? 3 : 1;
                for (int i = 0; i < bars; i++)
                    Box(new Rect(x - size * .07f, y + size * (.12f - i * .16f), size * .14f, size * .09f), steel);
            }
            else if (item is SecurityCard card)
            {
                Box(new Rect(x - size * .47f, y - size * .3f, size * .94f, size * .6f), steel);
                Box(new Rect(x - size * .47f, y - size * .19f, size * .94f, size * .1f), Panel);
                Box(new Rect(x - size * .36f, y, size * .22f, size * .17f), gold);
                for (int i = 0; i < card.Clearance; i++)
                    Box(new Rect(x + size * (.06f + i * .13f), y, size * .09f, size * .17f), Panel);
            }
            else if (item.Definition.Id == ItemId.JackHandle)
            {
                Box(new Rect(x - size * .05f, y - size * .4f, size * .1f, size * .85f), steel);
                Box(new Rect(x - size * .32f, y - size * .46f, size * .64f, size * .13f), gold);
                Box(new Rect(x - size * .08f, y + size * .31f, size * .16f, size * .15f), gold);
            }
            else if (item.Definition.Id == ItemId.DriveGear || item.Definition.Id == ItemId.DriveAssembly)
            {
                for (int i = 0; i < 4; i++)
                {
                    float angle = i * Mathf.PI / 4;
                    float dx = Mathf.Cos(angle) * size * .34f;
                    float dy = Mathf.Sin(angle) * size * .34f;
                    for (int sign = -1; sign <= 1; sign += 2)
                        Box(new Rect(x + sign * dx - size * .11f, y + sign * dy - size * .11f, size * .22f, size * .22f), steel);
                }
                Box(new Rect(x - size * .27f, y - size * .27f, size * .54f, size * .54f), steel);
                Box(new Rect(x - size * .16f, y - size * .16f, size * .32f, size * .32f), Panel);
                if (item.Definition.Id == ItemId.DriveAssembly)
                    Box(new Rect(x - size * .1f, y - size * .1f, size * .2f, size * .2f), gold);
            }
            else if (item.Definition.Id == ItemId.ControlCoupling)
            {
                Box(new Rect(x - size * .23f, y - size * .36f, size * .46f, size * .72f), steel);
                for (int i = -1; i <= 1; i++)
                    Box(new Rect(x - size * .32f, y + (i * .25f - .05f) * size, size * .64f, size * .1f), gold);
            }
            else if (item.Definition.Id == ItemId.MaintenanceKey)
            {
                Box(new Rect(x - size * .45f, y - size * .23f, size * .4f, size * .46f), gold);
                Box(new Rect(x - size * .32f, y - size * .09f, size * .15f, size * .18f), Tile);
                Box(new Rect(x - size * .05f, y - 2, size * .5f, 4), gold);
                Box(new Rect(x + size * .29f, y, size * .12f, size * .19f), gold);
            }
            else
            {
                Box(new Rect(x - size * .17f, y - size * .29f, size * .34f, size * .15f), steel);
                Box(new Rect(x - size * .14f, y - size * .45f, size * .1f, size * .19f), steel);
                Box(new Rect(x + size * .04f, y - size * .45f, size * .1f, size * .19f), steel);
                Box(new Rect(x - size * .09f, y - size * .19f, size * .18f, size * .18f), steel);
                Box(new Rect(x - size * .035f, y - size * .14f, size * .07f, size * .07f), Panel);
                for (int i = -1; i <= 1; i += 2)
                {
                    for (int section = 0; section < 6; section++)
                    {
                        float offset = size * (.07f + section * .028f);
                        Box(new Rect(x + i * offset - size * .065f, y + size * (section * .095f - .09f),
                            size * .13f, size * .115f), section < 2 ? steel : gold);
                    }
                }
            }
        }

        internal static void Box(Rect rect, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(Aligned(rect), Texture2D.whiteTexture);
        }

        private static Rect Aligned(Rect rect)
        {
            var matrix = GUI.matrix;
            float x = matrix.m03;
            float y = matrix.m13;
            float scale = matrix.m00;
            return Rect.MinMaxRect(
                (Mathf.Round(rect.xMin * scale + x) - x) / scale,
                (Mathf.Round(rect.yMin * scale + y) - y) / scale,
                (Mathf.Round(rect.xMax * scale + x) - x) / scale,
                (Mathf.Round(rect.yMax * scale + y) - y) / scale);
        }

        internal static void Write(Rect rect, string value, Color color, GUIStyle style)
        {
            GUI.color = color;
            GUI.Label(Aligned(rect), value, style);
        }
    }
}
