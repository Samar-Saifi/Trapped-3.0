using UnityEngine;

namespace Survival.Fuses
{
    [RequireComponent(typeof(FuseChargingStation))]
    public sealed class FuseChargingDisplay : MonoBehaviour
    {
        [SerializeField] private GameObject cartridge;
        [SerializeField] private Renderer indicator;
        [SerializeField] private Transform fill;
        [SerializeField] private Material offline;
        [SerializeField] private Material ready;
        [SerializeField] private Material charging;
        [SerializeField] private Material paused;
        [SerializeField] private Material complete;
        private FuseChargingStation station;

        private void OnEnable()
        {
            station = GetComponent<FuseChargingStation>();
            station.StateChanged += Show;
            Show(station, station.State);
        }

        private void OnDisable() => station.StateChanged -= Show;

        private void Show(FuseChargingStation source, ChargingState state)
        {
            cartridge.SetActive(source.HasFuse);
            indicator.sharedMaterial = state switch
            {
                ChargingState.Ready => ready,
                ChargingState.Charging => charging,
                ChargingState.Paused => paused,
                ChargingState.Complete => complete,
                _ => offline
            };
            UpdateBar();
        }

        private void LateUpdate()
        {
            if (station.IsCharging) UpdateBar();
        }

        private void UpdateBar()
        {
            float width = 0.4f * station.Progress;
            fill.gameObject.SetActive(width > 0f);
            fill.localScale = new Vector3(width, 0.04f, 0.02f);
            // Viewed from local +Z, the left edge is at positive X.
            fill.localPosition = new Vector3(0.2f - width / 2f, -0.31f, 0.11f);
        }
    }
}
