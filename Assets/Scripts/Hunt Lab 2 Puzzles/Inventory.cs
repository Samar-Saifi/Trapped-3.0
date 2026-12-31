using UnityEngine;
using System.Collections.Generic;
using UnityEngine.InputSystem;
using TMPro;
public class Inventory : MonoBehaviour
{
    public GameObject inventorySlots;
    public GameObject inventoryUI;
    private List<Slot> slots = new List<Slot>();
    public ItemSO selectedItem;
    public GameObject commDevice;
    //public TextMeshProUGUI itemText;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        inventoryUI.SetActive(true);
        inventoryUI.SetActive(false);
        slots.AddRange(inventorySlots.GetComponentsInChildren<Slot>());
        commDevice = GameObject.Find("Comm Device");
    }

    
    // Update is called once per frame
    private void Update()
    {

    }
    public void AddItem(ItemSO item)
    {
        foreach (Slot slot in slots)
        {
            if (!slot.hasItem())
            {
                slot.setItem(item);
                return;
            }
        }
    }

    public void equipItem()
    {
        if (selectedItem == null) return;
        Debug.Log("equipItem function from inventory");
        Time.timeScale = 1f;
        inventoryUI.SetActive(false);

    }

    public void dropItem()
    {
        if (selectedItem == null) return;
        foreach (Slot slot in slots)
        {
            if (slot.GetItem() == selectedItem)
            {
                slot.clearSlot();

                break;
            }
        }
    }

    public void toggleUI()
    {
        inventoryUI.SetActive(!inventoryUI.activeSelf);
        Time.timeScale = inventoryUI.activeSelf ? 0f : 1f;
        Cursor.lockState = inventoryUI.activeSelf ? CursorLockMode.None : CursorLockMode.Locked;
        commDevice.SetActive(!inventoryUI.activeSelf);
    }
}
