using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum NoiseCategory { ElectricalFailure, GeneratorActivation }

public readonly struct NoiseEvent
{
    public readonly GameObject Source;
    public readonly Vector3 Position;
    public readonly NoiseCategory Category;
    public readonly float Radius;

    public NoiseEvent(GameObject source, NoiseCategory category, float radius)
    {
        Source = source;
        Position = source.transform.position;
        Category = category;
        Radius = radius;
    }
}

// Subscribe to the channel for the listener's own scene. Audio playback is independent.
public sealed class SurvivalNoise
{
    private static readonly Dictionary<SceneHandle, SurvivalNoise> channels = new();
    public event Action<NoiseEvent> Emitted;

    private SurvivalNoise() { }

    public static SurvivalNoise ForScene(Scene scene)
    {
        if (!channels.TryGetValue(scene.handle, out var channel))
        {
            channel = new SurvivalNoise();
            channels.Add(scene.handle, channel);
        }
        return channel;
    }

    public static void Emit(GameObject source, NoiseCategory category, float radius)
    {
        if (source == null || radius <= 0) return;
        if (channels.TryGetValue(source.scene.handle, out var channel))
            channel.Emitted?.Invoke(new NoiseEvent(source, category, radius));
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        foreach (var channel in channels.Values) channel.Emitted = null;
        channels.Clear();
        SceneManager.sceneUnloaded -= Unload;
        SceneManager.sceneUnloaded += Unload;
    }

    private static void Unload(Scene scene)
    {
        if (!channels.TryGetValue(scene.handle, out var channel)) return;
        channel.Emitted = null;
        channels.Remove(scene.handle);
    }
}
