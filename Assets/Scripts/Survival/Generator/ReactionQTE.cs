
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;
using System;

[DisallowMultipleComponent]
public class ReactionQTE : MonoBehaviour
{
    [Header("QTE UI")]
    [SerializeField] private GameObject qtePanel;
    [SerializeField] private TMP_Text keyDisplay;
    [SerializeField] private Image timerFill;

    private readonly Key[] possibleKeys =
    {
        Key.R, Key.T, Key.Y, Key.F,
        Key.H, Key.V, Key.B, Key.N
    };

    private Key targetKey;
    private float timeRemaining;
    private float totalTime;
    private bool isActive;

    public bool IsActive => isActive;
    public string TargetKey => targetKey.ToString();
    public float TimeRemaining => timeRemaining;

    public float TimerProgress => totalTime > 0
        ? Mathf.Clamp01(timeRemaining / totalTime) : 0f;

    public event Action<bool> OnCompleted;

    private void Start()
    {
        qtePanel.SetActive(false);
    }

    public void Begin(GeneratorQTE.Difficulty difficulty)
    {
        targetKey = possibleKeys[
            UnityEngine.Random.Range(0, possibleKeys.Length)];

        totalTime = difficulty switch
        {
            GeneratorQTE.Difficulty.Easy => 3f,
            GeneratorQTE.Difficulty.Medium => 2f,
            GeneratorQTE.Difficulty.Hard => 1f,
            _ => 3f
        };

        timeRemaining = totalTime;
        isActive = true;

        keyDisplay.text = targetKey.ToString();
        timerFill.fillAmount = 1f;
        qtePanel.SetActive(true);
    }

    private void Update()
    {
        if (!isActive) return;

        timeRemaining -= Time.deltaTime;
        timerFill.fillAmount = TimerProgress;

        if (timeRemaining <= 0f)
        {
            Finish(false);
            return;
        }

        if (Keyboard.current == null) return;

        foreach (Key key in possibleKeys)
        {
            if (Keyboard.current[key].wasPressedThisFrame)
            {
                Finish(key == targetKey);
                return;
            }
        }
    }

    private void Finish(bool success)
    {
        Cancel();

        Debug.Log(success ? "QTE Passed!" : "QTE Failed!");

        OnCompleted?.Invoke(success);
    }

    public void Cancel()
    {
        isActive = false;

        if (qtePanel != null)
            qtePanel.SetActive(false);
    }
}
