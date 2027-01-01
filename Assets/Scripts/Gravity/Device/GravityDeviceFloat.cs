using UnityEngine;

public class GravityDeviceFloat : MonoBehaviour
{
    [Header("Floating Settings")]
    [SerializeField] private float floatAmplitude = 0.12f;
    [SerializeField] private float floatFrequency = 1.2f;

    private Vector3 startPosition;

    private void Start()
    {
        startPosition = transform.localPosition;
    }

    private void Update()
    {
        float offset = Mathf.Sin(
            Time.time * floatFrequency
        ) * floatAmplitude;

        transform.localPosition = startPosition +
                                  Vector3.up * offset;
    }
}