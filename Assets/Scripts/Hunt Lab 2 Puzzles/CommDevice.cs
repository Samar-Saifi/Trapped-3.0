using UnityEngine;

public class CommDevice : MonoBehaviour,IInteractable
{
    private CommPuzzle commPuzzle; // Reference to the CommPuzzle script
    private Inventory inventory; // Reference to the Inventory script
    [SerializeField]private GameObject RepairUI;
    public bool isRepaired = false; // Track whether the comm device is repaired

    public void Start()
    {
        commPuzzle = GameObject.Find("CommPuzzle").GetComponent<CommPuzzle>();
        inventory = GameObject.Find("InventorySystem").GetComponent<Inventory>();
    }
    public void Interact(Interactor interactor)
    {
        if (isRepaired)
        {
            commPuzzle.toggleUI();
            gameObject.SetActive(false); // Disable the comm device object when interacting
        }
        else
        {
            inventory.toggleUI();
            RepairUI.SetActive(inventory.inventoryUI.activeInHierarchy);
        }

    }
}
