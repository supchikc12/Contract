using System.Collections.Generic;
using UnityEngine;


public class DropAction : IItemAction
{
    public string ActionName => "Выбросить";

    public bool CanExecute(ItemInstance item)
    {
        if (item == null) return false;

        return item != null; // любой предмет можно выбросить
    }

    public void Execute(ItemInstance item)
    {
        InventoryManager.Instance.DropItem(item);
    }
}

public class UseAction : IItemAction
{
    public string ActionName => "Использовать";

    public bool CanExecute(ItemInstance item)
    {
        return ConsumableUseService.CanUse(item);
    }

    public void Execute(ItemInstance item)
    {
        if (!ConsumableUseService.CanUse(item)) return;

        ItemState state = item.GetItemState();
        ConsumableData data = state != null ? state.data as ConsumableData : null;
        if (data == null) return;

        if (data.target == ConsumableTarget.BodyPart)
        {
            EffectsHUD hud = Object.FindAnyObjectByType<EffectsHUD>();
            if (hud != null && hud.BeginTreatment(item))
                return;

            BodyPartInspectionUI ui = Object.FindAnyObjectByType<BodyPartInspectionUI>();
            if (ui != null && ui.BeginTreatment(item))
                return;

            Debug.LogWarning("Нет UI выбора части тела для расходника.");
            return;
        }

        ConsumableUseController controller = item.GetComponentInParent<ConsumableUseController>();
        if (controller == null)
            controller = Object.FindAnyObjectByType<ConsumableUseController>();

        bool started = controller != null
            ? controller.BeginUse(item, null)
            : ConsumableUseService.TryUse(item, null);

        if (!started)
            Debug.LogWarning("Не удалось использовать расходник.");
    }
}

public class EquipeItem : IItemAction
{
    public string ActionName => "Экипировать";

    public bool CanExecute(ItemInstance item)
    {
        if (item == null) return false;

        ItemState itemState = item.GetItemState();
        if (itemState == null || itemState.data == null) return false;

        // Если предмет уже лежит в слоте — нельзя его "экипировать" еще раз
        if (item.transform.parent != null && item.transform.parent.GetComponent<EquipmentSlot>() != null)
            return false;

        return (itemState.data.category & (ItemCategory.Backpack | ItemCategory.Armor | ItemCategory.Weapon | ItemCategory.SecondaryWeapons | ItemCategory.LightWeapon | ItemCategory.Helmet | ItemCategory.Rig)) != 0;
    }

    public void Execute(ItemInstance item)
    {
        // Ищем все слоты на сцене
        EquipmentSlot[] slots = Object.FindObjectsByType<EquipmentSlot>();
        foreach (var slot in slots)
        {
            if (slot.CanEquip(item.GetItemState()) && slot.IsEmpty)
            {
                slot.EquipItem(item);

                return;
            }
        }
        Debug.LogWarning("Нет подходящего свободного слота для этого предмета!");
    }
}

// Открывает окно модификации оружия
public class ModifyWeaponAction : IItemAction
{
    public string ActionName => "Модифицировать";

    public bool CanExecute(ItemInstance item)
    {
        if (item == null) return false;

        ItemState itemState = item.GetItemState();
        if (itemState == null || itemState.data == null) return false;

        return (itemState.data.category & ItemCategory.Weapon) != 0;
    }

    public void Execute(ItemInstance item)
    {
        if (WeaponModdingUI.Instance == null)
        {
            Debug.LogWarning("WeaponModdingUI не найден в сцене!");
            return;
        }

        WeaponModdingUI.Instance.Open(item);
    }
}

// Новый класс для снятия предмета из слота
public class UnequipAction : IItemAction
{
    public string ActionName => "Снять";

    public bool CanExecute(ItemInstance item)
    {
        if (item == null) return false;
        // Доступно только если предмет находится внутри слота
        return item.transform.parent != null && item.transform.parent.GetComponent<EquipmentSlot>() != null;
    }

    public void Execute(ItemInstance item)
    {
        EquipmentSlot slot = item.transform.parent.GetComponent<EquipmentSlot>();
        if (slot != null)
        {
            slot.UnequipItem();
        }
    }
}

public class SplitAction : IItemAction
{
    public string ActionName => "Разделить";

    public bool CanExecute(ItemInstance item)
    {
        if (item == null) return false;
        ItemState state = item.GetItemState();

        // Разделять можно только если предметов больше 1 и предмет не надет в слот
        return state != null && state.currentStack > 1 && item.transform.parent.GetComponent<EquipmentSlot>() == null;
    }

    public void Execute(ItemInstance item)
    {
        ItemState state = item.GetItemState();

        // Вычисляем половину (округляем вниз, чтобы не потерять патроны)
        int halfAmount = state.currentStack / 2;

        // Отнимаем у оригинала
        state.currentStack -= halfAmount;
        item.UpdateStackUI();

        // КЛОНИРУЕМ сам объект (вместе со всей его сеткой и UI)
        GameObject cloneObj = Object.Instantiate(item.gameObject, item.transform.parent);
        ItemInstance cloneItem = cloneObj.GetComponent<ItemInstance>();

        // Настраиваем клон
        ItemState cloneState = cloneItem.GetItemState();
        cloneState.currentStack = halfAmount;
        cloneState.uniqueId = System.Guid.NewGuid().ToString(); // Даем новый ID

        cloneItem.Init();

        // Пытаемся положить клон в первую свободную ячейку этой же сетки
        InitializeGrid grid = item.GetComponentInParent<InitializeGrid>();
        InventoryGrid filter = item.GetComponentInParent<InventoryGrid>();

        if (grid != null && filter != null)
        {
            bool placed = InventoryManager.Instance.TryPlaceInGridFirstFree(cloneItem, grid, filter);
            if (!placed)
            {
                // Если места нет — выкидываем на землю
                InventoryManager.Instance.DropItem(cloneItem);
            }
        }
    }
}


public class UnloadMagazineAction : IItemAction
{
    public string ActionName => "Разгрузить";

    public bool CanExecute(ItemInstance item)
    {
        if (item == null) return false;

        ItemState state = item.GetItemState();
        if (state == null || state.data == null) return false;

        MagazineData magazine = state.data as MagazineData;
        if (magazine == null) return false;

        return state.containerItems != null && state.containerItems.Count > 0;
    }

    public void Execute(ItemInstance item)
    {
        ItemState state = item.GetItemState();
        if (state == null) return;

        InventoryManager manager = InventoryManager.Instance;
        if (manager == null) return;

        List<ItemStateData> contents = MagazineService.TakeAll(state);

        for (int i = 0; i < contents.Count; i++)
        {
            ItemStateData data = contents[i];
            if (data.data == null || data.data.modelPrefab2D == null)
            {
                MagazineService.PutBack(state, data);
                continue;
            }

            GameObject obj = Object.Instantiate(data.data.modelPrefab2D, manager.transform);
            ItemInstance ammoItem = obj != null ? obj.GetComponent<ItemInstance>() : null;
            if (ammoItem == null)
            {
                if (obj != null) Object.Destroy(obj);
                MagazineService.PutBack(state, data);
                continue;
            }

            ItemState ammoState = ammoItem.GetItemState();
            if (ammoState != null) ammoState.SetStateData(data);
            ammoItem.Init();

            if (manager.TryAddItemToInventory(ammoItem))
                continue;

            // Некуда положить — возвращаем патроны в магазин
            Object.Destroy(obj);
            MagazineService.PutBack(state, data);
        }

        item.UpdateStackUI();

        if (MagazineService.GetRounds(state) > 0)
            Debug.LogWarning("Некуда положить часть патронов — они остались в магазине.");
        else
            Debug.Log("Магазин разгружен.");
    }
}


public class EjectMagazineAction : IItemAction
{
    public string ActionName => "Извлечь магазин";

    public bool CanExecute(ItemInstance item)
    {
        if (item == null) return false;

        ItemState state = item.GetItemState();
        if (state == null || state.data == null) return false;

        WeaponData weapon = state.data as WeaponData;
        if (weapon == null) return false;

        return state.installedMagazine.data != null;
    }

    public void Execute(ItemInstance item)
    {
        ItemState state = item.GetItemState();
        if (state == null) return;

        if (MagazineService.EjectInstalled(state))
            Debug.Log("Магазин извлечён.");
        else
            Debug.LogWarning("Некуда положить магазин.");
    }
}
