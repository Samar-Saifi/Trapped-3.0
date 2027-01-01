using UnityEngine;

namespace SuryaP4
{
    public sealed class P4Stabilizer : MonoBehaviour, IInteractable
    {
        [SerializeField] private string id;
        [SerializeField] private Vector3 requiredUp = Vector3.up;
        [SerializeField] private P4StabilizerManager manager;
        [SerializeField] private Renderer indicator;
        [SerializeField] private Transform rotor;
        [SerializeField] private bool requiresEcho;
        private bool activated;
        private float pulse;

        public string Id => id;
        public string InteractionPrompt
        {
            get
            {
                if (activated) return id + " stabilized";
                if (manager == null) return id + " unavailable";
                if (manager.CanActivate(id)) return "Activate " + id;
                if (id == "Anchor") return "Unlock the Gravity Device first";
                if (id == "Counterweight") return "Open all three shutters first";
                if (id == "Crown") return "Extend both Crown bridges first";
                if (id == "Echo") return "Align the Echo rings first";
                return id + " unavailable";
            }
        }

        public void Configure(string stabilizerId, Vector3 up, P4StabilizerManager owner, Renderer light, Transform movingRotor, bool echoRequired = false)
        {
            id = stabilizerId; requiredUp = up.normalized; manager = owner; indicator = light; rotor = movingRotor; requiresEcho = echoRequired;
            if (manager != null) manager.Register(this);
            SetIndicator(false);
        }

        private void OnEnable() { if (manager != null) manager.Register(this); }

        public bool CanInteract(Interactor interactor)
        {
            if (interactor == null || interactor.PlayerController == null || manager == null) return false;
            return true;
        }

        public void Interact(Interactor interactor)
        {
            FirstPersonController player = interactor != null ? interactor.PlayerController : null;
            if (!CanInteract(interactor) || player == null) return;
            if (activated)
            {
                FindAnyObjectByType<P4HUDController>()?.Notify(id.ToUpperInvariant() + " IS ALREADY STABILIZED");
                return;
            }
            if (!player.IsGrounded)
            {
                FindAnyObjectByType<P4HUDController>()?.Notify("LAND ON THE " + P4GravityValidator.SurfaceName(requiredUp) + " SURFACE FIRST");
                return;
            }
            if (!P4GravityValidator.HasExpectedUp(player, requiredUp))
            {
                FindAnyObjectByType<P4HUDController>()?.Notify("USE " + P4GravityValidator.SurfaceName(requiredUp) + " GRAVITY TO ACTIVATE " + id.ToUpperInvariant());
                return;
            }
            if (!manager.CanActivate(id))
            {
                string feedback = id == "Echo" ? "ECHO IS MISALIGNED — ADJUST THE RINGS AND TRY AGAIN" : InteractionPrompt.ToUpperInvariant();
                FindAnyObjectByType<P4HUDController>()?.Notify(feedback);
                return;
            }
            if (manager.Complete(this))
            {
                activated = true;
                P4CheckpointManager checkpoints = FindAnyObjectByType<P4CheckpointManager>();
                if (checkpoints != null) checkpoints.SetCheckpoint(player.transform.position, player.Facing, player.Up);
            }
        }

        public void ApplyCompletedState()
        {
            activated = true;
            SetIndicator(true);
        }

        private void Update()
        {
            if (!activated) { pulse += Time.deltaTime * 1.5f; if (indicator != null) indicator.material.SetColor("_EmissionColor", new Color(1f, .34f, .06f) * (.35f + .25f * Mathf.Sin(pulse))); return; }
            if (rotor != null) rotor.Rotate(Vector3.up, 20f * Time.deltaTime, Space.Self);
        }

        private void SetIndicator(bool on)
        {
            if (indicator == null) return;
            indicator.material.color = on ? new Color(.1f, .95f, 1f) : new Color(1f, .38f, .08f);
            indicator.material.SetColor("_EmissionColor", on ? new Color(.05f, .8f, 1f) * 2.5f : new Color(1f, .2f, .02f) * .8f);
        }

    }
}
