using UnityEngine;

public class RepairPuzzle : MonoBehaviour
{
    public ItemSO[] requiredItems; // Array to hold the required items for the puzzle
    private Inventory inventory; // Reference to the Inventory script
    [SerializeField] private GameObject repairUI; // Reference to the repair UI GameObject
    [SerializeField] private CommDevice commDevice;
    private int progress = 0; // Track the progress of the puzzle
    private void Start()
    {
        GameObject inventoryObject = GameObject.Find("InventorySystem");

        if (inventoryObject == null)
        {
            Debug.LogError("InventorySystem GameObject not found!");
            return;
        }

        inventory = inventoryObject.GetComponent<Inventory>();

        if (inventory == null)
        {
            Debug.LogError("Inventory component not found!");
            return;
        }

    }

    public void useItem()
    {
        if (inventory == null)
        {
            Debug.LogError("Inventory reference is missing!");
            return;
        }

        if (inventory.selectedItem == null)
        {
            Debug.Log("No item selected!");
            return;
        }

        ItemSO selected = inventory.selectedItem;

        Debug.Log("Attempting to use item: " + selected.itemName);

        foreach (ItemSO item in requiredItems)
        {
            if (selected == item)
            {
                progress++;

                inventory.dropItem();

                // Clear selected item after using it
                inventory.selectedItem = null;

                Debug.Log("Used item: " + item.itemName);
                Debug.Log("Repair progress: " + progress + "/" + requiredItems.Length);

                if (progress >= requiredItems.Length)
                {
                    Debug.Log("Repair completed!");
                    commDevice.isRepaired = true;
                }

                return;
            }
        }

        Debug.Log("This item is not required for the repair!");
    }

    private void LateUpdate()
    {
        if (inventory.inventoryUI.activeInHierarchy)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    public void closeRepairUI() {repairUI.SetActive(false);}
}
