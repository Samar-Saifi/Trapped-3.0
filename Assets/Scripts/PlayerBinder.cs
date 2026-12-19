using System.Reflection;
using UnityEngine;

namespace Trapped.Gameplay
{
    public class PlayerBinder : MonoBehaviour
    {
        public Transform spawnPoint;
        public GameObject fallbackPlayerPrefab;
        public Light optionalPrefabDirectionalLight;

        static readonly FieldInfo SprintField =
            typeof(FirstPersonController).GetField("enableSprint", BindingFlags.NonPublic | BindingFlags.Instance);
        static readonly FieldInfo FovField =
            typeof(PlayerCameraController).GetField("enableFOVChange", BindingFlags.NonPublic | BindingFlags.Instance);

        public FirstPersonController Controller { get; private set; }
        public PlayerInputHandler InputHandler { get; private set; }
        public PlayerCameraController CameraController { get; private set; }
        public Camera PlayerCamera { get; private set; }

        public bool ResolveOrSpawnPlayer()
        {
            FirstPersonController existing = FindAnyObjectByType<FirstPersonController>();
            if (existing == null && fallbackPlayerPrefab != null)
            {
                Vector3 pos = spawnPoint != null ? spawnPoint.position : transform.position;
                Quaternion rot = spawnPoint != null ? spawnPoint.rotation : transform.rotation;
                GameObject spawned = Instantiate(fallbackPlayerPrefab, pos, rot);
                spawned.name = "Player";
                existing = spawned.GetComponent<FirstPersonController>();
            }

            if (existing == null) return false;

            Controller = existing;
            InputHandler = existing.GetComponent<PlayerInputHandler>();
            CameraController = existing.GetComponentInChildren<PlayerCameraController>(true);
            PlayerCamera = existing.GetComponentInChildren<Camera>(true);

            DisableSprintInstance(Controller, CameraController);
            PlaceAtSpawn();
            ResolveDirectionalLightConflict();
            return Controller != null && PlayerCamera != null;
        }

        public void PlaceAtSpawn()
        {
            if (Controller == null || spawnPoint == null) return;
            Controller.transform.position = spawnPoint.position;
            Controller.transform.rotation = Quaternion.Euler(0f, spawnPoint.eulerAngles.y, 0f);
            if (Application.isPlaying)
            {
                Controller.SetFeetPosition(spawnPoint.position);
                Controller.SetHorizontalVelocity(Vector3.zero);
                Controller.SetVerticalVelocity(0f);
            }
            Physics.SyncTransforms();
        }

        public void SetControlsActive(bool active)
        {
            if (InputHandler != null) InputHandler.enabled = active;
            if (Controller != null) Controller.enabled = active;
            if (CameraController != null) CameraController.enabled = active;
            Cursor.lockState = active ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !active;
        }

        static void DisableSprintInstance(FirstPersonController fps, PlayerCameraController cam)
        {
            if (fps != null && SprintField != null)
                SprintField.SetValue(fps, false);
            if (cam != null && FovField != null)
                FovField.SetValue(cam, false);
        }

        void ResolveDirectionalLightConflict()
        {
            if (optionalPrefabDirectionalLight == null) return;
            Light[] lights = FindObjectsByType<Light>();
            bool externalDirectionalExists = false;
            for (int i = 0; i < lights.Length; i++)
            {
                Light l = lights[i];
                if (l != optionalPrefabDirectionalLight && l.enabled && l.type == LightType.Directional)
                {
                    externalDirectionalExists = true;
                    break;
                }
            }
            optionalPrefabDirectionalLight.gameObject.SetActive(!externalDirectionalExists);
            if (!externalDirectionalExists)
            {
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.50f, 0.54f, 0.62f, 1f);
            }
        }
    }
}
