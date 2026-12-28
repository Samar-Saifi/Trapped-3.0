using System;
using UnityEngine;

namespace Survival
{
    [DisallowMultipleComponent, RequireComponent(typeof(BoxCollider))]
    public sealed class EnvironmentalSwitch : MonoBehaviour, IInteractable
    {
        [SerializeField] private Renderer indicator;
        [SerializeField] private Material activatedMaterial;
        [SerializeField] private Transform lever;
        public bool IsActivated { get; private set; }
        public event Action<EnvironmentalSwitch> Activated;
        [SerializeField] private SwitchRequirement circuit;
        public string InteractionPrompt => circuit ? $"Set release switch ({circuit.ActivatedCount}/{circuit.RequiredCount})" : "Set release switch";
        public bool CanInteract(Interactor interactor) => isActiveAndEnabled && !IsActivated && !InventorySession.IsOpenFor(interactor);

        public void Interact(Interactor interactor)
        {
            if (!CanInteract(interactor)) return;
            IsActivated = true;
            if (indicator && activatedMaterial) indicator.sharedMaterial = activatedMaterial;
            if (lever) lever.localRotation *= Quaternion.Euler(0, 0, 90);
            Activated?.Invoke(this);
        }
    }
}
