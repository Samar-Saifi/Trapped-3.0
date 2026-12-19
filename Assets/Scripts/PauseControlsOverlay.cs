using TMPro;
using UnityEngine;

namespace Trapped.Gameplay
{
    public class PauseControlsOverlay : MonoBehaviour
    {
        public GameObject overlayRoot;
        public TMP_Text controlsText;

        const string ControlsText =
            "CONTROLS\n\n" +
            "WASD          Move\n" +
            "Mouse         Look Around\n" +
            "E             Interact\n" +
            "Right Mouse   Viewfinder\n" +
            "Left Mouse    Place Photograph\n" +
            "Q / F         Rotate Photograph\n" +
            "T             Reset Rotation\n" +
            "Tab           Switch Photograph\n" +
            "H             Hint\n" +
            "Esc           Pause / Unpause";

        public void SetPaused(bool paused)
        {
            if (overlayRoot != null)
                overlayRoot.SetActive(paused);
            if (paused && controlsText != null)
                controlsText.text = ControlsText;
        }
    }
}
