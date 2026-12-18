using UnityEngine;

// Проверка применимости и выполнение лечебных действий медицинских расходников.
// Общая логика для аптечек, хирургии и других предметов с MedicalCondition.
public static class MedicalTreatmentService
{
    public const float MinSurgeryHeal = 1f;
    public const float MaxSurgeryHealFraction = 0.6f;
    public const float MaxSurgeryPenalty = 0.6f;

    // Какие теги эффектов снимает предмет с указанными медицинскими условиями.
    public static EffectTag GetCureTags(MedicalCondition conditions)
    {
        EffectTag tags = EffectTag.None;
        if ((conditions & MedicalCondition.LightBleeding) != 0) tags |= EffectTag.Bleeding;
        if ((conditions & MedicalCondition.HeavyBleeding) != 0) tags |= EffectTag.HeavyBleeding;
        if ((conditions & MedicalCondition.Fracture) != 0) tags |= EffectTag.Fracture;
        if ((conditions & MedicalCondition.Pain) != 0) tags |= EffectTag.Pain;
        return tags;
    }

    // Проверяет, можно ли применить медицинский предмет к цели.
    public static bool CanTreat(
        ItemInstance item,
        ConsumableData data,
        BodyPartType? targetPart,
        CharacterEffectAggregator aggregator,
        out string reason)
    {
        reason = null;
        if (data == null)
        {
            reason = "Нет данных расходника.";
            return false;
        }

        MedicalCondition conditions = data.medicalConditions;
        if (conditions == MedicalCondition.None)
            return true; // старые и не медицинские расходники обрабатываются по effects/cureTags

        PlayerHealth health = aggregator != null ? aggregator.GetComponent<PlayerHealth>() : null;

        bool anyCondition = false;
        bool anyApplicable = false;
        string firstReason = null;

        if ((conditions & MedicalCondition.Damage) != 0)
        {
            anyCondition = true;
            string why;
            if (IsDamageApplicable(item, data, targetPart, health, out why))
                anyApplicable = true;
            else if (string.IsNullOrEmpty(firstReason))
                firstReason = why;
        }

        if ((conditions & MedicalCondition.BlackedOut) != 0)
        {
            anyCondition = true;
            string why;
            if (IsSurgeryApplicable(targetPart, health, aggregator, out why))
                anyApplicable = true;
            else if (string.IsNullOrEmpty(firstReason))
                firstReason = why;
        }

        EffectTag cureTags = GetCureTags(conditions);
        if (cureTags != EffectTag.None)
        {
            anyCondition = true;
            if (HasTargetToCure(cureTags, data, targetPart, aggregator))
            {
                anyApplicable = true;
            }
            else if (string.IsNullOrEmpty(firstReason))
            {
                if ((conditions & MedicalCondition.LightBleeding) != 0 &&
                    (conditions & MedicalCondition.HeavyBleeding) == 0 &&
                    data.target == ConsumableTarget.BodyPart && targetPart.HasValue &&
                    aggregator != null &&
                    aggregator.HasEffectTagOnPart(targetPart.Value, EffectTag.HeavyBleeding))
                    firstReason = "Нужен жгут или гемостатик.";
                else
                    firstReason = "Для этой зоны нечего лечить.";
            }
        }

        if (!anyCondition)
            return true;

        if (!anyApplicable)
        {
            reason = string.IsNullOrEmpty(firstReason) ? "Нечего лечить или применить." : firstReason;
            return false;
        }

        return true;
    }

    private static bool IsDamageApplicable(
        ItemInstance item,
        ConsumableData data,
        BodyPartType? targetPart,
        PlayerHealth health,
        out string reason)
    {
        reason = null;
        if (!targetPart.HasValue)
        {
            reason = "Нужно выбрать часть тела.";
            return false;
        }
        if (health == null)
        {
            reason = "Не найден PlayerHealth.";
            return false;
        }
        if (health.IsDead)
        {
            reason = "Персонаж мёртв.";
            return false;
        }

        BodyPartType part = targetPart.Value;
        float current = health.GetHealth(part);
        float max = health.GetMaxHealth(part);

        if (current <= 0f)
        {
            reason = "Зона отбита — нужен хирургический набор.";
            return false;
        }
        if (current >= max)
        {
            reason = "Зона уже здорова.";
            return false;
        }
        if (health.IsBlockedByProximalBlackout(part))
        {
            reason = "Сначала восстановите вышележащую зону.";
            return false;
        }

        if (data.useResourcePool)
        {
            if (data.resourcePool <= 0f)
            {
                reason = "У аптечки нет ресурса.";
                return false;
            }

            ItemState state = item != null ? item.GetItemState() : null;
            if (state != null && ConsumableUseService.GetRemainingResource(state, data) <= 0f)
            {
                reason = "Аптечка пуста.";
                return false;
            }
        }

        return true;
    }

    private static bool IsSurgeryApplicable(
        BodyPartType? targetPart,
        PlayerHealth health,
        CharacterEffectAggregator aggregator,
        out string reason)
    {
        reason = null;
        if (!targetPart.HasValue)
        {
            reason = "Нужно выбрать часть тела.";
            return false;
        }
        if (health == null)
        {
            reason = "Не найден PlayerHealth.";
            return false;
        }
        if (health.IsDead)
        {
            reason = "Персонаж мёртв.";
            return false;
        }

        BodyPartType part = targetPart.Value;
        if (health.GetHealth(part) > 0f)
        {
            reason = "Зона не отбита.";
            return false;
        }
        if (health.IsBlockedByProximalBlackout(part))
        {
            reason = "Сначала восстановите вышележащую зону.";
            return false;
        }

        if (aggregator != null &&
            (aggregator.HasEffectTagOnPart(part, EffectTag.Bleeding) ||
             aggregator.HasEffectTagOnPart(part, EffectTag.HeavyBleeding)))
        {
            reason = "Сначала остановите кровотечение.";
            return false;
        }

        return true;
    }

    private static bool HasTargetToCure(
        EffectTag cureTags,
        ConsumableData data,
        BodyPartType? targetPart,
        CharacterEffectAggregator aggregator)
    {
        if (aggregator == null) return false;

        if (data.target == ConsumableTarget.BodyPart)
        {
            if (!targetPart.HasValue) return false;
            BodyPartType part = targetPart.Value;
            if ((cureTags & EffectTag.Bleeding) != 0 && aggregator.HasEffectTagOnPart(part, EffectTag.Bleeding)) return true;
            if ((cureTags & EffectTag.HeavyBleeding) != 0 && aggregator.HasEffectTagOnPart(part, EffectTag.HeavyBleeding)) return true;
            if ((cureTags & EffectTag.Fracture) != 0 && aggregator.HasEffectTagOnPart(part, EffectTag.Fracture)) return true;
            if ((cureTags & EffectTag.Pain) != 0 && aggregator.HasAnyEffectTag(EffectTag.Pain)) return true;
            return false;
        }

        if ((cureTags & EffectTag.Pain) != 0 && aggregator.HasAnyEffectTag(EffectTag.Pain)) return true;
        return false;
    }

    // Применяет прямое лечебное действие (лечение HP или хирургия).
    // Возвращает расход ресурса аптечки (сколько HP восстановлено).
    public static float ApplyTreatment(
        ItemInstance item,
        ConsumableData data,
        BodyPartType? targetPart,
        CharacterEffectAggregator aggregator,
        out int medicalApplied)
    {
        medicalApplied = 0;
        float resourceCost = 0f;
        if (data == null || data.medicalConditions == MedicalCondition.None || aggregator == null)
            return 0f;

        PlayerHealth health = aggregator.GetComponent<PlayerHealth>();
        if (health == null) return 0f;

        MedicalCondition conditions = data.medicalConditions;

        if ((conditions & MedicalCondition.Damage) != 0 && targetPart.HasValue)
        {
            BodyPartType part = targetPart.Value;
            float current = health.GetHealth(part);
            float max = health.GetMaxHealth(part);

            if (current > 0f && current < max && !health.IsBlockedByProximalBlackout(part))
            {
                float healAmount = max - current;
                if (data.useResourcePool)
                {
                    ItemState state = item != null ? item.GetItemState() : null;
                    float remaining = state != null ? ConsumableUseService.GetRemainingResource(state, data) : 0f;
                    healAmount = Mathf.Min(healAmount, remaining);
                }

                if (healAmount > 0f)
                {
                    float before = current;
                    health.Heal(part, healAmount);
                    float healed = health.GetHealth(part) - before;
                    if (healed > 0f)
                    {
                        medicalApplied++;
                        if (data.useResourcePool)
                            resourceCost += healed;
                    }
                }
            }
        }

        if ((conditions & MedicalCondition.BlackedOut) != 0 && targetPart.HasValue &&
            health.GetHealth(targetPart.Value) <= 0f)
        {
            BodyPartType part = targetPart.Value;
            float skill = health.MedicalSkillNormalized;
            float kit = Mathf.Clamp01(data.surgeryQuality);
            float quality = Mathf.Clamp01((kit + skill) * 0.5f);
            float penalty = Mathf.Lerp(MaxSurgeryPenalty, 0f, quality);
            float baseMax = health.GetBaseMaxHealth(part);
            float restore = Mathf.Lerp(MinSurgeryHeal, baseMax * MaxSurgeryHealFraction, quality);
            if (health.ApplySurgery(part, restore, penalty))
                medicalApplied++;
        }

        return resourceCost;
    }
}
