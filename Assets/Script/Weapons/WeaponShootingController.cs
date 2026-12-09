using UnityEngine;

// Стрельба из оружия в руках: ЛКМ (полуавто/авто), темп, разброс и выстрел пули.
// Патроны, магазин и перезарядка подключатся на следующем этапе.
[DisallowMultipleComponent]
public class WeaponShootingController : MonoBehaviour
{
    [Header("Настройки")]
    [SerializeField] private float hipSpreadDegrees = 2f;  // Базовая дуга разброса
    [SerializeField] private float bulletSpeed = 700f;

    private PlayerWeaponController weaponController;
    private WeaponReloadController reloadController;
    private CharacterEffectAggregator effects;
    private Transform shooterRoot;

    private float cooldown;

    private void Awake()
    {
        weaponController = GetComponent<PlayerWeaponController>();
        reloadController = GetComponent<WeaponReloadController>();
        effects = GetComponent<CharacterEffectAggregator>();
        shooterRoot = transform;
    }

    private void Update()
    {
        cooldown -= Time.deltaTime;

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

    private void Shoot(ItemInstance weapon, WeaponData data)
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        ItemState state = weapon.GetItemState();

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
        Vector3 direction = SpreadDirection(cam.transform.forward, hipSpreadDegrees / Mathf.Max(0.1f, accuracy));

        float baseDamage = data.damage * ammoMultiplier;
        float damage = WeaponEffectAggregator.GetValue(weapon, effects, StatType.Damage, baseDamage);

        Projectile.Fire(cam.transform.position, direction, bulletSpeed, damage, penetration, shooterRoot);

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

        GUI.Label(new Rect(20f, Screen.height - 80f, 500f, 30f), text);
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
