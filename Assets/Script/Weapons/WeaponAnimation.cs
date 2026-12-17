using UnityEngine;

// Заглушка анимаций оружия. Если на модели есть Animator с нужными
// триггерами/параметрами — они вызываются; иначе это no-op.
// Реальные клипы (выстрел/перезарядка/доставание/спринт) добавятся позже.
public class WeaponAnimation : MonoBehaviour
{
    [Header("Ссылки")]
    public Animator animator;

    [Header("Имена триггеров и параметров")]
    public string fireTrigger = "Fire";
    public string reloadStartTrigger = "ReloadStart";
    public string reloadInsertTrigger = "ReloadInsert";
    public string drawTrigger = "Draw";
    public string holsterTrigger = "Holster";
    public string sprintBool = "Sprint";

    private void Awake()
    {
        if (animator == null)
            animator = GetComponentInChildren<Animator>();
    }

    public void PlayFire() => SetTrigger(fireTrigger);
    public void PlayReloadStart() => SetTrigger(reloadStartTrigger);
    public void PlayReloadInsert() => SetTrigger(reloadInsertTrigger);
    public void PlayDraw() => SetTrigger(drawTrigger);
    public void PlayHolster() => SetTrigger(holsterTrigger);

    public void SetSprint(bool sprinting)
    {
        if (animator == null) return;
        animator.SetBool(sprintBool, sprinting);
    }

    private void SetTrigger(string trigger)
    {
        if (animator == null || string.IsNullOrEmpty(trigger)) return;
        animator.SetTrigger(trigger);
    }
}
