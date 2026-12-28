using UnityEngine;
#if UNITY_EDITOR
using System;
using System.Collections;
using Survival.Fuses;
#endif

namespace Survival
{
    [DisallowMultipleComponent]
    public sealed class SurvivalDebugController : MonoBehaviour
    {
#if UNITY_EDITOR
        public enum Preset { Normal, AllGeneratorsRepaired, SectorAComplete, LiftAuthorized, ReadyForB2, ReadyForDistribution }

        [SerializeField] private Preset startingPreset;
        [SerializeField] private GeneratorInteractable[] generators;
        [SerializeField] private LabObjectives objectives;
        [SerializeField] private FuseInventory inventory;
        [SerializeField] private Interactor actor;
        [SerializeField] private FuseChargingStation station;
        [SerializeField] private FusePickup[] pickups;
        [SerializeField] private FuseSocket[] sockets;
        [SerializeField] private FusePoweredDoor[] doors;
        [SerializeField] private LabReturnRelease[] returns;
        [SerializeField] private MovableObstruction trolley;
        [SerializeField] private ItemPickup handle, gear, coupling, card;
        [SerializeField] private MechanicalAssembly jack, drive;
        [SerializeField] private CodeClue note;
        [SerializeField] private CodeKeypad keypad;
        [SerializeField] private SecurityReader[] readers;
        [SerializeField] private ServiceLift lift;
        [SerializeField] private SteamValve steam;
        [SerializeField] private DialConsole pressure;
        [SerializeField] private DrainagePump pump;

        public Preset CompletedPreset { get; private set; }
        public bool Running { get; private set; }

        private void Start()
        {
            if (startingPreset != Preset.Normal) StartPreset(startingPreset);
        }

        [ContextMenu("Complete generator 1")]
        public void CompleteOne() => Complete(0);
        [ContextMenu("Complete generator 2")]
        public void CompleteTwo() => Complete(1);
        [ContextMenu("Complete generator 3")]
        public void CompleteThree() => Complete(2);

        private void Complete(int index)
        {
            if (Application.isPlaying && index < generators.Length) generators[index].CompleteImmediately();
        }

        [ContextMenu("Complete all generators")]
        public void CompleteAll()
        {
            for (int i = 0; i < generators.Length; i++) Complete(i);
        }

        public void StartPreset(Preset preset)
        {
            if (!Application.isPlaying || Running || preset <= CompletedPreset || inventory.IsOpen) return;
            Running = true;
            StartCoroutine(Apply(preset));
        }

        // Exercise the shared store without changing the player's position or focus.
        public bool TestStorageTransfer(SupplyLocker locker, SurvivalItem item, bool withdraw)
        {
            if (!Application.isPlaying || Running || !locker || !locker.CanInteract(actor) ||
                !inventory.Session.Open(actor)) return false;
            try { return inventory.MoveStorage(item, withdraw); }
            finally { inventory.Session.Close(); }
        }

        private bool Check(bool success, string operation)
        {
            if (success) return true;
            Running = false;
            Debug.LogWarning("Survival preset stopped at " + operation, this);
            return false;
        }

        private IEnumerator Apply(Preset target)
        {
            CompleteAll();
            if (!Check(station.HasPower, "power")) yield break;
            if (CompletedPreset < Preset.AllGeneratorsRepaired) CompletedPreset = Preset.AllGeneratorsRepaired;
            if (target > CompletedPreset && CompletedPreset < Preset.SectorAComplete)
            {
                yield return Charge(0);
                yield return null;
                if (!Running || !Check(sockets[0].PresetTransfer(inventory, pickups[0].Token), "socket A")) yield break;
                doors[0].FinishMotionForPreset();
                trolley.Interact(actor);
                trolley.FinishMotionForPreset();
                if (!Check(doors[0].State == DoorState.Open && trolley.IsComplete, "maintenance entrance")) yield break;
                yield return null;
                if (!Check(inventory.Collect(handle), "handle")) yield break;
                yield return null;
                if (!Check(jack.Use(inventory, actor, handle.Token) == null, "jack installation")) yield break;
                jack.Interact(actor);
                jack.FinishMotionForPreset();
                if (!Check(jack.IsComplete, "jack")) yield break;
                foreach (var part in new[] { gear, coupling })
                {
                    yield return null;
                    if (!Check(inventory.Collect(part), "drive part")) yield break;
                    yield return null;
                    if (!Check(drive.Use(inventory, actor, part.Token) == null, "drive installation")) yield break;
                }
                drive.Interact(actor);
                drive.FinishMotionForPreset();
                if (!Check(drive.IsComplete, "workshop drive")) yield break;
                yield return null;
                if (!Check(inventory.TryCollect(pickups[1]), "second fuse")) yield break;
                returns[0].ReleaseForPreset();
                yield return null;
                if (!Check(returns[0].IsUnlocked && sockets[0].PresetTransfer(inventory, null), "A recovery")) yield break;
                doors[0].FinishMotionForPreset();
                yield return Charge(1);
                if (!Running || !Check(objectives.RecoveredA && inventory.Count == 2, "sector A")) yield break;
                CompletedPreset = Preset.SectorAComplete;
            }
            if (target > CompletedPreset && CompletedPreset < Preset.LiftAuthorized)
            {
                note.Interact(actor);
                if (!Check(keypad.SubmitForPreset(actor, note), "records PIN")) yield break;
                if (!Check(inventory.Collect(card), "security card")) yield break;
                foreach (var reader in readers)
                {
                    yield return null;
                    if (!Check(reader.Use(inventory, actor, card.Token) == null, reader.name)) yield break;
                    reader.FinishOpeningForPreset();
                }
                if (!Check(lift.Authorized, "lift authorization")) yield break;
                CompletedPreset = Preset.LiftAuthorized;
            }
            if (target > CompletedPreset && CompletedPreset < Preset.ReadyForB2)
            {
                foreach (int i in new[] { 1, 2 })
                {
                    yield return null;
                    if (!Check(sockets[i].PresetTransfer(inventory, pickups[i - 1].Token), "B socket")) yield break;
                }
                doors[1].FinishMotionForPreset();
                if (!Check(doors[1].State == DoorState.Open, "B access")) yield break;
                CompletedPreset = Preset.ReadyForB2;
            }
            if (target > CompletedPreset)
            {
                steam.Interact(actor);
                steam.FinishMotionForPreset();
                if (!Check(steam.IsComplete && pressure.SolveForPreset(), "steam and pressure")) yield break;
                pump.Interact(actor);
                pump.FinishMotionForPreset();
                if (!Check(pump.IsComplete, "drainage")) yield break;
                yield return null;
                if (!Check(inventory.TryCollect(pickups[2]), "third fuse")) yield break;
                returns[1].ReleaseForPreset();
                foreach (int i in new[] { 1, 2 })
                {
                    yield return null;
                    if (!Check(returns[1].IsUnlocked && sockets[i].PresetTransfer(inventory, null), "B recovery")) yield break;
                }
                doors[1].FinishMotionForPreset();
                yield return Charge(2);
                if (!Running || !Check(objectives.RecoveredB && objectives.DistributionReady, "distribution readiness")) yield break;
                CompletedPreset = Preset.ReadyForDistribution;
            }
            Running = false;
        }

        private IEnumerator Charge(int index)
        {
            var pickup = pickups[index];
            yield return null;
            if (pickup.Available && !Check(inventory.TryCollect(pickup), "fuse pickup")) yield break;
            yield return null;
            if (!Check(station.Use(inventory, actor, pickup.Token) == null, "charger insertion")) yield break;
            yield return null;
            station.FinishMotionForPreset();
            if (!Check(station.CanRetrieve && pickup.Token.IsCharged, "charging")) yield break;
            yield return null;
            station.Interact(actor);
            Check(inventory.Contains(pickup.Token), "charger retrieval");
        }
#endif
    }
}
