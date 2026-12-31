using UnityEngine;

public class Items : MonoBehaviour,IInteractable
{
    public ItemSO item;
    private Inventory inventory;
    public void Interact(Interactor interactor)
    {
        inventory.AddItem(item);
        gameObject.SetActive(false);
    }

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        inventory = GameObject.Find("InventorySystem").GetComponent<Inventory>();

    }

    // Update is called once per frame
    void Update()
    {
        
    }
}
