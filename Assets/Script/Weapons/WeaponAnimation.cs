using UnityEngine;

// Заглушка анимаций оружия. Если на модели есть Animator — дёргает триггеры
// Fire/ReloadStart/ReloadInsert/Draw/Holster и параметр Sprint. Без Animator —
// делает процедурные движения (подъём при доставании, опускание при перезарядке,
// наклон в спринте) и отдаёт оффсет позы в PlayerWeaponController.
public class WeaponAnimation : MonoBehaviour
{
    [Header("Ссылки")]
    public Animator animator;

    [Header("Имена триггеров/параметров (для реального Animator)")]
    public string fireTrigger = "Fire";
    public string reloadStartTrigger = "ReloadStart";
    public string reloadInsertTrigger = "ReloadInsert";
    public string drawTrigger = "Draw";
    public string holsterTrigger = "Holster";
    public string sprintBool = "Sprint";

    [Header("Процедурные заглушки (без Animator)")]
    public bool useProceduralPlaceholder = true;
    public float drawTime = 0.25f;   // подъём оружия при доставании, сек
    public float drawDrop = 0.12f;   // насколько ниже стартует оружие, м
    public float reloadDrop = 0.15f; // опускание при перезарядке, м
    public float reloadTilt = 18f;   // наклон вниз при перезарядке, градусы
    public float sprintTilt = 22f;   // наклон в спринте, градусы
    public float sprintLower = 0.05f; // опускание в спринте, м

    // Оффсеты позы, которые PlayerWeaponController добавляет в LateUpdate.
    public Vector3 PositionOffset { get; private set; }
    public Vector3 EulerOffset { get; private set; }

    private bool reloading;
    private float reloadBlend;
    private float drawBlend;   // 0 -> 1
    private bool sprinting;
    private bool hasAnimator;

    private void Awake()
    {
        if (animator == null)
            animator = GetComponentInChildren<Animator>();
        hasAnimator = animator != null;
    }

    public void PlayFire() => SetTrigger(fireTrigger);
    public void PlayReloadStart()
    {
        reloading = true;
        SetTrigger(reloadStartTrigger);
    }
    public void PlayReloadInsert()
    {
        reloading = false;
        SetTrigger(reloadInsertTrigger);
    }
    public void PlayDraw()
    {
        drawBlend = 0f;
        SetTrigger(drawTrigger);
    }
    public void PlayHolster() => SetTrigger(holsterTrigger);

    public void SetSprint(bool value)
    {
        sprinting = value;
        if (hasAnimator)
            animator.SetBool(sprintBool, value);
    }

    // Обновляет процедурные оффсеты. Вызывается из PlayerWeaponController.LateUpdate.
    public void Tick(float deltaTime)
    {
        if (hasAnimator || !useProceduralPlaceholder)
        {
            PositionOffset = Vector3.zero;
            EulerOffset = Vector3.zero;
            return;
        }

        float speed = 1f / Mathf.Max(0.01f, drawTime);
        drawBlend = Mathf.MoveTowards(drawBlend, 1f, speed * deltaTime);
        reloadBlend = Mathf.MoveTowards(reloadBlend, reloading ? 1f : 0f, speed * deltaTime);

        Vector3 pos = Vector3.zero;
        Vector3 eul = Vector3.zero;

        // Доставание: оружие поднимается снизу.
        pos += Vector3.down * (drawDrop * (1f - drawBlend));

        // Перезарядка: опускание + наклон вниз.
        pos += Vector3.down * (reloadDrop * reloadBlend);
        eul += new Vector3(-reloadTilt * reloadBlend, 0f, 0f);

        // Спринт: наклон + чуть ниже.
        if (sprinting)
        {
            eul += new Vector3(-sprintTilt, 0f, 0f);
            pos += Vector3.down * sprintLower;
        }

        PositionOffset = pos;
        EulerOffset = eul;
    }

    private void SetTrigger(string trigger)
    {
        if (!hasAnimator || string.IsNullOrEmpty(trigger)) return;
        animator.SetTrigger(trigger);
    }
}
