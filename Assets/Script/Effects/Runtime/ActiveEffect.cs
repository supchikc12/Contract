using UnityEngine;

// Runtime-экземпляр эффекта на конкретной цели.
public class ActiveEffect
{
    public EffectDefinition Definition;
    public Object Source;
    public int Stacks = 1;
    public float RemainingTime;
    public bool Permanent;
    public bool Discovered;
    public EffectTargetMask TargetMask;
    public float[] PeriodicTimers;
    public float TickScale = 1f;

    public bool IsExpired => !Permanent && RemainingTime <= 0f;
}
