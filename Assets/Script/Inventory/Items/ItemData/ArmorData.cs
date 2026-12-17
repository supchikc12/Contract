using UnityEngine;

// Броня и шлемы. Отдельный HelmetData не нужен: различие задаётся ArmorSlot.
[CreateAssetMenu(fileName = "New Armor", menuName = "Inventory/Armor Data")]
public class ArmorData : EquippableData
{
    [Header("Броня")]
    public ArmorSlot armorSlot = ArmorSlot.Torso;
    public int armorClass = 1;
    [Range(0f, 1f)] public float damageReduction;
    [Tooltip("Доля урона, которая проходит тупым ударом, если пуля не пробила броню")]
    [Range(0f, 1f)] public float bluntDamageFactor = 0.25f;

    [Header("Покрытие")]
    [Tooltip("None = покрытие по слоту: шлем — голова/шея, броня — торс/таз")]
    public EffectTargetMask coveredParts = EffectTargetMask.None;

    public override EffectTargetMask GetCoveredParts()
    {
        if (coveredParts != EffectTargetMask.None)
            return coveredParts;

        return armorSlot == ArmorSlot.Head
            ? EffectTargetMask.Head | EffectTargetMask.Neck
            : EffectTargetMask.Torso | EffectTargetMask.Pelvis;
    }
}
