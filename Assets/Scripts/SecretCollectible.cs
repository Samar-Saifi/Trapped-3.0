using UnityEngine;

namespace Trapped.Gameplay
{
    public class SecretCollectible : MonoBehaviour
    {
        public GameObject visualRoot;
        [HideInInspector] public TrappedGameplayController controller;
        bool collected;

        public bool IsCollected => collected;

        public void SetCollected(bool state)
        {
            collected = state;
            enabled = !state;
            if (visualRoot != null) visualRoot.SetActive(!state);
        }

        void Update()
        {
            if (!collected && visualRoot != null)
                visualRoot.transform.Rotate(0f, 55f * Time.deltaTime, 0f, Space.Self);
        }

        void OnTriggerEnter(Collider other)
        {
            if (collected || controller == null) return;
            if (other.GetComponentInParent<FirstPersonController>() != null)
            {
                SetCollected(true);
                controller.NotifySecretCollectibleFound();
            }
        }
    }
}
