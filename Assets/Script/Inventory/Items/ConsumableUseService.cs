using UnityEngine;

// Применение расходников: эффекты, лечение, снятие тегов и расход ресурса/стака.
public static class ConsumableUseService
{
    public static bool CanUse(ItemInstance item)
    {
        if (item == null) return false;

        ItemState state = item.GetItemState();
        if (state == null || state.data == null || state.currentStack <= 0)
            return false;

        ConsumableData data = state.data as ConsumableData;
        if (data == null)
            return false;

        if (data.useResourcePool && data.resourcePool > 0f)
        {
            if (GetRemainingResource(state, data) <= 0f)
                return false;
        }
        else if (state.currentUses == 0)
        {
            return false;
        }

        if (item.transform.parent != null &&
            item.transform.parent.GetComponent<EquipmentSlot>() != null)
            return false;

        return true;
    }

    // Проверка применимости к выбранной цели (части тела или персонажу).
    public static bool CanUseOnTarget(ItemInstance item, BodyPartType? targetPart, out string reason)
    {
        reason = null;
        if (!CanUse(item))
        {
            reason = "Предмет нельзя использовать.";
            return false;
        }

        ItemState state = item.GetItemState();
        ConsumableData data = state != null ? state.data as ConsumableData : null;
        if (data == null)
        {
            reason = "Это не расходник.";
            return false;
        }

        if (data.target == ConsumableTarget.BodyPart && !targetPart.HasValue)
        {
            reason = "Нужно выбрать часть тела.";
            return false;
        }

        if (data.target == ConsumableTarget.Self)
            targetPart = null;

        CharacterEffectAggregator aggregator = FindAggregator(item);
        if (aggregator == null)
        {
            reason = "Не найден CharacterEffectAggregator.";
            return false;
        }

        if (data.medicalConditions != MedicalCondition.None)
            return MedicalTreatmentService.CanTreat(item, data, targetPart, aggregator, out reason);

        return true;
    }

    public static bool TryUse(ItemInstance item, BodyPartType? targetPart)
    {
        if (!CanUseOnTarget(item, targetPart, out string failReason))
        {
            if (!string.IsNullOrEmpty(failReason))
                Debug.LogWarning("ConsumableUseService: " + failReason);
            return false;
        }

        ItemState state = item.GetItemState();
        ConsumableData data = state.data as ConsumableData;
        if (data == null) return false;

        if (data.target == ConsumableTarget.Self)
            targetPart = null;

        if (!data.useResourcePool)
            EnsureUses(state, data);
        else
            EnsureResource(state, data);

        if (!data.useResourcePool && state.currentUses <= 0) return false;

        CharacterEffectAggregator aggregator = FindAggregator(item);
        if (aggregator == null)
        {
            Debug.LogWarning("ConsumableUseService: CharacterEffectAggregator не найден.");
            return false;
        }

        if (targetPart.HasValue)
            aggregator.InspectPart(targetPart.Value);

        int applied = 0;

        if (data.effects != null)
        {
            for (int i = 0; i < data.effects.Count; i++)
            {
                EffectDefinition effect = data.effects[i];
                if (effect == null) continue;

                bool result = targetPart.HasValue
                    ? aggregator.ApplyToPart(targetPart.Value, effect, null)
                    : aggregator.ApplyToCharacter(effect, null);

                if (result) applied++;
            }
        }

        EffectTag cureMask = data.cureTags;
        if (data.medicalConditions != MedicalCondition.None)
            cureMask |= MedicalTreatmentService.GetCureTags(data.medicalConditions);

        int cured = 0;
        if (cureMask != EffectTag.None)
            cured = aggregator.RemoveEffectsByTag(cureMask, targetPart);

        int medicalApplied = 0;
        float resourceCost = 0f;
        if (data.medicalConditions != MedicalCondition.None)
            resourceCost = MedicalTreatmentService.ApplyTreatment(item, data, targetPart, aggregator, out medicalApplied);

        if (applied == 0 && cured == 0 && medicalApplied == 0)
        {
            Debug.LogWarning("ConsumableUseService: нечего применять или лечить.");
            return false;
        }

        if (data.useResourcePool)
        {
            float cost = resourceCost;
            if (cost <= 0f) cost = 1f;
            ConsumeResource(item, data, cost);
        }
        else
        {
            ConsumeOne(item, data);
        }

        return true;
    }

    // Остаток ресурса пула HP у медицинского предмета.
    public static float GetRemainingResource(ItemState state, ConsumableData data)
    {
        if (state == null || data == null) return 0f;
        if (state.currentResource < 0f)
            return Mathf.Max(0f, data.resourcePool);
        return Mathf.Max(0f, state.currentResource);
    }

    private static CharacterEffectAggregator FindAggregator(ItemInstance item)
    {
        CharacterEffectAggregator aggregator = item != null
            ? item.GetComponentInParent<CharacterEffectAggregator>()
            : null;
        if (aggregator == null)
            aggregator = Object.FindAnyObjectByType<CharacterEffectAggregator>();
        return aggregator;
    }

    private static void EnsureResource(ItemState state, ConsumableData data)
    {
        if (state != null && state.currentResource < 0f)
            state.currentResource = Mathf.Max(0f, data.resourcePool);
    }

    private static void EnsureUses(ItemState state, ConsumableData data)
    {
        if (state.currentUses <= 0)
            state.currentUses = MaxUses(data);
    }

    private static int MaxUses(ConsumableData data)
    {
        return Mathf.Max(1, data.uses);
    }

    private static void ConsumeResource(ItemInstance item, ConsumableData data, float amount)
    {
        ItemState state = item.GetItemState();
        if (state == null) return;

        EnsureResource(state, data);
        state.currentResource = Mathf.Max(0f, state.currentResource - Mathf.Max(0f, amount));

        if (state.currentResource > 0f)
        {
            item.UpdateStackUI();
            return;
        }

        if (state.currentStack > 1)
        {
            state.currentStack--;
            state.currentResource = Mathf.Max(0f, data.resourcePool);
            item.UpdateStackUI();
            return;
        }

        Object.Destroy(item.gameObject);
    }

    private static void ConsumeOne(ItemInstance item, ConsumableData data)
    {
        ItemState state = item.GetItemState();
        if (state == null) return;

        state.currentUses--;
        if (state.currentUses > 0)
        {
            item.UpdateStackUI();
            return;
        }

        if (state.currentStack > 1)
        {
            state.currentStack--;
            state.currentUses = MaxUses(data);
            item.UpdateStackUI();
            return;
        }

        Object.Destroy(item.gameObject);
    }
}
