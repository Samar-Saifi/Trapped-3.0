using UnityEngine;
using UnityEngine.UI;

public sealed partial class GeneratorGraphics
{
    private static readonly string[] terminalNames = { "A", "B", "C", "D", "E", "F" };
    private static readonly Color32[] terminalColors =
    {
        new(232, 91, 90, 255), new(91, 154, 245, 255), new(246, 216, 77, 255),
        new(94, 199, 121, 255), new(190, 136, 238, 255), new(244, 147, 62, 255)
    };

    private void ElectricalLabels(GeneratorChallenge active)
    {
        string title = active is VoltageQTE ? "VOLTAGE REGULATION" :
            active is WiringQTE ? "CIRCUIT WIRING" : active is RoutingQTE ? "POWER ROUTING" :
            active is FrequencyQTE ? "FREQUENCY CALIBRATION" : "CIRCUIT MEMORY";
        Label(0, panelY + 158, 26, White, title);
        Label(0, panelY - 152, 27, Amber, null).SetText("{0:1} s", active.Remaining);
        if (active is RoutingQTE or FrequencyQTE) AdvancedLabels(active);
        else if (active is VoltageQTE voltage)
        {
            Label(0, panelY + 99, 38, voltage.InRange ? Green : Amber, null)
                .SetText("{0:0} V", voltage.Voltage);
            Label(0, panelY + 49, 23, Green, null).SetText("SAFE  {0:0} - {1:0} V", voltage.Low, voltage.High);
            Label(-188, panelY - 7, 22, Red, "0 V");
            Label(188, panelY - 7, 22, Red, "100 V");
            if (voltage.Preparation > 0)
                Label(0, panelY - 43, 23, Amber, null).SetText("GET READY  {0:1} s", voltage.Preparation);
            else
                Label(0, panelY - 43, 23, White, null).SetText("STABLE  {0:0}%", voltage.Charge * 100);
            Label(0, panelY - 96, 25, White, "HOLD J TO INCREASE VOLTAGE");
            Label(0, panelY - 121, 20, White, "RELEASE J TO LOWER VOLTAGE");
        }
        else if (active is WiringQTE wires)
        {
            for (int i = 0; i < wires.Count; i++)
            {
                for (int side = 0; side < 2; side++)
                {
                    int id = wires.Terminal(side == 1, i);
                    Label(side == 0 ? -168 : 168, WireY(i, wires.Count), 27,
                        terminalColors[id], terminalNames[id]);
                }
            }
            Label(0, panelY + 116, 22, Green, null).SetText("{0:0} / {1:0} CONNECTED", (float)wires.Connected, wires.Count);
            string hint = wires.Connected == wires.Count ? "CIRCUIT CONNECTED" :
                wires.ErrorFeedback > 0 ? "MISMATCH - TRY AGAIN" :
                wires.DrawingWire ? "RELEASE ON A TARGET TO CONNECT" :
                wires.Pointer.Active ? (wires.ChoosingRight ? "CLICK TARGET / SOURCE TO DESELECT" : "DRAG OR CLICK TO CONNECT") :
                wires.ChoosingRight ? "UP / DOWN   K CONNECT   LEFT BACK" : "UP / DOWN   K SELECT";
            Label(0, panelY - 109, 22, wires.Connected == wires.Count ? Green : wires.ErrorFeedback > 0 ? Red : White, hint);
        }
        else if (active is MemoryQTE memory)
        {
            if (memory.TransitionRemaining > 0)
            {
                Label(0, panelY + 10, 26, Green, "STAGE SECURED");
                return;
            }
            Label(-155, panelY + 116, 22, Gray, null).SetText("STAGE {0:0}/{1:0}", (float)memory.Stage, memory.StageCount);
            if (memory.Preview)
                Label(65, panelY + 116, 22, Green, null).SetText("MEMORIZE {0:0}   {1:1} s", memory.Required, memory.PreviewRemaining);
            else
                Label(65, panelY + 116, 22, Amber, null).SetText("REPRODUCE   {0:0} / {1:0}", (float)memory.Selected, memory.Required);
            Label(0, panelY - 109, 22, White, memory.Preview ? "REMEMBER THE LIT NODES" :
                memory.Pointer.Active ? "CLICK NODES, THEN SUBMIT" : "ARROWS   K TOGGLE   L SUBMIT");
            if (memory.Pointer.Active && !memory.Preview)
                Label(PuzzleLayout.Submit.center.x, panelY + PuzzleLayout.Submit.center.y, 23, White, "SUBMIT");
        }
    }

    private float WireY(int row, int count) => panelY + PuzzleLayout.Terminal(row, count, false).center.y;

    private void ElectricalMesh(VertexHelper mesh)
    {
        if (challenge is RoutingQTE or FrequencyQTE) AdvancedMesh(mesh);
        else if (challenge is VoltageQTE voltage)
        {
            float y = panelY + 20;
            Box(mesh, 0, y, 400, 16, Steel);
            Box(mesh, 0, y, (voltage.High - voltage.Low) * 4, 16, Green);
            for (int side = -1; side <= 1; side += 2)
            {
                Box(mesh, side * 200, y, 6, 27, Red);
                Box(mesh, side * (voltage.High - 50) * 4, y, 3, 28, White);
            }
            Box(mesh, (voltage.Voltage - 50) * 4, y, 6, 36, Amber);
            Box(mesh, 0, panelY - 70, 320, 9, Steel);
            Box(mesh, -160 + voltage.Charge * 160, panelY - 70, voltage.Charge * 320, 9, Green);
        }
        else if (challenge is WiringQTE wires)
        {
            for (int row = 0; row < wires.Count; row++)
            {
                int id = wires.Terminal(false, row);
                if (!wires.ConnectedPair(id)) continue;
                int match = 0;
                while (wires.Terminal(true, match) != id) match++;
                Vector2 start = new(-144, WireY(row, wires.Count));
                Vector2 end = new(144, WireY(match, wires.Count));
                Wire(mesh, start, end, terminalColors[id], id);
            }
            if (wires.DrawingWire)
            {
                Vector2 start = new(-144, WireY(wires.Selected, wires.Count));
                int id = wires.Terminal(false, wires.Selected);
                Wire(mesh, start, wires.Pointer.Position + Vector2.up * panelY, terminalColors[id], id);
            }
            for (int row = 0; row < wires.Count; row++)
            {
                for (int side = 0; side < 2; side++)
                {
                    int id = wires.Terminal(side == 1, row);
                    float x = side == 0 ? -168 : 168, y = WireY(row, wires.Count);
                    float height = PuzzleLayout.Terminal(row, wires.Count, side == 1).height;
                    bool focus = !wires.ConnectedPair(id) && !wires.Pointer.Active &&
                        row == wires.Cursor && (side == 1) == wires.ChoosingRight;
                    bool chosen = side == 0 && row == wires.Selected;
                    bool connected = wires.ConnectedPair(id);
                    bool hover = wires.Pointer.Active && !connected &&
                        PuzzleLayout.Terminal(row, wires.Count, side == 1).Contains(wires.Pointer.Position);
                    if (wires.DrawingWire && side == 1 && !connected)
                        Box(mesh, x, y, 54, height - 2, Gray);
                    if (hover) Box(mesh, x, y, 56, height - 1, Amber);
                    if (focus || chosen || connected)
                        Box(mesh, x, y, 48, height - 2, focus ? Amber : chosen ? White : Green);
                    Box(mesh, x, y, 42, height - 8, Steel);
                    if (chosen) Box(mesh, x - 29, y, 5, 20, White);
                    if (hover) Box(mesh, x, y - height / 2 + 3, 26, 3, Amber);
                }
            }
        }
        else if (challenge is MemoryQTE memory)
        {
            if (memory.TransitionRemaining > 0) return;
            float pitch = PuzzleLayout.Cell(0, memory.Size).width;
            for (int i = 0; i < memory.Size * memory.Size; i++)
            {
                Rect cell = PuzzleLayout.Cell(i, memory.Size);
                float x = cell.center.x, y = panelY + cell.center.y;
                bool hover = memory.Pointer.Active && cell.Contains(memory.Pointer.Position);
                if (hover) Box(mesh, x, y, pitch - 2, pitch - 2, White);
                if (!memory.Preview && !memory.Pointer.Active && memory.Cursor == i)
                    Box(mesh, x, y, pitch - 3, pitch - 3, Amber);
                Box(mesh, x, y, pitch - 8, pitch - 8, Steel);
                if (memory.Lit(i)) Box(mesh, x, y, pitch - 15, pitch - 15, Green);
                if (hover) Box(mesh, x, y - pitch / 2 + 4, pitch - 12, 4, Amber);
            }
            if (memory.Pointer.Active && !memory.Preview)
            {
                Rect submit = PuzzleLayout.Submit;
                bool hover = submit.Contains(memory.Pointer.Position);
                Box(mesh, submit.center.x, panelY + submit.center.y, submit.width, submit.height, hover ? Amber : Gray);
                Box(mesh, submit.center.x, panelY + submit.center.y, submit.width - 6, submit.height - 6, Steel);
            }
        }
        PointerFrame pointer = challenge is WiringQTE w ? w.Pointer :
            challenge is MemoryQTE m ? m.Pointer : challenge is RoutingQTE r ? r.Pointer :
            challenge is FrequencyQTE f ? f.Pointer : default;
        if (pointer.Active)
        {
            float x = pointer.Position.x, y = panelY + pointer.Position.y;
            Box(mesh, x, y, 20, 6, Dark);
            Box(mesh, x, y, 6, 20, Dark);
            Box(mesh, x, y, 16, 3, White);
            Box(mesh, x, y, 3, 16, White);
        }
    }

    public static Vector2 CablePoint(Vector2 start, Vector2 end, int id, float t)
    {
        float reach = Mathf.Min(96, Mathf.Abs(end.x - start.x) * .36f);
        float slack = Mathf.Min(18 + id * 3, Vector2.Distance(start, end) * .2f);
        Vector2 a = start + new Vector2(reach, -slack);
        Vector2 b = end + new Vector2(-reach, -slack * .65f);
        float u = 1 - t;
        return u * u * u * start + 3 * u * u * t * a + 3 * u * t * t * b + t * t * t * end;
    }

    private static void Wire(VertexHelper mesh, Vector2 start, Vector2 end, Color32 color, int id)
    {
        Vector2 previous = start;
        for (int i = 1; i <= 24; i++)
        {
            Vector2 next = CablePoint(start, end, id, i / 24f);
            Stroke(mesh, previous, next, 12, Dark);
            Stroke(mesh, previous, next, 8, color);
            Stroke(mesh, previous + Vector2.up * 2, next + Vector2.up * 2, 1.6f, new Color32(255, 255, 255, 115));
            previous = next;
        }
    }

    private static void Stroke(VertexHelper mesh, Vector2 start, Vector2 end, float width, Color32 color)
    {
        Vector2 normal = Vector2.Perpendicular((end - start).normalized) * (width / 2);
        Quad(mesh, start - normal, start + normal, end + normal, end - normal, color);
    }
}
