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
    public bool Solved => powered[Output] && (ports[Output] & East) != 0;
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
        int turns = Mathf.Min(settings.routingComplexity, size);
        int[] columns = ElectricalOrder.Shuffle(size, random);
        for (int column = 0; column < size; column++)
        {
            int index = row * size + column;
            tiles[index] |= West;
            if (Array.IndexOf(columns, column, 0, turns) >= 0)
            {
                int destination = (row + random.Next(1, size)) % size;
                int step = destination > row ? 1 : -1;
                while (row != destination)
                {
                    tiles[index] |= step > 0 ? South : North;
                    row += step;
                    index = row * size + column;
                    tiles[index] |= step > 0 ? North : South;
                }
            }
            tiles[index] |= East;
        }
        int[] distractors = { North | South, East | West, North | East, East | South, South | West, West | North };
        for (int i = 0; i < tiles.Length; i++)
        {
            if (tiles[i] != 0) continue;
            tiles[i] = distractors[random.Next(distractors.Length)];
            if (settings.routingComplexity >= 3 && random.Next(3) == 0)
                tiles[i] |= 1 << random.Next(4);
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
        int changed = Mathf.Min(count, complexity * 2 + 1);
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
            while ((ports[Source] & West) != 0) Rotate(Source);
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
    private bool dragging;
    public PointerFrame Pointer { get; private set; }
    public float TargetHz => (float)target / StepsPerHz;
    public float CurrentHz => (float)current / StepsPerHz;
    public float Fraction => (float)(current - minimum) / (maximum - minimum);
    public float Tolerance { get; }
    public float Amplitude { get; }
    public float Phase { get; }
    public float Difference => (float)Mathf.Abs(current - target) / StepsPerHz;
    public bool Aligned => Difference <= Tolerance;
    public float Charge => Mathf.Clamp01(stable / stableSeconds);

    public FrequencyQTE(ElectricalSettings settings, System.Random random)
        : base(Key.None, settings.frequencyTimeout)
    {
        minimum = settings.minimumHz * StepsPerHz;
        maximum = settings.maximumHz * StepsPerHz;
        Tolerance = settings.frequencyTolerance;
        stableSeconds = settings.frequencyStability;
        Amplitude = settings.amplitude;
        Phase = settings.phase * Mathf.Deg2Rad;
        target = random.Next(minimum, maximum + 1);
        current = random.Next(minimum, maximum + 1);
        if (Aligned) current = target - minimum < maximum - target ? maximum : minimum;
    }

    public float Signal(float frequency, float phaseTime) =>
        Amplitude * Mathf.Sin(2 * Mathf.PI * frequency * phaseTime + Phase);

    protected override ChallengeResult Evaluate(ChallengeInput input, float delta)
    {
        Pointer = input.Pointer;
        int previous = current;
        if (Pointer.Active)
        {
            Rect slider = PuzzleLayout.Slider;
            if (Pointer.Pressed)
                dragging = Pointer.Position.x >= slider.xMin && Pointer.Position.x <= slider.xMax &&
                    Pointer.Position.y >= slider.yMin && Pointer.Position.y <= slider.yMax;
            if (dragging && (Pointer.Held || Pointer.Released))
            {
                float value = Mathf.InverseLerp(slider.xMin, slider.xMax, Pointer.Position.x);
                current = Mathf.RoundToInt(Mathf.Lerp(minimum, maximum, value));
            }
            if (!Pointer.Held || Pointer.Released) dragging = false;
        }
        else
        {
            dragging = false;
            if (input.Press == Key.LeftArrow) current = Mathf.Max(minimum, current - 1);
            if (input.Press == Key.RightArrow) current = Mathf.Min(maximum, current + 1);
        }

        if (!Aligned) stable = 0;
        else if (previous == current) stable += delta;
        return stable >= stableSeconds ? ChallengeResult.Success : ChallengeResult.Running;
    }
}
