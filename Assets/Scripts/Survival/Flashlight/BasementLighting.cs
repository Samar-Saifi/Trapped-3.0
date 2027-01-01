using UnityEngine;

namespace Survival
{
    public sealed class BasementLighting : MonoBehaviour
    {
        [SerializeField] private GeneratorObjectiveTracker objectives;
        [SerializeField] private Light[] poweredLights;

        [SerializeField] private Color emergencyAmbient = new Color(0.2f, 0.22f, 0.25f);

        private UnityEngine.Rendering.AmbientMode previousMode;
        private Color previousAmbient;
        private float previousReflection;

        private void OnEnable()
        {
            previousMode = RenderSettings.ambientMode;
            previousAmbient = RenderSettings.ambientLight;
            previousReflection = RenderSettings.reflectionIntensity;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = emergencyAmbient;
            RenderSettings.reflectionIntensity = 0.08f;
            if (objectives) objectives.AllGeneratorsCompleted += Restore;
            SetPowered(objectives && objectives.RequiredCount == 3 && objectives.IsComplete);
        }

        private void Start()
        {
            // The tracker may initialize after this component.
            if (objectives && objectives.IsComplete) Restore(objectives);
        }

        private void OnDisable()
        {
            if (objectives) objectives.AllGeneratorsCompleted -= Restore;
            SetPowered(false);
            RenderSettings.ambientLight = previousAmbient;
            RenderSettings.ambientMode = previousMode;
            RenderSettings.reflectionIntensity = previousReflection;
        }

        private void Restore(GeneratorObjectiveTracker tracker)
        {
            SetPowered(tracker.RequiredCount == 3 && tracker.IsComplete);
        }

        private void SetPowered(bool powered)
        {
            foreach (var light in poweredLights)
                if (light) light.enabled = powered;
        }
    }
}
