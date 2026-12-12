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

    [Header("Прочность")]
    [Tooltip("Расход прочности за выстрел")]
    public float durabilityCostPerShot = 0.05f;

    [Header("Модификации")]
    public List<WeaponModSlotType> allowedModSlots = new List<WeaponModSlotType>();
}
