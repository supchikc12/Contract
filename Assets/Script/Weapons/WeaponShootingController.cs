using UnityEngine;

// Стрельба из оружия в руках: ЛКМ (полуавто/авто), темп, разброс, патронник,
// магазин, отдача и прочность. Перезарядка — WeaponReloadController.
[DisallowMultipleComponent]
public class WeaponShootingController : MonoBehaviour
{
    [Header("Настройки")]
    [SerializeField] private float hipSpreadDegrees = 2f;  // Базовая дуга разброса
    [SerializeField] private float bulletSpeed = 700f;

    [Header("Отдача")]
    [SerializeField] private float recoilPitch = 0.8f;     // Базовый подброс камеры, градусы
    [SerializeField] private float recoilYaw = 0.35f;      // Боковой разброс отдачи
    [SerializeField] private float adsSpreadFactor = 0.3f; // Разброс в ADS
    [SerializeField] private float adsRecoilFactor = 0.6f; // Отдача в ADS
    [SerializeField] private float adsMoveSlow = 0.5f;     // Замедление ходьбы в ADS

    private PlayerWeaponController weaponController;
    private WeaponReloadController reloadController;
    private CharacterEffectAggregator effects;
    private PlayerCamera playerCamera;
    private PlayerMotor motor;
    private Transform shooterRoot;

    private float cooldown;
    private bool aiming;

    private void Awake()
    {
        weaponController = GetComponent<PlayerWeaponController>();
        reloadController = GetComponent<WeaponReloadController>();
        effects = GetComponent<CharacterEffectAggregator>();
        playerCamera = GetComponent<PlayerCamera>();
        motor = GetComponent<PlayerMotor>();
        shooterRoot = transform;
    }

    private void Update()
    {
        cooldown -= Time.deltaTime;

        UpdateAiming();

        if (Input.GetKeyDown(KeyCode.B) && weaponController != null && weaponController.IsInHands)
            ToggleFireMode();

        if (cooldown > 0f) return;
        if (weaponController == null || !weaponController.IsInHands) return;

        // Во время перезарядки не стреляем (выстрел прервал бы стадию)
        if (reloadController != null && reloadController.IsReloading)
        {
            cooldown = 0.2f;
            return;
        }

        ItemInstance weapon = weaponController.CurrentWeapon;
        if (weapon == null) return;

        ItemState state = weapon.GetItemState();
        WeaponData data = state != null ? state.data as WeaponData : null;
        if (data == null) return;

        bool firePressed = state.fireMode == 0
            ? Input.GetMouseButtonDown(0)
            : Input.GetMouseButton(0);

        if (!firePressed) return;

        Shoot(weapon, data);

        float fireRate = WeaponEffectAggregator.GetValue(weapon, effects, StatType.FireRate, data.fireRate);
        cooldown = 60f / Mathf.Max(1f, fireRate);
    }

    // Прицеливание: ПКМ удерживается, оружие в руках и не идёт перезарядка
    private void UpdateAiming()
    {
        bool canAim = weaponController != null && weaponController.IsInHands
            && (reloadController == null || !reloadController.IsReloading);

        bool wantAim = canAim && Input.GetMouseButton(1);
        if (wantAim == aiming) return;

        aiming = wantAim;

        if (weaponController != null) weaponController.SetAiming(aiming);
        if (playerCamera != null) playerCamera.SetAiming(aiming);
        if (motor != null) motor.SetExternalSpeedMultiplier(aiming ? adsMoveSlow : 1f);
    }

    private void Shoot(ItemInstance weapon, WeaponData data)
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        ItemState state = weapon.GetItemState();

        // Нулевая прочность — оружие заклинило
        if (state.currentDurability <= 0f)
        {
            Debug.Log("Оружие заклинило: нулевая прочность.");
            return;
        }

        // Патрон в патроннике: подаём из магазина, если ствол пуст
        if (!state.chambered)
            Chamber(state);

        if (!state.chambered)
        {
            Debug.Log("Клик впустую: нет патронов.");
            return;
        }

        AmmoData ammo = state.chamberedAmmo;
        float ammoMultiplier = ammo != null ? ammo.damageMultiplier : 1f;
        float penetration = ammo != null ? ammo.penetration : 1f;

        float accuracy = WeaponEffectAggregator.GetValue(weapon, effects, StatType.Accuracy, data.accuracy);
        float spread = hipSpreadDegrees / Mathf.Max(0.1f, accuracy);
        if (aiming) spread *= adsSpreadFactor;

        // Пуля вылетает из дула, но летит в точку под кроссхейром:
        // луч из камеры даёт точку прицеливания, иначе на близких
        // дистанциях пуля уходила бы мимо прицела из-за смещения дула.
        Transform muzzle = weaponController != null ? weaponController.Muzzle : null;
        Vector3 spawnPosition = muzzle != null ? muzzle.position : cam.transform.position;

        Vector3 aimPoint = cam.transform.position + cam.transform.forward * 1000f;
        RaycastHit aimHit;
        if (Physics.Raycast(cam.transform.position, cam.transform.forward, out aimHit, 1000f,
                ~0, QueryTriggerInteraction.Ignore))
        {
            Transform hitTransform = aimHit.collider.transform;
            bool ownHit = shooterRoot != null
                && (hitTransform == shooterRoot || hitTransform.IsChildOf(shooterRoot));
            if (!ownHit) aimPoint = aimHit.point;
        }

        Vector3 aimDirection = (aimPoint - spawnPosition).normalized;
        if (aimDirection.sqrMagnitude < 0.0001f)
            aimDirection = cam.transform.forward;

        Vector3 direction = SpreadDirection(aimDirection, spread);

        float baseDamage = data.damage * ammoMultiplier;
        float damage = WeaponEffectAggregator.GetValue(weapon, effects, StatType.Damage, baseDamage);

        Projectile.Fire(spawnPosition, direction, bulletSpeed, damage, penetration, shooterRoot);

        // Отдача: камера + визуальный подброс оружия
        float recoil = WeaponEffectAggregator.GetValue(weapon, effects, StatType.Recoil, data.recoil);
        float factor = aiming ? adsRecoilFactor : 1f;

        if (playerCamera != null)
            playerCamera.AddRecoil(
                recoilPitch * recoil * factor,
                Random.Range(-recoilYaw, recoilYaw) * recoil * factor);

        if (weaponController != null)
            weaponController.AddKick(Mathf.Clamp(recoil * factor, 0.2f, 1.5f));

        // Расход прочности
        state.currentDurability = Mathf.Max(0f, state.currentDurability - data.durabilityCostPerShot);

        // Выстрел сделан; подаём следующий патрон из магазина
        state.chambered = false;
        Chamber(state);
    }

    // Подача патрона из установленного магазина в патронник
    private static void Chamber(ItemState state)
    {
        AmmoData ammo = MagazineService.TakeRound(state);
        state.chamberedAmmo = ammo;
        state.chambered = ammo != null;
    }

    private void ToggleFireMode()
    {
        ItemInstance weapon = weaponController.CurrentWeapon;
        ItemState state = weapon != null ? weapon.GetItemState() : null;
        if (state == null) return;

        state.fireMode = state.fireMode == 0 ? 1 : 0;
        Debug.Log("Режим огня: " + (state.fireMode == 0 ? "полуавто" : "авто"));
    }

    // Временный счётчик патронов (полноценный HUD — на этапе 4)
    private void OnGUI()
    {
        if (weaponController == null || !weaponController.IsInHands) return;

        ItemInstance weapon = weaponController.CurrentWeapon;
        ItemState state = weapon != null ? weapon.GetItemState() : null;
        if (state == null) return;

        string text;
        int rounds = MagazineService.GetInstalledRounds(state);
        int capacity = MagazineService.GetInstalledCapacity(state);
        string chamberPart = state.chambered ? " +1" : "";

        if (capacity > 0)
            text = "Патроны: " + rounds + chamberPart + " / " + capacity;
        else if (state.chambered)
            text = "Патроны: 1 (ствол)";
        else
            text = "Патроны: -";

        if (reloadController != null && reloadController.IsReloading)
            text += "   Перезарядка " + (reloadController.Stage == 1 ? "(извлечение)" : "(вставка)")
                + " " + (reloadController.Progress * 100f).ToString("0") + "%";

        if (aiming) text += "   [ADS]";

        text += "   Прочность: " + state.currentDurability.ToString("0.#");
        if (state.currentDurability <= 0f) text += " (ЗАКЛИНИЛО)";

        GUI.Label(new Rect(20f, Screen.height - 80f, 700f, 30f), text);
    }

    // Направление с коническим разбросом вокруг forward
    private static Vector3 SpreadDirection(Vector3 forward, float spreadDegrees)
    {
        if (spreadDegrees <= 0f) return forward.normalized;

        float halfTan = Mathf.Tan(spreadDegrees * 0.5f * Mathf.Deg2Rad);
        Vector3 result = forward + Random.insideUnitSphere * halfTan;
        return result.normalized;
    }
}
