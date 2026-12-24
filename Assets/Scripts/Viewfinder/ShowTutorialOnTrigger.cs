using System;
using UnityEngine;

public class ShowTutorialOnTrigger : MonoBehaviour
{
    [SerializeField] private string tutorialMessage;
    [SerializeField] private bool IsPopUp = false;

    [SerializeField, ShowIf(nameof(IsPopUp))] private string title = "Tutorial";
    [SerializeField, ShowIf(nameof(IsPopUp))] private string buttonText = "Got it";
    [SerializeField] private float duration = 2f;

    private void OnTriggerEnter(Collider other)
    {
        if(!IsPopUp) PopUpNotificationManager.Instance.ShowNotification(tutorialMessage, UIAnimationSettings.Swipe(UIEdge.Left), duration);
        else PopUpNotificationManager.Instance.ShowPopUp(title, tutorialMessage, UIAnimationType.Fade, buttonText: buttonText);
        
        Destroy(gameObject);
    }
}
