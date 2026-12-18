using System.Collections.Generic;
using UnityEngine;

// ItemState теперь содержит ТОЛЬКО изменяемые данные предмета (runtime state)
// Вся UI логика перенесена в ItemInstance
public class ItemState : MonoBehaviour
{
    [Header("Неизменяемые данные")]
    public ItemData data;
    public GameObject childrenUI; //Копия этого же обьекта но изменённая под работу с инвентарём
    [Header("Изменяемые характеристики")]
    public int currentStack = 1;
    public float currentDurability = 100f;
    [Tooltip("Остаток применений расходника; -1 = ещё не инициализировано")]
    public int currentUses = -1;
    [Tooltip("Остаток ресурса медицинского предмета (пул HP); -1 = ещё не инициализировано")]
    public float currentResource = -1f;
    [Tooltip("Режим огня: Single — одиночный, Auto — автоматический, Burst — очередь")]
    public FireMode fireMode = FireMode.Single;
    [Header("Узлы оружия (прочность 0–100, только для WeaponData)")]
    public List<WeaponPartState> parts = new List<WeaponPartState>();
    [Header("Содержимое контейнера")]
    public List<ItemStateData> containerItems = new List<ItemStateData>();
    [Header("Установленные модификации")]
    [System.NonSerialized] public List<ItemStateData> installedMods = new List<ItemStateData>();
    [Header("Магазин и патронник")]
    [System.NonSerialized] public ItemStateData installedMagazine;
    [System.NonSerialized] public bool chambered;
    [System.NonSerialized] public AmmoData chamberedAmmo;
    [Header("Уникальная информация")]
    public string uniqueId;

    [System.NonSerialized] private bool fireModeInitialized;

    private void Awake()
    {
        // Генерируем уникальный ID при создании, если не задан
        if (string.IsNullOrEmpty(uniqueId))
        {
            uniqueId = System.Guid.NewGuid().ToString();
        }
    }

    // Поиск ItemState по родителям без учета activeInHierarchy
    public static ItemState FindInParents(Transform start)
    {
        Transform current = start;
        while (current != null)
        {
            ItemState state = current.GetComponent<ItemState>();
            if (state != null) return state;
            current = current.parent;
        }
        return null;
    }

    // Метод для проверки валидности состояния
    public bool IsValid()
    {
        return data != null && currentStack > 0 && currentDurability > 0;
    }

    // Создание копии данных (для экипировки/снятия)
    public ItemStateData GetStateData()
    {
        return new ItemStateData
        {
            data = this.data,
            currentStack = this.currentStack,
            currentDurability = this.currentDurability,
            currentUses = this.currentUses,
            currentResource = this.currentResource,
            uniqueId = this.uniqueId,
            containerItems = this.containerItems != null
            ? new List<ItemStateData>(this.containerItems)
            : new List<ItemStateData>(),
            installedMods = this.installedMods != null
            ? new List<ItemStateData>(this.installedMods)
            : new List<ItemStateData>(),
            parts = this.parts != null
            ? new List<WeaponPartState>(this.parts)
            : new List<WeaponPartState>()
        };
    }

    // Применение сохраненных данных
    public void SetStateData(ItemStateData stateData)
    {
        this.data = stateData.data;
        this.currentStack = stateData.currentStack;
        this.currentDurability = stateData.currentDurability;
        this.currentUses = stateData.currentUses;
        this.currentResource = stateData.currentResource;
        this.uniqueId = stateData.uniqueId;
        this.containerItems = stateData.containerItems != null
            ? new List<ItemStateData>(stateData.containerItems)
            : new List<ItemStateData>();
        this.installedMods = stateData.installedMods != null
            ? new List<ItemStateData>(stateData.installedMods)
            : new List<ItemStateData>();
        this.parts = stateData.parts != null
            ? new List<WeaponPartState>(stateData.parts)
            : new List<WeaponPartState>();
        fireModeInitialized = false;
    }

    // Применяет режим огня по умолчанию из WeaponData, если режим ещё не выбран
    // или текущий не входит в список доступных.
    public void ApplyDefaultFireMode(WeaponData weapon)
    {
        if (weapon == null) return;

        if (weapon.fireModes == null || weapon.fireModes.Count == 0)
        {
            fireMode = FireMode.Single;
            fireModeInitialized = true;
            return;
        }

        if (fireModeInitialized && weapon.fireModes.Contains(fireMode))
            return;

        fireMode = weapon.defaultFireMode;
        if (!weapon.fireModes.Contains(fireMode))
            fireMode = weapon.fireModes[0];
        fireModeInitialized = true;
    }

    public bool IsEmptyContainer()
    {
        return containerItems == null || containerItems.Count == 0;
    }

    // ---- Узлы оружия ----

    // Инициализирует недостающие узлы (только для оружия).
    public void EnsureParts(WeaponData weapon)
    {
        if (weapon == null) return;
        if (parts == null) parts = new List<WeaponPartState>();

        foreach (WeaponPartType part in System.Enum.GetValues(typeof(WeaponPartType)))
        {
            if (IndexOfPart(part) >= 0) continue;
            parts.Add(new WeaponPartState { part = part, durability = 100f });
        }
    }

    // Изнашивает узлы оружия за выстрел.
    public void WearParts(WeaponData weapon)
    {
        if (weapon == null) return;
        EnsureParts(weapon);

        float cost = weapon.durabilityCostPerShot;
        if (cost <= 0f || weapon.wearingParts == null || weapon.wearingParts.Count == 0) return;

        for (int i = 0; i < weapon.wearingParts.Count; i++)
        {
            int index = IndexOfPart(weapon.wearingParts[i]);
            if (index < 0) continue;

            WeaponPartState state = parts[index];
            state.durability = Mathf.Max(0f, state.durability - cost);
            parts[index] = state;
        }
    }

    // Прочность узла (100, если узла нет).
    public float GetPartDurability(WeaponPartType part)
    {
        int index = IndexOfPart(part);
        return index >= 0 ? parts[index].durability : 100f;
    }

    // Полностью чинит узел (прочность -> 100).
    public void RepairPart(WeaponPartType part)
    {
        int index = IndexOfPart(part);
        if (index < 0) return;

        WeaponPartState state = parts[index];
        state.durability = 100f;
        parts[index] = state;
    }

    // Минимальная прочность среди узлов (100, если узлов нет).
    public float MinPartDurability
    {
        get
        {
            if (parts == null || parts.Count == 0) return 100f;
            float min = 100f;
            for (int i = 0; i < parts.Count; i++)
                min = Mathf.Min(min, parts[i].durability);
            return min;
        }
    }

    // Клин: любая деталь изношена ниже порога.
    public bool IsJammed
    {
        get
        {
            if (parts == null) return false;
            for (int i = 0; i < parts.Count; i++)
            {
                if (parts[i].durability < WeaponPartState.JamThreshold)
                    return true;
            }
            return false;
        }
    }

    private int IndexOfPart(WeaponPartType part)
    {
        if (parts == null) return -1;
        for (int i = 0; i < parts.Count; i++)
        {
            if (parts[i].part == part) return i;
        }
        return -1;
    }
}

// Структура для передачи данных между компонентами (без MonoBehaviour)
[System.Serializable]
public struct ItemStateData
{
    public ItemData data;
    public int currentStack;
    public float currentDurability;
    public int currentUses;
    public float currentResource;
    public string uniqueId;
    // Не сериализуем вложенные контейнеры: иначе Unity уходит в рекурсию
    // при сериализации (Serialization depth limit 10 exceeded)
    [System.NonSerialized] public List<ItemStateData> containerItems;
    // Установленные модификации оружия (только runtime)
    [System.NonSerialized] public List<ItemStateData> installedMods;
    // Износ узлов оружия (сохраняемое состояние)
    public List<WeaponPartState> parts;
}
