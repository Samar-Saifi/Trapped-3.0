using System;
using UnityEngine;

public class PhotoStand : MonoBehaviour, IInteractable
{
    [Header("Photo")]
    [SerializeField] private PhotoData photoData;
    [SerializeField] private string interactionPrompt = "Take Photo";
    [SerializeField] private bool takeOnce = true;

    [Header("Visual (Optional)")]
    [Tooltip("Photo object/mesh on the stand to hide after it is picked up.")]
    [SerializeField] private GameObject photoVisual;

    private bool taken;

    public string InteractionPrompt => interactionPrompt;
    public PhotoData PhotoData => photoData;

    public bool IsTaken => taken;
    public event Action<PhotoStand> PickedUp;

    public void RestoreStand()
    {
        taken = false;
        if (photoVisual != null)
            photoVisual.SetActive(true);
    }

    public bool CanInteract(Interactor interactor)
    {
        return photoData != null && (!takeOnce || !taken);
    }

    private void Awake()
    {
        if (photoVisual && photoData) photoVisual.GetComponent<SpriteRenderer>().sprite = photoData.image;
    }

    public void Interact(Interactor interactor)
    {
        if (!CanInteract(interactor)) return;

        PhotoHolder holder = interactor != null
            ? interactor.GetComponentInParent<PhotoHolder>()
            : null;

        if (holder == null)
            holder = FindFirstObjectByType<PhotoHolder>();

        if (holder == null)
        {
            Debug.LogWarning("[PhotoStand] No PhotoHolder found on player or in scene.", this);
            return;
        }

        holder.AddPhoto(photoData);

        if (takeOnce)
        {
            taken = true;
            if (photoVisual != null)
                photoVisual.SetActive(false);
            PickedUp?.Invoke(this);
        }
    }
}

