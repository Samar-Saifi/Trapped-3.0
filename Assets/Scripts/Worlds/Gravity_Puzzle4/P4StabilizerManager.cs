using System;
using System.Collections.Generic;
using UnityEngine;

namespace SuryaP4
{
    /// <summary>Owns Puzzle 4 progress. Stabilizers register once and progress survives local recovery.</summary>
    public sealed class P4StabilizerManager : MonoBehaviour
    {
        [SerializeField] private P4HUDController hud;
        [SerializeField] private P4ReactorController reactor;
        [SerializeField] private P4EchoAlignmentPuzzle echo;
        [SerializeField] private GravityDeviceController device;
        [SerializeField] private AudioClip activationClip;
        private int shuttersOpened;
        private int irisesOpened;
        private readonly HashSet<P4Stabilizer> active = new HashSet<P4Stabilizer>();
        private readonly HashSet<string> completed = new HashSet<string>(StringComparer.Ordinal);
        private bool finalStarted;

        public int Count => completed.Count;
        public bool AnchorOnline => completed.Contains("Anchor");
        public bool EchoSolved => echo != null && echo.Solved;
        public bool DeviceUnlocked => device != null && device.IsUnlocked;
        public event Action<int> ProgressChanged;

        public void Configure(P4HUDController display, P4ReactorController engine, P4EchoAlignmentPuzzle echoPuzzle, GravityDeviceController gravityDevice, AudioClip clip)
        {
            hud = display; reactor = engine; echo = echoPuzzle; device = gravityDevice; activationClip = clip;
        }

        private void Awake()
        {
            if (device == null) device = FindAnyObjectByType<GravityDeviceController>();
            if (hud == null) Debug.LogError("[P4] Stabilizer manager has no HUD reference.", this);
            if (reactor == null) Debug.LogError("[P4] Stabilizer manager has no reactor reference.", this);
            if (echo == null) Debug.LogError("[P4] Stabilizer manager has no Echo puzzle reference.", this);
        }

        public void Register(P4Stabilizer stabilizer)
        {
            if (stabilizer != null) active.Add(stabilizer);
        }

        public bool CanActivate(string id)
        {
            if (id == "Anchor") return DeviceUnlocked;
            if (id == "Counterweight") return shuttersOpened >= 3;
            if (id == "Crown") return irisesOpened >= 2;
            if (id == "Echo") return EchoSolved;
            return false;
        }

        public void MechanismOpened(P4MechanismController.Kind kind)
        {
            if (kind == P4MechanismController.Kind.Shutter) shuttersOpened++;
            else irisesOpened++;
            hud?.Notify(kind == P4MechanismController.Kind.Shutter ? "COUNTERWEIGHT ROUTE CLEAR" : "CROWN IRIS EXTENDED THE WALKWAY");
        }

        public bool IsComplete(string id) => completed.Contains(id);

        public bool Complete(P4Stabilizer stabilizer)
        {
            if (stabilizer == null || !active.Contains(stabilizer) || completed.Contains(stabilizer.Id) || !CanActivate(stabilizer.Id)) return false;
            completed.Add(stabilizer.Id);
            if (activationClip != null) AudioSource.PlayClipAtPoint(activationClip, stabilizer.transform.position, .42f);
            stabilizer.ApplyCompletedState();
            ProgressChanged?.Invoke(Count);
            hud?.ShowProgress(Count);
            reactor?.RefreshPartial(Count);
            hud?.Notify(stabilizer.Id.ToUpperInvariant() + " STABILIZER RESTORED");
            if (Count == 4 && !finalStarted)
            {
                finalStarted = true;
                reactor?.BeginSynchronization();
            }
            return true;
        }

        public void SetEcho(P4EchoAlignmentPuzzle puzzle) => echo = puzzle;
        public void SetHud(P4HUDController display) => hud = display;
        public void SetReactor(P4ReactorController engine) => reactor = engine;
    }
}
