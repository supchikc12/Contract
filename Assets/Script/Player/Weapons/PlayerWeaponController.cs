using UnityEngine;

// Берёт оружие в руки из слота экипировки и убирает обратно.
// Клавиша 1 — основное оружие (ItemCategory.Weapon). В руках показывается
// 3D-модель предмета на точке GG/TargetHand; прицел и стрельба будут позже.
[DisallowMultipleComponent]
[DefaultExecutionOrder(-100)] // LateUpdate раньше камеры: она читает свежий поворот оружия
public class PlayerWeaponController : MonoBehaviour
{
    [Header("Ссылки")]
    [SerializeField] private Transform handAnchor;   // GG/TargetHand
    [SerializeField] private KeyCode primaryKey = KeyCode.Alpha1;
    [SerializeField] private ItemCategory weaponCategory = ItemCategory.Weapon;

    [Header("Прицеливание и отдача")]
    [SerializeField] private float aimSpeed = 10f;      // Скорость перехода в ADS
    [SerializeField] private float kickRecovery = 9f;   // Затухание отдачи оружия
    [SerializeField] private float kickBack = 0.05f;    // Смещение назад за 1 ед. отдачи
    [SerializeField] private float kickPitch = 4f;      // Подброс ствола за 1 ед. отдачи

    [Header("Плавность оружия в руках")]
    [SerializeField] private float followPositionSpeed = 16f; // Догон позиции
    [SerializeField] private float followRotationSpeed = 10f; // Догон поворота
    [SerializeField] private float aimFollowBoost = 1.8f;     // Ускорение догона в ADS

    private EquipmentSlot currentSlot;
    private GameObject handModel;
    private string handItemId;

    private Vector3 previewLocalPosition;
    private Vector3 previewLocalEuler;
    private Vector3 adsLocalPosition;
    private Vector3 adsLocalEuler;
    private Quaternion baseRotation = Quaternion.identity;

    private bool aiming;
    private float aimBlend;
    private float kick;
    private bool followReady;

    // Собственное (сглаженное) положение оружия в мире.
    // Нельзя сглаживать от transform: родитель (TargetHand) уже повернул модель.
    private Vector3 weaponWorldPosition;
    private Quaternion weaponAimWorldRotation = Quaternion.identity;

    public bool IsAiming => aiming;

    public bool IsInHands => handModel != null;
    public Transform HandModel => handModel != null ? handModel.transform : null;

    // Оружие уже в руках и его сглаженное направление готово
    public bool HasAimRotation => handModel != null && followReady;

    // Сглаженное направление оружия в мире: за ним идут камера и голова модели
    public Quaternion AimWorldRotation
    {
        get
        {
            if (followReady) return weaponAimWorldRotation;
            if (handAnchor != null) return handAnchor.rotation;
            return transform.rotation;
        }
    }

    // Переключение прицеливания (ADS)
    public void SetAiming(bool value)
    {
        aiming = value;
    }

    // Добавляет визуальную отдачу (1 = базовый выстрел)
    public void AddKick(float strength)
    {
        kick = Mathf.Clamp01(kick + Mathf.Max(0.1f, strength));
    }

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
        WeaponData weaponData = data.data as WeaponData;

        baseRotation = model.transform.localRotation;
        previewLocalPosition = equip != null ? equip.previewLocalPosition : Vector3.zero;
        previewLocalEuler = equip != null ? equip.previewLocalEuler : Vector3.zero;
        adsLocalPosition = weaponData != null ? weaponData.adsLocalPosition : previewLocalPosition;
        adsLocalEuler = weaponData != null ? weaponData.adsLocalEuler : previewLocalEuler;

        aiming = false;
        aimBlend = 0f;
        kick = 0f;
        followReady = false;

        model.transform.localPosition = previewLocalPosition;
        model.transform.localRotation = baseRotation * Quaternion.Euler(previewLocalEuler);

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

    private void LateUpdate()
    {
        if (handModel == null || handAnchor == null) return;

        aimBlend = Mathf.MoveTowards(aimBlend, aiming ? 1f : 0f, aimSpeed * Time.deltaTime);
        kick = Mathf.MoveTowards(kick, 0f, kickRecovery * Time.deltaTime);

        Vector3 position = Vector3.Lerp(previewLocalPosition, adsLocalPosition, aimBlend);
        Vector3 euler = Vector3.Lerp(previewLocalEuler, adsLocalEuler, aimBlend);

        // Отдачу показываем смещением назад и подбросом ствола
        position += Vector3.back * (kickBack * kick);
        euler += new Vector3(-kickPitch * kick, 0f, 0f);

        // Оружие плавно догоняет точку прицела (инерция в руках).
        // В ADS догон быстрее, чтобы прицеливание оставалось точным.
        Vector3 targetWorldPosition = handAnchor.TransformPoint(position);
        Quaternion targetAimRotation = handAnchor.rotation;

        if (!followReady)
        {
            weaponWorldPosition = targetWorldPosition;
            weaponAimWorldRotation = targetAimRotation;
            followReady = true;
        }
        else
        {
            float speedFactor = Mathf.Lerp(1f, aimFollowBoost, aimBlend);
            float posT = 1f - Mathf.Exp(-followPositionSpeed * speedFactor * Time.deltaTime);
            float rotT = 1f - Mathf.Exp(-followRotationSpeed * speedFactor * Time.deltaTime);

            weaponWorldPosition = Vector3.Lerp(weaponWorldPosition, targetWorldPosition, posT);
            weaponAimWorldRotation = Quaternion.Slerp(weaponAimWorldRotation, targetAimRotation, rotT);
        }

        // Модель ставится по сглаженному направлению оружия; локальный
        // поворот (прицел/отдача/поворот из ассета) применяется поверх.
        Quaternion worldRotation = weaponAimWorldRotation
            * baseRotation * Quaternion.Euler(euler);

        // Записываем сглаженное состояние в мир — перекрывает мгновенный
        // поворот родителя и даёт инерцию оружия
        handModel.transform.SetPositionAndRotation(weaponWorldPosition, worldRotation);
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
        aiming = false;
        aimBlend = 0f;
        kick = 0f;
        followReady = false;
        weaponAimWorldRotation = Quaternion.identity;
    }
}
