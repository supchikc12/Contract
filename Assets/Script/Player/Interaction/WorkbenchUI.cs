using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Окно верстака: слот оружия + 5 узлов с износом. Ремонт узла — перетащить
// подходящий расходник (RepairKitData) на узел. Открывает инвентарь рядом.
public class WorkbenchUI : MonoBehaviour
{
    public static WorkbenchUI Instance { get; private set; }

    private ItemInstance currentWeapon;
    private GameObject panel;
    private TMP_Text weaponName;
    private TMP_Text hint;
    private readonly List<TMP_Text> partValues = new List<TMP_Text>();
    private PlayerInventoryToggle inventoryToggle;
    private bool built;

    public bool IsOpen => panel != null && panel.activeSelf;

    private void Awake()
    {
        Instance = this;
    }

    private void Update()
    {
        // Оружие выбросили/израсходовали — закрываем.
        if (IsOpen && currentWeapon == null && panel != null && built)
            Close();
    }

    public void Toggle()
    {
        if (IsOpen) Close();
        else Open();
    }

    public void Open()
    {
        BuildUI();
        currentWeapon = null;
        panel.SetActive(true);
        panel.transform.SetAsLastSibling();
        Refresh();
        ResolveInventory();
        if (inventoryToggle != null) inventoryToggle.SetOpen(true);
    }

    public void Close()
    {
        if (panel != null) panel.SetActive(false);
        currentWeapon = null;
        ResolveInventory();
        if (inventoryToggle != null) inventoryToggle.SetOpen(false);
    }

    // Оружие из инвентаря кладут в слот верстака (drag).
    public void SetWeapon(ItemInstance weapon)
    {
        if (weapon == null) return;
        ItemState state = weapon.GetItemState();
        if (state == null || !(state.data is WeaponData)) return;

        currentWeapon = weapon;
        Refresh();
    }

    // Расходник кладут на узел (drag) — чиним, если он подходит.
    public void TryRepair(WeaponPartType part, ItemInstance kitItem)
    {
        if (currentWeapon == null || kitItem == null) return;

        ItemState weaponState = currentWeapon.GetItemState();
        ItemState kitState = kitItem.GetItemState();
        if (weaponState == null || kitState == null || kitState.data == null) return;

        RepairKitData kit = kitState.data as RepairKitData;
        if (kit == null || !kit.CanRepair(part))
        {
            SetHint("Этот расходник не чинит этот узел");
            return;
        }

        if (weaponState.GetPartDurability(part) >= 100f)
        {
            SetHint("Узел уже в идеальном состоянии");
            return;
        }

        weaponState.RepairPart(part);
        ConsumeKit(kitItem, kitState);
        SetHint("Починено: " + PartName(part));
        Refresh();
    }

    private void ConsumeKit(ItemInstance kitItem, ItemState kitState)
    {
        if (kitState.currentStack > 1)
        {
            kitState.currentStack--;
            return;
        }

        kitItem.ReleaseCells();
        InventoryManager manager = InventoryManager.Instance;
        if (manager != null) manager.ClearDragState();
        Destroy(kitItem.gameObject);
    }

    private void SetHint(string text)
    {
        if (hint != null) hint.text = text;
    }

    private void ResolveInventory()
    {
        if (inventoryToggle == null)
            inventoryToggle = Object.FindAnyObjectByType<PlayerInventoryToggle>(FindObjectsInactive.Include);
    }

    private void Refresh()
    {
        if (currentWeapon == null)
        {
            if (weaponName != null) weaponName.text = "Оружие не выбрано";
            for (int i = 0; i < partValues.Count; i++)
                if (partValues[i] != null) partValues[i].text = "";
            return;
        }

        ItemState state = currentWeapon.GetItemState();
        WeaponData data = state != null ? state.data as WeaponData : null;
        if (state == null || data == null)
        {
            currentWeapon = null;
            Refresh();
            return;
        }

        state.EnsureParts(data);

        if (weaponName != null) weaponName.text = data.itemName;

        foreach (WeaponPartType part in System.Enum.GetValues(typeof(WeaponPartType)))
        {
            int index = (int)part;
            if (index >= partValues.Count || partValues[index] == null) continue;
            partValues[index].text = Mathf.RoundToInt(state.GetPartDurability(part)) + "%";
        }
    }

    private static string PartName(WeaponPartType part)
    {
        switch (part)
        {
            case WeaponPartType.Barrel: return "Ствол и патронник";
            case WeaponPartType.Bolt: return "Затворная группа";
            case WeaponPartType.Feed: return "Магазин и подача";
            case WeaponPartType.Trigger: return "УСМ и предохранитель";
            case WeaponPartType.Optic: return "Оптика и крепления";
            default: return part.ToString();
        }
    }

    private void BuildUI()
    {
        if (built) return;
        built = true;

        GameObject canvasObj = new GameObject("WorkbenchCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObj.transform.SetParent(transform, false);
        Canvas canvas = canvasObj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 90;
        CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(2560f, 1440f);
        scaler.matchWidthOrHeight = 1f;

        panel = new GameObject("WorkbenchPanel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        panel.transform.SetParent(canvasObj.transform, false);
        RectTransform panelRect = panel.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0.5f, 0.5f);
        panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.pivot = new Vector2(0.5f, 0.5f);
        panelRect.sizeDelta = new Vector2(820f, 900f);
        panelRect.anchoredPosition = Vector2.zero;
        Image background = panel.GetComponent<Image>();
        background.color = new Color(0.07f, 0.08f, 0.1f, 0.98f);

        CreateText(panel.transform, "Title", "ВЕРСТАК", 30, new Vector2(0f, 400f), new Vector2(600f, 50f), Color.white);
        CreateText(panel.transform, "Hint", "Перетащите оружие в слот, затем расходник на узел. F — закрыть.", 15, new Vector2(0f, -415f), new Vector2(800f, 30f), new Color(0.75f, 0.78f, 0.82f, 1f));
        hint = CreateText(panel.transform, "Status", "", 18, new Vector2(0f, -370f), new Vector2(800f, 34f), new Color(0.6f, 0.9f, 0.6f, 1f));

        GameObject closeGO = new GameObject("CloseButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        closeGO.transform.SetParent(panel.transform, false);
        RectTransform closeRect = closeGO.GetComponent<RectTransform>();
        closeRect.anchorMin = new Vector2(0.5f, 0.5f);
        closeRect.anchorMax = new Vector2(0.5f, 0.5f);
        closeRect.pivot = new Vector2(0.5f, 0.5f);
        closeRect.sizeDelta = new Vector2(140f, 44f);
        closeRect.anchoredPosition = new Vector2(320f, 400f);
        closeGO.GetComponent<Image>().color = new Color(0.35f, 0.12f, 0.12f, 1f);
        closeGO.GetComponent<Button>().onClick.AddListener(Close);
        CreateText(closeGO.transform, "Label", "Закрыть", 20, Vector2.zero, new Vector2(140f, 44f), Color.white);

        // Слот оружия
        GameObject weaponSlot = CreateDropZone(panel.transform, "WeaponSlot", new Vector2(0f, 320f), new Vector2(700f, 80f), "Оружие (перетащи сюда)", WorkbenchDropSlot.SlotKind.Weapon, WeaponPartType.Barrel);
        weaponName = weaponSlot.transform.Find("Label").GetComponent<TMP_Text>();
        weaponName.text = "Оружие не выбрано";

        // 5 узлов
        partValues.Clear();
        float startY = 230f;
        float stepY = 100f;
        foreach (WeaponPartType part in System.Enum.GetValues(typeof(WeaponPartType)))
        {
            float y = startY - (int)part * stepY;
            GameObject row = CreateDropZone(panel.transform, "Part_" + part, new Vector2(0f, y), new Vector2(700f, 70f),
                PartName(part) + ": ", WorkbenchDropSlot.SlotKind.Part, part);
            TMP_Text value = row.transform.Find("Label").GetComponent<TMP_Text>();
            partValues.Add(value);
        }

        panel.SetActive(false);
    }

    private GameObject CreateDropZone(Transform parent, string name, Vector2 position, Vector2 size, string label, WorkbenchDropSlot.SlotKind kind, WeaponPartType part)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(WorkbenchDropSlot));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        go.GetComponent<Image>().color = new Color(0.16f, 0.18f, 0.22f, 1f);

        WorkbenchDropSlot slot = go.GetComponent<WorkbenchDropSlot>();
        slot.owner = this;
        slot.kind = kind;
        slot.part = part;

        CreateText(go.transform, "Label", label, 18, Vector2.zero, size, Color.white);
        return go;
    }

    private static TMP_Text CreateText(Transform parent, string name, string text, float size, Vector2 position, Vector2 rectSize, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = rectSize;
        rect.anchoredPosition = position;
        TMP_Text label = go.GetComponent<TextMeshProUGUI>();
        label.font = GetFont();
        label.fontSize = size;
        label.color = color;
        label.text = text;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        return label;
    }

    private static TMP_FontAsset GetFont()
    {
        if (TMP_Settings.defaultFontAsset != null) return TMP_Settings.defaultFontAsset;
        return Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
    }
}
