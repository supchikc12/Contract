using System.Collections.Generic;
using UnityEngine;

// HUD инвентаря: известные эффекты, лечение и прогресс использования расходника.
public class EffectsHUD : MonoBehaviour
{
    [SerializeField] private CharacterEffectAggregator effectAggregator;
    [SerializeField] private PlayerHealth playerHealth;
    [SerializeField] private ConsumableUseController useController;

    private ItemInstance treatmentItem;
    private ConsumableData treatmentData;
    private string treatmentStatus;
    private Vector2 scroll;
    private bool expanded;
    private BodyPartType? selectedPart;
    private GUIStyle partLabelStyle;

    public bool BeginTreatment(ItemInstance item)
    {
        if (item == null) return false;

        ItemState state = item.GetItemState();
        ConsumableData data = state != null ? state.data as ConsumableData : null;
        if (data == null || data.target != ConsumableTarget.BodyPart)
            return false;

        treatmentItem = item;
        treatmentData = data;
        treatmentStatus = null;
        scroll = Vector2.zero;
        expanded = true;
        return true;
    }

    private void Awake()
    {
        ResolveReferences();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.H))
            expanded = !expanded;

        if (useController != null && useController.IsUsing)
            expanded = true;

        if (treatmentData != null && treatmentItem == null)
            ClearTreatment();
    }

    private void OnGUI()
    {
        ResolveReferences();
        if (effectAggregator == null || playerHealth == null) return;

        if (!expanded)
        {
            Rect buttonRect = new Rect(20f, Screen.height - 56f, 260f, 30f);
            if (GUI.Button(buttonRect, "СОСТОЯНИЕ (H)   эффектов: " + effectAggregator.GetVisibleEffects().Count))
                expanded = true;

            return;
        }

        float width = Mathf.Min(760f, Screen.width - 40f);
        float height = Mathf.Min(Screen.height - 80f, 780f);
        Rect panel = new Rect(20f, 60f, width, height);

        GUI.color = new Color(0.04f, 0.04f, 0.04f, 0.82f);
        GUI.DrawTexture(panel, Texture2D.whiteTexture);
        GUI.color = Color.white;

        GUILayout.BeginArea(new Rect(panel.x + 10f, panel.y + 10f, panel.width - 20f, panel.height - 20f));

        GUILayout.BeginHorizontal();
        GUILayout.Label("СОСТОЯНИЕ", TitleStyle());
        if (GUILayout.Button("Свернуть (H)", GUILayout.Width(110f)))
        {
            expanded = false;
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
            return;
        }
        GUILayout.EndHorizontal();

        if (useController != null && useController.IsUsing)
        {
            GUILayout.Label("Использование: " + useController.CurrentItemName);
            Rect bar = GUILayoutUtility.GetRect(1f, 8f, GUILayout.ExpandWidth(true));
            GUI.color = new Color(0.15f, 0.15f, 0.15f, 0.9f);
            GUI.DrawTexture(bar, Texture2D.whiteTexture);
            GUI.color = new Color(0.35f, 0.75f, 0.95f, 1f);
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * useController.Progress, bar.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        if (treatmentItem != null)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("Лечение: " + treatmentData.itemName);
            if (GUILayout.Button("Отмена", GUILayout.Width(100f)))
                ClearTreatment();
            GUILayout.EndHorizontal();
        }

        if (!string.IsNullOrEmpty(treatmentStatus))
            GUILayout.Label(treatmentStatus);

        GUILayout.Space(4f);

        GUILayout.BeginHorizontal();

        GUILayout.BeginVertical(GUILayout.Width(300f));
        Rect figureRect = GUILayoutUtility.GetRect(300f, 430f);
        GUI.BeginGroup(figureRect);
        DrawHumanoidFigure();
        GUI.EndGroup();
        GUILayout.Label("Всего HP: " + playerHealth.TotalHealth.ToString("0")
            + " / " + playerHealth.TotalMaxHealth.ToString("0"), GUILayout.Width(300f));
        GUILayout.Label("Цвет: зелёный -> жёлтый -> красный -> чёрный (отбита)", GUILayout.Width(300f));
        GUILayout.EndVertical();

        GUILayout.Space(8f);

        GUILayout.BeginVertical(GUILayout.ExpandWidth(true));
        scroll = GUILayout.BeginScrollView(scroll, false, true, GUILayout.ExpandHeight(true));
        DrawSelectedPartDetails();
        GUILayout.Space(8f);
        DrawEffects();
        GUILayout.EndScrollView();
        GUILayout.EndVertical();

        GUILayout.EndHorizontal();

        GUILayout.EndArea();
    }

    private void DrawEffects()
    {
        List<ActiveEffect> effects = effectAggregator.GetVisibleEffects();
        GUILayout.Label("Эффекты");

        if (effects.Count == 0)
        {
            GUILayout.Label("Нет известных эффектов.");
            return;
        }

        for (int i = 0; i < effects.Count; i++)
        {
            ActiveEffect effect = effects[i];
            if (effect == null || effect.Definition == null) continue;

            string time = effect.Permanent
                ? "постоянно"
                : effect.RemainingTime.ToString("0") + " с";
            GUILayout.Label(GetTargetName(effect.TargetMask)
                + ": " + effect.Definition.effectName
                + (effect.Stacks > 1 ? " x" + effect.Stacks : "")
                + "  (" + time + ")");
        }
    }

    private void DrawHumanoidFigure()
    {
        DrawFigurePart(new Rect(120f, 0f, 60f, 54f), BodyPartType.Head, "Голова");
        DrawFigurePart(new Rect(134f, 54f, 32f, 18f), BodyPartType.Neck, "Шея");
        DrawFigurePart(new Rect(104f, 72f, 92f, 104f), BodyPartType.Torso, "Торс");
        DrawFigurePart(new Rect(106f, 176f, 88f, 40f), BodyPartType.Pelvis, "Таз");

        DrawFigurePart(new Rect(70f, 74f, 32f, 66f), BodyPartType.LeftUpperArm, "Плечо");
        DrawFigurePart(new Rect(64f, 140f, 28f, 62f), BodyPartType.LeftForearm, "Предпл.");
        DrawFigurePart(new Rect(64f, 202f, 28f, 30f), BodyPartType.LeftHand, "Кисть");
        DrawFigurePart(new Rect(198f, 74f, 32f, 66f), BodyPartType.RightUpperArm, "Плечо");
        DrawFigurePart(new Rect(208f, 140f, 28f, 62f), BodyPartType.RightForearm, "Предпл.");
        DrawFigurePart(new Rect(208f, 202f, 28f, 30f), BodyPartType.RightHand, "Кисть");

        DrawFigurePart(new Rect(110f, 220f, 38f, 78f), BodyPartType.LeftThigh, "Бедро");
        DrawFigurePart(new Rect(112f, 302f, 34f, 74f), BodyPartType.LeftShin, "Голень");
        DrawFigurePart(new Rect(106f, 380f, 42f, 28f), BodyPartType.LeftFoot, "Стопа");
        DrawFigurePart(new Rect(152f, 220f, 38f, 78f), BodyPartType.RightThigh, "Бедро");
        DrawFigurePart(new Rect(154f, 302f, 34f, 74f), BodyPartType.RightShin, "Голень");
        DrawFigurePart(new Rect(152f, 380f, 42f, 28f), BodyPartType.RightFoot, "Стопа");
    }

    private void DrawFigurePart(Rect rect, BodyPartType part, string label)
    {
        if (playerHealth == null) return;

        float current = playerHealth.GetHealth(part);
        float max = playerHealth.GetMaxHealth(part);

        GUI.color = GetHealthColor(current, max);
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = Color.white;

        if (selectedPart.HasValue && selectedPart.Value == part)
            DrawRectBorder(rect, Color.white, 2f);

        if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
            SelectPart(part);

        GUI.Label(rect, label, PartLabelStyle());
    }

    private static void DrawRectBorder(Rect rect, Color color, float thickness)
    {
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, thickness), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.y, thickness, rect.height), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), Texture2D.whiteTexture);
        GUI.color = previous;
    }

    private static Color GetHealthColor(float current, float max)
    {
        if (current <= 0f)
            return new Color(0.09f, 0.09f, 0.11f, 0.96f);

        float percent = max > 0f ? Mathf.Clamp01(current / max) : 0f;
        Color low = new Color(0.72f, 0.16f, 0.13f, 0.92f);
        Color mid = new Color(0.85f, 0.66f, 0.15f, 0.92f);
        Color high = new Color(0.2f, 0.62f, 0.27f, 0.92f);

        return percent < 0.5f
            ? Color.Lerp(low, mid, percent * 2f)
            : Color.Lerp(mid, high, (percent - 0.5f) * 2f);
    }

    private GUIStyle PartLabelStyle()
    {
        if (partLabelStyle == null)
        {
            partLabelStyle = new GUIStyle(GUI.skin.label);
            partLabelStyle.alignment = TextAnchor.MiddleCenter;
            partLabelStyle.fontSize = 10;
            partLabelStyle.fontStyle = FontStyle.Bold;
            partLabelStyle.wordWrap = true;
            partLabelStyle.clipping = TextClipping.Clip;
            partLabelStyle.normal.textColor = Color.white;
        }

        return partLabelStyle;
    }

    private void SelectPart(BodyPartType part)
    {
        selectedPart = part;
        if (effectAggregator != null)
            effectAggregator.InspectPart(part);
    }

    private void DrawSelectedPartDetails()
    {
        if (!selectedPart.HasValue)
        {
            GUILayout.Label("Кликни по части тела на человечке, чтобы осмотреть повреждения.");
            return;
        }

        BodyPartType part = selectedPart.Value;
        int index = playerHealth.IndexOf(part);
        if (index < 0) return;

        PlayerHealth.BodyPartState state = playerHealth.BodyParts[index];
        float maxHealth = playerHealth.GetMaxHealth(part);
        float percent = maxHealth > 0f ? Mathf.Clamp01(state.currentHealth / maxHealth) : 0f;

        GUILayout.Label("Часть тела: " + GetPartName(part), TitleStyle());
        GUILayout.Label("HP: " + state.currentHealth.ToString("0") + " / " + maxHealth.ToString("0")
            + "  (" + Mathf.RoundToInt(percent * 100f) + "%)");

        Rect bar = GUILayoutUtility.GetRect(1f, 10f, GUILayout.ExpandWidth(true));
        GUI.color = new Color(0.12f, 0.12f, 0.12f, 0.9f);
        GUI.DrawTexture(bar, Texture2D.whiteTexture);
        if (percent > 0f)
        {
            GUI.color = GetHealthColor(state.currentHealth, maxHealth);
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * percent, bar.height), Texture2D.whiteTexture);
        }
        GUI.color = Color.white;

        if (state.currentHealth <= 0f)
        {
            GUILayout.Label("Зона отбита (0 HP) — нужен хирургический набор.");
            if (playerHealth.IsBlockedByProximalBlackout(part))
                GUILayout.Label("Сначала восстановите вышележащую зону.");
        }

        GUILayout.Space(6f);
        GUILayout.Label("Повреждения и эффекты:");
        if (effectAggregator != null)
        {
            List<ActiveEffect> effects = effectAggregator.GetVisibleEffects(part);
            if (effects.Count == 0)
            {
                GUILayout.Label("Эффектов нет.");
            }
            else
            {
                for (int i = 0; i < effects.Count; i++)
                {
                    ActiveEffect effect = effects[i];
                    if (effect == null || effect.Definition == null) continue;

                    string time = effect.Permanent
                        ? "постоянно"
                        : effect.RemainingTime.ToString("0") + " с";
                    GUILayout.Label("- " + effect.Definition.effectName
                        + (effect.Stacks > 1 ? " x" + effect.Stacks : "")
                        + " (" + time + ")");
                }
            }
        }

        if (treatmentItem != null)
        {
            GUILayout.Space(6f);
            if (GUILayout.Button("Применить: " + treatmentData.itemName, GUILayout.Width(240f)))
                ApplyTreatment(part);
        }
    }

    private void ApplyTreatment(BodyPartType part)
    {
        if (treatmentItem == null) return;

        bool started;
        if (useController != null)
            started = useController.BeginUse(treatmentItem, part);
        else
            started = ConsumableUseService.TryUse(treatmentItem, part);

        if (started)
        {
            treatmentStatus = null;
        }
        else
        {
            string reason = useController != null ? useController.LastFailureReason : null;
            treatmentStatus = string.IsNullOrEmpty(reason) ? "Нечего лечить или применить." : reason;
        }
    }

    private void ClearTreatment()
    {
        treatmentItem = null;
        treatmentData = null;
        treatmentStatus = null;
    }

    private void ResolveReferences()
    {
        if (effectAggregator == null)
            effectAggregator = GetComponentInParent<CharacterEffectAggregator>();
        if (effectAggregator == null)
            effectAggregator = FindAnyObjectByType<CharacterEffectAggregator>();

        if (playerHealth == null)
            playerHealth = GetComponentInParent<PlayerHealth>();
        if (playerHealth == null)
            playerHealth = FindAnyObjectByType<PlayerHealth>();

        if (useController == null)
            useController = GetComponentInParent<ConsumableUseController>();
        if (useController == null)
            useController = FindAnyObjectByType<ConsumableUseController>();
    }

    private static GUIStyle titleStyle;

    private static GUIStyle TitleStyle()
    {
        if (titleStyle == null)
        {
            titleStyle = new GUIStyle(GUI.skin.label);
            titleStyle.fontSize = 16;
            titleStyle.fontStyle = FontStyle.Bold;
        }

        return titleStyle;
    }

    private static string GetTargetName(EffectTargetMask mask)
    {
        if (mask == EffectTargetMask.Character) return "Персонаж";
        if (mask == EffectTargetMask.Weapon) return "Оружие";
        if (mask == EffectTargetMask.Item) return "Предмет";
        if (mask == EffectTargetMask.Container) return "Контейнер";
        if (mask == (EffectTargetMask.Item | EffectTargetMask.Container)) return "Предмет/контейнер";

        foreach (BodyPartType part in System.Enum.GetValues(typeof(BodyPartType)))
        {
            if (mask == EffectTargets.ForBodyPart(part))
                return GetPartName(part);
        }

        return mask.ToString();
    }

    private static string GetPartName(BodyPartType part)
    {
        switch (part)
        {
            case BodyPartType.Head: return "Голова";
            case BodyPartType.Neck: return "Шея";
            case BodyPartType.Torso: return "Торс";
            case BodyPartType.Pelvis: return "Таз";
            case BodyPartType.LeftThigh: return "Левое бедро";
            case BodyPartType.LeftShin: return "Левая голень";
            case BodyPartType.LeftFoot: return "Левая стопа";
            case BodyPartType.RightThigh: return "Правое бедро";
            case BodyPartType.RightShin: return "Правая голень";
            case BodyPartType.RightFoot: return "Правая стопа";
            case BodyPartType.LeftUpperArm: return "Левое плечо";
            case BodyPartType.LeftForearm: return "Левое предплечье";
            case BodyPartType.LeftHand: return "Левая кисть";
            case BodyPartType.RightUpperArm: return "Правое плечо";
            case BodyPartType.RightForearm: return "Правое предплечье";
            case BodyPartType.RightHand: return "Правая кисть";
            default: return part.ToString();
        }
    }
}
