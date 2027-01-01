using System;
using UnityEngine;

public class GravityDevicePickup : MonoBehaviour
{
    public static event Action<GravityDeviceController> DeviceAcquired;

    [Header("References")]
    [SerializeField]
    private GameObject deviceHUDRoot;

    [SerializeField]
    private GameObject screenFlashRoot;

    [Header("Pickup Settings")]
    [SerializeField]
    private bool hidePickupAfterCollection = true;

    private bool collected;

    private void Awake()
    {
        // Keep the device interface hidden until pickup.
        if (deviceHUDRoot != null)
            deviceHUDRoot.SetActive(false);

        if (screenFlashRoot != null)
            screenFlashRoot.SetActive(false);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (collected)
            return;

        // Find the actual player who entered the trigger.
        FirstPersonController player =
            other.GetComponentInParent<FirstPersonController>();

        if (player == null)
            return;

        // Always retrieve the device from this exact Player.
        GravityDeviceController acquiredDevice =
            player.GetComponent<GravityDeviceController>();

        if (acquiredDevice == null)
        {
            Debug.LogError(
                "[Gravity Pickup] GravityDeviceController not found on Player!",
                player
            );

            return;
        }

        // Unlock the player's Gravity Device.
        acquiredDevice.UnlockDevice();

        // Verify that the device was successfully unlocked.
        if (!acquiredDevice.IsUnlocked)
        {
            Debug.LogError(
                "[Gravity Pickup] Device unlock failed!",
                player
            );

            return;
        }

        collected = true;

        Debug.Log(
            $"[Gravity Pickup] Device unlocked successfully! " +
            $"Player: {player.name}"
        );

        // Reveal the Gravity Device HUD.
        if (deviceHUDRoot != null)
            deviceHUDRoot.SetActive(true);

        // Enable screen transition effects.
        if (screenFlashRoot != null)
            screenFlashRoot.SetActive(true);

        Debug.Log("PLAYER HAS ACQUIRED THE GRAVITY DEVICE!");

        // Publish once, after the device state is committed and optional legacy visuals are enabled.
        DeviceAcquired?.Invoke(acquiredDevice);

        // Remove the collectible from the scene.
        if (hidePickupAfterCollection)
            gameObject.SetActive(false);
    }
}
