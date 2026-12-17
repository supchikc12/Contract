using UnityEngine;

// Патроны. Отдельный тип, потому что у них свои калибр, пробитие и баллистика.
[CreateAssetMenu(fileName = "New Ammo", menuName = "Inventory/Ammo Data")]
public class AmmoData : ItemData
{
    [Header("Баллистика")]
    public string caliber;
    public string bulletType = "FMJ";
    public float damageMultiplier = 1f;
    public float penetration = 1f;

    [Header("Падение урона с дистанцией")]
    public float damageFalloffStart = 25f;
    public float damageFalloffEnd = 150f;
    [Range(0f, 1f)] public float minDamagePercent = 0.5f;

    [Header("Фрагментация")]
    [Range(0f, 1f)] public float fragmentChance = 0f;
    public float fragmentBonus = 0.5f;

    [Header("Кровотечение")]
    [Range(0f, 1f)] public float bleedChance = 0.25f;

    [Header("Износ брони")]
    public float armorDamagePerHit = 3f;
}
