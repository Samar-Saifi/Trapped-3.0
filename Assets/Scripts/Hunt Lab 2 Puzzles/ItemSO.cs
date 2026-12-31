using UnityEngine;

[CreateAssetMenu(fileName = "NewItem", menuName = "Inventory/Item")]
public class ItemSO : ScriptableObject
{
    public string itemName;
    public Sprite itemImg;
    public GameObject itemPrefab;
    public GameObject pickable_itemPrefab;
}
