using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public sealed class SurvivalInputHandler : MonoBehaviour
{
    [SerializeField] private Key[] keys = { Key.J, Key.K, Key.L, Key.U };
    [SerializeField] private Key rotate = Key.K;
    [SerializeField] private Key decrease = Key.LeftArrow;
    [SerializeField] private Key increase = Key.RightArrow;
    public Key RotateKey => rotate;
    public Key DecreaseKey => decrease;
    public Key IncreaseKey => increase;
    private bool active;
    private bool suspended, rearm;
    private int activationFrame;
    private int polledFrame;
    private Key heldAtStart;
    private static readonly Key[] navigation =
        { Key.UpArrow, Key.DownArrow, Key.LeftArrow, Key.RightArrow, Key.K, Key.L };
    private Key repeat;
    private float nextRepeat;
    private readonly PuzzlePointer pointer = new();

    public Key RandomKey() => keys[Random.Range(0, keys.Length)];

    public void Begin(Key target)
    {
        active = true;
        activationFrame = Time.frameCount;
        var keyboard = Keyboard.current;
        repeat = Key.None;
        if (target == Key.None) pointer.Begin();
        heldAtStart = target != Key.None && keyboard != null && keyboard[target].isPressed ? target : Key.None;
    }

    public void End()
    {
        active = false;
        pointer.Reset(false);
        heldAtStart = Key.None;
    }

    public bool Pressed(Key key) => Ready && key != heldAtStart && Keyboard.current[key].wasPressedThisFrame;
    public bool Held(Key key) => Ready && Keyboard.current[key].isPressed;
    public bool Released(Key key) => Ready && Keyboard.current[key].wasReleasedThisFrame;
    private bool Ready => active && Time.frameCount != activationFrame && Keyboard.current != null;

    public ChallengeInput Poll(Key target, RectTransform surface = null, GeneratorChallenge challenge = null)
    {
        if (!active || suspended || Time.frameCount == activationFrame || Time.frameCount == polledFrame) return default;
        if (rearm)
        {
            rearm = false;
            Begin(target);
            return default;
        }
        polledFrame = Time.frameCount;
        if (target == Key.None)
        {
            var command = Ready ? PollNavigation(challenge) : default;
            var frame = pointer.Poll(surface, command.Press != Key.None);
            return frame.Active ? new ChallengeInput(frame) : command;
        }
        if (!Ready) return default;
        if (heldAtStart != Key.None && !Held(heldAtStart)) heldAtStart = Key.None;

        Key press = Key.None;
        bool multiple = false;
        var keyboard = Keyboard.current;
        bool shortcut = keyboard.ctrlKey.isPressed || keyboard.altKey.isPressed ||
            keyboard.leftMetaKey.isPressed || keyboard.rightMetaKey.isPressed;
        if (shortcut) return new ChallengeInput(Key.None, target != heldAtStart && Held(target), Released(target));
        foreach (var control in keyboard.allKeys)
        {
            Key key = control.keyCode;
            if (!IsGameplayKey(key) || !Pressed(key)) continue;
            multiple |= press != Key.None;
            press = key;
        }
        return new ChallengeInput(press, target != heldAtStart && Held(target), Released(target), multiple);
    }

    public static bool IsGameplayKey(Key key)
    {
        if (key == Key.W || key == Key.A || key == Key.S || key == Key.D || key == Key.E)
            return false;
        return (key >= Key.A && key <= Key.Z) || (key >= Key.Digit1 && key <= Key.Digit0) ||
            (key >= Key.Numpad0 && key <= Key.Numpad9) ||
            key == Key.UpArrow || key == Key.DownArrow || key == Key.LeftArrow || key == Key.RightArrow;
    }

    private ChallengeInput PollNavigation(GeneratorChallenge challenge)
    {
        Key press = Key.None;
        if (challenge is FrequencyQTE)
        {
            bool lower = Pressed(decrease), raise = Pressed(increase);
            if (lower != raise) press = lower ? decrease : increase;
            if (Pressed(Key.UpArrow)) press = Key.UpArrow;
            if (Pressed(Key.DownArrow)) press = Key.DownArrow;
            if (lower && raise) repeat = Key.None;
        }
        else foreach (Key binding in navigation)
        {
            Key key = challenge is RoutingQTE && binding == Key.K ? rotate : binding;
            if (!Pressed(key)) continue;
            if (press != Key.None)
            {
                repeat = Key.None;
                return default;
            }
            press = key;
        }
        if (press != Key.None)
        {
            repeat = challenge is FrequencyQTE || (press != Key.K && press != Key.L &&
                !(challenge is RoutingQTE && press == rotate)) ? press : Key.None;
            nextRepeat = Time.unscaledTime + .32f;
        }
        else if (repeat != Key.None && Held(repeat) && Time.unscaledTime >= nextRepeat)
        {
            press = repeat;
            nextRepeat = Time.unscaledTime + (challenge is FrequencyQTE ? .06f : .14f);
        }
        else if (repeat != Key.None && !Held(repeat)) repeat = Key.None;
        if (challenge is FrequencyQTE && (press == decrease || press == increase))
            press = press == decrease ? Key.LeftArrow : Key.RightArrow;
        if (challenge is RoutingQTE && press == rotate) press = Key.K;
        return new ChallengeInput(press);
    }

    private void OnDisable() => End();

    private void OnApplicationFocus(bool focused)
    {
        suspended = !focused;
        rearm = focused && active;
    }
}

public readonly struct ChallengeInput
{
    public readonly PointerFrame Pointer;
    public readonly Key Press;
    public readonly bool Held, Released, Multiple;

    public ChallengeInput(Key press, bool held = false, bool released = false, bool multiple = false)
    {
        Pointer = default;
        Press = press;
        Held = held;
        Released = released;
        Multiple = multiple;
    }

    public ChallengeInput(PointerFrame pointer) : this(Key.None) => Pointer = pointer;
}
