
using TMPro;
using UnityEngine;

public class CommPuzzle : MonoBehaviour
{
    public GameObject commUI;
    public TextMeshProUGUI curCombTxt;

    private int[] correct_comb = { 1, 0, 0, 0, 1, 0, 1 };
    private int[] cur_comb = { 0, 0, 0, 0, 0, 0, 0 };

    private bool isUI = false;
    private bool isSolved = false;

    void Start()
    {
        commUI.SetActive(false);
        UpdateCombinationText();
    }
    private void LateUpdate()
    {
        if (isUI)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    public void toggleUI()
    {
        if (isSolved)
            return;

        isUI = !isUI;

        if (isUI)
        {
            ResetCombination();
        }

        commUI.SetActive(isUI);

        Cursor.lockState = isUI ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = isUI;

        Time.timeScale = isUI ? 0f : 1f;
    }

    public void ResetCombination()
    {
        for (int i = 0; i < cur_comb.Length; i++)
        {
            cur_comb[i] = 0;
        }

        UpdateCombinationText();
    }

    private void toggleCombination(int i)
    {
        cur_comb[i] = cur_comb[i] == 0 ? 1 : 0;

        UpdateCombinationText();
        CheckCombination();
    }

    private void UpdateCombinationText()
    {
        curCombTxt.text = string.Join("-", cur_comb);
    }

    private bool CheckCombination()
    {
        for (int i = 0; i < correct_comb.Length; i++)
        {
            if (cur_comb[i] != correct_comb[i])
                return false;
        }

        // Puzzle solved
        isSolved = true;
        isUI = false;

        commUI.SetActive(false);

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        Time.timeScale = 1f;

        Debug.Log("Communication frequency matched!");

        return true;
    }

    public void closeUI()
    {
        commUI.SetActive(false);
    }
    public void btn1()
    {
        toggleCombination(0);
        toggleCombination(4);
    }

    public void btn2()
    {
        toggleCombination(6);
    }

    public void btn3()
    {
        toggleCombination(1);
    }

    public void btn4()
    {
        toggleCombination(2);
        toggleCombination(3);
        toggleCombination(5);
    }

    public void close()
    {
        commUI.SetActive(true);
        toggleUI();
    }
}
