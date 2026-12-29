using UnityEngine;
using UnityEngine.InputSystem;

namespace Survival
{
    [DisallowMultipleComponent, RequireComponent(typeof(Light))]
    public sealed class SurvivalFlashlight : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float intensity = 8f;
        [SerializeField, Min(0.1f)] private float range = 14f;
        [SerializeField, Range(5f, 90f)] private float coneAngle = 43f;
        [SerializeField, Range(0f, 0.15f)] private float smoothing = 0.035f;
        [SerializeField] private LightShadows shadows = LightShadows.Hard;

        [SerializeField, Range(0.05f, 0.95f)] private float hotspot = 0.36f;
        [SerializeField, Range(0f, 10f)] private float turnSwayDegrees = 7f;
        [SerializeField, Range(0.05f, 0.25f)] private float turnResponseSeconds = 0.125f;
        [SerializeField, Range(0f, 0.04f)] private float walkSway = 0.018f;
        [SerializeField, Range(0f, 0.05f)] private float sprintSway = 0.028f;
        [SerializeField, Range(0f, 1f)] private float sway = 0.3f;
        [SerializeField] private Transform model;
        [SerializeField] private Renderer lens;

        private Light beam;
        private MaterialPropertyBlock lensProperties;
        private bool lensActive;
        private Quaternion localAim = Quaternion.identity;
        private Camera view;
        private FirstPersonController player;
        private Vector3 previousForward;
        private Vector2 turnOffset;
        private Vector2 turnVelocity;
        private float movementAmplitude;
        private float stepRate;
        private float stepPhase;
        private PlayerInputHandler controls;
        private InventorySession[] sessions;
        private GeneratorInteractable[] generators;

        private void Awake()
        {
            beam = GetComponent<Light>();
            beam.enabled = false;
            lensProperties = new MaterialPropertyBlock();
            beam.type = LightType.Spot;
            beam.shadowNearPlane = 0.05f;
            beam.shadowBias = 0.02f;
            beam.shadowNormalBias = 0.1f;
            beam.color = new Color(1f, 0.96f, 0.88f);
            sessions = FindObjectsByType<InventorySession>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            generators = FindObjectsByType<GeneratorInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        }

        private void OnDisable()
        {
            previousForward = Vector3.zero;
            turnOffset = Vector2.zero;
            turnVelocity = Vector2.zero;
            movementAmplitude = 0f;
            stepRate = 0f;
            if (beam) beam.enabled = false;
            if (model) model.gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            if (!view || !view.isActiveAndEnabled)
            {
                view = Camera.main;
                player = view ? view.GetComponentInParent<FirstPersonController>() : null;
                previousForward = Vector3.zero;
                controls = view ? view.GetComponentInParent<PlayerInputHandler>() : null;
                if (!view)
                {
                    beam.enabled = false;
                    if (model) model.gameObject.SetActive(false);
                    return;
                }
            }

            if (Keyboard.current?.fKey.wasPressedThisFrame == true && CanToggle())
            {
                beam.enabled = !beam.enabled;
            }

            Transform cameraPose = view.transform;
            if (model) UpdateModel(cameraPose);
            if (!beam.enabled) return;

            beam.intensity = intensity;
            beam.range = range;
            beam.spotAngle = coneAngle;
            beam.innerSpotAngle = coneAngle * hotspot;
            beam.shadows = shadows;

            if (!model || !lens)
            {
                transform.SetPositionAndRotation(cameraPose.position, cameraPose.rotation);
                return;
            }

            Vector3 origin = lens.transform.position + model.forward * 0.01f;
            Vector3 offset = origin - cameraPose.position;
            int mask = controls ? ~(1 << controls.gameObject.layer) : Physics.DefaultRaycastLayers;
            // Keep the shadow frustum in front of the emitter clear of nearby walls.
            const float clearance = 0.12f;
            if (Physics.SphereCast(cameraPose.position, clearance, offset.normalized, out RaycastHit hit,
                    offset.magnitude, mask, QueryTriggerInteraction.Ignore))
                origin = cameraPose.position + offset.normalized * Mathf.Max(0f, hit.distance - 0.01f);
            else if (Physics.CheckSphere(origin, clearance, mask, QueryTriggerInteraction.Ignore))
                origin = cameraPose.position;

            // Moving the light also moves its child. Restore the camera-relative pose
            // after positioning the emitter, even when a wall shortens the offset.
            Vector3 position = model.position;
            Quaternion rotation = model.rotation;
            transform.SetPositionAndRotation(origin, rotation);
            model.SetPositionAndRotation(position, rotation);

            // Reduce glare on nearby surfaces while retaining full corridor reach.
            if (Physics.Raycast(origin, transform.forward, out RaycastHit surface, 4f, mask, QueryTriggerInteraction.Ignore))
                beam.intensity *= Mathf.Lerp(0.18f, 1f, Mathf.SmoothStep(0f, 1f, (surface.distance - 1.8f) / 2.2f));
        }

        private void UpdateModel(Transform cameraPose)
        {
            if (!model.gameObject.activeSelf) model.gameObject.SetActive(true);
            float dt = Time.deltaTime;
            float response = 1f - Mathf.Exp(-dt / 0.08f);
            Vector2 turnTarget = Vector2.zero;
            if (previousForward != Vector3.zero && dt > 0f)
            {
                Vector3 previousLocal = cameraPose.InverseTransformDirection(previousForward);
                turnTarget = Vector2.ClampMagnitude(new Vector2(-previousLocal.y, previousLocal.x)
                    * (0.5f / dt), 1f) * turnSwayDegrees;
            }
            previousForward = cameraPose.forward;
            // Critical damping reaches 95% of a step in roughly 4.74 / omega seconds.
            float omega = 4.74f / Mathf.Max(0.01f, turnResponseSeconds);
            float decay = Mathf.Exp(-omega * dt);
            Vector2 error = turnOffset - turnTarget;
            Vector2 slope = turnVelocity + omega * error;
            turnOffset = Vector2.ClampMagnitude(turnTarget + (error + slope * dt) * decay, turnSwayDegrees);
            turnVelocity = (turnVelocity - omega * slope * dt) * decay;

            float speed = 0f;
            if (player && player.IsGrounded && player.WalkSpeed > 0f)
                speed = Mathf.Clamp01(player.HorizontalSpeed / player.WalkSpeed);
            bool sprinting = player && player.IsSprinting;
            float amplitude = speed * (sprinting ? sprintSway : walkSway);
            movementAmplitude = Mathf.Lerp(movementAmplitude, amplitude, response);
            stepRate = Mathf.Lerp(stepRate, speed * (sprinting ? 10f : 7f), response);
            stepPhase = Mathf.Repeat(stepPhase + dt * stepRate, 2f * Mathf.PI);

            float phase = Time.time * 2f;
            Vector3 offset = new Vector3(0.19f, -0.115f, 0.34f);
            offset += new Vector3(Mathf.Sin(phase), Mathf.Cos(phase), 0f) * (sway * 0.005f);
            offset += new Vector3(Mathf.Sin(stepPhase), -Mathf.Cos(stepPhase * 2f) * 0.45f, 0f)
                * movementAmplitude;

            // Smooth only the small convergence angle, never the camera's world rotation.
            Quaternion target = Quaternion.LookRotation(Vector3.forward * 5f - offset, Vector3.up);
            if (!beam.enabled || !lensActive || smoothing <= 0f)
                localAim = target;
            else
                localAim = Quaternion.Slerp(localAim, target, 1f - Mathf.Exp(-Time.deltaTime / smoothing));

            Quaternion turn = Quaternion.Euler(turnOffset.x, turnOffset.y, 0f);
            model.SetPositionAndRotation(cameraPose.TransformPoint(offset), cameraPose.rotation * turn * localAim);

            if (!lens || lensActive == beam.enabled) return;
            lensActive = beam.enabled;
            lensProperties.SetColor("_BaseColor", lensActive ? new Color(1f, 0.94f, 0.76f) : new Color(0.09f, 0.12f, 0.14f));
            lens.SetPropertyBlock(lensProperties);
        }

        private bool CanToggle()
        {
            if (!controls || !controls.isActiveAndEnabled || !controls.LookEnabled ||
                Cursor.lockState != CursorLockMode.Locked || Time.timeScale <= 0f ||
                !Application.isFocused || controls.InteractPressed)
                return false;

            foreach (var session in sessions)
                if (session && session.HasModal) return false;

            foreach (var generator in generators)
                if (generator && (generator.State == GeneratorState.Repairing ||
                                  generator.State == GeneratorState.Recovery)) return false;

            return true;
        }
    }
}
