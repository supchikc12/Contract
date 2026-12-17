using UnityEngine;
using UnityEngine.EventSystems;

// Drop-зона в окне верстака: слот оружия или узел для ремонта.
public class WorkbenchDropSlot : MonoBehaviour, IDropHandler
{
    public enum SlotKind { Weapon, Part }

    public WorkbenchUI owner;
    public SlotKind kind;
    public WeaponPartType part;

    public void OnDrop(PointerEventData eventData)
    {
        if (owner == null || eventData == null || eventData.pointerDrag == null) return;

        ItemInstance item = eventData.pointerDrag.GetComponent<ItemInstance>();
        if (item == null) return;

        if (kind == SlotKind.Weapon)
            owner.SetWeapon(item);
        else
            owner.TryRepair(part, item);
    }
}
