using UnityEngine;

namespace SuryaYS
{
    [RequireComponent(typeof(Rigidbody))]
    // Apply acceleration after the controller and reset station have settled the axis.
    [DefaultExecutionOrder(100)]
    public sealed class YSGravityBody : MonoBehaviour
    {
        [SerializeField] private FirstPersonController player;

        private Rigidbody body;
        private Vector3 initialPosition;
        private Quaternion initialRotation;
        private Vector3 direction;
        private RigidbodyConstraints initialConstraints;
        private bool locked;

        public Vector3 Position => body.position;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.useGravity = false;
            initialConstraints = body.constraints;
            initialPosition = body.position;
            initialRotation = body.rotation;
        }

        private void OnEnable()
        {
            player.GravityChanged += SetDirection;
            SetDirection(player.Up);
        }

        private void OnDisable()
        {
            player.GravityChanged -= SetDirection;
        }

        private void SetDirection(Vector3 up)
        {
            direction = -up;
        }

        private void FixedUpdate()
        {
            if (!locked)
                body.AddForce(direction * player.Gravity, ForceMode.Acceleration);
        }

        public void Lock()
        {
            locked = true;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.constraints = RigidbodyConstraints.FreezeAll;
        }

        public void Restore()
        {
            locked = false;
            body.constraints = initialConstraints;
            body.position = initialPosition;
            body.rotation = initialRotation;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }
    }
}
