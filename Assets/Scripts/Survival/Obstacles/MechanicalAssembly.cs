using System;
using System.Collections.Generic;
using UnityEngine;
using Survival.Fuses;

namespace Survival
{
    [DisallowMultipleComponent, RequireComponent(typeof(BoxCollider))]
    public sealed class MechanicalAssembly : MonoBehaviour, IItemTarget
    {
        [Serializable]
        private sealed class Socket
        {
            public ItemId required;
            public GameObject installedVisual;
            [NonSerialized] public SurvivalItem installed;
        }

        [SerializeField] private string machineName = "Mechanical jack";
        [SerializeField] private EnvironmentalGate gate;
        [SerializeField] private Socket[] sockets;
        [SerializeField] private Transform actuator;
        [SerializeField] private Vector3 actuatorTravel = Vector3.up;
        [SerializeField, Min(.1f)] private float duration = 2;
        private Vector3 start;
        private bool valid;
        private bool operating;
        public int InstalledCount { get; private set; }
        public int RequiredCount => sockets?.Length ?? 0;
        public bool IsAssembled => valid && InstalledCount == RequiredCount;
        public bool IsComplete => gate && gate.IsUnlocked;
        public float Progress { get; private set; }
        public string TargetName => $"{machineName}  {InstalledCount}/{RequiredCount}";
        public string InteractionPrompt => IsAssembled ? "Operate " + machineName : "Install part  /  " + TargetName;
        public event Action<MechanicalAssembly> Completed;

        private void Awake()
        {
            var ids = new HashSet<ItemId>();
            valid = gate && actuator && RequiredCount > 0 && duration > 0;
            if (sockets != null)
            {
                foreach (var socket in sockets)
                {
                    if (socket == null || !socket.installedVisual || socket.required == ItemId.Fuse ||
                        !ids.Add(socket.required))
                    {
                        valid = false;
                        continue;
                    }
                    socket.installedVisual.SetActive(false);
                }
            }
            if (!valid) Debug.LogWarning("Assembly needs a gate, actuator and distinct part sockets.", this);
            else start = actuator.localPosition;
        }

        private void OnEnable()
        {
            if (gate) gate.Unlocked += OnUnlocked;
        }

        private void OnDisable()
        {
            if (gate) gate.Unlocked -= OnUnlocked;
        }

        public bool CanInteract(Interactor actor) => valid && isActiveAndEnabled && actor && gate &&
            gate.isActiveAndEnabled && !gate.IsOpening && !IsComplete && !operating && !InventorySession.IsOpenFor(actor);

        public bool CanUse(Interactor actor) => CanInteract(actor) && !IsAssembled;

        public void Interact(Interactor actor)
        {
            if (!CanInteract(actor)) return;
            if (IsAssembled) operating = true;
            else FuseInventory.Resolve(actor)?.Session?.Open(actor, this);
        }

        public string Use(FuseInventory inventory, Interactor actor, SurvivalItem item)
        {
            if (!CanUse(actor) || !inventory || inventory.Owner != actor.PlayerController ||
                !inventory.Contains(item)) return "Part unavailable.";
            if (item.Definition.Id == ItemId.DriveAssembly)
            {
                if (RequiredCount != 2 || InstalledCount != 0 ||
                    !Array.Exists(sockets, socket => socket.required == ItemId.DriveGear) ||
                    !Array.Exists(sockets, socket => socket.required == ItemId.ControlCoupling))
                    return "The assembly needs both workshop sockets free.";
                return inventory.UseTool(item, true, () =>
                {
                    foreach (var socket in sockets)
                    {
                        socket.installed = item;
                        socket.installedVisual.SetActive(true);
                    }
                    InstalledCount = RequiredCount;
                }, "Assembly installed") ? null : "Installation failed.";
            }
            foreach (var socket in sockets)
            {
                if (socket.required != item.Definition.Id) continue;
                if (socket.installed != null) return "Part already installed.";
                if (!inventory.UseTool(item, true, () =>
                {
                    socket.installed = item;
                    InstalledCount++;
                    socket.installedVisual.SetActive(true);
                }, "Part installed")) return "Installation failed.";
                return null;
            }
            return "This part does not fit.";
        }

        private void Update() => Advance(Time.deltaTime);

#if UNITY_EDITOR
        internal void FinishMotionForPreset()
        {
            Advance(60f);
            gate.FinishMotionForPreset();
        }
#endif

        private void Advance(float delta)
        {
            if (!operating || !gate || !actuator || IsComplete) return;
            Progress = Mathf.MoveTowards(Progress, 1, delta / duration);
            actuator.localPosition = start + actuatorTravel * Mathf.SmoothStep(0, 1, Progress);
            if (Progress >= 1) gate.Release();
        }

        private void OnUnlocked(EnvironmentalGate source)
        {
            if (!operating) return;
            operating = false;
            GetComponent<BoxCollider>().enabled = false;
            foreach (var visual in GetComponentsInChildren<Renderer>()) visual.enabled = false;
            Completed?.Invoke(this);
        }
    }
}
