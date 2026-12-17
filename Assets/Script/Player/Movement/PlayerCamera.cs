using UnityEngine;

// Обзор от первого лица и камера: свободный доворот оружия, каскад
// оружие -> голова/камера -> тело, шаговая тряска и толчки при прыжке.
// Не двигает игрока и не управляет инвентарём.
public class PlayerCamera : MonoBehaviour
{
    [Header("Ссылки")]
    [SerializeField] private Transform head;
    [SerializeField] private Transform body;
    [SerializeField] private PlayerMotor motor;
    [SerializeField] private PlayerWeaponController weaponController;
    [SerializeField] private PlayerHealth playerHealth;

    [Header("Чувствительность")]
    [Range(0.1f, 9f)]
    [SerializeField] private float sensitivity = 2f;

    [Header("Травма одной руки")]
    [Tooltip("Множитель чувствительности мыши, когда сломана одна рука")]
    [Range(0.1f, 1f)]
    [SerializeField] private float oneHandAimSensitivityMultiplier = 0.5f;
    [Range(0f, 90f)]
    [SerializeField] private float yRotationLimit = 88f;
    [Range(5f, 120f)]
    [SerializeField] private float headYawLimit = 60f; // до этого угла крутится только голова

    [Header("Доворот тела")]
    [SerializeField] private float bodyAlignSpeed = 240f; // градусов/сек; 0 = выключить

    [Tooltip("С какого угла доворота головы подключается тело, градусы")]
    [Range(0f, 120f)]
    [SerializeField] private float bodyAlignThreshold = 25f;

    [Tooltip("Доворачивать тело только при движении")]
    [SerializeField] private bool bodyAlignOnlyWhenMoving = true;

    [Header("Свободный доворот оружия")]
    [Tooltip("Конус по горизонтали, в котором оружие поворачивается, а камера смотрит вперёд")]
    [Range(0f, 60f)]
    [SerializeField] private float weaponFreeAimYaw = 20f;

    [Tooltip("Конус свободного доворота оружия по вертикали")]
    [Range(0f, 45f)]
    [SerializeField] private float weaponFreeAimPitch = 10f;

    [Tooltip("Скорость схлопывания конуса при прицеливании (ADS)")]
    [SerializeField] private float freeAimAdsSpeed = 10f;

    [Header("Инерция камеры")]
    [Tooltip("Скорость догона камеры за прицелом; больше — жёстче")]
    [SerializeField] private float cameraLagSpeed = 12f;

    [Tooltip("Ускорение догона камеры в ADS")]
    [SerializeField] private float adsCameraLagBoost = 2f;

    [Header("Прицеливание (ADS)")]
    [SerializeField] private float adsFieldOfView = 45f;
    [SerializeField] private float adsFovSpeed = 8f;

    [Header("Отдача")]
    [Tooltip("Скорость возврата камеры после отдачи")]
    [SerializeField] private float recoilRecovery = 8f;

    [Header("Шаговая тряска")]
    [SerializeField] private float bobFrequency = 12f;
    [SerializeField] private float bobAmount = 0.045f;
    [SerializeField] private float bobSmoothing = 20f;
    [Range(0.2f, 1f)]
    [SerializeField] private float bobSharpness = 0.35f;

    [Header("Прыжок и приземление")]
    [SerializeField] private float landShakeStrength = 0.6f;
    [SerializeField] private float jumpShakeStrength = 0.25f;
    [SerializeField] private float impactDistance = 0.08f;
    [SerializeField] private float impactRecovery = 9f;

    private const string MouseXAxis = "Mouse X";
    private const string MouseYAxis = "Mouse Y";

    private Vector2 rotation = Vector2.zero; // x — yaw головы, y — pitch головы
    private Vector3 baseHeadLocalPosition;
    private float currentCameraY;
    private float bobTimer;
    private Vector3 bobOffset;
    private float impact;
    private bool baseCaptured;

    private Transform cameraTransform;
    private Camera cameraComponent;
    private bool cameraReady;
    private float defaultFieldOfView;
    private bool aiming;
    private float recoilPitch;
    private float recoilYaw;
    private float freeAimScale = 1f; // 1 — полный конус, 0 — ADS (оружие точно в камеру)
    private float weaponYaw;   // текущий угол оружия относительно тела
    private float weaponPitch;
    private float headYaw;     // текущий угол головы относительно тела
    private float headPitch;
    private float rawWorldYaw; // непрерывный мировой yaw мыши (без перескока через 180°)

    public Transform Head => head;

    // В спринте каскад отключается: оружие, голова, камера и тело
    // поворачиваются вместе и сразу.
    public bool IsSprinting => motor != null && motor.IsSprinting;

    // Непрерывное направление мыши в мире — цель для оружия.
    // Yaw не заворачивается на 180°, поэтому резкий рывок не разворачивает оружие назад.
    public float RawAimWorldYaw => rawWorldYaw;
    public float RawAimPitch => rotation.y;

    private void Awake()
    {
        EnsureReferences();

        rawWorldYaw = head != null && head.parent != null
            ? head.parent.eulerAngles.y
            : transform.eulerAngles.y;
    }

    private void OnEnable()
    {
        if (motor == null) motor = GetComponent<PlayerMotor>();
        if (motor == null) return;

        motor.Jumped += OnJumped;
        motor.Landed += OnLanded;
    }

    private void OnDisable()
    {
        if (motor == null) return;

        motor.Jumped -= OnJumped;
        motor.Landed -= OnLanded;
    }

    private void EnsureReferences()
    {
        if (motor == null) motor = GetComponent<PlayerMotor>();
        if (weaponController == null) weaponController = GetComponent<PlayerWeaponController>();
        if (playerHealth == null) playerHealth = GetComponent<PlayerHealth>();
        if (body == null) body = transform;

        if (head == null)
        {
            Transform gg = transform.Find("GG");
            if (gg != null) head = gg.Find("Head");
        }
        if (head == null) head = transform;

        if (cameraTransform == null)
        {
            Camera cam = GetComponentInChildren<Camera>(true);
            if (cam != null)
            {
                cameraTransform = cam.transform;
                cameraComponent = cam;
            }
        }

        if (cameraComponent != null && defaultFieldOfView <= 0.01f)
            defaultFieldOfView = cameraComponent.fieldOfView;

        CaptureBase();
    }

    private void CaptureBase()
    {
        if (baseCaptured) return;

        baseHeadLocalPosition = head.localPosition;
        currentCameraY = baseHeadLocalPosition.y;
        baseCaptured = true;
    }

    private void Update()
    {
        EnsureReferences();

        // Затухание отдачи
        recoilPitch = Mathf.Lerp(recoilPitch, 0f, recoilRecovery * Time.deltaTime);
        recoilYaw = Mathf.Lerp(recoilYaw, 0f, recoilRecovery * Time.deltaTime);

        // Конус работает только с оружием в руках; в ADS он схлопывается,
        // чтобы оружие смотрело точно туда же, куда камера. В спринте
        // каскад выключается полностью.
        bool hasWeapon = weaponController != null && weaponController.IsInHands;

        if (!hasWeapon || IsSprinting)
            freeAimScale = 0f;
        else
            freeAimScale = Mathf.MoveTowards(
                freeAimScale, aiming ? 0f : 1f, freeAimAdsSpeed * Time.deltaTime);

        // Пока открыт инвентарь, мышь не крутит камеру.
        if (motor != null && !motor.InputEnabled) return;

        // Погиб — взгляд замирает.
        if (playerHealth != null && playerHealth.IsDead) return;

        CameraLook();
    }

    // Переключение прицеливания (зум камеры)
    public void SetAiming(bool value)
    {
        aiming = value;
    }

    // Добавляет отдачу: pitchKick — вверх, yawKick — вбок
    public void AddRecoil(float pitchKick, float yawKick)
    {
        recoilPitch = Mathf.Clamp(recoilPitch - pitchKick, -25f, 25f);
        recoilYaw = Mathf.Clamp(recoilYaw + yawKick, -25f, 25f);
    }

    private void LateUpdate()
    {
        EnsureReferences();
        if (motor == null) return;

        AlignBodyToView();
        UpdateCameraHeight();
        UpdateCameraBob();
        ApplyCameraLag();
        UpdateFieldOfView();
    }

    private void UpdateFieldOfView()
    {
        if (cameraComponent == null) return;

        if (defaultFieldOfView <= 0.01f)
            defaultFieldOfView = cameraComponent.fieldOfView;

        float target = aiming ? adsFieldOfView : defaultFieldOfView;
        cameraComponent.fieldOfView = Mathf.Lerp(
            cameraComponent.fieldOfView, target, adsFovSpeed * Time.deltaTime);
    }

    // Камера догоняет голову/прицел с инерцией: оружие уже повернулось,
    // голова и камера идут следом. Камера живёт под отдельным ригом
    // (не под Head), поэтому её поворот задаётся только здесь.
    private void ApplyCameraLag()
    {
        if (cameraTransform == null || head == null) return;

        cameraTransform.position = head.position;

        Quaternion target = head.rotation;

        if (!cameraReady || IsSprinting)
        {
            cameraTransform.rotation = target;
            cameraReady = true;
            return;
        }

        float speed = aiming ? cameraLagSpeed * adsCameraLagBoost : cameraLagSpeed;

        float t = 1f - Mathf.Exp(-speed * Time.deltaTime);
        cameraTransform.rotation = Quaternion.Slerp(cameraTransform.rotation, target, t);
    }

    private void CameraLook()
    {
        float sens = sensitivity;
        if (playerHealth != null && playerHealth.BrokenArmCount == 1)
            sens *= oneHandAimSensitivityMultiplier;

        float mouseX = Input.GetAxis(MouseXAxis) * sens;
        float mouseY = Input.GetAxis(MouseYAxis) * sens;

        // Сырой угол мыши уходит в оружие. Голова — «поводок»: она стоит,
        // пока оружие ходит в конусе вокруг текущего взгляда.
        rotation.x += mouseX;
        rotation.y -= mouseY;
        rotation.y = Mathf.Clamp(rotation.y, -yRotationLimit, yRotationLimit);
        rawWorldYaw += mouseX;

        UpdateWeaponAimAngles();

        if (IsSprinting)
        {
            headYaw = rotation.x;
            headPitch = rotation.y;
        }
        else
        {
            UpdateHeadFromWeapon();
        }

        // Если голова упёрлась в предел, тело подхватывает остаток.
        if (headYaw > headYawLimit)
        {
            float excess = headYaw - headYawLimit;
            body.Rotate(0f, excess, 0f);
            rotation.x -= excess;
            weaponYaw -= excess;
            headYaw -= excess;
        }
        else if (headYaw < -headYawLimit)
        {
            float excess = headYaw + headYawLimit;
            body.Rotate(0f, excess, 0f);
            rotation.x -= excess;
            weaponYaw -= excess;
            headYaw -= excess;
        }

        ApplyHeadRotation();
    }

    // Голова читает текущее направление оружия, а не сырую мышь:
    // оружие успевает повернуться, и только потом стартует камера.
    private void UpdateWeaponAimAngles()
    {
        if (weaponController != null && weaponController.HasAimRotation && head != null)
        {
            Transform parent = head.parent;
            Quaternion parentRotation = parent != null ? parent.rotation : transform.rotation;

            Vector3 euler = (Quaternion.Inverse(parentRotation)
                * weaponController.AimWorldRotation).eulerAngles;

            weaponYaw = Mathf.DeltaAngle(0f, euler.y);
            weaponPitch = Mathf.DeltaAngle(0f, euler.x);
            return;
        }

        weaponYaw = rotation.x;
        weaponPitch = rotation.y;
    }

    // Голова — «поводок» оружия: оружие свободно ходит в конусе вокруг
    // текущего взгляда, а голова подтягивается только когда оно выходит
    // за край. Поэтому при развороте сначала двигается оружие.
    private void UpdateHeadFromWeapon()
    {
        float coneYaw = weaponFreeAimYaw * freeAimScale;
        float deltaYaw = weaponYaw - headYaw;

        if (deltaYaw > coneYaw)
            headYaw = weaponYaw - coneYaw;
        else if (deltaYaw < -coneYaw)
            headYaw = weaponYaw + coneYaw;

        float conePitch = weaponFreeAimPitch * freeAimScale;
        float deltaPitch = weaponPitch - headPitch;

        if (deltaPitch > conePitch)
            headPitch = weaponPitch - conePitch;
        else if (deltaPitch < -conePitch)
            headPitch = weaponPitch + conePitch;

        headPitch = Mathf.Clamp(headPitch, -yRotationLimit, yRotationLimit);
    }

    private void ApplyHeadRotation()
    {
        if (head == null) return;

        // Отдачу добавляем после поводка: камера реагирует на выстрел сразу.
        head.localRotation = Quaternion.Euler(
            headPitch + recoilPitch, headYaw + recoilYaw, 0f);
    }

    // Тело догоняет прицел последним: только после порога bodyAlignThreshold
    // и (опционально) только во время движения.
    private void AlignBodyToView()
    {
        if (body == null) return;

        // В спринте тело сразу доворачивается по взгляду, без порога и скорости.
        if (IsSprinting)
        {
            float sprintStep = headYaw;
            if (Mathf.Abs(sprintStep) <= 0.001f) return;

            body.Rotate(0f, sprintStep, 0f);
            rotation.x -= sprintStep;
            weaponYaw -= sprintStep;
            headYaw = 0f;
            ApplyHeadRotation();
            return;
        }

        if (bodyAlignSpeed <= 0f) return;

        if (bodyAlignOnlyWhenMoving && (motor == null || !motor.IsMoving)) return;

        float threshold = Mathf.Max(0f, bodyAlignThreshold);
        float excess = headYaw - Mathf.Clamp(headYaw, -threshold, threshold);

        if (Mathf.Abs(excess) <= 0.001f) return;

        // Доворачиваем тело плавно; остаток угла остаётся голове.
        float maxStep = bodyAlignSpeed * Time.deltaTime;
        float step = Mathf.Clamp(excess, -maxStep, maxStep);

        body.Rotate(0f, step, 0f);
        rotation.x -= step;
        weaponYaw -= step; // оружие остаётся в мире, относительный угол меньше
        headYaw -= step;   // голова тоже остаётся в мире
        ApplyHeadRotation();
    }

    private void UpdateCameraHeight()
    {
        // Высота камеры повторяет сжатие капсулы при приседе.
        float ratio = motor.StandHeight > 0.01f
            ? Mathf.Clamp(motor.CurrentHeight / motor.StandHeight, 0.3f, 1f)
            : 1f;

        float targetY = baseHeadLocalPosition.y * ratio;
        currentCameraY = Mathf.Lerp(currentCameraY, targetY, motor.CrouchTransitionSpeed * Time.deltaTime);
    }

    private void UpdateCameraBob()
    {
        float dt = Time.deltaTime;
        bool moving = motor.IsGrounded && motor.IsMoving;
        float speedFactor = motor.IsSprinting ? 1.4f : (motor.IsCrouching ? 0.6f : 1f);

        if (moving) bobTimer += dt * bobFrequency * speedFactor;

        float amplitude = moving ? bobAmount * speedFactor : 0f;
        float wave = Mathf.Sin(bobTimer);
        float shaped = Mathf.Sign(wave) * Mathf.Pow(Mathf.Abs(wave), bobSharpness);

        Vector3 target = new Vector3(
            Mathf.Cos(bobTimer * 0.5f) * amplitude * 0.6f,
            shaped * amplitude,
            0f);

        bobOffset = Vector3.Lerp(bobOffset, target, bobSmoothing * dt);
        impact = Mathf.Lerp(impact, 0f, impactRecovery * dt);

        head.localPosition = new Vector3(
            baseHeadLocalPosition.x + bobOffset.x,
            currentCameraY + bobOffset.y - impact * impactDistance,
            baseHeadLocalPosition.z + bobOffset.z);
    }

    private void OnJumped()
    {
        impact = -jumpShakeStrength;
    }

    private void OnLanded(float strength)
    {
        impact = landShakeStrength * Mathf.Max(strength, 0.25f);
    }
}
