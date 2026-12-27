
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;

public class ButtonDown : MonoBehaviour, IPointerDownHandler
{
    public UnityEvent onButtonDown;

    public void OnPointerDown(PointerEventData eventData)
    {
        onButtonDown.Invoke();
    }
}
