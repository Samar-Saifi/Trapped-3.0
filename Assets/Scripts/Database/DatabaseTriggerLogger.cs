using UnityEngine;

[RequireComponent(typeof(Collider))]
public class DatabaseTriggerLogger : MonoBehaviour
{
    [SerializeField] private string columnName = "Checkpoint_1";
    [SerializeField] private bool includeTimestamp = true;
    [Tooltip("Leave empty to use DatabaseManager's default entry value.")]
    [SerializeField] private string customValue = "";
    [SerializeField] private bool triggerOnce = true;

    private bool hasTriggered;

    private void Awake()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (triggerOnce && hasTriggered) return;
        if (other.GetComponentInParent<FirstPersonController>() == null) return;
        if (DatabaseManager.Instance == null) return;

        hasTriggered = true;

        if (string.IsNullOrEmpty(customValue))
            DatabaseManager.Instance.LogEntry(columnName, includeTimestamp);
        else
            DatabaseManager.Instance.LogEntry(columnName, customValue, includeTimestamp);
    }

    public void ResetTrigger() => hasTriggered = false;
}
