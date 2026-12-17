using System.Collections.Generic;
using UnityEngine;

// Данные оружия. Общие поля предмета наследуются от EquippableData.
[CreateAssetMenu(fileName = "New Weapon", menuName = "Inventory/Weapon Data")]
public class WeaponData : EquippableData
{
    [Header("Оружие")]
    public WeaponClass weaponClass = WeaponClass.Primary;
    public float damage = 30f;
    public float fireRate = 600f;
    public string caliber;
    public float recoil = 1f;
    public float accuracy = 1f;

    [Header("Режим огня")]
    [Tooltip("Доступные режимы огня; B переключает по списку")]
    public List<FireMode> fireModes = new List<FireMode> { FireMode.Single, FireMode.Auto };
    [Tooltip("Режим огня по умолчанию при взятии оружия")]
    public FireMode defaultFireMode = FireMode.Single;
    [Tooltip("Количество выстрелов в очереди для режима Burst")]
    [Min(1)]
    public int burstCount = 3;

    [Header("Перезарядка")]
    [Tooltip("Время извлечения магазина, секунды")]
    public float ejectTime = 1.2f;
    [Tooltip("Время вставки магазина, секунды")]
    public float insertTime = 1.5f;

    [Header("Прицеливание")]
    [Tooltip("Позиция оружия в руках при прицеливании")]
    public Vector3 adsLocalPosition;
    [Tooltip("Поворот оружия в руках при прицеливании")]
    public Vector3 adsLocalEuler;

    [Header("Прочность и узлы")]
    [Tooltip("Расход прочности за выстрел")]
    public float durabilityCostPerShot = 0.05f;

    [Tooltip("Узлы, изнашиваемые за выстрел")]
    public List<WeaponPartType> wearingParts = new List<WeaponPartType>
    {
        WeaponPartType.Barrel, WeaponPartType.Bolt, WeaponPartType.Feed, WeaponPartType.Trigger
    };

    [Header("Модификации")]
    public List<WeaponModSlotType> allowedModSlots = new List<WeaponModSlotType>();
}
