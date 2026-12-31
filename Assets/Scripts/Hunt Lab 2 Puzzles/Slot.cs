using UnityEngine;
using TMPro;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Unity.VisualScripting;

public class Slot : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler, IPointerDownHandler
{
    private ItemSO item;
    public bool hovering;
    private Image itemImg;
    private Inventory inventory;
    private Image BGImg;
    private void Awake()
    {
        itemImg = transform.GetChild(1).GetComponent<Image>();
        BGImg = transform.GetChild(0).GetComponent<Image>();
        inventory = GameObject.Find("InventorySystem").GetComponent<Inventory>();
    }

    public ItemSO GetItem()
    {
        return item;
    }

    public void setItem(ItemSO new_item)
    {
        Debug.Log("Setting item: " + new_item.name);
        item = new_item;
        UpdateSlot();
    }

    public void UpdateSlot()
    {
        Debug.Log("Updating slot for item: " + (item != null ? item.name : "null"));
        if (item != null)
        {
            itemImg.sprite = item.itemImg;
            itemImg.enabled = true;
        }
        else
        {
            itemImg.sprite = null;
            itemImg.enabled = false;
        }
    }

    public void clearSlot()
    {
        if (item != null)
        {
            item = null;
            itemImg.sprite = null;
        }
    }

    public bool hasItem() 
    { 
        return (item != null);   
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        hovering = true;
        BGImg.color = Color.darkGreen;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hovering = false;
        BGImg.color = Color.grey;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        Debug.Log(item.name);
        if (item == null) return;
        if (inventory == null) return;
        inventory.selectedItem = item;
        Debug.Log(item.name);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        Debug.Log(item.name);
    }
}
