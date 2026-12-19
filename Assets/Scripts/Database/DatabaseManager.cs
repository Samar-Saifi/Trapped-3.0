using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

public class DatabaseManager : MonoBehaviour
{
    public static DatabaseManager Instance { get; private set; }

    [Header("Google Sheets")]
    [SerializeField] private string webAppUrl = "";
    [SerializeField] private string sheetTabName = "Logs";
    [SerializeField] private string keyColumnName = "TeamID";
    [SerializeField] private string teamNameColumn = "TeamName";

    [Header("Formatting")]
    [SerializeField] private string defaultEntryValue = "Logged";
    [SerializeField] private string timestampFormat = "yyyy-MM-dd HH:mm:ss";

    public string CurrentTeamId { get; private set; }
    public string CurrentTeamName { get; private set; }

    private readonly Queue<Payload> queue = new Queue<Payload>();
    private bool isSending;

    [Serializable]
    private class Entry
    {
        public string columnName;
        public string value;
    }

    [Serializable]
    private class Payload
    {
        public string sheetName;
        public string keyColumn;
        public string rowKey;
        public List<Entry> entries = new List<Entry>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void StartSession(string teamId, string teamName)
    {
        CurrentTeamId = string.IsNullOrWhiteSpace(teamId)
            ? $"TEAM-{DateTime.Now:yyyyMMdd-HHmmss}"
            : teamId.Trim();
        CurrentTeamName = teamName?.Trim() ?? string.Empty;

        var entries = new List<Entry>();
        if (!string.IsNullOrEmpty(CurrentTeamName))
            entries.Add(new Entry { columnName = teamNameColumn, value = CurrentTeamName });

        Enqueue(entries);
    }

    public void SetSheetTab(string tabName)
    {
        if (!string.IsNullOrWhiteSpace(tabName))
            sheetTabName = tabName.Trim();
    }

    public void LogEntry(string columnName, bool includeTimestamp = false)
    {
        LogEntry(columnName, defaultEntryValue, includeTimestamp);
    }

    public void LogEntry(string columnName, string value, bool includeTimestamp = false)
    {
        if (string.IsNullOrWhiteSpace(columnName)) return;

        string text = value ?? string.Empty;
        if (includeTimestamp)
        {
            string stamp = DateTime.Now.ToString(timestampFormat, CultureInfo.InvariantCulture);
            text = string.IsNullOrEmpty(text) ? stamp : $"{text} [{stamp}]";
        }

        Enqueue(new List<Entry>
        {
            new Entry { columnName = columnName.Trim(), value = text }
        });
    }

    private void Enqueue(List<Entry> entries)
    {
        if (string.IsNullOrWhiteSpace(webAppUrl))
        {
            Debug.LogWarning("[DatabaseManager] WebAppUrl is empty.");
            return;
        }

        if (string.IsNullOrWhiteSpace(CurrentTeamId))
            CurrentTeamId = $"TEAM-{DateTime.Now:yyyyMMdd-HHmmss}";

        queue.Enqueue(new Payload
        {
            sheetName = string.IsNullOrWhiteSpace(sheetTabName) ? "Logs" : sheetTabName.Trim(),
            keyColumn = string.IsNullOrWhiteSpace(keyColumnName) ? "TeamID" : keyColumnName.Trim(),
            rowKey = CurrentTeamId,
            entries = entries
        });

        if (!isSending)
            StartCoroutine(SendQueue());
    }

    private IEnumerator SendQueue()
    {
        isSending = true;

        while (queue.Count > 0)
        {
            string json = JsonUtility.ToJson(queue.Dequeue());
            byte[] body = Encoding.UTF8.GetBytes(json);

            using (var req = new UnityWebRequest(webAppUrl.Trim(), UnityWebRequest.kHttpVerbPOST))
            {
                req.uploadHandler = new UploadHandlerRaw(body);
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.timeout = 12;

                yield return req.SendWebRequest();

                if (req.result != UnityWebRequest.Result.Success)
                    Debug.LogError($"[DatabaseManager] {req.error}");
            }
        }

        isSending = false;
    }
}
