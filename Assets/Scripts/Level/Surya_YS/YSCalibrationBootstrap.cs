using UnityEngine;

namespace SuryaYS
{
    [DefaultExecutionOrder(-1000)]
    public sealed class YSCalibrationBootstrap : MonoBehaviour
    {
        [SerializeField] private GameObject core;
        [SerializeField] private Canvas popupCanvas;

        private void Start()
        {
            // GameManager clears its Canvas on sceneLoaded. Initialize after that event.
            core.SetActive(true);
            // The popup manager reads GameManager.Instance in Awake.
            popupCanvas.gameObject.SetActive(true);
        }
    }
}
