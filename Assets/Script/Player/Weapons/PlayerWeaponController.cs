using UnityEngine;

// Берёт оружие в руки из слота экипировки и убирает обратно.
// Клавиша 1 — основное оружие (ItemCategory.Weapon). В руках показывается
// 3D-модель предмета на точке GG/TargetHand; прицел и стрельба будут позже.
[DisallowMultipleComponent]
public class PlayerWeaponController : MonoBehaviour
{
    [Header("Ссылки")]
    [SerializeField] private Transform handAnchor;   // GG/TargetHand
    [SerializeField] private KeyCode primaryKey = KeyCode.Alpha1;
    [SerializeField] private ItemCategory weaponCategory = ItemCategory.Weapon;

    private EquipmentSlot currentSlot;
    private GameObject handModel;
    private string handItemId;

    public bool IsInHands => handModel != null;
    public Transform HandModel => handModel != null ? handModel.transform : null;

    public ItemInstance CurrentWeapon
    {
        get
        {
            if (currentSlot == null || currentSlot.IsEmpty) return null;
            return currentSlot.GetEquippedInstance();
        }
    }

    private void Awake()
    {
        if (handAnchor == null)
            handAnchor = FindDeep(transform, "TargetHand");
    }

    private static Transform FindDeep(Transform root, string name)
    {
        if (root.name == name) return root;

        foreach (Transform child in root)
        {
            Transform result = FindDeep(child, name);
            if (result != null) return result;
        }

        return null;
    }

    private void Update()
    {
        if (Input.GetKeyDown(primaryKey))
            ToggleWeapon(weaponCategory);

        // Оружие в руках исчезло из слота (снято/выброшено) — убираем модель
        if (handModel != null && !IsItemInSlot(currentSlot, handItemId))
            ClearHands();
    }

    // Берёт оружие из слота или убирает его обратно
    private void ToggleWeapon(ItemCategory category)
    {
        EquipmentSlot slot = FindSlotFor(category);

        if (handModel != null)
        {
            ClearHands();
            return;
        }

        if (slot == null || slot.IsEmpty) return;

        TakeInHands(slot);
    }

    private EquipmentSlot FindSlotFor(ItemCategory category)
    {
        foreach (EquipmentSlot slot in FindObjectsByType<EquipmentSlot>(FindObjectsInactive.Include))
        {
            if (slot.AcceptsCategory(category)) return slot;
        }

        return null;
    }

    private void TakeInHands(EquipmentSlot slot)
    {
        ItemStateData data = slot.GetEquippedItemData();
        if (data.data == null || data.data.modelPrefab3D == null)
        {
            Debug.LogWarning("У оружия нет 3D-модели: " + (data.data != null ? data.data.itemName : "?"));
            return;
        }

        if (handAnchor == null)
        {
            Debug.LogWarning("PlayerWeaponController: не найдена точка руки GG/TargetHand.");
            return;
        }

        GameObject model = Instantiate(data.data.modelPrefab3D, handAnchor);
        model.name = data.data.itemName + "_Hands";

        // Поворот из ассета добавляется к базовому повороту префаба
        // (у сгенерированных из FBX предметов он не нулевой).
        EquippableData equip = data.data as EquippableData;
        Quaternion baseRotation = model.transform.localRotation;
        Vector3 previewEuler = equip != null ? equip.previewLocalEuler : Vector3.zero;

        model.transform.localPosition = equip != null ? equip.previewLocalPosition : Vector3.zero;
        model.transform.localRotation = baseRotation * Quaternion.Euler(previewEuler);

        // В руках предмет не должен падать и сталкиваться с миром
        Rigidbody body = model.GetComponent<Rigidbody>();
        if (body != null) Destroy(body);

        Collider collider = model.GetComponent<Collider>();
        if (collider != null) Destroy(collider);

        currentSlot = slot;
        handItemId = data.uniqueId;
        handModel = model;
        Debug.Log("В руках: " + data.data.itemName);
    }

    private bool IsItemInSlot(EquipmentSlot slot, string uniqueId)
    {
        if (slot == null || slot.IsEmpty) return false;

        ItemStateData data = slot.GetEquippedItemData();
        return data.uniqueId == uniqueId;
    }

    private void ClearHands()
    {
        if (handModel != null) Destroy(handModel);

        handModel = null;
        handItemId = null;
        currentSlot = null;
    }
}
