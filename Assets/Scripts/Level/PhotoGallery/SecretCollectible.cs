using System;
using UnityEngine;

namespace Trapped.PhotoGallery
{
    [RequireComponent(typeof(Collider))]
    public class SecretCollectible : MonoBehaviour
    {
        [SerializeField] private float rotateSpeed = 90f;
        [SerializeField] private AudioSource audioSource;

        private Collider triggerCollider;

        public bool IsCollected { get; private set; }
        public event Action Collected;

        private void Awake()
        {
            triggerCollider = GetComponent<Collider>();
            if (triggerCollider != null) triggerCollider.isTrigger = true;
            if (audioSource == null) audioSource = GetComponent<AudioSource>();
        }

        private void Update()
        {
            if (!IsCollected)
            {
                transform.Rotate(Vector3.up, rotateSpeed * Time.deltaTime, Space.World);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (IsCollected) return;
            if (other.GetComponentInParent<PhotoInventory>() == null && other.GetComponentInParent<FirstPersonController>() == null)
            {
                return;
            }

            IsCollected = true;
            if (audioSource != null && audioSource.clip != null) audioSource.Play();
            Collected?.Invoke();
            gameObject.SetActive(false);
        }

        public void MarkAlreadyCollected()
        {
            IsCollected = true;
            gameObject.SetActive(false);
        }

        public void ResetCollectible()
        {
            IsCollected = false;
            gameObject.SetActive(true);
        }
    }
}
