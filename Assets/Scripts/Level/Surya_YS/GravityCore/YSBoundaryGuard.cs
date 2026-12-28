using UnityEngine;

namespace SuryaYS
{
    [DefaultExecutionOrder(80)]
    [RequireComponent(typeof(FirstPersonController), typeof(CapsuleCollider), typeof(Rigidbody))]
    public sealed class YSBoundaryGuard : MonoBehaviour
    {
        [SerializeField] private Camera view;
        [SerializeField] private Transform calibrationSpawn;
        [SerializeField] private Transform coreSpawn;
        [SerializeField] private YSGravityCore reactor;
        [SerializeField] private Bounds[] rooms;
        [SerializeField] private Bounds[] hazards;
        [SerializeField] private YSGate[] gates;
        [SerializeField] private Transform containmentSpawn;

        private readonly Collider[] nearby = new Collider[24];
        private FirstPersonController player;
        private CapsuleCollider capsule;
        private Rigidbody body;
        private bool recovering;
        private Transform checkpoint;
        private bool checkLanding;
        private int deepContacts;

        private void Awake()
        {
            player = GetComponent<FirstPersonController>();
            capsule = GetComponent<CapsuleCollider>();
            body = GetComponent<Rigidbody>();
        }

        private void OnEnable() => player.GravityChanged += OnGravityChanged;
        private void OnDisable() => player.GravityChanged -= OnGravityChanged;

        private void OnGravityChanged(Vector3 up)
        {
            checkLanding = Mathf.Max(Mathf.Abs(up.x), Mathf.Abs(up.y), Mathf.Abs(up.z)) < 0.9999f;
            // The shared controller rotates about the center, which can put a capsule end inside a wall.
            ResolvePenetration();
        }

        private void FixedUpdate()
        {
            if (player.ScriptedMoveActive || GameManager.Instance == null)
                return;

            Vector3 center = body.position + body.rotation * capsule.center;
            if (!InsideChamber(center) || InHazard(center) || BehindLockedGate(center.z))
                recovering = true;

            if (recovering)
            {
                if (player.Up != Vector3.up)
                {
                    if (!player.CanFlipGravity)
                        return;
                    player.SetGravityUp(Vector3.up);
                    if (player.Up != Vector3.up)
                        return;
                }

                GameManager.Instance.AddCheckpoint(checkpoint != null ? checkpoint : calibrationSpawn);
                GameManager.Instance.Respawn();
                deepContacts = 0;
                recovering = false;
                return;
            }

            UpdateCheckpoint(center.z);
            if (checkLanding && player.CanFlipGravity)
                AlignToSupportingFace(center);

            // Only recover if a real overlap survives several physics steps.
            deepContacts = ResolvePenetration() > 0.08f ? deepContacts + 1 : 0;
            if (deepContacts >= 8)
                recovering = true;
        }

        private bool InHazard(Vector3 center)
        {
            foreach (Bounds hazard in hazards)
                if (hazard.Contains(center))
                    return true;
            return false;
        }

        private bool BehindLockedGate(float z)
        {
            foreach (YSGate gate in gates)
                if (z > gate.Plane && !gate.Open)
                    return true;
            return z > reactor.ExitPlane && !reactor.Completed;
        }

        private void UpdateCheckpoint(float z)
        {
            Transform safe = calibrationSpawn;
            if (z >= coreSpawn.position.z)
                safe = coreSpawn;
            if (z > reactor.ExitPlane)
                safe = containmentSpawn;
            foreach (YSGate gate in gates)
                if (gate.Open && gate.Checkpoint != null && z > gate.Plane &&
                    gate.Checkpoint.position.z > safe.position.z)
                    safe = gate.Checkpoint;
            if (safe == checkpoint)
                return;
            checkpoint = safe;
            GameManager.Instance.AddCheckpoint(checkpoint);
        }

        private void AlignToSupportingFace(Vector3 center)
        {
            if (!Physics.SphereCast(center, capsule.radius * 0.9f, -player.Up, out RaycastHit hit,
                capsule.height * 0.5f - capsule.radius * 0.9f + 0.1f, player.GroundMask,
                QueryTriggerInteraction.Ignore))
                return;

            // Only correct oblique gravity on a solid, axis-aligned landing face.
            Vector3 normal = hit.normal;
            if (hit.collider is not BoxCollider || hit.rigidbody != null ||
                Mathf.Max(Mathf.Abs(normal.x), Mathf.Abs(normal.y), Mathf.Abs(normal.z)) < 0.9999f ||
                Vector3.Dot(normal, player.Up) < 0.55f)
                return;

            checkLanding = false;
            player.SetGravityUp(normal);
        }

        private bool InsideChamber(Vector3 center)
        {
            foreach (Bounds room in rooms)
                if (room.Contains(center))
                    return true;
            return false;
        }

        private float ResolvePenetration()
        {
            if (body.isKinematic)
                return 0f;

            Vector3 position = body.position;
            Quaternion rotation = body.rotation;
            Vector3 axis = rotation * Vector3.up;
            float half = capsule.height * 0.5f - capsule.radius;
            Vector3 center = position + rotation * capsule.center;
            float worst = 0f;
            // Re-query at the corrected position so a corner cannot alternate between stale contacts.
            for (int pass = 0; pass < 3; pass++)
            {
                int count = Physics.OverlapCapsuleNonAlloc(center - axis * half, center + axis * half,
                    capsule.radius, nearby, player.GroundMask, QueryTriggerInteraction.Ignore);
                Vector3 previous = position;
                for (int i = 0; i < count; i++)
                {
                    Collider other = nearby[i];
                    if (other.attachedRigidbody != null || other.transform.IsChildOf(transform))
                        continue;

                    if (Physics.ComputePenetration(capsule, position, rotation, other,
                        other.transform.position, other.transform.rotation, out Vector3 direction, out float depth)
                        && depth > 0.005f)
                    {
                        worst = Mathf.Max(worst, depth);
                        position += direction * (depth + 0.002f);
                    }
                }
                if (previous == position)
                    break;
                center = position + rotation * capsule.center;
            }

            if (position != body.position)
            {
                body.position = position;
                transform.position = position;
                Physics.SyncTransforms();
            }
            return worst;
        }

        private void LateUpdate()
        {
            // Keep the entire near plane clear during the shared camera's smoothed rotation.
            Vector3 origin = player.CapsuleCenter;
            Vector3 offset = view.transform.position - origin;
            float distance = offset.magnitude;
            if (distance < 0.001f)
                return;

            float halfHeight = view.nearClipPlane * Mathf.Tan(view.fieldOfView * Mathf.Deg2Rad * 0.5f);
            float radius = Mathf.Sqrt(view.nearClipPlane * view.nearClipPlane +
                halfHeight * halfHeight * (1f + view.aspect * view.aspect)) + 0.015f;
            if (Physics.SphereCast(origin, radius, offset / distance, out RaycastHit hit,
                distance, player.GroundMask, QueryTriggerInteraction.Ignore))
                view.transform.position = origin + offset.normalized * Mathf.Max(0f, hit.distance - 0.005f);
        }
    }
}
