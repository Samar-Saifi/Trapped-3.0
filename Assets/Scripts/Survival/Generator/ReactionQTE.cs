using System;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class ReactionQTE : GeneratorChallenge
{
    public ReactionQTE(Key key, float seconds) : base(key, seconds) => Solution = key.ToString();

    protected override ChallengeResult Evaluate(ChallengeInput input, float delta) =>
        input.Press == Target ? ChallengeResult.Success : ChallengeResult.Running;
}

public sealed class TimingQTE : GeneratorChallenge
{
    public float Angle { get; private set; }
    public float Center { get; }
    public float Width { get; }
    private readonly float speed;

    public TimingQTE(Key key, ChallengeSettings settings, float center) : base(key, settings.timingSeconds)
    {
        Center = center;
        Solution = $"{key}:{Mathf.RoundToInt(center)}";
        Width = settings.arcDegrees;
        speed = settings.degreesPerSecond;
    }

    protected override ChallengeResult Evaluate(ChallengeInput input, float delta)
    {
        // Evaluate the needle position the player actually saw before this frame.
        if (input.Press == Target)
            return Mathf.Abs(Mathf.DeltaAngle(Angle, Center)) <= Width / 2
                ? ChallengeResult.Success : ChallengeResult.Failure;
        Angle = Mathf.Repeat(Angle + speed * delta, 360);
        return ChallengeResult.Running;
    }
}

public sealed class SequenceQTE : GeneratorChallenge
{
    public Key[] Keys { get; }
    public int Index { get; private set; }

    public SequenceQTE(Func<Key> draw, ChallengeSettings settings) : base(Key.None, settings.sequenceSeconds)
    {
        Keys = new Key[settings.sequenceLength];
        for (int i = 0; i < Keys.Length; i++) Keys[i] = draw();
        Target = Keys[0];
        Solution = string.Join(",", Keys);
    }

    protected override ChallengeResult Evaluate(ChallengeInput input, float delta)
    {
        if (input.Press != Target) return ChallengeResult.Running;
        if (++Index == Keys.Length) return ChallengeResult.Success;
        Target = Keys[Index];
        return ChallengeResult.Running;
    }
}

public sealed class HoldQTE : GeneratorChallenge
{
    public float Charge { get; private set; }
    private readonly float duration;
    private bool holding;

    public HoldQTE(Key key, ChallengeSettings settings) : base(key, settings.holdTimeout)
    {
        duration = settings.holdSeconds;
        Solution = key.ToString();
    }

    protected override ChallengeResult Evaluate(ChallengeInput input, float delta)
    {
        if (!holding && input.Press != Target) return ChallengeResult.Running;
        if (!input.Held || input.Released) return ChallengeResult.Failure;
        if (holding) Charge = Mathf.Clamp01(Charge + delta / duration);
        holding = true;
        return Charge >= 1 ? ChallengeResult.Success : ChallengeResult.Running;
    }
}
