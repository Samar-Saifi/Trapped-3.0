using System;
using UnityEngine;
using Survival.Fuses;

namespace Survival
{
    [DisallowMultipleComponent]
    public sealed class LabObjectives : MonoBehaviour
    {
        [SerializeField] private GeneratorObjectiveTracker generators;
        [SerializeField] private FuseInventory inventory;
        [SerializeField] private FuseChargingStation station;
        [SerializeField] private FusePickup[] pickups;
        [SerializeField] private FuseSocket[] sockets;
        [SerializeField] private FusePowerRequirement doorA;
        [SerializeField] private FusePowerRequirement doorB;
        [SerializeField] private LabReturnRelease routeA;
        [SerializeField] private LabReturnRelease routeB;
        [SerializeField] private FusePowerRequirement distributor;
        [SerializeField] private FusePoweredDoor laboratoryEntrance;
        [SerializeField] private Renderer[] distributionLights;
        [SerializeField] private Material inactive;
        [SerializeField] private Material partial;
        [SerializeField] private Material active;
        [SerializeField] private float entryDepth = 0.55f;

        private readonly Fuse[] installed = new Fuse[3];
        private readonly bool[] recovered = new bool[3];
        private GUIStyle headingStyle;
        private GUIStyle instructionStyle;
        private bool insideA;
        private bool insideB;
        private int repairs;

        public bool VisitedA { get; private set; }
        public bool VisitedB { get; private set; }
        public bool RecoveredA => recovered[0];
        public bool RecoveredB => recovered[1] && recovered[2];
        public int DiscoveredCount { get; private set; }
        public int ChargedCount { get; private set; }
        public bool AllFusesAvailable => ChargedCount == 3 && inventory.Count == 3;
        public bool DistributionReady { get; private set; }
        public bool IsComplete => laboratoryEntrance.IsUnlocked;
        public int InstalledCount => distributor.PoweredCount;
        public bool DistributorPowered => distributor.IsPowered;
        public event Action<LabObjectives> BasementCompleted;
        public string Heading { get; private set; }
        public string Instruction { get; private set; }
        public event Action<LabObjectives> ProgressChanged;
        public event Action<LabObjectives> ObjectiveChanged;

        private void OnEnable()
        {
            generators.AllGeneratorsCompleted += OnGenerators;
            inventory.Changed += OnInventory;
            station.StateChanged += OnStation;
            doorA.ProgressChanged += OnPower;
            doorB.ProgressChanged += OnPower;
            distributor.ProgressChanged += OnPower;
            laboratoryEntrance.Unlocked += OnUnlocked;
            routeA.Unlocked += OnReturn;
            routeB.Unlocked += OnReturn;
            foreach (var socket in sockets) socket.PowerChanged += OnSocket;
            if (Heading != null) Refresh();
        }

        private void Start() => Refresh();

        private void OnDisable()
        {
            generators.AllGeneratorsCompleted -= OnGenerators;
            inventory.Changed -= OnInventory;
            station.StateChanged -= OnStation;
            doorA.ProgressChanged -= OnPower;
            doorB.ProgressChanged -= OnPower;
            distributor.ProgressChanged -= OnPower;
            laboratoryEntrance.Unlocked -= OnUnlocked;
            routeA.Unlocked -= OnReturn;
            routeB.Unlocked -= OnReturn;
            foreach (var socket in sockets) socket.PowerChanged -= OnSocket;
        }

        private void OnGenerators(GeneratorObjectiveTracker source) => Refresh();
        private void OnInventory(FuseInventory source) => Refresh();
        private void OnStation(FuseChargingStation source, ChargingState state) => Refresh();
        private void OnPower(FusePowerRequirement source) => Refresh();
        private void OnReturn(LabReturnRelease source) => Refresh();
        private void OnSocket(FuseSocket source, bool powered) => Refresh();
        private void OnUnlocked(FusePoweredDoor source)
        {
            Refresh();
            BasementCompleted?.Invoke(this);
        }

        private void Update()
        {
            // The rooms share a dividing wall halfway between their symmetric entrances.
            var position = inventory.Owner.CapsuleCenter;
            var local = doorA.transform.InverseTransformPoint(position);
            bool behind = local.z < -entryDepth;
            bool left = local.x < doorA.transform.InverseTransformPoint(doorB.transform.position).x * 0.5f;
            if (insideA == (behind && left) && insideB == (behind && !left) &&
                repairs == generators.CompletedCount) return;
            insideA = behind && left;
            insideB = behind && !left;
            VisitedA |= insideA;
            VisitedB |= insideB;
            Refresh();
        }

        private void Refresh()
        {
            repairs = generators.CompletedCount;
            int discoveries = 0;
            int charges = 0;
            foreach (var pickup in pickups)
            {
                if (pickup.Token == null || pickup.Available) continue;
                discoveries++;
                if (pickup.Token.IsCharged) charges++;
            }
            DiscoveredCount = discoveries;
            ChargedCount = charges;
            DistributionReady |= VisitedA && VisitedB && routeA.IsUnlocked && routeB.IsUnlocked &&
                DiscoveredCount == 3 && AllFusesAvailable;
            for (int i = 0; i < distributionLights.Length; i++)
                distributionLights[i].sharedMaterial = DistributorPowered ? active :
                    i < InstalledCount ? partial : inactive;

            for (int i = 0; i < sockets.Length; i++)
            {
                if (sockets[i].HasFuse) installed[i] = sockets[i].InstalledFuse;
                else if (installed[i] != null && inventory.Contains(installed[i])) recovered[i] = true;
            }

            var (heading, instruction) = CurrentObjective();
            bool changed = Heading != heading || Instruction != instruction;
            Heading = heading;
            Instruction = instruction;
            ProgressChanged?.Invoke(this);
            if (changed) ObjectiveChanged?.Invoke(this);
        }

        private (string, string) CurrentObjective()
        {
            if (!generators.IsComplete)
                return ("RESTORE POWER", $"Repair the generators ({generators.CompletedCount}/{generators.RequiredCount})");
            if (IsComplete) return ("POWER RESTORED", "Laboratory unlocked. Proceed to the entrance.");
            if (DistributionReady && InstalledCount + inventory.Count == 3)
                return ("CENTRAL DISTRIBUTION", $"Install charged fuses in the distributor ({InstalledCount}/3)");
            if (insideA || insideB)
            {
                var pickup = insideA ? pickups[1] : pickups[2];
                var route = insideA ? routeA : routeB;
                string lab = insideA ? "Maintenance Sector A" : "Utility Sector B";
                if (pickup.Available) return ("EXPLORATION", $"Find the fuse in {lab}");
                if (!route.IsUnlocked) return ("RETURN PASSAGE", insideA ?
                    "Release the maintenance hatch" : "Turn the return valve");
                return ("FUSE RECOVERY", "Return to the hub and recover installed fuses");
            }
            if (pickups[0].Available) return ("FUSE PREPARATION", "Find the fuse in the hub");
            if (station.HasFuse) return ("FUSE PREPARATION", station.InstalledFuse.IsCharged ?
                "Retrieve the charged fuse" : "Let the charging station finish");
            if (routeA.IsUnlocked && sockets[0].HasFuse)
                return ("FUSE RECOVERY", "Retrieve the fuse beside Maintenance Sector A");
            if (routeB.IsUnlocked && doorB.PoweredCount > 0)
                return ("FUSE RECOVERY", $"Retrieve the fuses beside Utility Sector B ({doorB.PoweredCount} left)");
            if (!routeA.IsUnlocked || pickups[1].Available)
            {
                if (routeA.IsUnlocked) return ("EXPLORATION", "Return to Maintenance Sector A for the fuse");
                if (doorA.IsPowered) return ("MAINTENANCE ACCESS", "Enter Maintenance Sector A");
                if (inventory.FirstCharged != null) return ("MAINTENANCE ACCESS", "Power Maintenance Sector A");
                if (doorB.PoweredCount > 0) return ("FUSE RECOVERY", "Recover a fuse from Utility Sector B");
                return ("FUSE PREPARATION", "Charge a fuse at the hub station");
            }
            if (!routeB.IsUnlocked || pickups[2].Available)
            {
                if (routeB.IsUnlocked) return ("EXPLORATION", "Return to Utility Sector B for the fuse");
                if (doorB.IsPowered) return ("RESTRICTED ACCESS", "Enter Utility Sector B");
                if (inventory.FirstCharged != null)
                    return ("RESTRICTED ACCESS", $"Power Utility Sector B ({doorB.PoweredCount}/2)");
                return ("FUSE PREPARATION", "Charge another fuse for Utility Sector B");
            }
            return ("CENTRAL DISTRIBUTION", "Charge the last fuse at the hub station");
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || Heading == null || inventory.Session && inventory.Session.HasModal) return;
            headingStyle ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
            instructionStyle ??= new GUIStyle(GUI.skin.label) { wordWrap = true };
            headingStyle.fontSize = Mathf.Clamp(Screen.height / 27, 13, 19);
            instructionStyle.fontSize = Mathf.Clamp(Screen.height / 32, 12, 17);
            // Leave the center clear for the generator panel on docked Game views.
            float width = Mathf.Min(365, Screen.width * .30f);
            float height = instructionStyle.CalcHeight(new GUIContent(Instruction), width - 16);
            var previous = GUI.color;
            GUI.color = new Color(0.05f, 0.08f, 0.11f, 0.9f);
            GUI.DrawTexture(new Rect(8, 8, width, height + 36), Texture2D.whiteTexture);
            GUI.color = new Color(.95f, .7f, .31f);
            GUI.Label(new Rect(15, 12, width - 14, 25), Heading, headingStyle);
            GUI.color = Color.white;
            GUI.Label(new Rect(15, 34, width - 16, height), Instruction, instructionStyle);
            GUI.color = previous;
        }
    }
}
