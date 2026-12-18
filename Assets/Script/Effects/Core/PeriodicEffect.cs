// ѕериодическа€ часть эффекта: урон или лечение каждые N секунд.
[System.Serializable]
public class PeriodicEffect
{
    public DamageType damageType = DamageType.Bleeding;
    public float amountPerTick = 1f;
    public float interval = 1f;
    public bool healing = false;
    public bool canKill = true;
    // Local Ч только зона-источник; AllBodyParts Ч все живые зоны тела.
    public PeriodicScope scope = PeriodicScope.Local;
}
