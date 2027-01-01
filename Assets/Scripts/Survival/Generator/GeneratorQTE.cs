using System;
using UnityEngine;
using UnityEngine.InputSystem;

public enum ChallengeType { Reaction, Timing, Sequence, Hold, Voltage, Wiring, Memory, Routing, Frequency }
public enum ChallengeResult { Running, Success, Failure }
public enum GeneratorDifficulty { Easy, Medium, Hard }

[Serializable]
public sealed class ChallengeSettings
{
    [Min(0.1f)] public float reactionSeconds;
    [Min(1f)] public float degreesPerSecond;
    [Range(5, 180)] public float arcDegrees;
    [Min(1f)] public float timingSeconds;
    [Range(3, 5)] public int sequenceLength;
    [Min(1f)] public float sequenceSeconds;
    [Min(0.1f)] public float holdSeconds;
    [Min(1f)] public float holdTimeout;

    public ChallengeSettings(float reaction, float speed, float arc, int length, float hold)
    {
        reactionSeconds = reaction;
        degreesPerSecond = speed;
        arcDegrees = arc;
        timingSeconds = 6;
        sequenceLength = length;
        sequenceSeconds = 6;
        holdSeconds = hold;
        holdTimeout = hold + 3;
    }
}

public abstract class GeneratorChallenge
{
    public Key Target { get; protected set; }
    public float Remaining { get; private set; }
    public float TimeFraction => Remaining / duration;
    private float duration;
    private ChallengeResult result;
    internal string Solution { get; set; }

    protected GeneratorChallenge(Key target, float duration)
    {
        Target = target;
        ResetClock(duration);
    }

    protected void ResetClock(float seconds) => Remaining = duration = seconds;

    public ChallengeResult Tick(ChallengeInput input, float delta)
    {
        if (result != ChallengeResult.Running) return result;
        if (PrepareFrame(delta)) return ChallengeResult.Running;
        Remaining = Mathf.Max(0, Remaining - delta);
        result = Remaining <= 0 || (StrictKey && (input.Multiple ||
            (input.Press != Key.None && input.Press != Target)))
            ? ChallengeResult.Failure : Evaluate(input, delta);
        return result;
    }

    protected virtual bool StrictKey => Target != Key.None;
    protected virtual bool PrepareFrame(float delta) => false;
    protected abstract ChallengeResult Evaluate(ChallengeInput input, float delta);
}

[DisallowMultipleComponent]
[RequireComponent(typeof(SurvivalInputHandler))]
public sealed class GeneratorQTE : MonoBehaviour
{
    [SerializeField] private GeneratorDifficulty difficulty;
    [SerializeField] private ChallengeSettings easy = new(3, 120, 80, 3, 1.5f);
    [SerializeField] private ChallengeSettings medium = new(2, 155, 60, 4, 2);
    [SerializeField] private ChallengeSettings hard = new(1, 190, 40, 5, 3);
    [SerializeField] private ElectricalSettings easyElectrical = new(15, 19, 2, .2f, 5, 1, 35, 3, 3.5f)
    {
        frequencyTimeout = 24, frequencyTolerance = .15f
    };
    [SerializeField] private ElectricalSettings mediumElectrical = new(11, 21, 2.5f, .14f, 6, 0, 35, 4, 3)
    {
        secondStageNodes = 4, routingSize = 5, routingComplexity = 2, routingTimeout = 55,
        frequencyTimeout = 28, frequencyTolerance = .1f, frequencyStability = 1.5f
    };
    [SerializeField] private ElectricalSettings hardElectrical = new(8, 25, 3, .1f, 6, 0, 28, 4, 2.5f)
    {
        secondStageNodes = 5, memoryTimeout = 18, routingSize = 6, routingComplexity = 3,
        routingTimeout = 75, frequencyTimeout = 32, frequencyTolerance = .05f, frequencyStability = 2
    };

    private delegate GeneratorChallenge Factory(SurvivalInputHandler input, ChallengeSettings settings,
        ElectricalSettings electrical);

    private static System.Random AttemptRandom() => new(UnityEngine.Random.Range(0, int.MaxValue));
    private static readonly System.Collections.Generic.Dictionary<ChallengeType, Factory> factories = new()
    {
        [ChallengeType.Reaction] = (input, settings, electrical) => new ReactionQTE(input.RandomKey(), settings.reactionSeconds),
        [ChallengeType.Timing] = (input, settings, electrical) => new TimingQTE(input.RandomKey(), settings, UnityEngine.Random.Range(0f, 360f)),
        [ChallengeType.Sequence] = (input, settings, electrical) => new SequenceQTE(input.RandomKey, settings),
        [ChallengeType.Hold] = (input, settings, electrical) => new HoldQTE(input.RandomKey(), settings),
        [ChallengeType.Voltage] = (input, settings, electrical) => new VoltageQTE(Key.J, electrical, AttemptRandom()),
        [ChallengeType.Wiring] = (input, settings, electrical) => new WiringQTE(electrical, AttemptRandom()),
        [ChallengeType.Memory] = (input, settings, electrical) => new MemoryQTE(electrical, AttemptRandom()),
        [ChallengeType.Routing] = (input, settings, electrical) => new RoutingQTE(electrical, AttemptRandom()),
        [ChallengeType.Frequency] = (input, settings, electrical) => new FrequencyQTE(electrical, AttemptRandom())
    };

    internal static readonly ChallengeType[] Registered = new System.Collections.Generic.List<ChallengeType>(factories.Keys).ToArray();
    public GeneratorDifficulty Difficulty => difficulty;
    public static ChallengeBag<ChallengeType> CreateBag(int? seed = null) => new(Registered, seed: seed);
    private SurvivalInputHandler input;
    private ChallengeType failedType;
    private string failedSolution;
    public bool InputAvailable => input != null && input.isActiveAndEnabled;
    public GeneratorChallenge Active { get; private set; }
    public event Action<ChallengeResult> OnCompleted;

    private void Awake() => input = GetComponent<SurvivalInputHandler>();

    public void Begin(ChallengeType type)
    {
        Cancel();
        var settings = difficulty == GeneratorDifficulty.Easy ? easy :
            difficulty == GeneratorDifficulty.Medium ? medium : hard;
        var electrical = difficulty == GeneratorDifficulty.Easy ? easyElectrical :
            difficulty == GeneratorDifficulty.Medium ? mediumElectrical : hardElectrical;
        Active = factories[type](input, settings, electrical);
        if (failedSolution != null && failedType == type)
        {
            for (int i = 0; i < 24 && Active.Solution == failedSolution; i++)
                Active = factories[type](input, settings, electrical);
        }
        failedType = type;
        failedSolution = null;
        input.Begin(Active.Target);
    }

    public void Tick(float delta, RectTransform surface = null)
    {
        if (Active == null) return;
        bool preview = Active is MemoryQTE memory && memory.InputBlocked;
        var result = Active.Tick(preview ? default : input.Poll(Active.Target, surface, Active), delta);
        if (preview && Active is MemoryQTE ended && !ended.InputBlocked)
            input.Begin(Key.None);
        if (result == ChallengeResult.Running) return;
        failedSolution = result == ChallengeResult.Failure ? Active.Solution : null;
        Cancel();
        OnCompleted?.Invoke(result);
    }

    public void Cancel()
    {
        Active = null;
        if (input != null) input.End();
    }

    private void OnDisable() => Cancel();
}
