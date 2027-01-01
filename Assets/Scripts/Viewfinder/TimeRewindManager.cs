using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class TimeRewindManager : MonoBehaviour
{
    [Header("References (auto-found if empty)")]
    [SerializeField] private FirstPersonController playerController;
    [SerializeField] private PhotoHolder photoHolder;

    [Header("Controls")]
    [SerializeField] private string rewindBinding = "<Keyboard>/r";
    [SerializeField] private string pinBinding = "<Keyboard>/p";

    [Header("Timeline Settings")]
    [SerializeField, Range(0.02f, 0.25f)] private float sampleInterval = 0.05f;
    [SerializeField, Range(10f, 300f)] private float maxHistorySeconds = 120f;
    [SerializeField, Range(1f, 8f)] private float rewindSpeedMultiplier = 2.5f;

    [Header("Minimal On-Screen Feedback")]
    [SerializeField] private bool showHUD = true;

    public bool IsRewinding { get; private set; }
    public bool HasPin => pinnedTime >= 0f;
    public float CurrentTime => timelineTime;
    public float PinnedTime => pinnedTime;

    private struct PlayerFrame
    {
        public float time;
        public Vector3 position;
        public Vector3 facing;
        public Vector3 up;
        public Vector3 horizontalVelocity;
        public float verticalVelocity;
        public List<PhotoData> photos;
        public int photoIndex;
    }

    private enum EventKind { Slice, PhotoSpawn, StandPickup }

    private struct WorldEvent
    {
        public float time;
        public EventKind kind;
        public GameObject original;
        public List<GameObject> createdPieces;
        public PhotoStand stand;
    }

    private readonly List<PlayerFrame> frames = new List<PlayerFrame>();
    private readonly List<WorldEvent> eventsLog = new List<WorldEvent>();

    private InputAction rewindAction;
    private InputAction pinAction;

    private float timelineTime;
    private float sampleTimer;
    private float pinnedTime = -1f;
    private bool wasRewinding;
    private float statusFlashTimer;
    private string statusFlashText = "";

    private void Awake()
    {
        rewindAction = new InputAction("RewindTime", InputActionType.Button, rewindBinding);
        pinAction = new InputAction("PinTime", InputActionType.Button, pinBinding);
    }

    private void Start()
    {
        ResolveReferences();
        SubscribeEvents();
        RecordFrame();
    }

    private void OnEnable()
    {
        rewindAction?.Enable();
        pinAction?.Enable();
        Sliceable.OnSliced += HandleSliced;
    }

    private void OnDisable()
    {
        rewindAction?.Disable();
        pinAction?.Disable();
        Sliceable.OnSliced -= HandleSliced;
        UnsubscribeEvents();

        if (wasRewinding && playerController != null)
            playerController.EndScriptedMove(Vector3.zero);
    }

    private void OnDestroy()
    {
        rewindAction?.Dispose();
        pinAction?.Dispose();
    }

    private void ResolveReferences()
    {
        if (playerController == null && GameManager.Instance != null)
            playerController = GameManager.Instance.GetFirstPersonController();
        if (playerController == null)
            playerController = FindAnyObjectByType<FirstPersonController>();

        if (photoHolder == null && playerController != null)
            photoHolder = playerController.GetComponent<PhotoHolder>();
        if (photoHolder == null)
            photoHolder = FindAnyObjectByType<PhotoHolder>();
    }

    private void SubscribeEvents()
    {
        if (photoHolder != null)
            photoHolder.PhotoPlaced += HandlePhotoPlaced;

        foreach (var stand in FindObjectsByType<PhotoStand>(FindObjectsSortMode.None))
            stand.PickedUp += HandleStandPickedUp;
    }

    private void UnsubscribeEvents()
    {
        if (photoHolder != null)
            photoHolder.PhotoPlaced -= HandlePhotoPlaced;

        foreach (var stand in FindObjectsByType<PhotoStand>(FindObjectsSortMode.None))
            stand.PickedUp -= HandleStandPickedUp;
    }

    private void HandleSliced(GameObject original, List<GameObject> pieces)
    {
        if (IsRewinding) return;
        eventsLog.Add(new WorldEvent
        {
            time = timelineTime,
            kind = EventKind.Slice,
            original = original,
            createdPieces = pieces
        });
    }

    private void HandlePhotoPlaced(GameObject spawned, PhotoData data)
    {
        if (IsRewinding || spawned == null) return;
        eventsLog.Add(new WorldEvent
        {
            time = timelineTime,
            kind = EventKind.PhotoSpawn,
            original = spawned
        });
    }

    private void HandleStandPickedUp(PhotoStand stand)
    {
        if (IsRewinding || stand == null) return;
        eventsLog.Add(new WorldEvent
        {
            time = timelineTime,
            kind = EventKind.StandPickup,
            stand = stand
        });
    }

    /// <summary>
    /// Pins the current moment so all changes made up to now become permanent and cannot be rewound past.
    /// </summary>
    public void PinCurrentTime()
    {
        pinnedTime = timelineTime;

        // Permanently destroy backups of slices committed before the pin to free memory
        for (int i = eventsLog.Count - 1; i >= 0; i--)
        {
            if (eventsLog[i].time <= pinnedTime)
            {
                if (eventsLog[i].kind == EventKind.Slice && eventsLog[i].original != null)
                    Destroy(eventsLog[i].original);
                eventsLog.RemoveAt(i);
            }
        }

        // Trim frames strictly before the pin
        frames.RemoveAll(f => f.time < pinnedTime - sampleInterval);

        ShowFlash("TIME PINNED");
    }

    /// <summary>
    /// Clears the current pin boundary so future history can rewind back to the earliest recorded frame.
    /// </summary>
    public void ClearPin()
    {
        pinnedTime = -1f;
        ShowFlash("PIN CLEARED");
    }

    private void Update()
    {
        if (statusFlashTimer > 0f)
            statusFlashTimer -= Time.unscaledDeltaTime;

        if (Time.timeScale <= 0f) return;

        if (pinAction.WasPressedThisFrame())
            PinCurrentTime();

        IsRewinding = rewindAction.IsPressed();
    }

    private void FixedUpdate()
    {
        if (playerController == null)
        {
            ResolveReferences();
            if (playerController == null) return;
        }

        if (IsRewinding)
        {
            if (!wasRewinding)
            {
                playerController.BeginScriptedMove();
                wasRewinding = true;
            }

            float minTime = HasPin ? pinnedTime : (frames.Count > 0 ? frames[0].time : 0f);
            float targetTime = Mathf.Max(minTime, timelineTime - Time.fixedDeltaTime * rewindSpeedMultiplier);
            timelineTime = targetTime;

            UndoEventsAfter(timelineTime);
            ApplyFrameAtTime(timelineTime);
        }
        else
        {
            if (wasRewinding)
            {
                wasRewinding = false;
                // Truncate future frames after the rewound moment
                frames.RemoveAll(f => f.time > timelineTime);
                if (frames.Count > 0)
                {
                    PlayerFrame last = frames[frames.Count - 1];
                    playerController.EndScriptedMove(last.horizontalVelocity);
                    playerController.SetVerticalVelocity(last.verticalVelocity);
                }
                else
                {
                    playerController.EndScriptedMove(Vector3.zero);
                }
                Physics.SyncTransforms();
            }

            timelineTime += Time.fixedDeltaTime;
            sampleTimer += Time.fixedDeltaTime;
            if (sampleTimer >= sampleInterval)
            {
                sampleTimer = 0f;
                RecordFrame();
            }
        }
    }

    private void RecordFrame()
    {
        var frame = new PlayerFrame
        {
            time = timelineTime,
            position = playerController.FeetPosition,
            facing = playerController.Facing,
            up = playerController.Up,
            horizontalVelocity = playerController.HorizontalVelocity,
            verticalVelocity = playerController.VerticalVelocity,
            photos = photoHolder != null ? photoHolder.GetPhotosSnapshot() : null,
            photoIndex = photoHolder != null ? photoHolder.CurrentIndex : 0
        };
        frames.Add(frame);

        float cutoff = timelineTime - maxHistorySeconds;
        if (HasPin) cutoff = Mathf.Max(cutoff, pinnedTime - sampleInterval);

        while (frames.Count > 2 && frames[0].time < cutoff)
            frames.RemoveAt(0);
    }

    private void UndoEventsAfter(float timeLimit)
    {
        bool changedPhysics = false;

        for (int i = eventsLog.Count - 1; i >= 0; i--)
        {
            WorldEvent ev = eventsLog[i];
            if (ev.time <= timeLimit) continue;

            switch (ev.kind)
            {
                case EventKind.Slice:
                    if (ev.createdPieces != null)
                    {
                        foreach (var piece in ev.createdPieces)
                            if (piece != null) Destroy(piece);
                    }
                    if (ev.original != null)
                        ev.original.SetActive(true);
                    changedPhysics = true;
                    break;

                case EventKind.PhotoSpawn:
                    if (ev.original != null)
                        Destroy(ev.original);
                    changedPhysics = true;
                    break;

                case EventKind.StandPickup:
                    if (ev.stand != null)
                        ev.stand.RestoreStand();
                    break;
            }

            eventsLog.RemoveAt(i);
        }

        if (changedPhysics)
            Physics.SyncTransforms();
    }

    private void ApplyFrameAtTime(float time)
    {
        if (frames.Count == 0) return;

        PlayerFrame chosen = frames[0];
        for (int i = frames.Count - 1; i >= 0; i--)
        {
            if (frames[i].time <= time)
            {
                chosen = frames[i];
                break;
            }
        }

        playerController.transform.position = chosen.position;
        playerController.SetFeetPosition(chosen.position);

        float yawDelta = Vector3.SignedAngle(playerController.Facing, chosen.facing, playerController.Up);
        if (Mathf.Abs(yawDelta) > 0.01f)
            playerController.AddYaw(yawDelta);

        if (photoHolder != null && chosen.photos != null)
            photoHolder.RestorePhotos(chosen.photos, chosen.photoIndex);
    }

    private void ShowFlash(string msg)
    {
        statusFlashText = msg;
        statusFlashTimer = 1.6f;
    }

    private void OnGUI()
    {
        if (!showHUD || Time.timeScale <= 0f) return;

        // Compact status badge in top-right
        string pinLabel = HasPin ? $"PINNED @ {pinnedTime:0.0}s" : "UNPINNED";
        string hint = $"[R] Hold Rewind   [P] Pin ({pinLabel})";
        var badgeRect = new Rect(Screen.width - 330f, 18f, 310f, 28f);
        GUI.color = new Color(0.04f, 0.09f, 0.16f, 0.8f);
        GUI.Box(badgeRect, GUIContent.none);
        GUI.color = HasPin ? new Color(1f, 0.82f, 0.35f, 1f) : new Color(0.8f, 0.9f, 1f, 0.95f);
        GUI.Label(badgeRect, hint, new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 12, fontStyle = FontStyle.Bold });

        if (IsRewinding)
        {
            float barW = 360f;
            float minT = HasPin ? pinnedTime : (frames.Count > 0 ? frames[0].time : 0f);
            float maxT = frames.Count > 0 ? frames[frames.Count - 1].time : timelineTime;
            float frac = maxT > minT ? Mathf.Clamp01((timelineTime - minT) / (maxT - minT)) : 0f;

            var bg = new Rect(Screen.width * 0.5f - barW * 0.5f, Screen.height - 62f, barW, 18f);
            GUI.color = new Color(0f, 0f, 0f, 0.7f);
            GUI.Box(bg, GUIContent.none);
            GUI.color = new Color(0.25f, 0.85f, 1f, 0.95f);
            GUI.DrawTexture(new Rect(bg.x + 2, bg.y + 2, (bg.width - 4) * frac, bg.height - 4), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(bg.x, bg.y - 22f, bg.width, 20f), "⏪ REWINDING", new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold });
        }
        else if (statusFlashTimer > 0f)
        {
            var r = new Rect(Screen.width * 0.5f - 120f, Screen.height - 90f, 240f, 28f);
            GUI.color = new Color(1f, 0.85f, 0.35f, Mathf.Clamp01(statusFlashTimer));
            GUI.Label(r, statusFlashText, new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 16, fontStyle = FontStyle.Bold });
        }
    }
}
