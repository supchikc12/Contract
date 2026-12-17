// Состояние одного узла оружия: тип и текущая прочность (0–100).
[System.Serializable]
public struct WeaponPartState
{
    // Порог клина: если прочность детали ниже — оружие клинит.
    public const float JamThreshold = 50f;

    public WeaponPartType part;
    public float durability;
}
