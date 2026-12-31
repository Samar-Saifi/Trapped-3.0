using System;
using System.Collections.Generic;
using UnityEngine;

namespace Survival
{
    [DisallowMultipleComponent]
    public sealed class SwitchRequirement : MonoBehaviour
    {
        [SerializeField] private EnvironmentalGate gate;
        [SerializeField] private EnvironmentalSwitch[] switches;
        private readonly HashSet<EnvironmentalSwitch> required = new();
        private bool valid;
        public int RequiredCount => required.Count;
        public int ActivatedCount { get; private set; }
        public bool IsComplete => valid && ActivatedCount == RequiredCount;
        public event Action<SwitchRequirement> ProgressChanged;
        public event Action<SwitchRequirement> Completed;

        private void OnEnable()
        {
            required.Clear();
            valid = gate && switches != null && switches.Length > 0;
            if (switches != null)
            {
                foreach (var item in switches)
                {
                    if (!item || !required.Add(item))
                    {
                        valid = false;
                        continue;
                    }
                    item.Activated += OnActivated;
                }
            }
            if (!valid) Debug.LogWarning("Assign a gate and a nonempty list of distinct switches.", this);
            Evaluate();
        }

        private void OnDisable()
        {
            foreach (var item in required)
                if (item) item.Activated -= OnActivated;
        }

        private void OnActivated(EnvironmentalSwitch item) => Evaluate();

        private void Evaluate()
        {
            int count = 0;
            foreach (var item in required)
                if (item && item.IsActivated) count++;

            if (count == ActivatedCount) return;
            ActivatedCount = count;
            if (IsComplete)
            {
                gate.Release();
                Completed?.Invoke(this);
            }
            ProgressChanged?.Invoke(this);
        }
    }
}
