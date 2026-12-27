using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

public sealed partial class GeneratorGraphics
{
    private SurvivalInputHandler controls;
    private string rotateHint, adjustHint;

    private void AdvancedLabels(GeneratorChallenge active)
    {
        if (controls == null)
        {
            controls = GetComponentInParent<SurvivalInputHandler>();
            string rotate = controls != null ? controls.RotateKey.ToString() : "K";
            rotateHint = "ARROWS   " + rotate + " ROTATE";
            adjustHint = controls == null || (controls.DecreaseKey == Key.LeftArrow && controls.IncreaseKey == Key.RightArrow)
                ? "LEFT / RIGHT   ADJUST" : controls.DecreaseKey + " / " + controls.IncreaseKey + "   ADJUST";
        }
        if (active is RoutingQTE routing)
        {
            Label(-169, panelY + 117, 23, Green, "INPUT");
            Label(169, panelY + 117, 23, White, "OUTPUT");
            Label(0, panelY - 109, 22, White, routing.Pointer.Active ? "CLICK TILE TO ROTATE" : rotateHint);
        }
        else if (active is FrequencyQTE signal)
        {
            Label(-125, panelY + 117, 23, Green, null).SetText("TARGET  {0:2} Hz", signal.TargetHz);
            Label(125, panelY + 117, 23, Amber, null).SetText("CURRENT  {0:2} Hz", signal.CurrentHz);
            Label(0, panelY - 15, 22, signal.Aligned ? Green : White, null)
                .SetText("OFFSET  {0:2} Hz     STABLE  {1:0}%", signal.Difference, signal.Charge * 100);
            Label(0, panelY - 109, 22, White, signal.Pointer.Active ? "CLICK OR DRAG TO ADJUST" : adjustHint);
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
            Box(mesh, slider.xMin + slider.width * signal.Fraction, trackY, 15, 31, White);
            Box(mesh, 0, panelY - 82, slider.width, 5, Steel);
            Box(mesh, slider.xMin + slider.width * signal.Charge / 2, panelY - 82, slider.width * signal.Charge, 5, Green);
        }
    }

    private void Wave(VertexHelper mesh, FrequencyQTE signal, float hz, Color32 color, bool dashed)
    {
        Vector2 previous = new(-210, panelY + 52 + 38 * signal.Signal(hz, 0));
        for (int i = 1; i <= 160; i++)
        {
            float time = i / 160f;
            Vector2 next = new(-210 + 420 * time, panelY + 52 + 38 * signal.Signal(hz, time));
            if (!dashed || i % 6 < 4) Stroke(mesh, previous, next, dashed ? 5 : 3, color);
            previous = next;
        }
    }
}
