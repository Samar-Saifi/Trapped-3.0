
using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
public class FirstPersonController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] PlayerInputHandler inputHandler;

    [Header("Movement")]
    [SerializeField] float moveSpeed = 5f;

    [Header("Jump")]
    [SerializeField] float jumpHeight = 1.5f;
    [SerializeField] float gravity = -20f;

    [Header("Ground Check")]
    [SerializeField] LayerMask groundMask = ~0;
    [SerializeField] float groundCheckDistance = 0.15f;

    Rigidbody rb;
    CapsuleCollider col;

    bool isGrounded;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        col = GetComponent<CapsuleCollider>();

        if (!inputHandler)
            inputHandler = GetComponent<PlayerInputHandler>();

        rb.useGravity = false;
        rb.constraints = RigidbodyConstraints.FreezeRotation;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
    }

    void FixedUpdate()
    {
        CheckGround();
        Move();
        Jump();
        ApplyGravity();
    }

    void CheckGround()
    {
        float radius = col.radius * 0.9f;

        Vector3 origin = transform.position + Vector3.up * radius;

        isGrounded = Physics.SphereCast(
            origin,
            radius,
            Vector3.down,
            out _,
            col.bounds.extents.y - radius + groundCheckDistance,
            groundMask,
            QueryTriggerInteraction.Ignore
        );
    }

    void Move()
    {
        Vector2 input = inputHandler.Move;

        Vector3 direction =
            transform.forward * input.y +
            transform.right * input.x;

        direction = Vector3.ClampMagnitude(direction, 1f);

        Vector3 velocity = GetVelocity();

        velocity.x = direction.x * moveSpeed;
        velocity.z = direction.z * moveSpeed;

        SetVelocity(velocity);
    }

    void Jump()
    {
        if (isGrounded && inputHandler.JumpPressed)
        {
            Vector3 velocity = GetVelocity();

            velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);

            SetVelocity(velocity);
            isGrounded = false;
        }
    }

    void ApplyGravity()
    {
        Vector3 velocity = GetVelocity();

        if (!isGrounded)
            velocity.y += gravity * Time.fixedDeltaTime;
        else if (velocity.y < 0f)
            velocity.y = -1f;

        SetVelocity(velocity);
    }

    public void AddYaw(float degrees)
    {
        transform.Rotate(Vector3.up, degrees);
    }

    Vector3 GetVelocity()
    {
        return rb.linearVelocity;
    }

    void SetVelocity(Vector3 velocity)
    {
        rb.linearVelocity = velocity;

    }
}
