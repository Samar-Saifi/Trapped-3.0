using UnityEngine;

namespace SuryaP4
{
    public sealed class P4EchoRing : MonoBehaviour, IInteractable
    {
        [SerializeField] private P4EchoAlignmentPuzzle puzzle;
        [SerializeField] private int index;
        [SerializeField] private Transform rotor;
        [SerializeField] private Vector3 requiredUp = Vector3.left;
        private float shownAngle;
        private Quaternion restRotation;
        private void Awake()
        {
            if (rotor == null) return;
            restRotation = rotor.localRotation;
            foreach (var part in rotor.GetComponentsInChildren<Renderer>())
            {
                if (part.name == "Echo center marker") continue;
                var material = part.material;
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", new Color(.04f, 2f, 3f));
            }
        }
        public string InteractionPrompt => "Rotate Ring " + (index + 1);

        public void Configure(P4EchoAlignmentPuzzle owner, int ringIndex, Vector3 surfaceUp)
        {
            puzzle = owner; index = ringIndex; requiredUp = surfaceUp.normalized;
            if (rotor == null) rotor = transform;
        }
        public bool CanInteract(Interactor interactor)
        {
            if (puzzle == null || interactor == null || interactor.PlayerController == null) return false;
            return true;
        }
        public void Interact(Interactor interactor)
        {
            if (!CanInteract(interactor)) return;
            if (!interactor.PlayerController.IsGrounded)
            {
                P4HUDController.Find()?.Notify("LAND ON THE " + P4GravityValidator.SurfaceName(requiredUp) + " SURFACE TO ROTATE THIS RING");
                return;
            }
            if (!P4GravityValidator.HasExpectedUp(interactor.PlayerController, requiredUp))
            {
                P4HUDController.Find()?.Notify("USE " + P4GravityValidator.SurfaceName(requiredUp) + " GRAVITY TO ROTATE THIS RING");
                return;
            }
            puzzle.Rotate(index);
            P4HUDController.Find()?.Notify("RING " + (index + 1) + " — " + (puzzle.State(index) == puzzle.Target(index) ? "ALIGNED" : "STATE " + (puzzle.State(index) + 1) + "/4"));
        }
        private void Update()
        {
            if (puzzle == null || rotor == null) return;
            float target = -puzzle.State(index) * 90f;
            shownAngle = Mathf.MoveTowardsAngle(shownAngle, target, 210f * Time.deltaTime);
            rotor.localRotation = restRotation * Quaternion.Euler(0f, 0f, shownAngle);
        }
    }
}



