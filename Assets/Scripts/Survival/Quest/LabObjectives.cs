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
        [SerializeField] private Bounds sectorA;
        [SerializeField] private Bounds sectorB;
        [SerializeField] private ServiceLift lift;
        [SerializeField] private SecurityReader clearance;
        [SerializeField] private SecurityReader levelOne;
        [SerializeField] private CodeKeypad records;
        [SerializeField] private ItemPickup card;

        private readonly Fuse[] installed = new Fuse[3];
        private readonly bool[] recovered = new bool[3];
        private GUIStyle headingStyle;
        private GUIStyle instructionStyle;
        private bool insideA;
        private bool insideB;
        private int repairs;
        private bool lowerFloor;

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
            clearance.Completed += OnSecurity;
            levelOne.Completed += OnSecurity;
            records.Completed += OnRecords;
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
            clearance.Completed -= OnSecurity;
            levelOne.Completed -= OnSecurity;
            records.Completed -= OnRecords;
            routeA.Unlocked -= OnReturn;
            routeB.Unlocked -= OnReturn;
            foreach (var socket in sockets) socket.PowerChanged -= OnSocket;
        }

        private void OnSecurity(SecurityReader source) => Refresh();
        private void OnRecords(CodeKeypad source) => Refresh();
        private void OnGenerators(GeneratorObjectiveTracker source) => Refresh();
        private void OnInventory(FuseInventory source) => Refresh();
        private void OnStation(FuseChargingStation source, ChargingState state) => Refresh();
        private void OnPower(FusePowerRequirement source) => Refresh();
        private void OnReturn(LabReturnRelease source)
        {
            // The release controls are only operable from their respective sectors.
            if (source == routeA) VisitedA = true;
            if (source == routeB) VisitedB = true;
            Refresh();
        }
        private void OnSocket(FuseSocket source, bool powered) => Refresh();
        private void OnUnlocked(FusePoweredDoor source)
        {
            Refresh();
            BasementCompleted?.Invoke(this);
        }

        private void Update()
        {
            var position = inventory.Owner.CapsuleCenter;
            bool inA = sectorA.Contains(position);
            bool inB = sectorB.Contains(position);
            if (insideA == inA && insideB == inB && repairs == generators.CompletedCount && lowerFloor == lift.AtLowerFloor) return;
            insideA = inA;
            insideB = inB;
            VisitedA |= insideA;
            VisitedB |= insideB;
            Refresh();
        }

        private void Refresh()
        {
            repairs = generators.CompletedCount;
            lowerFloor = lift.AtLowerFloor;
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
                return ("FUSE RECOVERY", "Open the return route and recover installed fuses");
            }
            if (pickups[0].Available) return ("FUSE PREPARATION", "Find the fuse in the charging room");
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
                return ("FUSE PREPARATION", "Charge a fuse in the charging room");
            }
            if (!routeB.IsUnlocked || pickups[2].Available)
            {
                if (routeB.IsUnlocked) return ("EXPLORATION", "Return to Utility Sector B for the fuse");
                if (!lift.Authorized)
                {
                    if (!records.IsComplete) return ("SECURITY", "Read the PIN note and open the records vault");
                    if (card.Available) return ("SECURITY", "Collect the card in the records vault");
                    if (!levelOne.IsComplete) return ("SECURITY", "Use the card at the level 1 reader");
                    if (!clearance.IsComplete) return ("SECURITY", "Upgrade your card at the clearance terminal");
                    return ("SECURITY", "Use level 2 clearance at the lift entrance");
                }
                if (!lift.AtLowerFloor) return ("LIFT", "Take the service lift to B2");
                if (doorB.IsPowered) return ("RESTRICTED ACCESS", "Enter Utility Sector B");
                if (inventory.FirstCharged != null && inventory.Count + doorB.PoweredCount >= 2)
                    return ("RESTRICTED ACCESS", $"Power Utility Sector B ({doorB.PoweredCount}/2)");
                return ("FUSE PREPARATION", "Charge another fuse for Utility Sector B");
            }
            return ("CENTRAL DISTRIBUTION", "Charge the last fuse in the charging room");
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
