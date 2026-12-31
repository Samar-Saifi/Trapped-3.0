using System;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class GeneratorObjectiveTracker : MonoBehaviour
{
    [SerializeField] private GeneratorInteractable[] generators = Array.Empty<GeneratorInteractable>();
    private readonly HashSet<GeneratorInteractable> required = new();
    private readonly HashSet<GeneratorInteractable> completed = new();
    private bool announced;

    public int RequiredCount => required.Count;
    public int CompletedCount => completed.Count;
    public bool IsComplete => RequiredCount > 0 && CompletedCount == RequiredCount;
    public event Action<GeneratorObjectiveTracker> AllGeneratorsCompleted;

    private void OnEnable()
    {
        required.Clear();
        completed.Clear();
        foreach (var generator in generators)
        {
            if (generator == null || generator.gameObject.scene != gameObject.scene || !required.Add(generator)) continue;
            generator.RepairCompleted += OnCompleted;
            if (generator.IsOperational) completed.Add(generator);
        }
        CheckCompletion();
    }

    private void Start()
    {
        // Reserve slots in Inspector order, independently of the player's route.
        foreach (var generator in generators)
            if (generator != null && required.Contains(generator)) generator.Prepare();
    }

    private void OnCompleted(GeneratorInteractable generator)
    {
        if (!required.Contains(generator) || !generator.IsOperational || !completed.Add(generator)) return;
        Debug.Log($"Generators operational: {CompletedCount}/{RequiredCount}", this);
        CheckCompletion();
    }

    private void CheckCompletion()
    {
        if (!IsComplete || announced) return;
        announced = true;
        AllGeneratorsCompleted?.Invoke(this);
    }

    private void OnDisable()
    {
        foreach (var generator in required)
            if (generator != null) generator.RepairCompleted -= OnCompleted;
    }

#if UNITY_EDITOR
    [ContextMenu("Log generator assignments and objective progress")]
    private void LogDiagnostics()
    {
        Debug.Log($"Generators operational: {CompletedCount}/{RequiredCount}", this);
        foreach (var generator in generators)
            if (generator != null && required.Contains(generator)) generator.LogDiagnostics();
    }
#endif
}
