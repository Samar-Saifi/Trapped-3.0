using TMPro;
using UnityEngine;

public class GravityDeviceHUD : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private FirstPersonController playerController;
    [SerializeField] private GravityDeviceController gravityDevice;

    [Header("HUD Elements")]
    [SerializeField] private TMP_Text gravityStateText;
    [SerializeField] private TMP_Text deviceHintText;
    [SerializeField] private TMP_Text deviceStatusText;

    private void OnEnable()
    {
        if (playerController != null)
            playerController.GravityChanged += UpdateGravityDisplay;
    }

    private void OnDisable()
    {
        if (playerController != null)
            playerController.GravityChanged -= UpdateGravityDisplay;
    }

    private void Start()
    {
        if (playerController != null)
            UpdateGravityDisplay(playerController.Up);

        if (deviceHintText != null)
            deviceHintText.text = "[ F ] ACTIVATE GRAVITY DEVICE";

        UpdateDeviceStatus();
    }

    private void Update()
    {
        UpdateDeviceStatus();
    }

    private void UpdateGravityDisplay(Vector3 up)
    {
        if (gravityStateText == null)
            return;

        float direction = Vector3.Dot(up, Vector3.up);

        if (direction > 0.5f)
        {
            gravityStateText.text = "GRAVITY: NORMAL";
            gravityStateText.color = Color.cyan;
        }
        else if (direction < -0.5f)
        {
            gravityStateText.text = "GRAVITY: INVERTED";
            gravityStateText.color = new Color(1f, 0.55f, 0.2f);
        }
        else
        {
            gravityStateText.text = "GRAVITY: SIDEWAYS";
            gravityStateText.color = Color.yellow;
        }
    }

    private void UpdateDeviceStatus()
    {
        if (deviceStatusText == null || gravityDevice == null)
            return;

        bool ready = gravityDevice.CanActivate;

        deviceStatusText.text = ready
            ? "DEVICE READY"
            : "DEVICE UNAVAILABLE";

        deviceStatusText.color = ready
            ? Color.cyan
            : new Color(1f, 0.55f, 0.2f);
    }
}