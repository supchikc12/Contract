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
}
