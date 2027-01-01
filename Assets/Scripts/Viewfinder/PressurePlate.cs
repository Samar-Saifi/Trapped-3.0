using UnityEngine;

public class PressurePlate : MonoBehaviour
{
    [Header("Door")]
    [SerializeField] private Transform door;
    [SerializeField] private Vector3 openOffset = new Vector3(3f, 0f, 0f);
    [SerializeField] private float openSpeed = 3f;

    private Vector3 closedPosition;
    private Vector3 openPosition;
    private bool isPressed;

    private int objectsOnPlate;

    private void Start()
    {
        closedPosition = door.position;
        openPosition = closedPosition + openOffset;
    }

    private void Update()
    {
        Vector3 target = isPressed ? openPosition : closedPosition;

        door.position = Vector3.Lerp(
            door.position,
            target,
            openSpeed * Time.deltaTime
        );
    }

    private void OnTriggerEnter(Collider other)
    {
        objectsOnPlate++;
        isPressed = true;
    }

    private void OnTriggerExit(Collider other)
    {
        objectsOnPlate = Mathf.Max(0, objectsOnPlate - 1);
        isPressed = objectsOnPlate > 0;
    }
    
    
    private void OnDrawGizmos()
    {
        if (door == null) return;

        Vector3 closedPos = Application.isPlaying
            ? closedPosition
            : door.position;

        Vector3 openPos = closedPos + openOffset;

        Gizmos.color = Color.green;
        Gizmos.DrawWireCube(
            openPos,
            door.localScale
        );

        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(closedPos, openPos);

        Gizmos.color = Color.red;
        Gizmos.DrawWireCube(
            closedPos,
            door.localScale
        );
    }
}