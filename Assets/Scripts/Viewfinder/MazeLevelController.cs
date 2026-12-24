using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class MazeLevelController : MonoBehaviour
{
    private FirstPersonController playerController;
    private ParkourAbilities _parkourAbilities;
    [SerializeField] private string mapBinding = "<Keyboard>/f";
    public Transform overviewCamera;
    private InputAction showMap;
    private Camera sourceCamera;
    
    [SerializeField] private FloorTrail trail;
    
    [SerializeField] private float overviewFOV = 15;
    [SerializeField] private float yLoc = 450f;
    [SerializeField] private float overviewCooldownTime = 60f;
    
    private float overviewTimer;
    private bool timerRunning;
    
    private bool overviewCameraActive;
    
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
        _parkourAbilities.SetAutoLedgePullUp(true);
    }

    private void Update()
    {
        if(timerRunning) overviewTimer -= Time.deltaTime;
        if(overviewTimer <= 0) timerRunning = false;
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
        trail.SetVisibility(true);
        LeanTween.value(overviewCamera.gameObject, 0f, 1f, 0.8f)
            .setEase(LeanTweenType.easeInOutCubic)
            .setOnUpdate((float t) =>
            {
                overviewCamera.rotation = Quaternion.Slerp(startRot, targetRot, t);
                over.fieldOfView = Mathf.Lerp(startFOV, overviewFOV, t);
            });
    }
}
