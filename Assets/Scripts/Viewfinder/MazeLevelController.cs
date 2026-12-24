using System;
using TMPro;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class MazeLevelController : MonoBehaviour
{
    private FirstPersonController playerController;
    private ParkourAbilities _parkourAbilities;
    [SerializeField] private string mapBinding = "<Keyboard>/f";
    public Transform overviewCamera;
    private InputAction showMap;
    private Camera sourceCamera;
    
    [SerializeField] private FloorTrail trail;

    [SerializeField] private GameObject photoIndicators;
    
    [SerializeField] private float overviewFOV = 15;
    [SerializeField] private float yLoc = 450f;
    [SerializeField] private float overviewCooldownTime = 60f;
    
    //UI Related Field (To be kept here temporarily) 
    //YE BAAD ME YAHA SE HATAKE PROPER UI M DAALNI PDEGIII
    public Image cooldownSlider;
    public TextMeshProUGUI timerText;
    private float timeElapsed;
    
    private float overviewTimer;
    private bool timerRunning;
    
    private bool overviewCameraActive;
    private bool firstTimeOpeningMap = true;
    
    void Awake()
    {
        playerController = GameManager.Instance.GetFirstPersonController();
        if (playerController == null)
        {
            playerController = FindFirstObjectByType<FirstPersonController>();
        }
        _parkourAbilities = playerController.gameObject.GetComponent<ParkourAbilities>();
        if (_parkourAbilities == null) {Debug.LogError("ParkourAbilities not found");}
        
        showMap = new InputAction("Show Map", InputActionType.Button, mapBinding);
        if(trail == null) trail = GetComponent<FloorTrail>();

        trail.SetDrawing(true);
        trail.SetVisibility(false);
        photoIndicators.SetActive(false);
        
        SetupAbilities();
    }
    
    private void OnEnable() { showMap.Enable();}
    private void OnDisable() { showMap.Disable();}
    private void OnDestroy() {showMap.Dispose();}
    
    public void SetupAbilities()
    {
        _parkourAbilities.enableDoubleJump = false;
        _parkourAbilities.enableWallRun = false;
        _parkourAbilities.enableSlide = true;
        _parkourAbilities.enableVault = true;
        _parkourAbilities.SetAutoLedgePullUp(false);
        _parkourAbilities.enableLedgeGrab = false;

        playerController.SetSprintSpeed(10);
    }

    private void Update()
    {
        //Ye bhi yaha se hatake kahi aur lagana pdega
        timeElapsed += Time.deltaTime;
        TimeSpan time = TimeSpan.FromSeconds(timeElapsed);
        timerText.text = $"{(int)time.TotalMinutes:00}:{time.Seconds:00}";
        //IDK kaha, but kahi to daalna hi pdega
        
        if (timerRunning)
        {
            overviewTimer -= Time.deltaTime;
            overviewTimer = Mathf.Max(overviewTimer, 0f);
    
            cooldownSlider.fillAmount =
                1f - (overviewTimer / overviewCooldownTime);
    
            if (overviewTimer <= 0f)
            {
                timerRunning = false;
                cooldownSlider.fillAmount = 1f;
            }
        }
    }

    void LateUpdate()
    {
        if (showMap.WasPressedThisFrame())
        {
            if (overviewCameraActive)
            {
                ReturnToPlayerView();
            }
            else if (!timerRunning && overviewTimer <= 0)
            {
                ShowMapOverview();
            }
        }
    }

    private void ReturnToPlayerView()
    {
        Vector3 targetPos = sourceCamera.transform.position;
        Quaternion targetRot = sourceCamera.transform.rotation;
        Quaternion startRot = overviewCamera.rotation;
        float targetFOV = sourceCamera.fieldOfView;
        
        LeanTween.move(overviewCamera.gameObject, targetPos, 0.8f).setEase(LeanTweenType.easeInOutCubic);
        Camera over = overviewCamera.GetComponent<Camera>(); 
        LeanTween.value(overviewCamera.gameObject, 0f, 1f, 0.8f).setEase(LeanTweenType.easeInExpo)
            .setOnUpdate((float t) =>
            {
                overviewCamera.rotation = Quaternion.Slerp(startRot, targetRot, t);
                over.fieldOfView = Mathf.Lerp(overviewFOV, targetFOV, t);
                
            }).setOnComplete(() =>
            {
                trail.SetVisibility(false);
                photoIndicators.SetActive(false);

                overviewTimer = overviewCooldownTime;
                timerRunning = true;
                overviewCamera.gameObject.SetActive(false);
                overviewCameraActive = false;
                playerController.EndScriptedMove(Vector3.zero);
            });
    }
    
    private void ShowMapOverview()
    {
        sourceCamera = Camera.main;
        if (sourceCamera == null) return;

        overviewCamera.SetPositionAndRotation(
            sourceCamera.transform.position,
            sourceCamera.transform.rotation);

        playerController.BeginScriptedMove();
        overviewCameraActive = true;
        overviewCamera.gameObject.SetActive(true);

        LeanTween.cancel(overviewCamera.gameObject);

        Vector3 targetPos = new Vector3(0f, yLoc, 0f);
        Quaternion startRot = overviewCamera.rotation;
        Quaternion targetRot = Quaternion.Euler(90f, 0f, 0f);

        LeanTween.move(overviewCamera.gameObject, targetPos, 0.8f)
            .setEase(LeanTweenType.easeInExpo);

        Camera over = overviewCamera.GetComponent<Camera>(); 
        float startFOV = over.fieldOfView;
        photoIndicators.SetActive(true);
        trail.SetVisibility(true);
        LeanTween.value(overviewCamera.gameObject, 0f, 1f, 0.8f)
            .setEase(LeanTweenType.easeInOutCubic)
            .setOnComplete(() =>
            {
                if (firstTimeOpeningMap)
                {
                    PopUpNotificationManager.Instance.ShowPopUp("Map Instructions",
                        "This is the top view of the map\nThe map has a cooldown period of 2 mins, so try to remember layout as much as you can\nThe pink spots you see on the map are the pictures, they will help you overcome obstacles in your way\n Also, you can press \"C\" to clear your trail (Red lines yeah) till now\n\n Lag jaao ab kaam pe :)", 
                        UIAnimationType.Fade, buttonText: "Alright");
                    
                    firstTimeOpeningMap = false;
                }
            })
            .setOnUpdate((float t) =>
            {
                overviewCamera.rotation = Quaternion.Slerp(startRot, targetRot, t);
                over.fieldOfView = Mathf.Lerp(startFOV, overviewFOV, t);
            });
    }
}
