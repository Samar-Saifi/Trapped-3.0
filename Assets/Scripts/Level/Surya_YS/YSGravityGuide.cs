using UnityEngine;
using UnityEngine.InputSystem;

namespace SuryaYS
{
    public sealed class YSGravityGuide : MonoBehaviour
    {
        [SerializeField] private GravityDeviceController device;
        [SerializeField] private GameObject panel;

        private InputAction toggle;

        private void Awake()
        {
            toggle = new InputAction("Gravity guide", InputActionType.Button, "<Keyboard>/h");
        }

        private void OnEnable()
        {
            panel.SetActive(false);
            toggle.Enable();
        }

        private void Update()
        {
            if (device.IsUnlocked && !GameManager.Instance.IsPaused && toggle.WasPressedThisFrame())
                panel.SetActive(!panel.activeSelf);
        }

        private void OnDisable()
        {
            toggle.Disable();
            panel.SetActive(false);
        }

        private void OnDestroy()
        {
            toggle.Dispose();
        }
    }
}
