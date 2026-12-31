using UnityEngine;

namespace SuryaP4
{
    public sealed class P4EchoAlignmentPuzzle : MonoBehaviour
    {
        [SerializeField] private int[] target = { 1, 2, 3 };
        [SerializeField] private P4EchoRing[] rings = new P4EchoRing[3];
        [SerializeField] private Renderer beam;
        [SerializeField] private Renderer[] confirmations = new Renderer[3];
        [SerializeField] private Renderer rightWallConduit;
        private readonly int[] states = new int[3];
        private bool rightWallConduitActivated;
        public bool Solved { get; private set; }

        private void Awake() => Refresh();

        public void Configure(P4EchoRing[] ringControls, int[] solution, Renderer energyBeam, Renderer[] lamps)
        {
            rings = ringControls; target = solution; beam = energyBeam; confirmations = lamps;
            for (int i = 0; i < rings.Length; i++) if (rings[i] != null) rings[i].Configure(this, i, Vector3.left);
            Refresh();
        }

        public void SetRightWallConduit(Renderer conduit)
        {
            rightWallConduit = conduit;
            Refresh();
        }

        public int State(int index) => index >= 0 && index < states.Length ? states[index] : 0;
        public int Target(int index) => index >= 0 && index < target.Length ? target[index] : 0;

        public void Rotate(int index)
        {
            if (index < 0 || index >= states.Length) return;
            states[index] = (states[index] + 1) % 4;
            Refresh();
            P4HUDController.Find()?.ShowEchoHint(index, states[index], target[index]);
        }

        public void ResetPuzzle()
        {
            for (int i = 0; i < states.Length; i++) states[i] = 0;
            Refresh(); P4HUDController.Find()?.Notify("ECHO RINGS REALIGNED TO START");
        }

        private void Refresh()
        {
            bool all = true;
            for (int i = 0; i < states.Length; i++)
            {
                bool aligned = i < target.Length && states[i] == target[i];
                all &= aligned;
                if (i < confirmations.Length && confirmations[i] != null)
                {
                    confirmations[i].material.color = aligned ? Color.cyan : new Color(1f, .38f, .08f);
                    confirmations[i].material.SetColor("_EmissionColor", aligned ? Color.cyan * 2.3f : new Color(1f, .2f, .02f));
                }
            }
            Solved = all;
            if (all) rightWallConduitActivated = true;
            if (beam != null)
            {
                beam.material.color = all ? Color.cyan : new Color(.12f, .18f, .22f);
                beam.material.SetColor("_EmissionColor", all ? Color.cyan * 3f : Color.black);
            }
            if (rightWallConduit != null)
            {
                Color conduitColor = rightWallConduitActivated ? Color.cyan : new Color(.12f, .18f, .22f);
                rightWallConduit.material.color = conduitColor;
                rightWallConduit.material.SetColor("_EmissionColor", rightWallConduitActivated ? Color.cyan * 3f : Color.black);
            }
            if (all) P4HUDController.Find()?.Notify("ECHO ALIGNMENT CONFIRMED — STABILIZER UNLOCKED");
        }
    }
}
