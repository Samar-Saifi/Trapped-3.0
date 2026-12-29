using UnityEngine;

public class GravityDeviceOrbit : MonoBehaviour
{
    [Header("Ring References")]
    [SerializeField] private Transform ringA;
    [SerializeField] private Transform ringB;

    [Header("Rotation Speeds")]
    [SerializeField] private float ringASpeed = 35f;
    [SerializeField] private float ringBSpeed = 25f;

    private void Update()
    {
        if (ringA != null)
        {
            // Ring A rotates around the world Y axis.
            ringA.Rotate(
                Vector3.up * ringASpeed * Time.deltaTime,
                Space.World
            );
        }

        if (ringB != null)
        {
            // Ring B rotates around the world X axis.
            ringB.Rotate(
                Vector3.right * ringBSpeed * Time.deltaTime,
                Space.World
            );
        }
    }
}