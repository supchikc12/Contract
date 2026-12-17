using UnityEngine;

// Стрельба из оружия в руках: ЛКМ, режимы огня из WeaponData (одиночный/
// автоматический/очередь), темп, разброс, патронник, магазин, отдача и прочность.
// Перезарядка — WeaponReloadController.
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
    private int burstRemaining;

    private WeaponAudio weaponAudio;

    private void Awake()
    {
        weaponController = GetComponent<PlayerWeaponController>();
        reloadController = GetComponent<WeaponReloadController>();
        effects = GetComponent<CharacterEffectAggregator>();
        playerCamera = GetComponent<PlayerCamera>();
        motor = GetComponent<PlayerMotor>();
        shooterRoot = transform;
        weaponAudio = WeaponAudio.Ensure(gameObject);
    }

    private void Update()
    {
        cooldown -= Time.deltaTime;

        UpdateAiming();

        if (Input.GetKeyDown(KeyCode.B) && weaponController != null && weaponController.IsInHands)
            ToggleFireMode();

        if (weaponController == null || !weaponController.IsInHands)
        {
            burstRemaining = 0;
            return;
        }

        ItemInstance weapon = weaponController.CurrentWeapon;
        if (weapon == null)
        {
            burstRemaining = 0;
            return;
        }

        ItemState state = weapon.GetItemState();
        WeaponData data = state != null ? state.data as WeaponData : null;
        if (state == null || data == null)
        {
            burstRemaining = 0;
            return;
        }

        state.ApplyDefaultFireMode(data);

        // Во время перезарядки не стреляем (выстрел прервал бы стадию)
        if (reloadController != null && reloadController.IsReloading)
        {
            burstRemaining = 0;
            cooldown = 0.2f;
            return;
        }

        FireMode mode = state.fireMode;

        // Очередь: клик запускает серию, даже если ещё идёт задержка темпа.
        if (mode == FireMode.Burst && Input.GetMouseButtonDown(0) && burstRemaining <= 0)
            burstRemaining = Mathf.Max(1, data.burstCount);

        if (cooldown > 0f) return;

        bool firePressed;
        if (mode == FireMode.Single)
        {
            burstRemaining = 0;
            firePressed = Input.GetMouseButtonDown(0);
        }
        else if (mode == FireMode.Auto)
        {
            burstRemaining = 0;
            firePressed = Input.GetMouseButton(0);
        }
        else
        {
            firePressed = burstRemaining > 0;
        }

        if (!firePressed) return;

        Shoot(weapon, data);

        if (mode == FireMode.Burst)
            burstRemaining = Mathf.Max(0, burstRemaining - 1);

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
            if (weaponAudio != null) weaponAudio.PlayDryFire();
            return;
        }

        // Патрон в патроннике: подаём из магазина, если ствол пуст
        if (!state.chambered)
            Chamber(state);

        if (!state.chambered)
        {
            Debug.Log("Клик впустую: нет патронов.");
            if (weaponAudio != null) weaponAudio.PlayDryFire();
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

        if (weaponAudio != null) weaponAudio.PlayShot();
        if (weaponController != null && weaponController.WeaponAnimation != null)
            weaponController.WeaponAnimation.PlayFire();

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
        WeaponData data = state != null ? state.data as WeaponData : null;
        if (state == null || data == null) return;

        state.ApplyDefaultFireMode(data);

        if (data.fireModes == null || data.fireModes.Count <= 1)
        {
            Debug.Log("Режим огня: один доступный режим.");
            return;
        }

        int current = data.fireModes.IndexOf(state.fireMode);
        if (current < 0) current = 0;

        for (int i = 1; i <= data.fireModes.Count; i++)
        {
            FireMode next = data.fireModes[(current + i) % data.fireModes.Count];
            if (next == state.fireMode) continue;

            state.fireMode = next;
            burstRemaining = 0;
            Debug.Log("Режим огня: " + FireModeName(next, data));
            return;
        }
    }

    private static string FireModeName(FireMode mode, WeaponData data)
    {
        switch (mode)
        {
            case FireMode.Single: return "одиночный";
            case FireMode.Auto: return "автоматический";
            case FireMode.Burst: return "очередь (" + Mathf.Max(1, data.burstCount) + ")";
            default: return mode.ToString();
        }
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
