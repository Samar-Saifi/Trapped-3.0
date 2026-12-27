using UnityEngine;
using UnityEngine.UI;
using Control = SuryaYS.YSCoreStation.Control;

namespace SuryaYS
{
    public sealed class YSGravityCore : MonoBehaviour
    {
        private enum Stage { Braked, Raising, Caught, Armed, Returning, Powered }

        [SerializeField] private FirstPersonController player;
        [SerializeField] private GravityDeviceController device;
        [SerializeField] private Text objective;
        [SerializeField] private YSGate[] gates;
        [SerializeField] private YSObservatory observatory;
        [SerializeField] private Transform exitBridge;
        [SerializeField] private Transform ballast;
        [SerializeField] private Transform cable;
        [SerializeField] private Transform[] pulleys;
        [SerializeField] private Transform catchJaw;
        [SerializeField] private Transform bridge;
        [SerializeField] private Transform conductor;
        [SerializeField] private BoxCollider[] terminals;
        [SerializeField] private BoxCollider[] shoes;
        [SerializeField] private Renderer[] contactLights;
        [SerializeField] private Renderer brakeLight;
        [SerializeField] private Renderer latchLight;
        [SerializeField] private Renderer catchLight;
        [SerializeField] private Renderer[] powerLights;
        [SerializeField] private Light reactorLight;
        [SerializeField] private Transform exitDoor;
        [SerializeField] private Material amber;
        [SerializeField] private Material cyan;

        private const float Stroke = 7.5f;
        private const float TransferDistance = 5.6f;
        private const float DoorTravel = 14.2f;
        private const float MaxSpeed = 5f;

        private Stage stage;
        private float height;
        private float speed;
        private float doorLift;
        private float gravity;
        private Vector3 ballastStart;
        private Vector3 bridgeStart;
        private Vector3 conductorStart;
        private Vector3 jawStart;
        private Vector3 doorStart;
        private Vector3 bridgeRest;
        private float cableTop;
        private bool left;
        private bool right;
        private string feedback;
        private float feedbackUntil;

        public FirstPersonController Player => player;
        public bool Completed => stage == Stage.Powered;
        public float ExitPlane => exitDoor.position.z;
        public bool LeftContact => left;
        public bool RightContact => right;

        private void Awake()
        {
            ballastStart = ballast.position;
            bridgeStart = bridge.position;
            conductorStart = conductor.position;
            jawStart = catchJaw.position;
            doorStart = exitDoor.position;
            bridgeRest = exitBridge.position;
            cableTop = cable.position.y + cable.localScale.y * 0.5f;
            ResetMechanism();
        }

        private void OnEnable()
        {
            player.GravityChanged += ReadGravity;
            ReadGravity(player.Up);
        }

        private void OnDisable() => player.GravityChanged -= ReadGravity;

        private void ReadGravity(Vector3 up)
        {
            // A rail has no lateral degree of freedom. Sideways gravity holds the carriage.
            gravity = Mathf.Abs(up.y) > 0.99f ? -up.y : 0f;
            if (gravity == 0f)
                speed = 0f;
        }

        public string Prompt(Control control)
        {
            if (!gates[2].Open)
                return "Clear the passage first";
            if (!device.IsUnlocked)
                return "Collect the Gravity Device first";
            switch (control)
            {
                case Control.Brake:
                    return stage == Stage.Braked ? "Release ballast brake" : "Brake already released";
                case Control.Latch:
                    if (stage == Stage.Caught && player.Up != Vector3.down)
                        return "Reach the upper latch under inverted gravity";
                    if (stage == Stage.Caught)
                        return "Release transfer latch";
                    return stage < Stage.Caught ? "Latch locked - raise ballast first" : "Latch already released";
                default:
                    return "Reset Gravity Core";
            }
        }

        public void Operate(Control control)
        {
            if (!device.IsUnlocked || !gates[2].Open)
            {
                Notify("Collect the Gravity Device in calibration.");
                return;
            }

            switch (control)
            {
                case Control.Brake:
                    if (stage != Stage.Braked)
                    {
                        Notify("Brake already released. Use RESET to restart.");
                        return;
                    }
                    stage = Stage.Raising;
                    Notify("Brake released. Invert gravity to lift the ballast.");
                    break;
                case Control.Latch:
                    if (stage == Stage.Caught && (player.Up != Vector3.down || !player.IsGrounded))
                    {
                        Notify("Stand on the upper walkway under inverted gravity.");
                        return;
                    }
                    if (stage != Stage.Caught || height < Stroke)
                    {
                        Notify(stage < Stage.Caught ? "Latch locked. Raise the ballast to the upper catch."
                            : "Transfer latch already released.");
                        return;
                    }
                    stage = Stage.Armed;
                    Notify("Latch released. Restore normal gravity to drive the conductor.");
                    break;
                case Control.Reset:
                    if (player.CapsuleCenter.z >= ExitPlane - 2f)
                    {
                        Notify("Return to the reactor side before closing the exit.");
                        return;
                    }
                    ResetMechanism();
                    Notify("Core reset. Brake engaged. Both contacts disconnected.");
                    break;
            }
            UpdateIndicators();
        }

        private void Notify(string message)
        {
            feedback = message;
            feedbackUntil = Time.time + 2.3f;
        }

        private void ResetMechanism()
        {
            stage = Stage.Braked;
            height = speed = doorLift = 0f;
            left = right = false;
            feedbackUntil = 0f;
            exitDoor.position = doorStart;
            exitBridge.position = bridgeRest;
            ApplyMechanism();
            UpdateIndicators();
        }

        private void FixedUpdate()
        {
            if (Completed)
            {
                doorLift = Mathf.MoveTowards(doorLift, DoorTravel, 5f * Time.fixedDeltaTime);
                exitDoor.position = doorStart + Vector3.up * doorLift;
                exitBridge.position = Vector3.MoveTowards(exitBridge.position,
                    bridgeRest + Vector3.up * 2f, 4f * Time.fixedDeltaTime);
                return;
            }

            if (stage == Stage.Armed && gravity < 0f)
                stage = Stage.Returning;

            if (stage != Stage.Raising && stage != Stage.Returning)
                return;

            float dt = Time.fixedDeltaTime;
            speed = Mathf.Clamp(speed + gravity * player.Gravity * dt, -MaxSpeed, MaxSpeed);
            height = Mathf.Clamp(height + speed * dt, 0f, Stroke);
            if (height == 0f || height == Stroke)
                speed = 0f;

            if (stage == Stage.Raising && height == Stroke && gravity > 0f)
            {
                stage = Stage.Caught;
                Notify("Upper catch engaged. Release the transfer latch.");
            }

            ApplyMechanism();
            if (stage == Stage.Returning && height == 0f && gravity < 0f && left && right)
            {
                stage = Stage.Powered;
                Notify("Both contacts live. Reactor online.");
            }
            UpdateIndicators();
        }

        private void ApplyMechanism()
        {
            ballast.position = ballastStart + Vector3.up * height;
            float length = cableTop - ballast.position.y - 0.85f;
            cable.localScale = new Vector3(0.1f, length, 0.1f);
            cable.position = new Vector3(ballast.position.x, cableTop - length * 0.5f, ballast.position.z);
            foreach (Transform pulley in pulleys)
                pulley.localRotation = Quaternion.Euler(0f, 0f, -height * Mathf.Rad2Deg / 0.65f);

            bool caught = stage == Stage.Caught || stage == Stage.Armed ||
                (stage == Stage.Returning && height == Stroke);
            catchJaw.position = jawStart + Vector3.right * (caught ? 0.9f : 0f);

            float travel = stage >= Stage.Returning ? (1f - height / Stroke) * TransferDistance : 0f;
            bridge.position = bridgeStart + Vector3.right * travel;
            conductor.position = conductorStart + Vector3.right * travel;
            // These are two distinct pairs of moving pads and fixed bus shoes.
            Physics.SyncTransforms();
            left = stage >= Stage.Returning && Connected(0);
            right = stage >= Stage.Returning && Connected(1);
        }

        private bool Connected(int index)
        {
            BoxCollider terminal = terminals[index];
            BoxCollider shoe = shoes[index];
            if (!terminal.enabled || !shoe.enabled || !terminal.gameObject.activeInHierarchy ||
                !shoe.gameObject.activeInHierarchy)
                return false;

            Bounds pad = terminal.bounds;
            Bounds bus = shoe.bounds;
            return pad.Intersects(bus) && Mathf.Abs(pad.center.x - bus.center.x) < 0.07f &&
                Mathf.Abs(pad.center.z - bus.center.z) < 0.07f;
        }

        private void UpdateIndicators()
        {
            brakeLight.sharedMaterial = stage == Stage.Braked ? amber : cyan;
            latchLight.sharedMaterial = stage >= Stage.Armed ? cyan : amber;
            catchLight.sharedMaterial = stage == Stage.Caught || stage == Stage.Armed ? cyan : amber;
            contactLights[0].sharedMaterial = left ? cyan : amber;
            contactLights[1].sharedMaterial = right ? cyan : amber;
            foreach (Renderer light in powerLights)
                light.sharedMaterial = Completed ? cyan : amber;
            reactorLight.color = Completed ? Color.cyan : new Color(1f, 0.42f, 0.08f);
            reactorLight.intensity = Completed ? 7f : 1.5f;
        }

        private void LateUpdate()
        {
            string message;
            if (!device.IsUnlocked)
                message = "Walk into the cyan device to unlock gravity.";
            else if (player.CapsuleCenter.z < gates[0].Plane)
                message = gates[0].Instruction;
            else if (player.CapsuleCenter.z < gates[1].Plane)
                message = gates[1].Instruction;
            else if (player.CapsuleCenter.z < gates[2].Plane)
                message = gates[2].Instruction;
            else if (player.CapsuleCenter.z < gates[2].Plane + 12f)
                message = "Cross the last gap   /   Enter the Gravity Core";
            else if (player.CapsuleCenter.z > gates[6].Plane)
                message = gates[7].Open ? "Puzzle 1 complete   /   Escape secured" : gates[7].Instruction;
            else if (player.CapsuleCenter.z > gates[5].Plane)
                message = gates[6].Open ? "Observatory online   /   Exit through the cyan gate" : observatory.Instruction;
            else if (player.CapsuleCenter.z > gates[4].Plane)
                message = gates[5].Instruction;
            else if (player.CapsuleCenter.z > gates[3].Plane)
                message = gates[4].Instruction;
            else if (player.CapsuleCenter.z > ExitPlane)
                message = gates[3].Open ? "Containment secured   /   Both receivers locked" : gates[3].Instruction;
            else if (Time.time < feedbackUntil)
                message = feedback;
            else
                message = Objective();

            if (objective.text != message)
                objective.text = message;
        }

        private string Objective()
        {
            switch (stage)
            {
                case Stage.Braked: return "Reactor offline   /   Release the brake at the left console";
                case Stage.Raising: return gravity == 0f ? "Rail paused   /   Use vertical gravity"
                    : "Brake released   /   Invert gravity to raise the ballast";
                case Stage.Caught: return "Catch engaged   /   Cross the ceiling to the right latch";
                case Stage.Armed: return "Transfer armed   /   Restore normal gravity";
                case Stage.Returning:
                    if (height == 0f && (!left || !right))
                        return "Circuit incomplete   /   Check both contacts or reset";
                    return gravity < 0f ? "Transferring conductor   /   Align both contacts"
                        : "Transfer interrupted   /   Restore normal gravity";
                default: return "Gravity Core complete   /   Exit through the cyan door";
            }
        }
    }
}
