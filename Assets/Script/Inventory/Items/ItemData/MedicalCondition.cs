// Состояния, которые умеет лечить медицинский расходник.
[System.Flags]
public enum MedicalCondition
{
    None = 0,
    Damage = 1 << 0,
    LightBleeding = 1 << 1,
    HeavyBleeding = 1 << 2,
    Fracture = 1 << 3,
    BlackedOut = 1 << 4,
    Pain = 1 << 5
}
