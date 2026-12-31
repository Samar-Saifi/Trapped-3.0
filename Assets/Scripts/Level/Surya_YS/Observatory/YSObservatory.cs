using UnityEngine;

namespace SuryaYS
{
    public sealed class YSObservatory : MonoBehaviour
    {
        [SerializeField] private Transform source, mirrorA, mirrorB, mirrorC, receiver;
        [SerializeField] private YSSwitch lockB, powerC;
        [SerializeField] private YSGate exit;
        [SerializeField] private LineRenderer beam;
        [SerializeField] private Renderer receiverLight;
        [SerializeField] private Material cyan, amber;
        [SerializeField] private Light glow;
        private int a, c;

        public string Instruction => a != 1 ? "Ceiling relay A / Turn toward B"
            : !lockB.Satisfied ? "Pull B to the right wall / Lock the carriage"
            : !powerC.Satisfied ? "Restore floor gravity / Dock the core and power C"
            : c != 1 ? "Turn C toward the central receiver" : "Transmission restored / Enter the escape route";

        public void Turn(bool first, FirstPersonController player)
        {
            if (!player.IsGrounded || player.Up != (first ? Vector3.down : Vector3.up))
                return;
            if (first)
                a = (a + 1) % 3;
            else if (powerC.Satisfied)
                c = (c + 1) % 3;
        }

        public void ResetMirrors()
        {
            a = c = 0;
            Refresh();
        }

        private void LateUpdate() => Refresh();

        private void Refresh()
        {
            Vector3 start = source.position;
            Vector3 pa = mirrorA.position;
            Vector3 pb = mirrorB.position;
            Vector3 pc = mirrorC.position;
            Vector3 end = receiver.position;
            Vector3 outA = a == 1 ? pb : pa + (a == 0 ? Vector3.right : Vector3.forward) * 5f;
            Vector3 outC = c == 1 ? end : pc + (c == 0 ? Vector3.left : Vector3.back) * 5f;
            mirrorA.rotation = Quaternion.LookRotation((start - pa).normalized + (outA - pa).normalized);
            mirrorC.rotation = Quaternion.LookRotation((pb - pc).normalized + (outC - pc).normalized);
            mirrorB.rotation = Quaternion.LookRotation((pa - pb).normalized + (pc - pb).normalized);

            beam.positionCount = 2;
            beam.SetPosition(0, start);
            beam.SetPosition(1, pa);
            Append(outA);
            if (a == 1 && lockB.Satisfied)
            {
                Append(pc);
                if (powerC.Satisfied)
                    Append(outC);
            }

            bool connected = a == 1 && lockB.Satisfied && powerC.Satisfied && c == 1;
            exit.SetTransmission(connected);
            receiverLight.sharedMaterial = connected ? cyan : amber;
            glow.enabled = connected;
        }

        private void Append(Vector3 point)
        {
            beam.positionCount++;
            beam.SetPosition(beam.positionCount - 1, point);
        }
    }
}
