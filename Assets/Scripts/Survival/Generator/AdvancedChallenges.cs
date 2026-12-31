using System;
using UnityEngine;
using UnityEngine.InputSystem;

// Ports are clockwise from north. Only reciprocal connections carry power.
public sealed class CircuitBoard
{
    public const int North = 1, East = 2, South = 4, West = 8;
    private readonly int[] ports, queue;
    private readonly bool[] powered;
    public int Size { get; }
    public int Source { get; }
    public int Output { get; }
    public bool Solved
    {
        get
        {
            if (!powered[Output] || (ports[Output] & East) == 0) return false;
            for (int i = 0; i < ports.Length; i++)
            {
                if (ports[i] == 0) continue;
                if (!powered[i]) return false;
                int column = i % Size;
                if ((ports[i] & North) != 0 && (i < Size || (ports[i - Size] & South) == 0)) return false;
                if ((ports[i] & South) != 0 && (i >= ports.Length - Size || (ports[i + Size] & North) == 0)) return false;
                if ((ports[i] & West) != 0 && i != Source && (column == 0 || (ports[i - 1] & East) == 0)) return false;
                if ((ports[i] & East) != 0 && i != Output && (column == Size - 1 || (ports[i + 1] & West) == 0)) return false;
            }
            return true;
        }
    }
    internal string Solution => $"{Source}:{Output}:{string.Join(",", ports)}";
    public int Ports(int index) => ports[index];
    public bool Powered(int index) => powered[index];

    public CircuitBoard(int size, int sourceRow, int outputRow, int[] tiles)
    {
        Size = size;
        Source = sourceRow * size;
        Output = outputRow * size + size - 1;
        ports = (int[])tiles.Clone();
        queue = new int[ports.Length];
        powered = new bool[ports.Length];
        Propagate();
    }

    public static int Clockwise(int mask) => ((mask << 1) & 15) | (mask >> 3);

    public void Rotate(int index)
    {
        ports[index] = Clockwise(ports[index]);
        Propagate();
    }

    private void Propagate()
    {
        Array.Clear(powered, 0, powered.Length);
        if ((ports[Source] & West) == 0) return;
        powered[Source] = true;
        queue[0] = Source;
        int tail = 1;
        for (int head = 0; head < tail; head++)
        {
            int tile = queue[head];
            for (int direction = 0; direction < 4; direction++)
            {
                if ((ports[tile] & (1 << direction)) == 0) continue;
                int row = tile / Size, column = tile % Size;
                if (direction == 0) row--;
                if (direction == 1) column++;
                if (direction == 2) row++;
                if (direction == 3) column--;
                if (row < 0 || row >= Size || column < 0 || column >= Size) continue;
                int neighbor = row * Size + column;
                if (powered[neighbor] || (ports[neighbor] & (1 << ((direction + 2) % 4))) == 0) continue;
                powered[neighbor] = true;
                queue[tail++] = neighbor;
            }
        }
    }

    public static CircuitBoard GenerateSolved(ElectricalSettings settings, System.Random random)
    {
        int size = settings.routingSize;
        int[] tiles = new int[size * size];
        int source = random.Next(size);
        int row = source;
        // Sweep successive columns in alternating directions. Long sweeps
        // guarantee coverage even when the first and last rows are partial.
        int direction = source < size / 2 ? 1 : -1;
        int minimum = settings.routingComplexity == 1 ? 1 : size - 2;
        for (int column = 0; column < size; column++)
        {
            int index = row * size + column;
            tiles[index] |= West;
            int available = direction > 0 ? size - 1 - row : row;
            int distance = random.Next(Mathf.Min(minimum, available), available + 1);
            for (int step = 0; step < distance; step++)
            {
                tiles[index] |= direction > 0 ? South : North;
                row += direction;
                index = row * size + column;
                tiles[index] |= direction > 0 ? North : South;
            }
            tiles[index] |= East;
            direction = -direction;
        }

        // Add reciprocal links between neighboring runs, never loose branches.
        int junctions = settings.routingComplexity == 3 ? 4 : settings.routingComplexity == 2 ? 2 : 0;
        foreach (int index in ElectricalOrder.Shuffle(tiles.Length, random))
        {
            if (junctions == 0) break;
            if (index % size == size - 1 || tiles[index] == 0 || tiles[index + 1] == 0 ||
                (tiles[index] & East) != 0 || tiles[index] == 15 || tiles[index + 1] == 15) continue;
            tiles[index] |= East;
            tiles[index + 1] |= West;
            junctions--;
        }
        return new CircuitBoard(size, source, row, tiles);
    }

    public void Scramble(int complexity, System.Random random)
    {
        int[] path = new int[ports.Length];
        int count = 0;
        for (int i = 0; i < ports.Length; i++)
            if (powered[i]) path[count++] = i;
        int[] order = ElectricalOrder.Shuffle(count, random);
        int changed = Mathf.Min(count, complexity == 1 ? 6 : complexity == 2 ? 12 : 20);
        for (int i = 0; i < changed; i++)
        {
            int index = path[order[i]];
            int turns = Clockwise(Clockwise(ports[index])) == ports[index] ? 1 : random.Next(1, 4);
            for (int j = 0; j < turns; j++) ports[index] = Clockwise(ports[index]);
        }
        Propagate();
        if (Solved)
        {
            // A corner turned once may still face the supply.
            for (int i = 0; i < 3 && Solved; i++) Rotate(Source);
        }
    }
}

public sealed class RoutingQTE : GeneratorChallenge
{
    public CircuitBoard Board { get; }
    public int Cursor { get; private set; }
    public PointerFrame Pointer { get; private set; }
    private int pressed = -1;

    public RoutingQTE(ElectricalSettings settings, System.Random random)
        : base(Key.None, settings.routingTimeout)
    {
        Board = CircuitBoard.GenerateSolved(settings, random);
        Solution = Board.Solution;
        Board.Scramble(settings.routingComplexity, random);
    }

    protected override ChallengeResult Evaluate(ChallengeInput input, float delta)
    {
        Pointer = input.Pointer;
        if (Pointer.Active)
        {
            int cell = PuzzleLayout.Hit(Pointer.Position, Board.Size, true);
            if (Pointer.Pressed) pressed = cell;
            if (Pointer.Released && !Pointer.Dragging && pressed >= 0 && pressed == cell)
                Board.Rotate(cell);
            if (!Pointer.Held) pressed = -1;
        }
        else
        {
            pressed = -1;
            Cursor = PuzzleLayout.Navigate(Cursor, Board.Size, input.Press);
            if (input.Press == Key.K) Board.Rotate(Cursor);
        }
        return Board.Solved ? ChallengeResult.Success : ChallengeResult.Running;
    }
}

public sealed class FrequencyQTE : GeneratorChallenge
{
    private const int StepsPerHz = 20;
    private readonly int minimum, maximum, target;
    private readonly float stableSeconds;
    private int current;
    private float stable;
    private int dragging;
    private readonly int amplitudeTarget;
    private int amplitude;
    private readonly int amplitudeTolerance;
    public PointerFrame Pointer { get; private set; }
    public float TargetHz => (float)target / StepsPerHz;
    public float CurrentHz => (float)current / StepsPerHz;
    public float Fraction => (float)(current - minimum) / (maximum - minimum);
    public float Tolerance { get; }
    public float TargetAmplitude => amplitudeTarget / 20f;
    public float Amplitude => amplitude / 20f;
    public float AmplitudeFraction => (amplitude - 4) / 16f;
    public float Phase { get; }
    public float Difference => (float)Mathf.Abs(current - target) / StepsPerHz;
    public bool Aligned => Difference <= Tolerance && Mathf.Abs(amplitude - amplitudeTarget) <= amplitudeTolerance;
    public float Charge => Mathf.Clamp01(stable / stableSeconds);

    public FrequencyQTE(ElectricalSettings settings, System.Random random)
        : base(Key.None, settings.frequencyTimeout)
    {
        minimum = settings.minimumHz * StepsPerHz;
        maximum = settings.maximumHz * StepsPerHz;
        Tolerance = settings.frequencyTolerance;
        stableSeconds = settings.frequencyStability;
        amplitudeTolerance = 3 - settings.routingComplexity;
        amplitudeTarget = random.Next(8, 21);
        amplitude = amplitudeTarget > 12 ? 5 : 19;
        Phase = settings.phase * Mathf.Deg2Rad;
        target = random.Next(minimum, maximum + 1);
        current = random.Next(minimum, maximum + 1);
        if (Difference <= Tolerance) current = target - minimum < maximum - target ? maximum : minimum;
        Solution = $"{target}:{amplitudeTarget}";
    }

    public float Signal(float frequency, float phaseTime, bool targetWave) =>
        (targetWave ? TargetAmplitude : Amplitude) * Mathf.Sin(2 * Mathf.PI * frequency * phaseTime + Phase);

    protected override ChallengeResult Evaluate(ChallengeInput input, float delta)
    {
        Pointer = input.Pointer;
        int previous = current;
        int previousAmplitude = amplitude;
        if (Pointer.Active)
        {
            Rect slider = PuzzleLayout.Slider;
            if (Pointer.Pressed)
                dragging = slider.Contains(Pointer.Position) ? 1 :
                    PuzzleLayout.AmplitudeSlider.Contains(Pointer.Position) ? 2 : 0;
            if (dragging != 0 && (Pointer.Held || Pointer.Released))
            {
                float value = Mathf.InverseLerp(slider.xMin, slider.xMax, Pointer.Position.x);
                if (dragging == 1) current = Mathf.RoundToInt(Mathf.Lerp(minimum, maximum, value));
                else amplitude = Mathf.RoundToInt(Mathf.Lerp(4, 20, value));
            }
            if (!Pointer.Held || Pointer.Released) dragging = 0;
        }
        else
        {
            dragging = 0;
            if (input.Press == Key.UpArrow) amplitude = Mathf.Min(20, amplitude + 1);
            if (input.Press == Key.DownArrow) amplitude = Mathf.Max(4, amplitude - 1);
            if (input.Press == Key.LeftArrow) current = Mathf.Max(minimum, current - 1);
            if (input.Press == Key.RightArrow) current = Mathf.Min(maximum, current + 1);
        }

        if (!Aligned || previous != current || previousAmplitude != amplitude) stable = 0;
        else stable += delta;
        return stable >= stableSeconds ? ChallengeResult.Success : ChallengeResult.Running;
    }
}
