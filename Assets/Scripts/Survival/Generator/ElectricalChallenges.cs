using System;
using UnityEngine;
using UnityEngine.InputSystem;

[Serializable]
public sealed class ElectricalSettings
{
    [Range(5, 30)] public float safeHalfWidth;
    [Range(5, 35)] public float drift;
    [Range(0, .25f)] public float variation = .15f;
    [Min(.1f)] public float stabilizationSeconds;
    [Range(0, .4f)] public float graceSeconds;
    [Min(1)] public float voltageTimeout = 12;
    [Range(5, 6)] public int pairs;
    [Range(0, 3)] public int allowedErrors;
    [Min(1)] public float wiringTimeout;
    [Range(3, 5)] public int gridSize = 4;
    [Range(1, 9)] public int nodes;
    [Min(.1f)] public float previewSeconds;
    [Min(1)] public float memoryTimeout = 20;
    [Range(0, 9)] public int secondStageNodes;
    [Range(3, 5)] public int secondStageSize = 5;
    [Range(.1f, 1)] public float stageTransition = .45f;

    [Range(3, 4)] public int routingSize = 3;
    [Range(1, 3)] public int routingComplexity = 1;
    [Min(1)] public float routingTimeout = 25;
    [Min(1)] public float frequencyTimeout = 20;
    [Range(.025f, .5f)] public float frequencyTolerance = .2f;
    [Min(.1f)] public float frequencyStability = 1;
    [Range(1, 4)] public int minimumHz = 1;
    [Range(5, 8)] public int maximumHz = 5;
    [Range(.1f, 1f)] public float amplitude = .85f;
    [Range(0, 360)] public float phase;

    public ElectricalSettings(float width, float drift, float duration, float grace,
        int pairs, int errors, float wiringTime, int nodes, float preview)
    {
        safeHalfWidth = width;
        this.drift = drift;
        stabilizationSeconds = duration;
        graceSeconds = grace;
        this.pairs = pairs;
        allowedErrors = errors;
        wiringTimeout = wiringTime;
        this.nodes = nodes;
        previewSeconds = preview;
    }
}

public sealed class VoltageQTE : GeneratorChallenge
{
    protected override bool StrictKey => false;
    public float Voltage { get; private set; }
    public float Low { get; }
    public float High { get; }
    public float Charge => Mathf.Clamp01(stable / duration);
    public bool InRange => Voltage >= Low && Voltage <= High;
    private readonly float drift, duration, grace;
    private float stable, outside;

    public VoltageQTE(Key key, ElectricalSettings settings, System.Random random)
        : base(key, settings.voltageTimeout)
    {
        Low = 50 - settings.safeHalfWidth;
        High = 50 + settings.safeHalfWidth;
        duration = settings.stabilizationSeconds;
        grace = settings.graceSeconds;
        drift = settings.drift * (1 + settings.variation * ((float)random.NextDouble() * 2 - 1));
        Voltage = random.Next(28, 73);
    }

    protected override ChallengeResult Evaluate(ChallengeInput input, float delta)
    {
        // Small integration steps prevent a slow frame from skipping the safe band.
        while (delta > 0)
        {
            float step = Mathf.Min(delta, .02f);
            delta -= step;
            Voltage = Mathf.Clamp(Voltage + (input.Held ? drift : -drift) * step, 0, 100);
            if (Voltage <= 0 || Voltage >= 100) return ChallengeResult.Failure;
            if (InRange)
            {
                outside = 0;
                stable += step;
                if (stable >= duration) return ChallengeResult.Success;
            }
            else
            {
                outside += step;
                if (outside > grace) stable = 0;
            }
        }
        return ChallengeResult.Running;
    }
}

public sealed class WiringQTE : GeneratorChallenge
{
    private readonly int[] left, right;
    private readonly bool[] connected;
    private readonly int allowedErrors;
    public int Count => left.Length;
    public int Connected { get; private set; }
    public int Cursor { get; private set; }
    public int Selected { get; private set; } = -1;
    public bool ChoosingRight => Selected >= 0;
    public float ErrorFeedback { get; private set; }
    public int Errors { get; private set; }
    public PointerFrame Pointer { get; private set; }
    private int pressedSource = -1, pressedTarget = -1;
    private bool deselect;
    public bool DrawingWire => pressedSource >= 0 && Pointer.Held;

    public WiringQTE(ElectricalSettings settings, System.Random random)
        : base(Key.None, settings.wiringTimeout)
    {
        left = ElectricalOrder.Shuffle(settings.pairs, random);
        right = ElectricalOrder.Shuffle(settings.pairs, random);
        connected = new bool[settings.pairs];
        allowedErrors = settings.allowedErrors;
    }

    public int Terminal(bool rightSide, int row) => (rightSide ? right : left)[row];
    public bool ConnectedPair(int id) => connected[id];

    private void Move(int direction)
    {
        do Cursor = (Cursor + direction + Count) % Count;
        while (connected[Terminal(ChoosingRight, Cursor)]);
    }

    protected override ChallengeResult Evaluate(ChallengeInput input, float delta)
    {
        ErrorFeedback = Mathf.Max(0, ErrorFeedback - delta);
        Pointer = input.Pointer;
        if (Pointer.Active) return HandlePointer();
        if (pressedSource >= 0) Back();
        pressedTarget = -1;
        if (input.Press == Key.UpArrow) Move(-1);
        if (input.Press == Key.DownArrow) Move(1);
        if (input.Press == Key.LeftArrow && ChoosingRight) Back();
        if (input.Press != Key.K) return ChallengeResult.Running;
        if (ChoosingRight) return Connect(Cursor);
        Select(Cursor);
        return ChallengeResult.Running;
    }

    private void Select(int row)
    {
        Selected = row;
        Cursor = Count - 1;
        Move(1);
    }

    private void Back()
    {
        Cursor = Selected;
        Selected = -1;
        pressedSource = -1;
    }

    private ChallengeResult HandlePointer()
    {
        int source = PuzzleLayout.Hit(Pointer.Position, Count, false);
        int target = PuzzleLayout.Hit(Pointer.Position, Count, false, true);
        if (source >= 0 && connected[left[source]]) source = -1;
        if (target >= 0 && connected[right[target]]) target = -1;
        if (Pointer.Pressed)
        {
            pressedSource = source;
            pressedTarget = ChoosingRight ? target : -1;
            deselect = source >= 0 && Selected == source;
            if (source >= 0) Select(source);
        }
        if (!Pointer.Released)
        {
            if (!Pointer.Held && pressedSource >= 0) Back();
            return ChallengeResult.Running;
        }

        bool fromSource = pressedSource >= 0;
        bool clickTarget = target >= 0 && target == pressedTarget && !Pointer.Dragging;
        pressedSource = pressedTarget = -1;
        if (target >= 0 && (fromSource || clickTarget)) return Connect(target);
        if (fromSource && (Pointer.Dragging || source != Selected || deselect)) Back();
        return ChallengeResult.Running;
    }

    private ChallengeResult Connect(int row)
    {
        Cursor = row;
        int id = left[Selected];
        if (id != right[Cursor])
        {
            ErrorFeedback = .75f;
            return ++Errors > allowedErrors ? ChallengeResult.Failure : ChallengeResult.Running;
        }

        connected[id] = true;
        if (++Connected == Count)
        {
            Selected = -1;
            Pointer = default;
            return ChallengeResult.Success;
        }
        Cursor = Selected;
        Selected = -1;
        Move(1);
        return ChallengeResult.Running;
    }
}

public sealed class MemoryQTE : GeneratorChallenge
{
    private readonly ElectricalSettings settings;
    private readonly System.Random random;
    private bool[] targets, selected;
    public int Size { get; private set; }
    public int Required { get; private set; }
    public int Selected { get; private set; }
    public int Cursor { get; private set; }
    public int Stage { get; private set; }
    public int StageCount => settings.secondStageNodes > 0 ? 2 : 1;
    public float PreviewRemaining { get; private set; }
    public float TransitionRemaining { get; private set; }
    public bool Preview => PreviewRemaining > 0;
    public bool InputBlocked => Preview || TransitionRemaining > 0;
    public PointerFrame Pointer { get; private set; }
    private int pressed = -1;
    public bool Lit(int index) => Preview ? targets[index] : selected[index];

    public MemoryQTE(ElectricalSettings settings, System.Random random)
        : base(Key.None, settings.memoryTimeout + settings.previewSeconds)
    {
        this.settings = settings;
        this.random = random;
        StartStage();
    }

    private void StartStage()
    {
        Stage++;
        Size = Stage == 1 ? settings.gridSize : settings.secondStageSize;
        Required = Mathf.Min(Stage == 1 ? settings.nodes : settings.secondStageNodes, Size * Size);
        Selected = Cursor = 0;
        pressed = -1;
        Pointer = default;
        PreviewRemaining = settings.previewSeconds;
        targets = new bool[Size * Size];
        selected = new bool[targets.Length];
        int[] order = ElectricalOrder.Shuffle(targets.Length, random);
        for (int i = 0; i < Required; i++) targets[order[i]] = true;
        ResetClock(settings.previewSeconds + settings.memoryTimeout);
    }

    protected override ChallengeResult Evaluate(ChallengeInput input, float delta)
    {
        if (TransitionRemaining > 0)
        {
            TransitionRemaining = Mathf.Max(0, TransitionRemaining - delta);
            if (TransitionRemaining <= 0) StartStage();
            return ChallengeResult.Running;
        }
        if (Preview)
        {
            PreviewRemaining = Mathf.Max(0, PreviewRemaining - delta);
            if (!Preview) ResetClock(settings.memoryTimeout);
            return ChallengeResult.Running;
        }
        Pointer = input.Pointer;
        if (Pointer.Active)
        {
            int hit = PuzzleLayout.Submit.Contains(Pointer.Position) ? -2 :
                PuzzleLayout.Hit(Pointer.Position, Size, true);
            if (Pointer.Pressed) pressed = hit;
            if (!Pointer.Released)
            {
                if (!Pointer.Held) pressed = -1;
                return ChallengeResult.Running;
            }
            bool click = !Pointer.Dragging && hit == pressed;
            pressed = -1;
            if (!click) return ChallengeResult.Running;
            if (hit == -2) return Submit();
            if (hit >= 0) Toggle(hit);
            return ChallengeResult.Running;
        }
        pressed = -1;
        if (input.Press == Key.K) Toggle(Cursor);
        if (input.Press == Key.L) return Submit();
        Cursor = PuzzleLayout.Navigate(Cursor, Size, input.Press);
        return ChallengeResult.Running;
    }

    private void Toggle(int index)
    {
        selected[index] = !selected[index];
        Selected += selected[index] ? 1 : -1;
    }

    private ChallengeResult Submit()
    {
        for (int i = 0; i < targets.Length; i++)
            if (targets[i] != selected[i]) return ChallengeResult.Failure;
        if (Stage == StageCount) return ChallengeResult.Success;
        TransitionRemaining = settings.stageTransition;
        ResetClock(settings.stageTransition + settings.previewSeconds + settings.memoryTimeout);
        Array.Clear(selected, 0, selected.Length);
        Selected = 0;
        Pointer = default;
        return ChallengeResult.Running;
    }
}

internal static class ElectricalOrder
{
    public static int[] Shuffle(int count, System.Random random)
    {
        int[] order = new int[count];
        for (int i = 0; i < count; i++) order[i] = i;
        for (int i = count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (order[i], order[j]) = (order[j], order[i]);
        }
        return order;
    }
}
