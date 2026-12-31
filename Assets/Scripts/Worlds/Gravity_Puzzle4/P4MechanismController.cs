using UnityEngine;

namespace SuryaP4
{
    /// <summary>Persistent, non-timed route controls for the wall shutters and ceiling irises.</summary>
    public sealed class P4MechanismController : MonoBehaviour, IInteractable
    {
        public enum Kind { Shutter, Iris }
        [SerializeField] private Kind kind;
        [SerializeField] private P4StabilizerManager manager;
        [SerializeField] private Transform movingPart;
        [SerializeField] private Vector3 openOffset;
        [SerializeField] private Vector3 openEuler;
        [SerializeField] private Renderer indicator;
        [SerializeField] private string label = "Release Shutter";
        [SerializeField] private Vector3 requiredUp;
        [SerializeField] private bool validateSurface;
        [SerializeField] private Collider movingCollider;
        private Vector3 closedPosition;
        private Quaternion closedRotation;
        private bool opened;
        private float speed = 3.2f;
        private string eligibilityPrompt;
        public string InteractionPrompt => opened ? label + " open" : string.IsNullOrEmpty(eligibilityPrompt) ? label : eligibilityPrompt;

        private void Awake()
        {
            if (movingPart != null)
            {
                closedPosition = movingPart.localPosition;
                closedRotation = movingPart.localRotation;
                if (kind == Kind.Iris)
                {
                    if (movingCollider == null) movingCollider = movingPart.GetComponent<Collider>();
                    if (movingCollider != null) movingCollider.enabled = false;
                }
            }
            SetLamp(false);
        }

        public void Configure(Kind type, P4StabilizerManager owner, Transform part, Vector3 offset, Vector3 euler, string prompt, Renderer lamp, Vector3 surfaceUp)
        {
            kind = type; manager = owner; movingPart = part; openOffset = offset; openEuler = euler; label = prompt; indicator = lamp;
            requiredUp = surfaceUp.normalized; validateSurface = true;
            if (movingPart != null) { closedPosition = movingPart.localPosition; closedRotation = movingPart.localRotation; }
            if (kind == Kind.Iris && movingPart != null)
            {
                movingCollider = movingPart.GetComponent<Collider>();
                if (movingCollider != null) movingCollider.enabled = false;
            }
            SetLamp(false);
        }

        public bool CanInteract(Interactor interactor)
        {
            if (manager == null || interactor == null || interactor.PlayerController == null) return false;
            if (opened) return true;
            FirstPersonController player = interactor.PlayerController;
            string surface = SurfaceName(requiredUp);
            if (!player.IsGrounded) eligibilityPrompt = "Land on the " + surface + " to use this handle";
            else if (validateSurface && !P4GravityValidator.HasExpectedUp(player, requiredUp)) eligibilityPrompt = "Use " + surface + " gravity for this handle";
            else eligibilityPrompt = label;
            return true;
        }

        public void Interact(Interactor interactor)
        {
            if (!CanInteract(interactor)) return;
            if (opened)
            {
                P4HUDController.Find()?.Notify(label.ToUpperInvariant() + " IS ALREADY OPEN");
                return;
            }
            if (!interactor.PlayerController.IsGrounded)
            {
                P4HUDController.Find()?.Notify("LAND ON THE " + SurfaceName(requiredUp) + " BEFORE USING THIS HANDLE");
                return;
            }
            if (validateSurface && !P4GravityValidator.HasExpectedUp(interactor.PlayerController, requiredUp))
            {
                P4HUDController.Find()?.Notify("USE " + SurfaceName(requiredUp) + " GRAVITY TO USE THIS HANDLE");
                return;
            }
            opened = true; SetLamp(true);
            if (movingCollider != null) movingCollider.enabled = true;
            manager.MechanismOpened(kind);
            P4HUDController.Find()?.Notify(label.ToUpperInvariant() + " OPENED");
        }

        private void Update()
        {
            if (movingPart == null) return;
            Vector3 targetPos = closedPosition + (opened ? openOffset : Vector3.zero);
            Quaternion targetRot = closedRotation * Quaternion.Euler(opened ? openEuler : Vector3.zero);
            movingPart.localPosition = Vector3.MoveTowards(movingPart.localPosition, targetPos, speed * Time.deltaTime);
            movingPart.localRotation = Quaternion.RotateTowards(movingPart.localRotation, targetRot, 75f * Time.deltaTime);
        }

        private void SetLamp(bool on)
        {
            if (indicator == null) return;
            indicator.material.color = on ? Color.cyan : new Color(1f, .38f, .08f);
            indicator.material.SetColor("_EmissionColor", on ? Color.cyan * 2f : new Color(1f, .2f, 0f));
        }

        private static string SurfaceName(Vector3 up) => P4GravityValidator.SurfaceName(up);
    }
}
