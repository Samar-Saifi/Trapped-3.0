using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/* This script handles the notifications for the game. If you want to add a popUp in the game or a simple notification, you can call PopUp and Notification API in the script to add that.
 The script uses the template in Resources/UI by default but you can also pass you own*/

/* Below are some examples for calling the API

   PopUpNotificationManager.Instance.ShowPopUp("Game Over", "Try again?", UIAnimationType.Scale);
   
   PopUpNotificationManager.Instance.ShowNotification("Item picked up", UIAnimationSettings.Swipe(UIEdge.Right), 3f);
   
   Cutom Template
   GameObject rewardPopUp = Resources.Load<GameObject>("UI/RewardPopUp");
   m.ShowPopUp("Reward", "You got 100 coins", UIAnimationType.Scale, template: rewardPopUp);
   m.ShowPopUp(null, null, UIAnimationType.Fade, template: shopPopUpPrefab, onSetup: popUp =>
   {
       popUp.transform.Find("CoinsLabel").GetComponent<TMP_Text>().text = "x100";
       popUp.transform.Find("BuyButton").GetComponent<Button>().onClick.AddListener(Buy);
       popUp.transform.Find("CancelButton").GetComponent<Button>().onClick.AddListener(() => m.ClosePopUp(popUp));
   });
   
   Custom Animation Example
   var bounce = UIAnimationSettings.Custom((target, group, isIn, onComplete) =>
   {
       group.alpha = 1f;
       if (isIn) target.localScale = Vector3.zero;
       LeanTween.scale(target.gameObject, isIn ? Vector3.one : Vector3.zero, 0.5f)
           .setEase(LeanTweenType.easeOutElastic)
           .setIgnoreTimeScale(true)
           .setOnComplete(onComplete);
   });
   PopUpNotificationManager.Instance.ShowPopUp("Custom", "Bouncy!", bounce);
 */

public enum UIAnimationType { None, Fade, Swipe, Wipe, Scale, Custom }

public enum UIEdge { Left, Right, Top, Bottom }

public delegate void CustomUIAnimation(RectTransform target, CanvasGroup group, bool isIn, Action onComplete);

[Serializable]
public class UIAnimationSettings
{
    public UIAnimationType type = UIAnimationType.Fade;
    public float duration = 0.3f;
    public LeanTweenType ease = LeanTweenType.easeOutCubic;
    public UIEdge edge = UIEdge.Top;        
    [NonSerialized] public CustomUIAnimation custom;

    public static UIAnimationSettings Fade(float duration = 0.3f) =>
        new UIAnimationSettings { type = UIAnimationType.Fade, duration = duration };

    public static UIAnimationSettings Scale(float duration = 0.3f, LeanTweenType ease = LeanTweenType.easeOutBack) =>
        new UIAnimationSettings { type = UIAnimationType.Scale, duration = duration, ease = ease };

    public static UIAnimationSettings Swipe(UIEdge edge = UIEdge.Top, float duration = 0.35f) =>
        new UIAnimationSettings { type = UIAnimationType.Swipe, duration = duration, edge = edge };

    public static UIAnimationSettings Wipe(UIEdge edge = UIEdge.Left, float duration = 0.4f) =>
        new UIAnimationSettings { type = UIAnimationType.Wipe, duration = duration, edge = edge };

    public static UIAnimationSettings Custom(CustomUIAnimation animation) =>
        new UIAnimationSettings { type = UIAnimationType.Custom, custom = animation };
}


public class PopUpNotificationManager : MonoBehaviour
{
    public static PopUpNotificationManager Instance { get; private set; }

    [Header("Setup")]
    [Tooltip("Canvas the popUps / notifications are spawned under. Auto-found if empty.")]
    public Canvas uiCanvas;

    [Header("Default animations (used when none is passed in)")]
    [SerializeField] private UIAnimationSettings defaultPopUpAnimation = UIAnimationSettings.Scale();
    [SerializeField] private UIAnimationSettings defaultNotificationAnimation = UIAnimationSettings.Swipe(UIEdge.Top);

    [Header("Notification")]
    [SerializeField] private float defaultNotificationDuration = 2.5f;

    private const string PopUpPath = "UI/PopUp";
    private const string NotificationPath = "UI/Notification";

    private const string TitleName = "Title";
    private const string MessageName = "Message";
    private const string ButtonTextName = "ButtonText";

    private GameObject popUpPrefab;
    private GameObject notificationPrefab;

    private class PopUpInstance
    {
        public UIAnimationSettings animation;
        public Action onClosed;
    }

    private readonly List<GameObject> activePopUps = new List<GameObject>();
    private readonly Dictionary<GameObject, PopUpInstance> popUpData = new Dictionary<GameObject, PopUpInstance>();
    private float timeScaleBeforePause = 1f;
    

    private struct NotificationRequest
    {
        public string message;
        public float duration;
        public UIAnimationSettings animation;
        public GameObject template;
        public Action<GameObject> onSetup;
    }
    private readonly Queue<NotificationRequest> notificationQueue = new Queue<NotificationRequest>();
    private bool isShowingNotification;

    public bool IsPopUpOpen => activePopUps.Count > 0;
    
    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;

        if (uiCanvas == null) uiCanvas = GetComponent<Canvas>();
        if (uiCanvas == null) uiCanvas = FindFirstObjectByType<Canvas>();
        if (uiCanvas == null) Debug.LogError("[PopUpNotificationManager] No Canvas found.");

        popUpPrefab = Resources.Load<GameObject>(PopUpPath);
        notificationPrefab = Resources.Load<GameObject>(NotificationPath);

        if (popUpPrefab == null) Debug.LogWarning($"[PopUpNotificationManager] No default prefab at Resources/{PopUpPath}. A custom template must be supplied.");
        if (notificationPrefab == null) Debug.LogWarning($"[PopUpNotificationManager] No default prefab at Resources/{NotificationPath}. A custom template must be supplied.");
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
            if (IsPopUpOpen)
            {
                Time.timeScale = timeScaleBeforePause;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }
    }
    
    private void LateUpdate()
    {
        if (IsPopUpOpen)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    public GameObject ShowPopUp(string title, string message, UIAnimationType animation,
                                Action onClosed = null, string buttonText = null,
                                GameObject template = null, Action<GameObject> onSetup = null)
    {
        return ShowPopUp(title, message, SettingsFromType(animation), onClosed, buttonText, template, onSetup);
    }

    public GameObject ShowPopUp(string title, string message, UIAnimationSettings animation = null,
                                Action onClosed = null, string buttonText = null,
                                GameObject template = null, Action<GameObject> onSetup = null)
    {
        if (uiCanvas == null) uiCanvas = GetComponent<Canvas>() ?? FindFirstObjectByType<Canvas>();
        GameObject prefab = template != null ? template : popUpPrefab;
        if (prefab == null || uiCanvas == null)
        {
            Debug.LogError("[PopUpNotificationManager] Cannot show popUp: no template or canvas.");
            return null;
        }
        animation = animation ?? defaultPopUpAnimation;

        GameObject popUp = Instantiate(prefab, uiCanvas.transform, false);
        popUp.transform.SetAsLastSibling();

        SetText(popUp, TitleName, title);
        SetText(popUp, MessageName, message);
        if (!string.IsNullOrEmpty(buttonText)) SetText(popUp, ButtonTextName, buttonText);

        onSetup?.Invoke(popUp);

        Button closeButton = popUp.GetComponentInChildren<Button>(true);
        if (closeButton != null)
        {
            closeButton.onClick.AddListener(() =>
            {
                closeButton.interactable = false;
                ClosePopUp(popUp);
            });
        }
        else
        {
            Debug.LogWarning("[PopUpNotificationManager] PopUp template has no Button. Close it yourself via ClosePopUp(popUp) in onSetup.");
        }

        PauseGame();
        activePopUps.Add(popUp);
        popUpData[popUp] = new PopUpInstance { animation = animation, onClosed = onClosed };
        // UI_Manager.Instance.OnPopUpOpened(popUp);

        PlayAnimation(popUp, animation, true, null);
        return popUp;
    }

    public void ClosePopUp(GameObject popUp, UIAnimationSettings animation = null, Action onClosed = null)
    {
        if (popUp == null || !activePopUps.Contains(popUp)) return;

        popUpData.TryGetValue(popUp, out PopUpInstance data);
        animation = animation ?? data?.animation ?? defaultPopUpAnimation;
        onClosed = onClosed ?? data?.onClosed;

        activePopUps.Remove(popUp); 
        popUpData.Remove(popUp);

        PlayAnimation(popUp, animation, false, () =>
        {
            Destroy(popUp);
            ResumeGameIfNoPopUps();
            // UI_Manager.Instance.OnPopUpClosed(popUp);
            onClosed?.Invoke();
        });
    }
    
    
    //Temporary Method, to be replaced with GameManager.PauseGame() in the future
    private void PauseGame()
    {
        if (activePopUps.Count == 0)
        {
            GameManager.Instance.PauseGame(false);
            // timeScaleBeforePause = Time.timeScale;
            // Time.timeScale = 0f;
            // Cursor.lockState = CursorLockMode.None;
            // Cursor.visible = true;
            // AudioListener.pause = true;  
        }
    }

    private void ResumeGameIfNoPopUps()
    {
        if (activePopUps.Count == 0)
        {
            GameManager.Instance.ResumeGame();
            // Time.timeScale = timeScaleBeforePause;
            // Cursor.lockState = CursorLockMode.Locked;
            // Cursor.visible = false;
            // AudioListener.pause = false;  // optional
        }
    }
    
    public void ShowNotification(string message, UIAnimationType animation, float duration = -1f,
                                 GameObject template = null, Action<GameObject> onSetup = null)
    {
        ShowNotification(message, SettingsFromType(animation), duration, template, onSetup);
    }

    public void ShowNotification(string message, UIAnimationSettings animation = null, float duration = -1f,
                                 GameObject template = null, Action<GameObject> onSetup = null)
    {
        notificationQueue.Enqueue(new NotificationRequest
        {
            message = message,
            duration = duration > 0f ? duration : defaultNotificationDuration,
            animation = animation ?? defaultNotificationAnimation,
            template = template,
            onSetup = onSetup
        });
        TryShowNextNotification();
    }

    private void TryShowNextNotification()
    {
        if (isShowingNotification || notificationQueue.Count == 0) return;
        if (uiCanvas == null) { notificationQueue.Clear(); return; }

        NotificationRequest req = notificationQueue.Dequeue();
        GameObject prefab = req.template != null ? req.template : notificationPrefab;
        if (prefab == null)
        {
            Debug.LogError("[PopUpNotificationManager] Cannot show notification: no template. Skipping it.");
            TryShowNextNotification(); 
            return;
        }

        isShowingNotification = true;

        GameObject noti = Instantiate(prefab, uiCanvas.transform, false);
        noti.transform.SetAsLastSibling();
        SetText(noti, MessageName, req.message);
        req.onSetup?.Invoke(noti);
        // UI_Manager.Instance.OnNotificationShown(noti);

        PlayAnimation(noti, req.animation, true, () =>
        {
            LeanTween.delayedCall(noti, req.duration, () =>
            {
                PlayAnimation(noti, req.animation, false, () =>
                {
                    Destroy(noti);
                    isShowingNotification = false;
                    TryShowNextNotification();
                });
            }).setIgnoreTimeScale(true);
        });
    }
    
    private UIAnimationSettings SettingsFromType(UIAnimationType type)
    {
        switch (type)
        {
            case UIAnimationType.Fade:  return UIAnimationSettings.Fade();
            case UIAnimationType.Scale: return UIAnimationSettings.Scale();
            case UIAnimationType.Swipe: return UIAnimationSettings.Swipe();
            case UIAnimationType.Wipe:  return UIAnimationSettings.Wipe();
            case UIAnimationType.None:  return new UIAnimationSettings { type = UIAnimationType.None };
            default:
                Debug.LogWarning("[PopUpNotificationManager] Custom needs a delegate. Use UIAnimationSettings.Custom(...). Falling back to Fade.");
                return UIAnimationSettings.Fade();
        }
    }

    private void PlayAnimation(GameObject go, UIAnimationSettings s, bool isIn, Action onComplete)
    {
        RectTransform rt = (RectTransform)go.transform;
        CanvasGroup group = go.GetComponent<CanvasGroup>();
        if (group == null) group = go.AddComponent<CanvasGroup>();

        LeanTween.cancel(go);

        group.interactable = false;
        group.blocksRaycasts = isIn ? false : true;

        Action finish = () =>
        {
            if (go == null) return;
            if (isIn)
            {
                group.interactable = true;
                group.blocksRaycasts = true;
            }
            onComplete?.Invoke();
        };

        switch (s.type)
        {
            case UIAnimationType.None:
                group.alpha = isIn ? 1f : 0f;
                finish();
                break;

            case UIAnimationType.Fade:
                PlayFade(go, group, s, isIn, finish);
                break;

            case UIAnimationType.Scale:
                PlayScale(go, rt, group, s, isIn, finish);
                break;

            case UIAnimationType.Swipe:
                PlaySwipe(go, rt, group, s, isIn, finish);
                break;

            case UIAnimationType.Wipe:
                PlayWipe(go, rt, group, s, isIn, finish);
                break;

            case UIAnimationType.Custom:
                if (s.custom == null)
                {
                    Debug.LogWarning("[PopUpNotificationManager] Custom animation delegate is null, using Fade.");
                    PlayFade(go, group, s, isIn, finish);
                }
                else
                {
                    s.custom(rt, group, isIn, finish);
                }
                break;
        }
    }

    private void PlayFade(GameObject go, CanvasGroup group, UIAnimationSettings s, bool isIn, Action done)
    {
        if (isIn) group.alpha = 0f;
        LeanTween.alphaCanvas(group, isIn ? 1f : 0f, s.duration)
            .setEase(s.ease)
            .setIgnoreTimeScale(true)
            .setOnComplete(done);
    }

    private void PlayScale(GameObject go, RectTransform rt, CanvasGroup group, UIAnimationSettings s, bool isIn, Action done)
    {
        group.alpha = 1f;
        if (isIn) rt.localScale = Vector3.zero;
        LeanTween.scale(go, isIn ? Vector3.one : Vector3.zero, s.duration)
            .setEase(isIn ? s.ease : LeanTweenType.easeInBack)
            .setIgnoreTimeScale(true)
            .setOnComplete(done);
    }

    private void PlaySwipe(GameObject go, RectTransform rt, CanvasGroup group, UIAnimationSettings s, bool isIn, Action done)
    {
        group.alpha = 1f;

        Vector2 rest = rt.anchoredPosition;
        Vector2 offscreen = rest + EdgeOffset(s.edge);
        Vector2 from = isIn ? offscreen : rest;
        Vector2 to = isIn ? rest : offscreen;

        rt.anchoredPosition = from;
        LeanTween.value(go, from, to, s.duration)
            .setEase(s.ease)
            .setIgnoreTimeScale(true)
            .setOnUpdate((Vector2 v) => { if (rt != null) rt.anchoredPosition = v; })
            .setOnComplete(() =>
            {
                if (rt != null && isIn) rt.anchoredPosition = rest;
                done();
            });
    }

    private void PlayWipe(GameObject go, RectTransform rt, CanvasGroup group, UIAnimationSettings s, bool isIn, Action done)
    {
        group.alpha = 1f;

        RectMask2D mask = go.GetComponent<RectMask2D>();
        if (mask == null) mask = go.AddComponent<RectMask2D>();

        Rect r = rt.rect;
        float full = (s.edge == UIEdge.Left || s.edge == UIEdge.Right) ? r.width : r.height;
        float from = isIn ? full : 0f;
        float to = isIn ? 0f : full;

        Action<float> apply = amount =>
        {
            if (mask == null) return;
            Vector4 p = Vector4.zero;
            switch (s.edge)
            {
                case UIEdge.Left:   p.z = amount; break;
                case UIEdge.Right:  p.x = amount; break;
                case UIEdge.Top:    p.y = amount; break;
                case UIEdge.Bottom: p.w = amount; break;
            }
            mask.padding = p;
        };

        apply(from);
        LeanTween.value(go, from, to, s.duration)
            .setEase(s.ease)
            .setIgnoreTimeScale(true)
            .setOnUpdate(apply)
            .setOnComplete(() =>
            {
                if (isIn && mask != null) mask.padding = Vector4.zero;
                done();
            });
    }

    private Vector2 EdgeOffset(UIEdge edge)
    {
        Rect canvasRect = ((RectTransform)uiCanvas.transform).rect;
        switch (edge)
        {
            case UIEdge.Left:   return new Vector2(-canvasRect.width, 0f);
            case UIEdge.Right:  return new Vector2(canvasRect.width, 0f);
            case UIEdge.Top:    return new Vector2(0f, canvasRect.height);
            default:            return new Vector2(0f, -canvasRect.height);
        }
    }
    
    private static void SetText(GameObject root, string childName, string value)
    {
        if (value == null) return;
        foreach (TMP_Text t in root.GetComponentsInChildren<TMP_Text>(true))
        {
            if (t.name == childName) { t.text = value; return; }
        }
    }
}