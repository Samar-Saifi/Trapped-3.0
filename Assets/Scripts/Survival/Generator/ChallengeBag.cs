using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// A batch can span two cycles. Skip conflicting entries in the new cycle,
// leaving them in the bag for the next generator.
public sealed class ChallengeBag<T>
{
    private readonly T[] pool;
    private readonly List<T> remaining = new List<T>();
    private readonly System.Random random;
    private readonly Func<T, int> category;
    private T last;
    private bool hasLast;

    public ChallengeBag(T[] pool, Func<T, int> category = null, int? seed = null)
    {
        if (pool.Length == 0 || new HashSet<T>(pool).Count != pool.Length)
            throw new ArgumentException("Expected distinct challenge identifiers.");
        this.pool = (T[])pool.Clone();
        this.category = category;
        random = seed.HasValue ? new System.Random(seed.Value) : new System.Random();
    }

    public T[] Draw(int count)
    {
        if (count < 1 || count > pool.Length) throw new ArgumentOutOfRangeException(nameof(count));
        var batch = new T[count];
        for (int n = 0; n < count; n++)
        {
            if (remaining.Count == 0)
            {
                remaining.AddRange(pool);
                for (int i = remaining.Count - 1; i > 0; i--)
                {
                    int j = random.Next(i + 1);
                    (remaining[i], remaining[j]) = (remaining[j], remaining[i]);
                }
            }

            int best = -1;
            for (int i = 0; i < remaining.Count; i++)
            {
                T candidate = remaining[i];
                if (Array.IndexOf(batch, candidate, 0, n) >= 0) continue;
                if (hasLast && EqualityComparer<T>.Default.Equals(candidate, last)) continue;
                if (best < 0) best = i;
                if (!hasLast || category == null || category(candidate) != category(last))
                {
                    best = i;
                    break;
                }
            }
            last = batch[n] = remaining[best];
            hasLast = true;
            remaining.RemoveAt(best);
        }
        return batch;
    }
}

internal static class LevelChallenges
{
    private static readonly Dictionary<SceneHandle, ChallengeBag<ChallengeType>> bags = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        bags.Clear();
        SceneManager.sceneUnloaded -= Unload;
        SceneManager.sceneUnloaded += Unload;
    }

    private static void Unload(Scene scene) => bags.Remove(scene.handle);

    public static ChallengeType[] Assign(Scene scene, int count)
    {
        if (!bags.TryGetValue(scene.handle, out var bag))
        {
            bag = GeneratorQTE.CreateBag();
            bags.Add(scene.handle, bag);
        }
        return bag.Draw(count);
    }
}
