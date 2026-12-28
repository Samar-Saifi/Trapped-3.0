using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

public sealed partial class GeneratorGraphics
{
    private SurvivalInputHandler controls;
    private string rotateHint;

    private void AdvancedLabels(GeneratorChallenge active)
    {
        if (controls == null)
        {
            controls = GetComponentInParent<SurvivalInputHandler>();
            string rotate = controls != null ? controls.RotateKey.ToString() : "K";
            rotateHint = "ARROWS   " + rotate + " ROTATE";
        }
        if (active is RoutingQTE routing)
        {
            Label(-169, panelY + 117, 23, Green, "INPUT");
            Label(169, panelY + 117, 23, White, "OUTPUT");
            Label(0, panelY + 117, 18, White, "CONNECT ALL PORTS");
            Label(0, panelY - 109, 22, White, routing.Pointer.Active ? "CLICK TILE TO ROTATE" : rotateHint);
        }
        else if (active is FrequencyQTE signal)
        {
            Label(-119, panelY + 117, 20, Green, null).SetText("TARGET {0:2} Hz  {1:0}%", signal.TargetHz, signal.TargetAmplitude * 100);
            Label(119, panelY + 117, 20, Amber, null).SetText("YOU {0:2} Hz  {1:0}%", signal.CurrentHz, signal.Amplitude * 100);
            Label(0, panelY - 10, 20, signal.Aligned ? Green : White, null)
                .SetText("MATCH BOTH   STABLE {0:0}%", signal.Charge * 100);
            Label(-187, panelY - 35, 18, White, "Hz");
            Label(-187, panelY - 65, 18, White, "AMP");
            Label(0, panelY - 111, 21, White, signal.Pointer.Active ? "DRAG BOTH SLIDERS" : "LEFT / RIGHT Hz    UP / DOWN AMP");
        }
    }

    private void AdvancedMesh(VertexHelper mesh)
    {
        if (challenge is RoutingQTE routing)
        {
            var board = routing.Board;
            for (int i = 0; i < board.Size * board.Size; i++)
            {
                Rect cell = PuzzleLayout.Cell(i, board.Size);
                Vector2 center = cell.center + Vector2.up * panelY;
                bool focused = routing.Pointer.Active ? cell.Contains(routing.Pointer.Position) : i == routing.Cursor;
                if (focused) Box(mesh, center.x, center.y, cell.width - 1, cell.height - 1, Amber);
                Box(mesh, center.x, center.y, cell.width - 5, cell.height - 5, Steel);
                Color32 color = board.Powered(i) ? Green : Gray;
                int ports = board.Ports(i);
                if (ports == 0) continue;
                float radius = cell.width / 2;
                if ((ports & CircuitBoard.North) != 0) Stroke(mesh, center, center + Vector2.up * radius, 6, color);
                if ((ports & CircuitBoard.East) != 0) Stroke(mesh, center, center + Vector2.right * radius, 6, color);
                if ((ports & CircuitBoard.South) != 0) Stroke(mesh, center, center + Vector2.down * radius, 6, color);
                if ((ports & CircuitBoard.West) != 0) Stroke(mesh, center, center + Vector2.left * radius, 6, color);
                Box(mesh, center.x, center.y, 9, 9, color);
            }
            float source = panelY + PuzzleLayout.Cell(board.Source, board.Size).center.y;
            float output = panelY + PuzzleLayout.Cell(board.Output, board.Size).center.y;
            float edge = PuzzleLayout.Cell(0, board.Size).xMin;
            Box(mesh, edge - 22, source, 44, 7, Green);
            Box(mesh, edge - 48, source, 16, 26, Green);
            Box(mesh, -edge + 22, output, 44, 7, board.Solved ? Green : Gray);
            Box(mesh, -edge + 48, output, 16, 26, board.Solved ? Green : Gray);
        }
        else if (challenge is FrequencyQTE signal)
        {
            Box(mesh, 0, panelY + 52, 436, 90, Steel);
            Box(mesh, 0, panelY + 52, 420, 2, Gray);
            Wave(mesh, signal, signal.TargetHz, Green, true);
            Wave(mesh, signal, signal.CurrentHz, Amber, false);
            Rect slider = PuzzleLayout.Slider;
            float trackY = panelY + slider.center.y;
            Box(mesh, 0, trackY, slider.width, 8, Steel);
            Box(mesh, slider.xMin + slider.width * signal.Fraction / 2, trackY, slider.width * signal.Fraction, 8, Amber);
            Box(mesh, slider.xMin + slider.width * signal.Fraction, trackY, 12, 22, White);
            float ampY = panelY + PuzzleLayout.AmplitudeSlider.center.y;
            Box(mesh, 0, ampY, slider.width, 8, Steel);
            Box(mesh, slider.xMin + slider.width * signal.AmplitudeFraction / 2, ampY, slider.width * signal.AmplitudeFraction, 8, Amber);
            Box(mesh, slider.xMin + slider.width * signal.AmplitudeFraction, ampY, 12, 22, White);
            Box(mesh, 0, panelY - 88, slider.width, 5, Steel);
            Box(mesh, slider.xMin + slider.width * signal.Charge / 2, panelY - 88, slider.width * signal.Charge, 5, Green);
        }
    }

    private void Wave(VertexHelper mesh, FrequencyQTE signal, float hz, Color32 color, bool dashed)
    {
        Vector2 previous = new(-210, panelY + 52 + 38 * signal.Signal(hz, 0, dashed));
        for (int i = 1; i <= 160; i++)
        {
            float time = i / 160f;
            Vector2 next = new(-210 + 420 * time, panelY + 52 + 38 * signal.Signal(hz, time, dashed));
            if (!dashed || i % 6 < 4) Stroke(mesh, previous, next, dashed ? 5 : 3, color);
            previous = next;
        }
    }
}
