
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody))]
public class PickupObject : MonoBehaviour, IInteractable
{
    [Header("Holding Position")]
    [SerializeField] private float holdDistance = 2f;
    [SerializeField] private float verticalOffset = -0.25f;

    [Header("Following")]
    [SerializeField] private float followSpeed = 20f;
    [SerializeField] private float rotationSpeed = 15f;

    private Rigidbody rb;
    private Interactor currentInteractor;

    private bool isHeld;
    private bool originalKinematic;
    private bool originalGravity;
    private bool originalCollision;

    public string InteractionPrompt => "Pick up";

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
    }

    private void Update()
    {
        if (!isHeld) return;

        // Drop without needing to look at the object.
        if (Keyboard.current != null &&
            Keyboard.current.eKey.wasPressedThisFrame)
        {
            Drop();
        }
    }

    public bool CanInteract(Interactor interactor)
    {
        return !isHeld && interactor != null;
    }

    public void Interact(Interactor interactor)
    {
        if (!isHeld)
            Pickup(interactor);
    }

    private void Pickup(Interactor interactor)
    {
        currentInteractor = interactor;
        isHeld = true;

        originalKinematic = rb.isKinematic;
        originalGravity = rb.useGravity;
        originalCollision = rb.detectCollisions;

        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;

        rb.isKinematic = true;
        rb.useGravity = false;
        rb.detectCollisions = false;
    }

    private void Drop()
    {
        if (!isHeld) return;

        isHeld = false;

        rb.isKinematic = originalKinematic;
        rb.useGravity = originalGravity;
        rb.detectCollisions = originalCollision;

        currentInteractor = null;
    }

    private void FixedUpdate()
    {
        if (!isHeld || currentInteractor == null)
            return;

        Transform cam = currentInteractor.transform;

        Vector3 targetPosition =
            cam.position +
            cam.forward * holdDistance +
            cam.up * verticalOffset;

        rb.MovePosition(Vector3.Lerp(
            rb.position,
            targetPosition,
            followSpeed * Time.fixedDeltaTime
        ));

        rb.MoveRotation(Quaternion.Slerp(
            rb.rotation,
            cam.rotation,
            rotationSpeed * Time.fixedDeltaTime
        ));
    }

    private void OnDisable()
    {
        if (isHeld)
            Drop();
    }
}
