using System.Collections;
using UnityEngine;

// Пошаговое использование расходника: задержка useTime и прогресс для HUD.
public class ConsumableUseController : MonoBehaviour
{
    private Coroutine routine;
    private float progress;

    public bool IsUsing { get; private set; }
    public float Progress => progress;
    public string CurrentItemName { get; private set; }
    public string LastFailureReason { get; private set; }

    public bool BeginUse(ItemInstance item, BodyPartType? targetPart)
    {
        LastFailureReason = null;

        if (IsUsing)
        {
            LastFailureReason = "Уже используется другой предмет.";
            return false;
        }

        if (!ConsumableUseService.CanUseOnTarget(item, targetPart, out string reason))
        {
            LastFailureReason = reason;
            return false;
        }

        ItemState state = item.GetItemState();
        ConsumableData data = state != null ? state.data as ConsumableData : null;
        if (data == null) return false;

        if (data.target == ConsumableTarget.BodyPart && !targetPart.HasValue)
        {
            LastFailureReason = "Нужно выбрать часть тела.";
            return false;
        }

        float duration = Mathf.Max(0f, data.useTime);
        if (duration <= 0f)
        {
            if (ConsumableUseService.TryUse(item, targetPart))
                return true;

            LastFailureReason = "Не удалось применить предмет.";
            return false;
        }

        routine = StartCoroutine(UseRoutine(item, targetPart, duration, data.itemName));
        return true;
    }

    public void CancelUse()
    {
        StopUseRoutine();
        LastFailureReason = null;
    }

    private void StopUseRoutine()
    {
        if (routine != null)
            StopCoroutine(routine);

        routine = null;
        IsUsing = false;
        progress = 0f;
        CurrentItemName = null;
    }

    private IEnumerator UseRoutine(ItemInstance item, BodyPartType? targetPart, float duration, string itemName)
    {
        IsUsing = true;
        CurrentItemName = itemName;
        progress = 0f;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (item == null || !ConsumableUseService.CanUse(item))
            {
                LastFailureReason = "Использование прервано: предмет больше недоступен.";
                StopUseRoutine();
                yield break;
            }

            elapsed += Time.deltaTime;
            progress = Mathf.Clamp01(elapsed / duration);
            yield return null;
        }

        IsUsing = false;
        progress = 0f;

        if (item != null)
        {
            if (!ConsumableUseService.CanUseOnTarget(item, targetPart, out string reason))
            {
                if (!string.IsNullOrEmpty(reason))
                    LastFailureReason = reason;
            }
            else if (!ConsumableUseService.TryUse(item, targetPart))
            {
                LastFailureReason = "Не удалось применить предмет.";
            }
        }

        CurrentItemName = null;
        routine = null;
    }
}
