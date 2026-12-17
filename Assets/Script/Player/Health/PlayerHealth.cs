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
    [Tooltip("Эффект кровотечения; если пусто — ищется в EffectDatabase по id 'test_bleeding'")]
    [SerializeField] private EffectDefinition bleedEffect;

    [Header("Значения по умолчанию")]
    [SerializeField] private float defaultMaxHealth = 100f;

    private CharacterEffectAggregator effectAggregator;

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
                total += bodyParts[i].maxHealth;
            return total;
        }
    }

    private void Awake()
    {
        if (effectAggregator == null)
            effectAggregator = GetComponent<CharacterEffectAggregator>();

        EnsureAllParts();
        EnsureProfiles();

        if (bleedEffect == null)
        {
            EffectDatabase database = Resources.Load<EffectDatabase>("Effects/EffectDatabase");
            bleedEffect = database != null ? database.Find("test_bleeding") : null;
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
            state.currentHealth = Mathf.Clamp(state.currentHealth, 0f, state.maxHealth);
            bodyParts[i] = state;
        }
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
        return index >= 0 ? bodyParts[index].maxHealth : 0f;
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

    public bool IsLeftArmBroken => !IsAlive(BodyPartType.LeftUpperArm);
    public bool IsRightArmBroken => !IsAlive(BodyPartType.RightUpperArm);
    public bool IsLeftLegBroken => !IsAlive(BodyPartType.LeftThigh);
    public bool IsRightLegBroken => !IsAlive(BodyPartType.RightThigh);
    public int BrokenArmCount => (IsLeftArmBroken ? 1 : 0) + (IsRightArmBroken ? 1 : 0);
    public int BrokenLegCount => (IsLeftLegBroken ? 1 : 0) + (IsRightLegBroken ? 1 : 0);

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
        if (amount <= 0f) return;
        SetHealth(part, GetHealth(part) + amount);
    }

    public void SetHealth(BodyPartType part, float value)
    {
        int index = IndexOf(part);
        if (index < 0) return;

        BodyPartState state = bodyParts[index];
        float previous = state.currentHealth;
        state.currentHealth = Mathf.Clamp(value, 0f, state.maxHealth);
        bodyParts[index] = state;

        if (Mathf.Approximately(previous, state.currentHealth)) return;

        HealthChanged?.Invoke(part, state.currentHealth, state.maxHealth);

        if (previous > 0f && state.currentHealth <= 0f)
        {
            PartDied?.Invoke(part);

            if (IsVital(part))
                Die();
        }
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
            state.currentHealth = state.maxHealth;
            bodyParts[i] = state;
            HealthChanged?.Invoke(state.part, state.currentHealth, state.maxHealth);
        }
    }
}
