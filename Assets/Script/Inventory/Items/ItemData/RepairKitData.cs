using System.Collections.Generic;
using UnityEngine;

// Расходник для ремонта оружия на верстаке. Чинит узлы из repairableParts.
[CreateAssetMenu(fileName = "New Repair Kit", menuName = "Inventory/Repair Kit Data")]
public class RepairKitData : ItemData
{
    [Header("Ремонт")]
    [Tooltip("Какие узлы оружия чинит этот расходник")]
    public List<WeaponPartType> repairableParts = new List<WeaponPartType>();

    public bool CanRepair(WeaponPartType part)
    {
        return repairableParts != null && repairableParts.Contains(part);
    }
}
