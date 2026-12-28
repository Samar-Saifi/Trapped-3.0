using UnityEngine;
using UnityEngine.InputSystem;

// Panel-local coordinates, with the origin at the center of the challenge panel.
public readonly struct PointerFrame
{
    public readonly Vector2 Position;
    public readonly bool Active, Pressed, Held, Released, Dragging;

    public PointerFrame(Vector2 position, bool pressed, bool held, bool released, bool dragging)
    {
        Position = position;
        Active = true;
        Pressed = pressed;
        Held = held;
        Released = released;
        Dragging = dragging;
    }
}

public sealed class PuzzlePointer
{
    private Vector2 position, origin, lastActivity;
    private bool active, captured, dragging, blocked;
    private Mouse mouse;

    public void Begin()
    {
        mouse = Mouse.current;
        Reset(mouse != null && mouse.leftButton.isPressed);
    }

    public void Reset(bool held)
    {
        active = captured = dragging = false;
        position = lastActivity = Vector2.zero;
        blocked = held;
    }

    public PointerFrame Poll(RectTransform surface, bool keyboardUsed)
    {
        if (mouse != Mouse.current) Begin();
        if (mouse == null || surface == null) return default;
        var button = mouse.leftButton;
        if (keyboardUsed)
        {
            Reset(button.isPressed);
            return default;
        }

        // The player owns the OS cursor. Use relative motion while it is locked.
        float center = PuzzleLayout.PanelY(surface.rect.height);
        Vector2 offset = Vector2.up * center;
        Vector2 screen = Cursor.lockState == CursorLockMode.Locked
            ? RectTransformUtility.WorldToScreenPoint(null, surface.TransformPoint(position + offset))
                + mouse.delta.ReadValue()
            : mouse.position.ReadValue();
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(surface, screen, null, out var local))
            return default;
        return Sample(local - offset, button.wasPressedThisFrame, button.isPressed, button.wasReleasedThisFrame);
    }

    public PointerFrame Sample(Vector2 local, bool pressed, bool held, bool released)
    {
        position = new Vector2(Mathf.Clamp(local.x, -246, 246), Mathf.Clamp(local.y, -191, 191));
        if (blocked)
        {
            if (!held) blocked = false;
            return default;
        }
        if (pressed || (position - lastActivity).sqrMagnitude >= 36)
        {
            active = true;
            lastActivity = position;
        }
        if (!active) return default;

        if (pressed)
        {
            captured = true;
            origin = position;
            dragging = false;
        }
        if (captured && (position - origin).sqrMagnitude >= 64) dragging = true;
        var frame = new PointerFrame(position, pressed, held && captured, released && captured, dragging);
        if (released || !held) captured = dragging = false;
        return frame;
    }
}

public static class PuzzleLayout
{
    public static float PanelY(float height) => height / 2 - 218;
    public static Rect Submit => new(102, -76, 128, 52);
    public static Rect Slider => new(-150, -50, 350, 30);
    public static Rect AmplitudeSlider => new(-150, -80, 350, 30);

    public static int Navigate(int index, int size, Key key)
    {
        int row = index / size, column = index % size;
        switch (key)
        {
            case Key.UpArrow: row = (row + size - 1) % size; break;
            case Key.DownArrow: row = (row + 1) % size; break;
            case Key.LeftArrow: column = (column + size - 1) % size; break;
            case Key.RightArrow: column = (column + 1) % size; break;
        }
        return row * size + column;
    }

    public static Rect Terminal(int row, int count, bool right)
    {
        float pitch = count == 6 ? 34 : 40;
        float y = 10 + ((count - 1) / 2f - row) * pitch;
        return new Rect((right ? 168 : -168) - 30, y - pitch / 2, 60, pitch);
    }

    public static Rect Cell(int index, int size)
    {
        float pitch = size == 6 ? 32 : size == 5 ? 38 : size == 4 ? 46 : 56;
        float half = size * pitch / 2;
        return new Rect(index % size * pitch - half, 12 + half - (index / size + 1) * pitch, pitch, pitch);
    }

    public static int Hit(Vector2 position, int count, bool grid, bool right = false)
    {
        int total = grid ? count * count : count;
        for (int i = 0; i < total; i++)
        {
            Rect region = grid ? Cell(i, count) : Terminal(i, count, right);
            if (region.Contains(position)) return i;
        }
        return -1;
    }
}
