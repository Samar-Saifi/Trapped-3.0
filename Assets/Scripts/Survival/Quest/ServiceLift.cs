using UnityEngine;

namespace Survival
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class ServiceLift : MonoBehaviour, IInteractable
    {
        [SerializeField] private GeneratorObjectiveTracker generators;
        [SerializeField] private SecurityReader authorization;
        [SerializeField] private Rigidbody platform;
        [SerializeField] private GameObject upperShutter;
        [SerializeField] private GameObject[] lowerShutters;
        [SerializeField] private float descent = 10f;
        [SerializeField] private float speed = 1.6f;

        private float upperHeight;
        private float destination;
        private bool moving;
        public bool Authorized => generators && generators.IsComplete && authorization && authorization.IsComplete;
        public bool AtLowerFloor => platform.position.y < upperHeight - descent * 0.5f;
        public string InteractionPrompt => moving ? "Lift in transit" :
            !generators.IsComplete ? "Restore all generators" :
            !Authorized ? "Level 2 clearance required" : AtLowerFloor ? "Lift to B1" : "Lift to B2";

        private void Awake()
        {
            upperHeight = platform.position.y;
            destination = upperHeight;
            SetShutters();
        }

        public bool CanInteract(Interactor actor) =>
            actor && actor.PlayerController && !InventorySession.IsOpenFor(actor);

        public void Interact(Interactor actor)
        {
            if (!CanInteract(actor) || moving || !Authorized) return;
            var player = actor.PlayerController;
            Vector3 offset = player.FeetPosition - platform.position;
            if (!player.IsGrounded || Mathf.Abs(offset.y) > 0.25f ||
                Mathf.Abs(offset.x) > 3.3f || Mathf.Abs(offset.z) > 3.3f) return;
            RequestTrip();
        }

#if UNITY_EDITOR
        [ContextMenu("Test empty lift travel (Play Mode)")]
        public void TestEmptyTrip()
        {
            if (Application.isPlaying) RequestTrip();
        }
#endif

        private void RequestTrip()
        {
            if (moving || !Authorized) return;
            destination = AtLowerFloor ? upperHeight : upperHeight - descent;
            moving = true;
            SetShutters();
        }

        private void FixedUpdate()
        {
            if (!moving) return;
            Vector3 position = platform.position;
            if (Mathf.Abs(position.y - destination) < 0.001f)
            {
                moving = false;
                SetShutters();
                return;
            }
            position.y = Mathf.MoveTowards(position.y, destination, speed * Time.fixedDeltaTime);
            platform.MovePosition(position);
        }

        private void SetShutters()
        {
            upperShutter.SetActive(moving || AtLowerFloor);
            foreach (var shutter in lowerShutters) shutter.SetActive(moving || !AtLowerFloor);
        }
    }
}
