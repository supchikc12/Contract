using UnityEngine;

// Берёт оружие в руки из слота экипировки и убирает обратно.
// Клавиша 1 — основное оружие (ItemCategory.Weapon). Ведёт модель в руках:
// инерция, свободный доворот вокруг приклада, ADS и визуальная отдача.
// Стрельба — WeaponShootingController, перезарядка — WeaponReloadController.
[DisallowMultipleComponent]
[DefaultExecutionOrder(100)] // LateUpdate после камеры: тело уже довернулось, оружие ставит позу последним
public class PlayerWeaponController : MonoBehaviour
{
    [Header("Ссылки")]
    [SerializeField] private Transform handAnchor;   // GG/TargetHand
    [SerializeField] private PlayerCamera playerCamera;
    [SerializeField] private KeyCode primaryKey = KeyCode.Alpha1;
    [SerializeField] private ItemCategory weaponCategory = ItemCategory.Weapon;
    [SerializeField] private KeyCode secondaryKey = KeyCode.Alpha2;
    [SerializeField] private ItemCategory secondaryWeaponCategory = ItemCategory.LightWeapon;
    [SerializeField] private WeaponReloadController reloadController;
    [SerializeField] private PlayerHealth playerHealth;

    [Header("Прицеливание и отдача")]
    [SerializeField] private float aimSpeed = 10f;      // Скорость перехода в ADS
    [SerializeField] private float kickRecovery = 9f;   // Затухание отдачи оружия
    [SerializeField] private float kickBack = 0.05f;    // Смещение назад за 1 ед. отдачи
    [SerializeField] private float kickPitch = 4f;      // Подброс ствола за 1 ед. отдачи

    [Header("Плавность оружия в руках")]
    [SerializeField] private float followRotationSpeed = 10f; // Догон поворота
    [SerializeField] private float aimFollowBoost = 1.8f;     // Ускорение догона в ADS

    [Header("Точка вращения свободного доворота")]
    [Tooltip("Сдвиг точки вращения от края приклада внутрь, доля длины оружия")]
    [Range(0f, 0.4f)]
    [SerializeField] private float freeAimPivotInset = 0.05f;

    private EquipmentSlot currentSlot;
    private GameObject handModel;
    private string handItemId;

    private WeaponAudio weaponAudio;
    private WeaponAnimation weaponAnimation;

    private Vector3 previewLocalPosition;
    private Vector3 previewLocalEuler;
    private Vector3 adsLocalPosition;
    private Vector3 adsLocalEuler;
    private Quaternion baseRotation = Quaternion.identity;

    private bool aiming;
    private float aimBlend;
    private float kick;
    private bool followReady;

    // Собственное положение оружия в мире: жёстко следует за рукой.
    // Нельзя брать от transform: родитель (TargetHand) уже повернул модель.
    private Vector3 weaponWorldPosition;
    private float weaponAimWorldYaw; // непрерывный мировой yaw оружия
    private float weaponAimPitch;

    // Точка приклада в локальных осях модели, в метрах: вокруг неё
    // доворачивается оружие, поэтому ствол идёт быстрее приклада.
    private Vector3 weaponPivotLocal;

    // Точка дула в локальных осях модели, в метрах.
    private Vector3 weaponMuzzleLocal;
    private Transform muzzle;

    public bool IsInHands => handModel != null;

    // Точка вылета пули; создаётся по геометрии, если в префабе нет Muzzle.
    public Transform Muzzle => muzzle;

    // Компонент-заглушка анимаций текущего оружия в руках.
    public WeaponAnimation WeaponAnimation => weaponAnimation;

    // Оружие в руках и его сглаженное направление готово
    public bool HasAimRotation => handModel != null && followReady;

    // Текущее (сглаженное) направление оружия в мире.
    // По нему идут голова и камера, поэтому оружие поворачивается первым.
    public Quaternion AimWorldRotation
    {
        get
        {
            if (followReady)
                return Quaternion.Euler(weaponAimPitch, weaponAimWorldYaw, 0f);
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
        if (playerCamera == null)
            playerCamera = GetComponent<PlayerCamera>();
        if (reloadController == null)
            reloadController = GetComponent<WeaponReloadController>();
        if (playerHealth == null)
            playerHealth = GetComponent<PlayerHealth>();
        weaponAudio = WeaponAudio.Ensure(gameObject);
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
        // Без обеих рук (или погиб) оружие не держится.
        bool handsWork = playerHealth == null
            || (!playerHealth.IsDead && playerHealth.BrokenArmCount < 2);

        if (!handsWork && handModel != null)
            ClearHands();

        if (handsWork && Input.GetKeyDown(primaryKey))
            ToggleWeapon(weaponCategory);

        if (handsWork && Input.GetKeyDown(secondaryKey))
            ToggleWeapon(secondaryWeaponCategory);

        // Оружие в руках исчезло из слота (снято/выброшено) — убираем модель
        if (handModel != null && !IsItemInSlot(currentSlot, handItemId))
            ClearHands();
    }

    // Берёт оружие из слота или убирает его обратно
    private void ToggleWeapon(ItemCategory category)
    {
        if (handModel != null && currentSlot != null && currentSlot.AcceptsCategory(category))
        {
            ClearHands();
            return;
        }

        EquipmentSlot slot = FindSlotFor(category);
        if (slot == null || slot.IsEmpty) return;

        // Переключение primary <-> secondary: старое убрать, новое взять
        if (handModel != null) ClearHands();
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
        weaponPivotLocal = Vector3.zero;
        weaponMuzzleLocal = Vector3.zero;
        muzzle = null;
        weaponPivotLocal = ComputeFreeAimPivot(model);
        SetupMuzzle(model);

        ItemInstance equipped = slot.GetEquippedInstance();
        ItemState equippedState = equipped != null ? equipped.GetItemState() : null;
        if (equippedState != null)
        {
            equippedState.ApplyDefaultFireMode(weaponData);
            equippedState.EnsureParts(weaponData); // узлы оружия инициализируются при взятии
        }

        weaponAnimation = model.GetComponent<WeaponAnimation>();
        if (weaponAnimation == null) weaponAnimation = model.AddComponent<WeaponAnimation>();
        weaponAnimation.PlayDraw();
        if (weaponAudio != null) weaponAudio.PlayDraw();

        Debug.Log("В руках: " + data.data.itemName);
    }

    private void LateUpdate()
    {
        if (handModel == null || handAnchor == null) return;

        if (weaponAnimation != null)
            weaponAnimation.SetSprint(playerCamera != null && playerCamera.IsSprinting);

        aimBlend = Mathf.MoveTowards(aimBlend, aiming ? 1f : 0f, aimSpeed * Time.deltaTime);
        kick = Mathf.MoveTowards(kick, 0f, kickRecovery * Time.deltaTime);

        // Процедурные заглушки анимаций (доставание/перезарядка/спринт).
        if (weaponAnimation != null)
            weaponAnimation.Tick(Time.deltaTime);

        Vector3 position = Vector3.Lerp(previewLocalPosition, adsLocalPosition, aimBlend);
        Vector3 euler = Vector3.Lerp(previewLocalEuler, adsLocalEuler, aimBlend);

        // Заглушки анимаций добавляются поверх базовой позы и ADS.
        if (weaponAnimation != null)
        {
            position += weaponAnimation.PositionOffset;
            euler += weaponAnimation.EulerOffset;
        }

        // Отдачу показываем смещением назад и подбросом ствола
        position += Vector3.back * (kickBack * kick);
        euler += new Vector3(-kickPitch * kick, 0f, 0f);

        // Нейтральная поза оружия: без свободного доворота.
        Quaternion localRotation = baseRotation * Quaternion.Euler(euler);
        Quaternion neutralRotation = handAnchor.rotation * localRotation;
        Vector3 neutralPosition = handAnchor.TransformPoint(position);

        // Приклад — неподвижная точка вращения; ствол описывает дугу.
        Vector3 pivotWorld = neutralPosition + neutralRotation * weaponPivotLocal;

        // Оружие целится по сырому направлению мыши. Углы непрерывные:
        // резкий рывок не перескакивает через 180° и не разворачивает
        // оружие назад (в отличие от Quaternion.Slerp).
        float targetYaw = playerCamera != null
            ? playerCamera.RawAimWorldYaw
            : handAnchor.eulerAngles.y;
        float targetPitch = playerCamera != null ? playerCamera.RawAimPitch : 0f;

        float speedFactor = Mathf.Lerp(1f, aimFollowBoost, aimBlend);
        float rotT = 1f - Mathf.Exp(-followRotationSpeed * speedFactor * Time.deltaTime);

        // В спринте оружие не отстаёт: сразу встаёт по мыши.
        bool instant = playerCamera != null && playerCamera.IsSprinting;

        if (!followReady || instant)
        {
            weaponAimWorldYaw = targetYaw;
            weaponAimPitch = targetPitch;
        }
        else
        {
            weaponAimWorldYaw = Mathf.Lerp(weaponAimWorldYaw, targetYaw, rotT);
            weaponAimPitch = Mathf.Lerp(weaponAimPitch, targetPitch, rotT);
        }

        // Модель ставится по сглаженному направлению оружия; локальный
        // поворот (прицел/отдача/поворот из ассета) применяется поверх.
        Quaternion aimRotation = Quaternion.Euler(
            Mathf.Clamp(weaponAimPitch, -89f, 89f), weaponAimWorldYaw, 0f);
        Quaternion worldRotation = aimRotation * localRotation;

        // Компенсируем позицию так, чтобы приклад остался на месте.
        Vector3 targetWorldPosition = pivotWorld - worldRotation * weaponPivotLocal;

        // Позиция всегда жёстко следует за рукой: при ходьбе оружие не отстаёт.
        // Инерция остаётся только у поворота.
        weaponWorldPosition = targetWorldPosition;
        followReady = true;

        // Записываем сглаженное состояние в мир — перекрывает мгновенный
        // поворот родителя и даёт инерцию оружия
        handModel.transform.SetPositionAndRotation(weaponWorldPosition, worldRotation);
    }

    // Ищет точку приклада: край по самой длинной оси модели, ближайший к руке.
    // Возвращает смещение от центра модели в метрах вдоль её локальных осей.
    private Vector3 ComputeFreeAimPivot(GameObject model)
    {
        Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0 || handAnchor == null) return Vector3.zero;

        Transform t = model.transform;

        Vector3 min = Vector3.one * float.MaxValue;
        Vector3 max = Vector3.one * float.MinValue;
        bool hasBounds = false;

        foreach (Renderer r in renderers)
        {
            Bounds b = r.bounds;
            Vector3 c = b.center;
            Vector3 e = b.extents;

            for (int i = 0; i < 8; i++)
            {
                Vector3 world = c + new Vector3(
                    (i & 1) == 0 ? -e.x : e.x,
                    (i & 2) == 0 ? -e.y : e.y,
                    (i & 4) == 0 ? -e.z : e.z);

                Vector3 local = t.InverseTransformPoint(world);
                min = Vector3.Min(min, local);
                max = Vector3.Max(max, local);
                hasBounds = true;
            }
        }

        if (!hasBounds) return Vector3.zero;

        Vector3 size = max - min;
        int axis = 0;
        if (size.y > size[axis]) axis = 1;
        if (size.z > size[axis]) axis = 2;

        if (size[axis] <= 0.00001f) return Vector3.zero;

        Vector3 center = (min + max) * 0.5f;
        Vector3 endA = center;
        Vector3 endB = center;
        endA[axis] = min[axis];
        endB[axis] = max[axis];

        Vector3 worldA = t.TransformPoint(endA);
        Vector3 worldB = t.TransformPoint(endB);

        bool aCloser = Vector3.Distance(worldA, handAnchor.position)
            <= Vector3.Distance(worldB, handAnchor.position);

        Vector3 stockEnd = aCloser ? endA : endB;
        Vector3 otherEnd = aCloser ? endB : endA;

        // Чуть внутрь от самого края, чтобы точка вращения была в прикладе
        Vector3 inward = (otherEnd - stockEnd).normalized
            * (size[axis] * Mathf.Clamp01(freeAimPivotInset));

        Vector3 pivotLocal = stockEnd + inward;

        // Дуло — противоположный конец по самой длинной оси.
        weaponMuzzleLocal = Vector3.Scale(otherEnd, t.lossyScale);

        // Локальные единицы модели -> метры вдоль её локальных осей
        return Vector3.Scale(pivotLocal, t.lossyScale);
    }

    // Берёт готовый Muzzle из модели или создаёт точку по габаритам.
    private void SetupMuzzle(GameObject model)
    {
        muzzle = FindDeep(model.transform, "Muzzle");
        if (muzzle != null) return;

        if (weaponMuzzleLocal.sqrMagnitude < 0.000001f)
        {
            muzzle = null;
            return;
        }

        Vector3 scale = model.transform.lossyScale;
        Vector3 local = new Vector3(
            weaponMuzzleLocal.x / Mathf.Max(0.0001f, Mathf.Abs(scale.x)),
            weaponMuzzleLocal.y / Mathf.Max(0.0001f, Mathf.Abs(scale.y)),
            weaponMuzzleLocal.z / Mathf.Max(0.0001f, Mathf.Abs(scale.z)));

        GameObject obj = new GameObject("Muzzle");
        obj.transform.SetParent(model.transform, false);
        obj.transform.localPosition = local;
        obj.transform.localRotation = Quaternion.identity;
        muzzle = obj.transform;
    }

    private bool IsItemInSlot(EquipmentSlot slot, string uniqueId)
    {
        if (slot == null || slot.IsEmpty) return false;

        ItemStateData data = slot.GetEquippedItemData();
        return data.uniqueId == uniqueId;
    }

    private void ClearHands()
    {
        if (reloadController != null) reloadController.CancelReload();

        if (weaponAnimation != null) weaponAnimation.PlayHolster();
        if (weaponAudio != null) weaponAudio.PlayHolster();

        if (handModel != null) Destroy(handModel);

        handModel = null;
        handItemId = null;
        currentSlot = null;
        aiming = false;
        aimBlend = 0f;
        kick = 0f;
        followReady = false;
        weaponAimWorldYaw = 0f;
        weaponAimPitch = 0f;
        weaponPivotLocal = Vector3.zero;
        weaponMuzzleLocal = Vector3.zero;
        muzzle = null;
        weaponAnimation = null;
    }
}
