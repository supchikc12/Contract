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
    private CharacterEffectAggregator effects;
    private Transform shooterRoot;

    private float cooldown;

    private void Awake()
    {
        weaponController = GetComponent<PlayerWeaponController>();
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

        float accuracy = WeaponEffectAggregator.GetValue(weapon, effects, StatType.Accuracy, data.accuracy);
        Vector3 direction = SpreadDirection(cam.transform.forward, hipSpreadDegrees / Mathf.Max(0.1f, accuracy));

        // Множитель патрона добавится вместе с магазинами (этап 2)
        float baseDamage = data.damage;
        float damage = WeaponEffectAggregator.GetValue(weapon, effects, StatType.Damage, baseDamage);

        Projectile.Fire(cam.transform.position, direction, bulletSpeed, damage, 1f, shooterRoot);
    }

    private void ToggleFireMode()
    {
        ItemInstance weapon = weaponController.CurrentWeapon;
        ItemState state = weapon != null ? weapon.GetItemState() : null;
        if (state == null) return;

        state.fireMode = state.fireMode == 0 ? 1 : 0;
        Debug.Log("Режим огня: " + (state.fireMode == 0 ? "полуавто" : "авто"));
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
