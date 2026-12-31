using System.Collections;
using UnityEngine;

namespace SuryaP4
{
    public sealed class P4ReactorController : MonoBehaviour
    {
        [SerializeField] private Transform[] rings = new Transform[4];
        [SerializeField] private Renderer core;
        [SerializeField] private Light reactorLight;
        [SerializeField] private Transform exitDoor;
        [SerializeField] private Renderer[] conduits = new Renderer[4];
        [SerializeField] private AudioClip startupClip;
        private bool syncing;
        private bool powered;
        private Vector3 doorClosed;
        public bool Powered => powered;

        private void Awake()
        {
            if (exitDoor != null) doorClosed = exitDoor.localPosition;
            RefreshPartial(0);
        }

        public void Configure(Transform[] ringTransforms, Renderer energyCore, Light glow, Transform door, Renderer[] energyConduits)
        {
            rings = ringTransforms; core = energyCore; reactorLight = glow; exitDoor = door; conduits = energyConduits;
            if (exitDoor != null) doorClosed = exitDoor.localPosition;
            RefreshPartial(0);
        }

        public void SetClip(AudioClip clip) => startupClip = clip;
        public void RefreshPartial(int count)
        {
            for (int i = 0; i < conduits.Length; i++) SetEmission(conduits[i], i < count ? Color.cyan : new Color(.18f, .1f, .04f));
            if (core != null) SetEmission(core, count > 0 ? Color.Lerp(new Color(.04f, .16f, .19f), Color.cyan, count / 4f) : new Color(.24f, .5f, .62f));
            if (reactorLight != null) { reactorLight.color = count > 0 ? Color.cyan : new Color(.24f, .5f, .62f); reactorLight.intensity = 1.15f + count * .65f; }
            if (rings != null) for (int i = 0; i < rings.Length; i++) if (rings[i] != null) rings[i].localRotation = Quaternion.Euler(0, 0, count >= i + 1 ? 18f : 0f);
        }

        public void BeginSynchronization()
        {
            if (syncing || powered) return;
            syncing = true; StartCoroutine(Synchronize());
        }

        private IEnumerator Synchronize()
        {
            P4HUDController.Find()?.Notify("ALL FOUR STABILIZERS ONLINE — SYNCHRONIZING", 4f);
            for (float t = 0; t < 4.2f; t += Time.deltaTime)
            {
                float progress = Mathf.Clamp01(t / 4.2f);
                for (int i = 0; i < rings.Length; i++) if (rings[i] != null) rings[i].Rotate(Vector3.up, (22f + i * 13f) * Time.deltaTime, Space.Self);
                if (reactorLight != null) reactorLight.intensity = 2f + Mathf.PingPong(t * 2.2f, 5f) + progress * 3f;
                if (core != null) SetEmission(core, Color.Lerp(new Color(.15f, .65f, .8f), Color.cyan, .55f + .45f * Mathf.Sin(t * 4f)) * 1.7f);
                yield return null;
            }
            powered = true;
            RefreshPartial(4);
            if (core != null) SetEmission(core, Color.cyan * 3.5f);
            if (reactorLight != null) reactorLight.intensity = 8f;
            if (startupClip != null) AudioSource.PlayClipAtPoint(startupClip, transform.position, .65f);
            P4HUDController.Find()?.Notify("MERIDIAN ENGINE RESTORED", 4f);
            if (exitDoor != null) StartCoroutine(OpenDoor());
        }

        private IEnumerator OpenDoor()
        {
            Vector3 start = exitDoor.localPosition; Vector3 end = doorClosed + Vector3.up * 9f;
            for (float t = 0; t < 2.8f; t += Time.deltaTime) { float u = Mathf.SmoothStep(0, 1, t / 2.8f); exitDoor.localPosition = Vector3.Lerp(start, end, u); yield return null; }
            exitDoor.localPosition = end;
        }

        private static void SetEmission(Renderer renderer, Color color)
        {
            if (renderer == null) return;
            renderer.material.color = color;
            renderer.material.SetColor("_EmissionColor", color);
        }
    }
}
