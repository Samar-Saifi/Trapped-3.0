using System;
using UnityEngine;

namespace Survival
{
    // Optional progress is separate from the mandatory basement objective sequence.
    public sealed class EnvironmentalMilestones : MonoBehaviour
    {
        [SerializeField] private EnvironmentalGate[] gates = Array.Empty<EnvironmentalGate>();
        [SerializeField] private ExplorationTrigger[] discoveries = Array.Empty<ExplorationTrigger>();
        [SerializeField] private MovableObstruction[] movements = Array.Empty<MovableObstruction>();
        [SerializeField] private SecurityReader[] upgrades = Array.Empty<SecurityReader>();
        public int RequiredCount => gates.Length + discoveries.Length + movements.Length + upgrades.Length;
        public int CompletedCount { get; private set; }
        public bool IsComplete => RequiredCount > 0 && CompletedCount == RequiredCount;
        public event Action<EnvironmentalMilestones> ProgressChanged;

        private void OnEnable()
        {
            foreach (var gate in gates) if (gate) gate.Unlocked += OnGate;
            foreach (var trigger in discoveries) if (trigger) trigger.Discovered += OnDiscovery;
            foreach (var movement in movements) if (movement) movement.Completed += OnMovement;
            foreach (var terminal in upgrades) if (terminal) terminal.Completed += OnUpgrade;
            Refresh();
        }

        private void OnDisable()
        {
            foreach (var terminal in upgrades) if (terminal) terminal.Completed -= OnUpgrade;
            foreach (var gate in gates) if (gate) gate.Unlocked -= OnGate;
            foreach (var trigger in discoveries) if (trigger) trigger.Discovered -= OnDiscovery;
            foreach (var movement in movements) if (movement) movement.Completed -= OnMovement;
        }

        private void OnUpgrade(SecurityReader reader) => Refresh();
        private void OnGate(EnvironmentalGate gate) => Refresh();
        private void OnDiscovery(ExplorationTrigger trigger, FirstPersonController player) => Refresh();
        private void OnMovement(MovableObstruction movement) => Refresh();

        private void Refresh()
        {
            int count = 0;
            foreach (var terminal in upgrades) if (terminal && terminal.IsComplete) count++;
            foreach (var gate in gates) if (gate && gate.IsUnlocked) count++;
            foreach (var trigger in discoveries) if (trigger && trigger.IsDiscovered) count++;
            foreach (var movement in movements) if (movement && movement.IsComplete) count++;
            if (count == CompletedCount) return;
            CompletedCount = count;
            ProgressChanged?.Invoke(this);
        }
    }
}
