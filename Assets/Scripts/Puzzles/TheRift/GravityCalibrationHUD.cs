using UnityEngine;
using UnityEngine.UI;

/// <summary>Single scene-local gameplay HUD. The legacy prefab Canvas is disabled here to prevent overlapping status text.</summary>
public sealed class GravityCalibrationHUD : MonoBehaviour
{
    private static GravityCalibrationHUD activeInstance;
    private Canvas canvas;
    private Text objectiveText;
    private Text hintText;
    private Text gravityText;
    private Text notificationText;
    private Text interactionText;
    private GameObject interactionPanel;
    private RectTransform controlsButton;
    private RectTransform walkthroughButton;
    private float notificationUntil;
    private GravityDeviceGuideUI guide;
    private GravityCalibrationSequence sequence;
    private bool guideOpen;

    private void Awake()
    {
        if(activeInstance!=null && activeInstance!=this)
        {
            enabled=false;
            return;
        }
        activeInstance=this;
        sequence=GetComponent<GravityCalibrationSequence>();
        DisableLegacyDeviceHud();
        GameObject root = new GameObject("Recovery Gameplay HUD",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
        root.transform.SetParent(transform,false);
        canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.pixelPerfect = true;
        canvas.sortingOrder = 30;
        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920,1080);
        scaler.matchWidthOrHeight = .5f;
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        objectiveText = MakeText(root.transform,"Objective",font,23,TextAnchor.MiddleLeft,new Color(.42f,.94f,.96f));
        AnchorTopLeft(objectiveText.rectTransform,new Vector2(34,-27),new Vector2(880,38));
        hintText = MakeText(root.transform,"Objective hint",font,18,TextAnchor.MiddleLeft,new Color(.87f,.9f,.91f));
        AnchorTopLeft(hintText.rectTransform,new Vector2(34,-68),new Vector2(1000,34));

        gravityText = MakeText(root.transform,"Gravity state",font,16,TextAnchor.MiddleRight,new Color(.64f,.8f,.82f));
        gravityText.rectTransform.anchorMin=gravityText.rectTransform.anchorMax=new Vector2(1,1);
        gravityText.rectTransform.pivot=new Vector2(1,1);
        gravityText.rectTransform.anchoredPosition=new Vector2(-34,-28);
        gravityText.rectTransform.sizeDelta=new Vector2(245,30);
        SetGravityState(Vector3.up);
        gravityText.gameObject.SetActive(false);

        controlsButton = MakeButton(root.transform,"CONTROLS  [H]",font,new Vector2(166,38));
        controlsButton.anchorMin=controlsButton.anchorMax=new Vector2(1,1);
        controlsButton.pivot=new Vector2(1,1);
        controlsButton.anchoredPosition=new Vector2(-34,-66);
        walkthroughButton=MakeButton(root.transform,"WALKTHROUGH",font,new Vector2(190,38));
        walkthroughButton.anchorMin=walkthroughButton.anchorMax=new Vector2(1,1);
        walkthroughButton.pivot=new Vector2(1,1);
        walkthroughButton.anchoredPosition=new Vector2(-214,-66);

        notificationText = MakeText(root.transform,"Puzzle notification",font,24,TextAnchor.MiddleCenter,new Color(.58f,1f,1f));
        notificationText.rectTransform.anchorMin=notificationText.rectTransform.anchorMax=new Vector2(.5f,1);
        notificationText.rectTransform.pivot=new Vector2(.5f,1);
        notificationText.rectTransform.anchoredPosition=new Vector2(0,-118);
        notificationText.rectTransform.sizeDelta=new Vector2(880,44);
        notificationText.gameObject.SetActive(false);

        BuildInteractionPrompt(root.transform,font);

        guide = GetComponent<GravityDeviceGuideUI>();
        if(guide==null) guide=gameObject.AddComponent<GravityDeviceGuideUI>();
        guide.Initialize(canvas,controlsButton,walkthroughButton,font);
    }

    private void OnDestroy()
    {
        if(activeInstance==this) activeInstance=null;
    }

    private void DisableLegacyDeviceHud()
    {
        // Include inactive scene instances: the pickup can hide the legacy prefab before its Awake runs.
        foreach(GravityDeviceHUD legacy in Resources.FindObjectsOfTypeAll<GravityDeviceHUD>())
        {
            if(legacy==null || !legacy.gameObject.scene.IsValid() || string.IsNullOrEmpty(legacy.gameObject.scene.path)) continue;
            legacy.enabled=false;
            Canvas legacyCanvas=legacy.GetComponent<Canvas>();
            if(legacyCanvas==null) legacyCanvas=legacy.GetComponentInParent<Canvas>(true);
            if(legacyCanvas==null) legacyCanvas=legacy.GetComponentInChildren<Canvas>(true);
            if(legacyCanvas!=null) legacyCanvas.gameObject.SetActive(false);
            else legacy.gameObject.SetActive(false);
        }
    }

    public void HandleDeviceAcquired()
    {
        DisableLegacyDeviceHud();
        if(sequence!=null) SetGravityState(sequence.Player != null ? sequence.Player.Up : Vector3.up);
    }

    public void SetGuideOpen(bool open)
    {
        guideOpen=open;
        bool visible=!open;
        if(objectiveText!=null) objectiveText.gameObject.SetActive(visible);
        if(hintText!=null) hintText.gameObject.SetActive(visible);
        if(gravityText!=null) gravityText.gameObject.SetActive(visible && sequence!=null && sequence.DeviceUnlocked);
        if(controlsButton!=null) controlsButton.gameObject.SetActive(visible && sequence!=null && sequence.DeviceUnlocked);
        if(walkthroughButton!=null) walkthroughButton.gameObject.SetActive(visible);
        if(interactionPanel!=null) interactionPanel.SetActive(visible && interactionText!=null && !string.IsNullOrEmpty(interactionText.text));
    }

    public void SetObjective(string title,string hint)
    {
        if(objectiveText!=null) objectiveText.text=title;
        if(hintText!=null) hintText.text=hint;
    }

    public void SetGravityState(Vector3 gravityUp)
    {
        if(gravityText==null) return;
        float vertical=Vector3.Dot(gravityUp,Vector3.up);
        if(vertical < -.5f)
        {
            gravityText.text="GRAVITY  /  INVERTED";
            gravityText.color=new Color(.92f,.69f,.39f);
        }
        else if(vertical > .5f)
        {
            gravityText.text="GRAVITY  /  NORMAL";
            gravityText.color=new Color(.64f,.8f,.82f);
        }
        else
        {
            gravityText.text="GRAVITY  /  SIDEWAYS";
            gravityText.color=new Color(.74f,.79f,.8f);
        }
    }

    public void ShowNotification(string message,float duration)
    {
        if(notificationText==null) return;
        notificationText.text=message;
        notificationUntil=Time.unscaledTime+duration;
        notificationText.gameObject.SetActive(true);
    }

    private void Update()
    {
        bool unlocked=sequence!=null && sequence.DeviceUnlocked;
        bool showStatus=unlocked && !guideOpen;
        if(gravityText!=null && gravityText.gameObject.activeSelf!=showStatus) gravityText.gameObject.SetActive(showStatus);
        if(sequence!=null) SetInteractionPrompt(sequence.CurrentInteractionPrompt);
        if(notificationText!=null && notificationText.gameObject.activeSelf && Time.unscaledTime>=notificationUntil)
            notificationText.gameObject.SetActive(false);
    }

    public void SetInteractionPrompt(string prompt)
    {
        if(interactionText==null || interactionPanel==null) return;
        interactionText.text=prompt;
        interactionPanel.SetActive(!guideOpen && !string.IsNullOrEmpty(prompt));
    }

    private void BuildInteractionPrompt(Transform parent,Font font)
    {
        GameObject panel=new GameObject("Focused interaction prompt",typeof(RectTransform),typeof(Image));
        panel.transform.SetParent(parent,false);
        interactionPanel=panel;
        RectTransform rect=panel.GetComponent<RectTransform>();
        rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);
        rect.pivot=new Vector2(.5f,.5f);
        rect.anchoredPosition=new Vector2(0,-56);
        rect.sizeDelta=new Vector2(620,46);
        panel.GetComponent<Image>().color=new Color(.018f,.028f,.034f,.78f);
        interactionText=MakeText(panel.transform,"Prompt text",font,20,TextAnchor.MiddleCenter,new Color(.94f,.96f,.96f));
        interactionText.rectTransform.anchorMin=Vector2.zero;
        interactionText.rectTransform.anchorMax=Vector2.one;
        interactionText.rectTransform.offsetMin=new Vector2(12,3);
        interactionText.rectTransform.offsetMax=new Vector2(-12,-3);
        panel.SetActive(false);
    }

    private static void AnchorTopLeft(RectTransform rect,Vector2 position,Vector2 size)
    {
        rect.anchorMin=rect.anchorMax=new Vector2(0,1);
        rect.pivot=new Vector2(0,1);
        rect.anchoredPosition=position;
        rect.sizeDelta=size;
    }

    private static Text MakeText(Transform parent,string title,Font font,int size,TextAnchor align,Color color)
    {
        GameObject go=new GameObject(title,typeof(RectTransform),typeof(Text));
        go.transform.SetParent(parent,false);
        Text text=go.GetComponent<Text>();
        text.font=font;
        text.fontSize=size;
        text.alignment=align;
        text.color=color;
        text.supportRichText=false;
        text.horizontalOverflow=HorizontalWrapMode.Wrap;
        text.verticalOverflow=VerticalWrapMode.Overflow;
        return text;
    }

    private static RectTransform MakeButton(Transform parent,string label,Font font,Vector2 size)
    {
        GameObject go=new GameObject(label,typeof(RectTransform),typeof(Image));
        go.transform.SetParent(parent,false);
        RectTransform rect=go.GetComponent<RectTransform>();
        rect.sizeDelta=size;
        Image image=go.GetComponent<Image>();
        image.color=new Color(.035f,.055f,.064f,.78f);
        Text text=MakeText(go.transform,"Label",font,14,TextAnchor.MiddleCenter,new Color(.76f,.87f,.88f));
        text.rectTransform.anchorMin=Vector2.zero;
        text.rectTransform.anchorMax=Vector2.one;
        text.rectTransform.offsetMin=new Vector2(4,2);
        text.rectTransform.offsetMax=new Vector2(-4,-2);
        text.text=label;
        return rect;
    }
}
