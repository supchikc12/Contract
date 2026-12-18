using System;
using System.Collections.Generic;
using UnityEngine;

// Здоровье игрока по зонам тела.
// Состояние хранится централизованно, чтобы система работала и без готовой модели.
public class PlayerHealth : MonoBehaviour
{
    [Serializable]
    public struct BodyPartState
    {
        public BodyPartType part;
        public float maxHealth;
        public float currentHealth;
        [Tooltip("Штраф к максимальному HP зоны (0..0.9), например после операции")]
        [Range(0f, 0.9f)] public float maxHealthPenalty;
    }

    // Настройки зоны: множитель урона, «жизненно важная», обильность кровотечения.
    [Serializable]
    public struct BodyPartProfile
    {
        public BodyPartType part;
        [Range(0.1f, 5f)] public float damageMultiplier;
        public bool vital;
        [Range(0f, 5f)] public float bleedSeverity;
    }

    [Header("Зоны тела")]
    [SerializeField] private List<BodyPartState> bodyParts = new List<BodyPartState>();

    [Header("Профили зон (урон / жизненно важно / кровотечение)")]
    [SerializeField] private List<BodyPartProfile> profiles = new List<BodyPartProfile>();

    [Header("Эффекты")]
    [Tooltip("Эффект лёгкого кровотечения; если пусто — ищется в EffectDatabase по id 'test_bleeding'")]
    [SerializeField] private EffectDefinition bleedEffect;
    [Tooltip("Эффект тяжёлого кровотечения; если пусто — ищется в EffectDatabase по id 'test_heavybleeding'")]
    [SerializeField] private EffectDefinition heavyBleedEffect;

    [Header("Значения по умолчанию")]
    [SerializeField] private float defaultMaxHealth = 100f;

    [Header("Медицина")]
    [SerializeField] private MedicalSkill medicalSkill;

    private CharacterEffectAggregator effectAggregator;
    private const float MaxHealthPenaltyLimit = 0.9f;

    // part, currentHealth, maxHealth
    public event Action<BodyPartType, float, float> HealthChanged;
    public event Action<BodyPartType> PartDied;
    public event Action Death;

    public bool IsDead { get; private set; }

    public IReadOnlyList<BodyPartState> BodyParts => bodyParts;
    public float DefaultMaxHealth => defaultMaxHealth;

    public float TotalHealth
    {
        get
        {
            float total = 0f;
            for (int i = 0; i < bodyParts.Count; i++)
                total += bodyParts[i].currentHealth;
            return total;
        }
    }

    public float TotalMaxHealth
    {
        get
        {
            float total = 0f;
            for (int i = 0; i < bodyParts.Count; i++)
                total += GetMaxHealth(bodyParts[i].part);
            return total;
        }
    }

    private void Awake()
    {
        if (effectAggregator == null)
            effectAggregator = GetComponent<CharacterEffectAggregator>();

        EnsureMedicalSkill();
        EnsureAllParts();
        EnsureProfiles();

        if (bleedEffect == null || heavyBleedEffect == null)
        {
            EffectDatabase database = Resources.Load<EffectDatabase>("Effects/EffectDatabase");
            if (bleedEffect == null && database != null)
                bleedEffect = database.Find("test_bleeding");
            if (heavyBleedEffect == null && database != null)
                heavyBleedEffect = database.Find("test_heavybleeding");
        }
    }

    private void Reset()
    {
        defaultMaxHealth = 100f;
        FillAllParts();
    }

    private void OnValidate()
    {
        defaultMaxHealth = Mathf.Max(1f, defaultMaxHealth);
        ClampAllParts();
        EnsureProfiles(); // заполняем дефолтами и в редакторе, чтобы их было видно в инспекторе
    }

    private void ClampAllParts()
    {
        if (bodyParts == null) return;

        for (int i = 0; i < bodyParts.Count; i++)
        {
            BodyPartState state = bodyParts[i];
            state.maxHealth = Mathf.Max(1f, state.maxHealth);
            state.maxHealthPenalty = Mathf.Clamp(state.maxHealthPenalty, 0f, MaxHealthPenaltyLimit);
            float effectiveMax = GetEffectiveMaxHealth(state);
            state.currentHealth = Mathf.Clamp(state.currentHealth, 0f, effectiveMax);
            bodyParts[i] = state;
        }
    }

    private static float GetEffectiveMaxHealth(BodyPartState state)
    {
        float baseMax = Mathf.Max(1f, state.maxHealth);
        float penalty = Mathf.Clamp(state.maxHealthPenalty, 0f, MaxHealthPenaltyLimit);
        return Mathf.Max(0.1f, baseMax * (1f - penalty));
    }
    // Добавляет недостающие зоны, не трогая уже настроенные значения
    public void EnsureAllParts()
    {
        if (bodyParts == null) bodyParts = new List<BodyPartState>();

        foreach (BodyPartType part in Enum.GetValues(typeof(BodyPartType)))
        {
            if (IndexOf(part) >= 0) continue;

            bodyParts.Add(new BodyPartState
            {
                part = part,
                maxHealth = Mathf.Max(1f, defaultMaxHealth),
                currentHealth = Mathf.Max(1f, defaultMaxHealth)
            });
        }

        ClampAllParts();
    }

    // Полностью пересоздаёт список зон со стартовыми значениями
    [ContextMenu("Заполнить все зоны")]
    public void FillAllParts()
    {
        bodyParts = new List<BodyPartState>();

        foreach (BodyPartType part in Enum.GetValues(typeof(BodyPartType)))
        {
            bodyParts.Add(new BodyPartState
            {
                part = part,
                maxHealth = Mathf.Max(1f, defaultMaxHealth),
                currentHealth = Mathf.Max(1f, defaultMaxHealth)
            });
        }
    }

    public int IndexOf(BodyPartType part)
    {
        if (bodyParts == null) return -1;

        for (int i = 0; i < bodyParts.Count; i++)
        {
            if (bodyParts[i].part == part) return i;
        }
        return -1;
    }

    public float GetHealth(BodyPartType part)
    {
        int index = IndexOf(part);
        return index >= 0 ? bodyParts[index].currentHealth : 0f;
    }

    public float GetMaxHealth(BodyPartType part)
    {
        int index = IndexOf(part);
        return index >= 0 ? GetEffectiveMaxHealth(bodyParts[index]) : 0f;
    }

    // Базовый максимум зоны до штрафов (например, для расчёта хирургии).
    public float GetBaseMaxHealth(BodyPartType part)
    {
        int index = IndexOf(part);
        return index >= 0 ? Mathf.Max(1f, bodyParts[index].maxHealth) : 0f;
    }

    public float GetHealthPercent(BodyPartType part)
    {
        float max = GetMaxHealth(part);
        if (max <= 0f) return 0f;
        return Mathf.Clamp01(GetHealth(part) / max);
    }

    public bool IsAlive(BodyPartType part)
    {
        return GetHealth(part) > 0f;
    }

    public bool IsLeftArmBroken => IsLimbBroken(BodyPartType.LeftUpperArm);
    public bool IsRightArmBroken => IsLimbBroken(BodyPartType.RightUpperArm);
    public bool IsLeftLegBroken => IsLimbBroken(BodyPartType.LeftThigh);
    public bool IsRightLegBroken => IsLimbBroken(BodyPartType.RightThigh);
    public int BrokenArmCount => (IsLeftArmBroken ? 1 : 0) + (IsRightArmBroken ? 1 : 0);
    public int BrokenLegCount => (IsLeftLegBroken ? 1 : 0) + (IsRightLegBroken ? 1 : 0);

    // Конечность считается отбитой, если обнулился любой её сегмент.
    private bool IsLimbBroken(BodyPartType proximal)
    {
        BodyPartType current = proximal;
        while (true)
        {
            if (!IsAlive(current)) return true;
            if (!TryGetDistalPart(current, out BodyPartType distal)) return false;
            current = distal;
        }
    }

    // Нельзя лечить сегмент, пока вышележащий сегмент конечности отбит.
    public bool IsBlockedByProximalBlackout(BodyPartType part)
    {
        BodyPartType current = part;
        while (TryGetProximalPart(current, out BodyPartType proximal))
        {
            if (GetHealth(proximal) <= 0f) return true;
            current = proximal;
        }
        return false;
    }

    private static bool TryGetDistalPart(BodyPartType part, out BodyPartType distal)
    {
        switch (part)
        {
            case BodyPartType.LeftUpperArm: distal = BodyPartType.LeftForearm; return true;
            case BodyPartType.LeftForearm: distal = BodyPartType.LeftHand; return true;
            case BodyPartType.RightUpperArm: distal = BodyPartType.RightForearm; return true;
            case BodyPartType.RightForearm: distal = BodyPartType.RightHand; return true;
            case BodyPartType.LeftThigh: distal = BodyPartType.LeftShin; return true;
            case BodyPartType.LeftShin: distal = BodyPartType.LeftFoot; return true;
            case BodyPartType.RightThigh: distal = BodyPartType.RightShin; return true;
            case BodyPartType.RightShin: distal = BodyPartType.RightFoot; return true;
            default: distal = part; return false;
        }
    }

    private static bool TryGetProximalPart(BodyPartType part, out BodyPartType proximal)
    {
        switch (part)
        {
            case BodyPartType.LeftForearm: proximal = BodyPartType.LeftUpperArm; return true;
            case BodyPartType.LeftHand: proximal = BodyPartType.LeftForearm; return true;
            case BodyPartType.RightForearm: proximal = BodyPartType.RightUpperArm; return true;
            case BodyPartType.RightHand: proximal = BodyPartType.RightForearm; return true;
            case BodyPartType.LeftShin: proximal = BodyPartType.LeftThigh; return true;
            case BodyPartType.LeftFoot: proximal = BodyPartType.LeftShin; return true;
            case BodyPartType.RightShin: proximal = BodyPartType.RightThigh; return true;
            case BodyPartType.RightFoot: proximal = BodyPartType.RightShin; return true;
            default: proximal = part; return false;
        }
    }

    public bool IsVital(BodyPartType part) => GetProfile(part).vital;
    public float GetDamageMultiplier(BodyPartType part) => GetProfile(part).damageMultiplier;
    public float GetBleedSeverity(BodyPartType part) => GetProfile(part).bleedSeverity;

    public BodyPartProfile GetProfile(BodyPartType part)
    {
        int index = IndexOfProfile(part);
        return index >= 0 ? profiles[index] : DefaultProfile(part);
    }

    public int IndexOfProfile(BodyPartType part)
    {
        if (profiles == null) return -1;
        for (int i = 0; i < profiles.Count; i++)
        {
            if (profiles[i].part == part) return i;
        }
        return -1;
    }

    // Заполняет недостающие профили дефолтами, не трогая уже настроенные.
    public void EnsureProfiles()
    {
        if (profiles == null) profiles = new List<BodyPartProfile>();

        foreach (BodyPartType part in Enum.GetValues(typeof(BodyPartType)))
        {
            if (IndexOfProfile(part) >= 0) continue;
            profiles.Add(DefaultProfile(part));
        }
    }

    private static BodyPartProfile DefaultProfile(BodyPartType part)
    {
        BodyPartProfile p = new BodyPartProfile
        {
            part = part,
            damageMultiplier = 1f,
            vital = false,
            bleedSeverity = 1f
        };

        switch (part)
        {
            case BodyPartType.Head:
                p.damageMultiplier = 3f; p.vital = true; p.bleedSeverity = 2f; break;
            case BodyPartType.Neck:
                p.damageMultiplier = 2.5f; p.vital = true; p.bleedSeverity = 3f; break;
            case BodyPartType.Torso:
                p.damageMultiplier = 1f; p.vital = true; p.bleedSeverity = 1.5f; break;
            case BodyPartType.Pelvis:
                p.damageMultiplier = 1f; p.bleedSeverity = 1.5f; break;
            case BodyPartType.LeftThigh:
            case BodyPartType.RightThigh:
                p.damageMultiplier = 0.6f; p.bleedSeverity = 1f; break;
            case BodyPartType.LeftShin:
            case BodyPartType.RightShin:
                p.damageMultiplier = 0.6f; p.bleedSeverity = 0.8f; break;
            case BodyPartType.LeftFoot:
            case BodyPartType.RightFoot:
                p.damageMultiplier = 0.5f; p.bleedSeverity = 0.5f; break;
            case BodyPartType.LeftUpperArm:
            case BodyPartType.RightUpperArm:
                p.damageMultiplier = 0.6f; p.bleedSeverity = 0.8f; break;
            case BodyPartType.LeftForearm:
            case BodyPartType.RightForearm:
                p.damageMultiplier = 0.6f; p.bleedSeverity = 0.7f; break;
            case BodyPartType.LeftHand:
            case BodyPartType.RightHand:
                p.damageMultiplier = 0.5f; p.bleedSeverity = 0.5f; break;
        }

        return p;
    }

    public void ApplyDamage(BodyPartType part, float amount)
    {
        if (amount <= 0f) return;
        SetHealth(part, GetHealth(part) - amount);
    }

    public void ApplyDamage(BodyPartType part, DamageInfo info)
    {
        float amount = info.amount;
        if (amount <= 0f) return;

        BodyPartProfile profile = GetProfile(part);
        DamageType type = info.type;

        // 1. Броня: класс против пробития (сначала пробитие, потом урон).
        if (type == DamageType.Ballistic && effectAggregator != null)
            amount = effectAggregator.ResolveArmor(part, amount, info.penetration, info.armorDamage, ref type);

        // 2. Сопротивление по типу урона.
        if (effectAggregator != null)
            amount *= 1f - effectAggregator.GetResistance(type, part);

        // 3. Множитель части тела.
        amount *= profile.damageMultiplier;

        ApplyDamage(part, amount);

        // 4. Кровотечение от пулевого попадания.
        TryApplyBleeding(part, info);
    }

    private void TryApplyBleeding(BodyPartType part, DamageInfo info)
    {
        if (bleedEffect == null || info.bleedChance <= 0f) return;
        if (IsDead) return;
        if (UnityEngine.Random.value >= info.bleedChance) return;

        float severity = GetBleedSeverity(part);
        if (effectAggregator != null)
            effectAggregator.ApplyBleedingToPart(part, severity, bleedEffect, info.source);
    }

    public void Heal(BodyPartType part, float amount)
    {
        if (amount <= 0f || IsDead) return;
        float current = GetHealth(part);
        if (current <= 0f) return; // отбитую зону обычным лечением не поднять
        if (IsBlockedByProximalBlackout(part)) return;
        SetHealth(part, current + amount);
    }

    // Лечение периодическими эффектами всех живых повреждённых зон.
    public void HealAllLiving(float amount)
    {
        if (amount <= 0f || IsDead) return;

        for (int i = 0; i < bodyParts.Count; i++)
        {
            BodyPartState state = bodyParts[i];
            if (state.currentHealth <= 0f) continue;
            if (state.currentHealth >= GetMaxHealth(state.part)) continue;
            if (IsBlockedByProximalBlackout(state.part)) continue;
            Heal(state.part, amount);
        }
    }

    // Периодический урон тяжёлого кровотечения по всем живым зонам.
    public void ApplyPeriodicDamageToAll(float amount, DamageType type, UnityEngine.Object source, bool canKill)
    {
        if (amount <= 0f) return;

        for (int i = 0; i < bodyParts.Count; i++)
        {
            if (IsDead) break;

            BodyPartState state = bodyParts[i];
            if (state.currentHealth <= 0f) continue;

            float damage = amount;
            if (!canKill)
            {
                if (state.currentHealth <= 1f) continue;
                damage = Mathf.Min(damage, state.currentHealth - 1f);
            }

            DamageInfo info = new DamageInfo(damage, type, state.part, source);
            ApplyDamage(state.part, info);
        }
    }

    public void SetHealth(BodyPartType part, float value)
    {
        int index = IndexOf(part);
        if (index < 0) return;

        BodyPartState state = bodyParts[index];
        float max = GetEffectiveMaxHealth(state);
        float clamped = Mathf.Clamp(value, 0f, max);

        // Нельзя поднимать HP зоны, пока вышележащий сегмент конечности отбит.
        if (clamped > 0f && IsBlockedByProximalBlackout(part))
            return;

        float previous = state.currentHealth;
        if (Mathf.Approximately(previous, clamped)) return;

        state.currentHealth = clamped;
        bodyParts[index] = state;

        HealthChanged?.Invoke(part, state.currentHealth, max);

        if (previous > 0f && clamped <= 0f)
        {
            PartDied?.Invoke(part);

            if (IsVital(part))
                Die();

            CascadeBlackout(part);
        }
    }

    // При отбитии сегмента все сегменты ниже по конечности тоже уходят в 0 HP.
    private void CascadeBlackout(BodyPartType part)
    {
        BodyPartType current = part;
        while (TryGetDistalPart(current, out BodyPartType distal))
        {
            current = distal;
            int index = IndexOf(current);
            if (index < 0) continue;

            BodyPartState state = bodyParts[index];
            if (state.currentHealth <= 0f) continue;

            float max = GetEffectiveMaxHealth(state);
            state.currentHealth = 0f;
            bodyParts[index] = state;

            HealthChanged?.Invoke(current, 0f, max);
            PartDied?.Invoke(current);

            if (IsVital(current))
                Die();
        }
    }

    // Хирургия: возвращает отбитую зону к restoreAmount HP и применяет штраф к максимуму.
    public bool ApplySurgery(BodyPartType part, float restoreAmount, float maxHealthPenalty)
    {
        int index = IndexOf(part);
        if (index < 0 || IsDead) return false;

        BodyPartState state = bodyParts[index];
        if (state.currentHealth > 0f) return false;
        if (IsBlockedByProximalBlackout(part)) return false;

        float penalty = Mathf.Clamp(maxHealthPenalty, 0f, MaxHealthPenaltyLimit);
        state.maxHealthPenalty = Mathf.Max(state.maxHealthPenalty, penalty);
        float effectiveMax = GetEffectiveMaxHealth(state);
        state.currentHealth = Mathf.Clamp(restoreAmount, 0f, effectiveMax);
        bodyParts[index] = state;

        if (state.currentHealth <= 0f) return false;

        HealthChanged?.Invoke(part, state.currentHealth, effectiveMax);
        return true;
    }

    public void Die()
    {
        if (IsDead) return;
        IsDead = true;
        Death?.Invoke();
        Debug.Log("Персонаж погиб: уничтожена жизненно важная зона.");
    }

    [ContextMenu("Сбросить здоровье")]
    public void ResetAll()
    {
        IsDead = false;

        for (int i = 0; i < bodyParts.Count; i++)
        {
            BodyPartState state = bodyParts[i];
            state.maxHealthPenalty = 0f;
            float max = GetEffectiveMaxHealth(state);
            state.currentHealth = max;
            bodyParts[i] = state;
            HealthChanged?.Invoke(state.part, state.currentHealth, max);
        }
    }

    // ---- Медицина и тестовые действия ----

    public float MedicalSkillNormalized
    {
        get
        {
            EnsureMedicalSkill();
            return medicalSkill != null ? medicalSkill.Normalized : 0f;
        }
    }

    private void EnsureMedicalSkill()
    {
        if (medicalSkill == null) medicalSkill = GetComponent<MedicalSkill>();
        if (medicalSkill == null) medicalSkill = gameObject.AddComponent<MedicalSkill>();
    }

    public bool ApplyHeavyBleeding(BodyPartType part, UnityEngine.Object source = null)
    {
        if (heavyBleedEffect == null || IsDead) return false;
        if (effectAggregator == null) effectAggregator = GetComponent<CharacterEffectAggregator>();
        if (effectAggregator == null) return false;
        return effectAggregator.ApplyBleedingToPart(part, GetBleedSeverity(part), heavyBleedEffect, source);
    }

    [ContextMenu("Тест: лёгкое кровотечение (торс)")]
    private void TestLightBleeding()
    {
        if (bleedEffect == null || IsDead) return;
        if (effectAggregator == null) effectAggregator = GetComponent<CharacterEffectAggregator>();
        if (effectAggregator != null)
            effectAggregator.ApplyBleedingToPart(BodyPartType.Torso, GetBleedSeverity(BodyPartType.Torso), bleedEffect);
    }

    [ContextMenu("Тест: тяжёлое кровотечение (торс)")]
    private void TestHeavyBleeding()
    {
        ApplyHeavyBleeding(BodyPartType.Torso);
    }
}
