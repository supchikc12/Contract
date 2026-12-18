using UnityEngine;

// Навык медицины: влияет на эффективность хирургии (качество операции).
[DisallowMultipleComponent]
public class MedicalSkill : MonoBehaviour
{
    public const int MaxLevel = 10;

    [SerializeField, Range(0, MaxLevel)] private int skillLevel = 0;

    public int SkillLevel => skillLevel;

    // Нормированный уровень 0..1 для расчётов.
    public float Normalized => Mathf.Clamp01(skillLevel / (float)MaxLevel);

    public void SetSkillLevel(int level)
    {
        skillLevel = Mathf.Clamp(level, 0, MaxLevel);
    }

    private void OnValidate()
    {
        skillLevel = Mathf.Clamp(skillLevel, 0, MaxLevel);
    }
}
