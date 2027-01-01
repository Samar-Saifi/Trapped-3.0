using UnityEngine;

/// <summary>Completes Level 1 only after the reactor and existing ceiling switch have both completed.</summary>
public sealed class LevelExitCompletionTrigger : MonoBehaviour
{
    private GravityCalibrationSequence sequence;
    private bool completed;

    public void Initialize(GravityCalibrationSequence owner) => sequence=owner;

    private void OnTriggerEnter(Collider other) => TryComplete(other);
    private void OnTriggerStay(Collider other) => TryComplete(other);

    private void TryComplete(Collider other)
    {
        if(completed || sequence==null || !sequence.CanCompleteLevel) return;
        if(other.GetComponentInParent<FirstPersonController>()==null) return;
        completed=true;
        sequence.CompleteLevelAtExit();
    }
}
