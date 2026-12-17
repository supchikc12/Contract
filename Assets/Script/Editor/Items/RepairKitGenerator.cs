using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Создаёт ассеты расходников ремонта и их 2D-префабы для инвентаря.
public static class RepairKitGenerator
{
    private const string Folder = "Assets/Data/Items/RepairKits";

    [MenuItem("Tools/Contract/Generate Repair Kits")]
    public static void Generate()
    {
        Create("Очиститель-смазка", "repair_cleaner", "Assets/Textures/Placeholders/Underbarrel_Placeholder.png",
            WeaponPartType.Barrel, WeaponPartType.Bolt, WeaponPartType.Feed, WeaponPartType.Trigger);
        Create("Ремнабор", "repair_kit", "Assets/Textures/Placeholders/Grip_Placeholder.png",
            WeaponPartType.Bolt, WeaponPartType.Feed, WeaponPartType.Trigger, WeaponPartType.Optic);
        Create("Полироль-паста", "repair_polish", "Assets/Textures/Placeholders/Stock_Placeholder.png",
            WeaponPartType.Barrel, WeaponPartType.Bolt, WeaponPartType.Feed);
        Create("Оптический набор", "repair_optic", "Assets/Textures/Placeholders/Scope_Placeholder.png",
            WeaponPartType.Optic);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("Расходники ремонта созданы в " + Folder);
    }

    private static void Create(string itemName, string id, string iconPath, params WeaponPartType[] parts)
    {
        ItemPrefabPaths.EnsureFolder(Folder);

        string path = Folder + "/" + itemName + ".asset";
        RepairKitData data = AssetDatabase.LoadAssetAtPath<RepairKitData>(path);
        if (data == null)
        {
            data = ScriptableObject.CreateInstance<RepairKitData>();
            AssetDatabase.CreateAsset(data, path);
        }

        data.id = id;
        data.itemName = itemName;
        data.prefabName = itemName;
        data.category = ItemCategory.RepairKit;
        data.size = new Vector2Int(1, 1);
        data.maxStackSize = 1;
        data.icon = AssetDatabase.LoadAssetAtPath<Sprite>(iconPath);
        data.repairableParts = new List<WeaponPartType>(parts);
        EditorUtility.SetDirty(data);

        // 2D-префаб для инвентаря (3D-префаб расходникам не нужен).
        data.modelPrefab2D = ItemPrefabFactory.Create2D(data, PrefabOverwriteMode.Overwrite);
        EditorUtility.SetDirty(data);
    }
}
