using UnityEngine;

namespace SuryaYS
{
    public sealed class YSGate : MonoBehaviour
    {
        [SerializeField] private YSSwitch[] switches;
        [SerializeField] private Transform door;
        [SerializeField] private Renderer indicator;
        [SerializeField] private Material amber;
        [SerializeField] private Material cyan;
        [SerializeField] private float lift;
        [SerializeField] private Transform checkpoint;

        private Vector3 closedPosition;
        private bool open;
        [SerializeField] private bool requiresTransmission;
        private bool transmitting;

        public void SetTransmission(bool active)
        {
            if (transmitting == active)
                return;
            transmitting = active;
            Evaluate();
        }

        public bool Open => open;
        public float Plane => closedPosition.z;
        public Transform Checkpoint => checkpoint;

        public string Instruction
        {
            get
            {
                foreach (var control in switches)
                    if (!control.Satisfied)
                        return control.Instruction;
                return "Gate open   /   Follow the cyan route";
            }
        }

        private void Awake()
        {
            closedPosition = door.position;
        }

        private void OnEnable()
        {
            foreach (var control in switches)
                control.Changed += Evaluate;
            Evaluate();
        }

        private void OnDisable()
        {
            foreach (var control in switches)
                control.Changed -= Evaluate;
        }

        private void Evaluate()
        {
            open = switches.Length > 0 && (!requiresTransmission || transmitting);
            foreach (var control in switches)
                open &= control.Satisfied;
            indicator.sharedMaterial = open ? cyan : amber;
        }

        private void FixedUpdate()
        {
            Vector3 target = closedPosition + Vector3.up * (open ? lift : 0f);
            if (door.position != target)
                door.position = Vector3.MoveTowards(door.position, target, 8f * Time.fixedDeltaTime);
        }

        public void ResetGate()
        {
            foreach (var control in switches)
                control.ResetSwitch();
            door.position = closedPosition;
        }
    }
}
