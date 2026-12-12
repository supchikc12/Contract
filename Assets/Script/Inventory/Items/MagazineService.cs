using System.Collections.Generic;
using UnityEngine;

// Логика магазина: счётчик патронов, загрузка и выгрузка содержимого.
// Содержимое хранится в ItemState.containerItems как снимки ItemStateData,
// поэтому патроны — реальные предметы, их можно достать обратно.
public static class MagazineService
{
    public static int GetRounds(ItemState state)
    {
        if (state == null || state.containerItems == null) return 0;

        int rounds = 0;
        for (int i = 0; i < state.containerItems.Count; i++)
            rounds += state.containerItems[i].currentStack;

        return rounds;
    }

    public static bool CanAccept(MagazineData magazine, AmmoData ammo)
    {
        return magazine != null && ammo != null && magazine.caliber == ammo.caliber;
    }

    // Добавляет патроны в магазин. Ёмкость проверяет вызывающий.
    public static void AddRounds(ItemState state, AmmoData ammo, int rounds)
    {
        if (state == null || ammo == null || rounds <= 0) return;

        if (state.containerItems == null)
            state.containerItems = new List<ItemStateData>();

        // Доливаем в существующий стак того же ассета
        for (int i = 0; i < state.containerItems.Count && rounds > 0; i++)
        {
            ItemStateData entry = state.containerItems[i];
            if (entry.data != ammo) continue;

            int space = Mathf.Max(0, Mathf.Max(1, ammo.maxStackSize) - entry.currentStack);
            int move = Mathf.Min(space, rounds);
            if (move <= 0) continue;

            entry.currentStack += move;
            rounds -= move;
            state.containerItems[i] = entry;
        }

        // Остаток — новыми стаками
        while (rounds > 0)
        {
            int stack = Mathf.Min(rounds, Mathf.Max(1, ammo.maxStackSize));
            state.containerItems.Add(new ItemStateData
            {
                data = ammo,
                currentStack = stack,
                currentDurability = ammo.maxDurability,
                uniqueId = System.Guid.NewGuid().ToString()
            });
            rounds -= stack;
        }
    }

    // Забирает всё содержимое магазина списком снимков.
    public static List<ItemStateData> TakeAll(ItemState state)
    {
        List<ItemStateData> result = state != null && state.containerItems != null
            ? new List<ItemStateData>(state.containerItems)
            : new List<ItemStateData>();

        if (state != null)
            state.containerItems = new List<ItemStateData>();

        return result;
    }

    // Возвращает снимок обратно в магазин (если некуда положить в инвентаре).
    public static void PutBack(ItemState state, ItemStateData data)
    {
        if (state == null) return;

        if (state.containerItems == null)
            state.containerItems = new List<ItemStateData>();

        state.containerItems.Add(data);
    }

    // --- Магазин в оружии ---

    public static bool CanInstall(WeaponData weapon, MagazineData magazine)
    {
        return weapon != null && magazine != null && weapon.caliber == magazine.caliber;
    }

    // Снимает установленный магазин и кладёт его в инвентарь.
    public static bool EjectInstalled(ItemState weaponState)
    {
        if (weaponState == null || weaponState.installedMagazine.data == null) return false;

        InventoryManager manager = InventoryManager.Instance;
        ItemStateData data = weaponState.installedMagazine;

        if (manager == null || data.data == null || data.data.modelPrefab2D == null)
            return false;

        // Инвентарь может быть закрыт: на время извлечения включаем его,
        // чтобы сетки и ячейки успели инициализироваться (как при подборе).
        bool wasActive = manager.gameObject.activeSelf;
        if (!wasActive) manager.gameObject.SetActive(true);

        try
        {
            GameObject obj = Object.Instantiate(data.data.modelPrefab2D, manager.transform);
            ItemInstance item = obj != null ? obj.GetComponent<ItemInstance>() : null;
            if (item == null)
            {
                if (obj != null) Object.Destroy(obj);
                return false;
            }

            ItemState itemState = item.GetItemState();
            if (itemState != null) itemState.SetStateData(data);
            item.Init();

            if (manager.TryAddItemToInventory(item))
            {
                weaponState.installedMagazine = default;
                return true;
            }

            Object.Destroy(obj);
            return false;
        }
        finally
        {
            if (!wasActive) manager.gameObject.SetActive(false);
        }
    }

    // Устанавливает магазин-предмет в оружие; старый — в инвентарь.
    // Возвращает true; предмет-магазин уничтожается вызывающим.
    public static bool Install(ItemState weaponState, ItemInstance magazineItem)
    {
        if (weaponState == null || magazineItem == null) return false;

        ItemState magState = magazineItem.GetItemState();
        WeaponData weapon = weaponState.data as WeaponData;
        MagazineData magazine = magState != null ? magState.data as MagazineData : null;
        if (!CanInstall(weapon, magazine)) return false;

        if (weaponState.installedMagazine.data != null && !EjectInstalled(weaponState))
            return false;

        weaponState.installedMagazine = magState.GetStateData();
        return true;
    }

    // Патроны в установленном магазине оружия
    public static int GetInstalledRounds(ItemState weaponState)
    {
        if (weaponState == null || weaponState.installedMagazine.data == null) return 0;

        List<ItemStateData> items = weaponState.installedMagazine.containerItems;
        if (items == null) return 0;

        int rounds = 0;
        for (int i = 0; i < items.Count; i++)
            rounds += items[i].currentStack;

        return rounds;
    }

    // Ёмкость установленного магазина (0, если магазин не установлен)
    public static int GetInstalledCapacity(ItemState weaponState)
    {
        if (weaponState == null || weaponState.installedMagazine.data == null) return 0;

        MagazineData magazine = weaponState.installedMagazine.data as MagazineData;
        return magazine != null ? magazine.ammoCapacity : 0;
    }

    // Достаёт один патрон из установленного магазина (подача в патронник)
    public static AmmoData TakeRound(ItemState weaponState)
    {
        if (weaponState == null || weaponState.installedMagazine.data == null) return null;

        List<ItemStateData> items = weaponState.installedMagazine.containerItems;
        if (items == null || items.Count == 0) return null;

        ItemStateData entry = items[0];
        AmmoData ammo = entry.data as AmmoData;
        if (ammo == null)
        {
            items.RemoveAt(0);
            return TakeRound(weaponState);
        }

        entry.currentStack--;
        if (entry.currentStack <= 0) items.RemoveAt(0);
        else items[0] = entry;

        return ammo;
    }
}
