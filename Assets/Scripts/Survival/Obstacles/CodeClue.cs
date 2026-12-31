using System;
using UnityEngine;

namespace Survival
{
    [DisallowMultipleComponent, RequireComponent(typeof(BoxCollider))]
    public sealed class CodeClue : MonoBehaviour, IInteractable
    {
        [SerializeField] private string puzzleId = "b1.maintenance.pin";
        [SerializeField] private string label = "Maintenance access";
        public string Code { get; private set; }
        public string Title => label;
        public string PuzzleId => puzzleId;
        public bool Examined { get; internal set; }
        public bool Discovered { get; internal set; }
        public bool IsValid
        {
            get
            {
                if (Code == null || Code.Length != 4) return false;
                foreach (char digit in Code)
                    if (digit < '0' || digit > '9') return false;
                return true;
            }
        }
        public bool IsInspected { get; private set; }
        public event Action<CodeClue> Inspected;
        public string InteractionPrompt => "Collect access note";

        private void Awake()
        {
            var inventory = FindAnyObjectByType<Fuses.FuseInventory>();
            if (inventory && !string.IsNullOrWhiteSpace(puzzleId))
                Code = inventory.PuzzleRandom(puzzleId).Next(10000).ToString("D4");
        }

        public bool CanInteract(Interactor interactor) => isActiveAndEnabled && !IsInspected && IsValid && !InventorySession.IsOpenFor(interactor);

        public void Interact(Interactor interactor)
        {
            if (IsInspected || !CanInteract(interactor)) return;
            var archive = Fuses.FuseInventory.Resolve(interactor)?.Session;
            if (!archive || !archive.CollectDocument(this)) return;
            IsInspected = true;
            gameObject.SetActive(false);
            Inspected?.Invoke(this);
        }
    }
}
