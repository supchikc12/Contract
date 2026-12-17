// Суммирует эффекты оружия, установленные моды и глобальные эффекты персонажа
// для оружейных статов. Формула: (base + add) * (1 + mult).
public static class WeaponEffectAggregator
{
    public static float GetValue(
        ItemInstance weapon,
        CharacterEffectAggregator character,
        StatType stat,
        float baseValue)
    {
        float add = 0f;
        float mult = 0f;

        if (weapon != null)
        {
            weapon.Effects.Accumulate(stat, ref add, ref mult);
            AccumulateMods(weapon, stat, ref add, ref mult);
        }

        if (character != null)
            character.Effects.Accumulate(stat, ref add, ref mult);

        return (baseValue + add) * (1f + mult);
    }

    // Модификаторы установленных модов складываются так же, как эффекты.
    private static void AccumulateMods(ItemInstance weapon, StatType stat, ref float add, ref float mult)
    {
        ItemState state = weapon.GetItemState();
        if (state == null || state.installedMods == null) return;

        for (int i = 0; i < state.installedMods.Count; i++)
        {
            ItemStateData modState = state.installedMods[i];
            WeaponModData mod = modState.data as WeaponModData;
            if (mod == null || mod.statModifiers == null) continue;

            for (int j = 0; j < mod.statModifiers.Count; j++)
            {
                StatModifier modifier = mod.statModifiers[j];
                if (modifier.stat != stat) continue;

                if (modifier.mode == StatModifier.Mode.Add)
                    add += modifier.value;
                else
                    mult += modifier.value;
            }
        }
    }
}
