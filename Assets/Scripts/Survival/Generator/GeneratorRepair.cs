using UnityEngine;

// Each generator retains its own assignment order and secured progress across sessions.
public sealed class GeneratorRepair
{
    private readonly ChallengeType[] assignments;
    private readonly float duration, recoveryDelay;
    public int Count => assignments.Length;
    public int Completed { get; private set; }
    public float Progress { get; private set; }
    public float Recovery { get; private set; }
    public bool AwaitingResult { get; private set; }
    public bool IsComplete => Completed == Count && Progress >= 1f;
    public ChallengeType Current => assignments[Completed];
    public string AssignmentSummary => string.Join(", ", assignments);

    public GeneratorRepair(ChallengeType[] assignments, float duration, float recoveryDelay)
    {
        this.assignments = assignments;
        this.duration = duration;
        this.recoveryDelay = recoveryDelay;
    }

    public bool Advance(float delta)
    {
        if (AwaitingResult || IsComplete) return false;
        if (Recovery > 0)
        {
            Recovery = Mathf.Max(0, Recovery - delta);
            return false;
        }

        float threshold = (float)(Completed + 1) / Count;
        Progress = Mathf.Min(threshold, Progress + delta / duration);
        AwaitingResult = Progress >= threshold;
        return AwaitingResult;
    }

    public bool Resolve(ChallengeResult result)
    {
        if (!AwaitingResult || result == ChallengeResult.Running) return false;
        AwaitingResult = false;
        if (result == ChallengeResult.Success) Completed++;
        else Recovery = recoveryDelay;
        Progress = (float)Completed / Count;
        return true;
    }

#if UNITY_EDITOR
    internal void CompleteImmediately()
    {
        Cancel();
        while (!IsComplete)
        {
            Advance(duration);
            Resolve(ChallengeResult.Success);
        }
    }
#endif

    public void Cancel()
    {
        AwaitingResult = false;
        Recovery = 0;
        Progress = (float)Completed / Count;
    }
}
