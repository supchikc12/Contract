using System.Collections.Generic;
using UnityEngine;

// Еда, напитки, медицина и стимуляторы.
// Эффекты хранятся здесь, их применение будет отдельной системой.
[CreateAssetMenu(fileName = "New Consumable", menuName = "Inventory/Consumable Data")]
public class ConsumableData : ItemData
{
    [Header("Использование")]
    public ConsumableType consumableType = ConsumableType.Food;
    public float useTime = 1f;
    public int uses = 1;

    [Header("Применение")]
    public ConsumableTarget target = ConsumableTarget.Self;
    public EffectTag cureTags = EffectTag.None;

    [Header("Эффекты")]
    public List<EffectDefinition> effects = new List<EffectDefinition>();

    [Header("Медицина")]
    [Tooltip("Какие состояния умеет лечить предмет; None — старые расходники по effects/cureTags")]
    public MedicalCondition medicalConditions = MedicalCondition.None;
    [Tooltip("Тратить ресурс пулом HP (аптечки), а не счётчиком применений")]
    public bool useResourcePool = false;
    [Min(0f)] public float resourcePool = 0f;
    [Tooltip("Качество хирургического набора (0..1) для лечения отбитых зон")]
    [Range(0f, 1f)] public float surgeryQuality = 0.5f;
}
