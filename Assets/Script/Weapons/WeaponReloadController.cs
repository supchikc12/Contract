using UnityEngine;

// Перезарядка в две стадии: извлечь магазин, затем вставить запасной.
// Стадия 1 необратима (магазин уже вынут), стадия 2 при прерывании
// начинается заново. Патрон в патроннике не трогается.
[DisallowMultipleComponent]
public class WeaponReloadController : MonoBehaviour
{
    [SerializeField] private KeyCode reloadKey = KeyCode.R;

    private PlayerWeaponController weaponController;
    private CharacterEffectAggregator effects;
    private PlayerMotor motor;

    private int stage;      // 0 — нет, 1 — извлечение, 2 — вставка
    private float stageTime;

    public bool IsReloading => stage != 0;
    public int Stage => stage;

    public float Progress
    {
        get
        {
            if (stage == 0) return 0f;
            return Mathf.Clamp01(stageTime / Mathf.Max(0.1f, CurrentStageDuration()));
        }
    }

    private void Awake()
    {
        weaponController = GetComponent<PlayerWeaponController>();
        effects = GetComponent<CharacterEffectAggregator>();
        motor = GetComponent<PlayerMotor>();
    }

    private void Update()
    {
        if (weaponController == null || !weaponController.IsInHands)
        {
            Cancel();
            return;
        }

        ItemInstance weapon = weaponController.CurrentWeapon;
        ItemState state = weapon != null ? weapon.GetItemState() : null;
        WeaponData data = state != null ? state.data as WeaponData : null;
        if (weapon == null || data == null)
        {
            Cancel();
            return;
        }

        if (stage == 0)
        {
            if (Input.GetKeyDown(reloadKey))
                TryStart(weapon, data);
            return;
        }

        // Прерывания: спринт или выстрел.
        // Стадия 1 отменяется целиком, стадия 2 начинается заново.
        if (IsSprinting() || Input.GetMouseButtonDown(0))
        {
            if (stage == 1) Cancel();
            else { stageTime = 0f; }
            return;
        }

        // Ограничиваем шаг времени: фриз кадра не должен проскакивать стадии
        stageTime += Mathf.Min(Time.deltaTime, 0.1f);
        if (stageTime < CurrentStageDuration()) return;

        if (stage == 1)
        {
            // Извлечь магазин; если некуда — отменяем перезарядку
            if (!MagazineService.EjectInstalled(state))
            {
                Cancel();
                return;
            }

            stage = 2;
            stageTime = 0f;
            return;
        }

        // Стадия 2: вставить запасной магазин
        ItemInstance spare = FindSpareMagazine(data);
        if (spare != null)
        {
            state.installedMagazine = spare.GetStateData();
            spare.ReleaseOwnerSlot();
            Destroy(spare.gameObject);
        }

        Cancel();
    }

    private void TryStart(ItemInstance weapon, WeaponData data)
    {
        if (FindSpareMagazine(data) == null)
        {
            Debug.Log("Нет запасного магазина.");
            return;
        }

        stage = 1;
        stageTime = 0f;
        Debug.Log("Перезарядка: извлечение магазина...");
    }

    // Запасной магазин: совместимый калибр, с патронами, не оружие в руках.
    // Выбирается самый полный.
    private ItemInstance FindSpareMagazine(WeaponData data)
    {
        ItemInstance current = weaponController.CurrentWeapon;
        ItemInstance best = null;
        int bestRounds = 0;

        foreach (ItemInstance item in FindObjectsByType<ItemInstance>(FindObjectsInactive.Include))
        {
            if (item == current) continue;

            ItemState state = item.GetItemState();
            if (state == null || state.data == null) continue;

            MagazineData magazine = state.data as MagazineData;
            if (magazine == null || magazine.caliber != data.caliber) continue;

            int rounds = MagazineService.GetRounds(state);
            if (rounds > bestRounds)
            {
                bestRounds = rounds;
                best = item;
            }
        }

        return best;
    }

    private float CurrentStageDuration()
    {
        ItemInstance weapon = weaponController != null ? weaponController.CurrentWeapon : null;
        ItemState state = weapon != null ? weapon.GetItemState() : null;
        WeaponData data = state != null ? state.data as WeaponData : null;
        if (data == null) return 0.1f;

        float baseTime = stage == 1 ? data.ejectTime : data.insertTime;
        float reload = effects != null && weapon != null
            ? WeaponEffectAggregator.GetValue(weapon, effects, StatType.ReloadSpeed, 1f)
            : 1f;

        return Mathf.Max(0.05f, baseTime / Mathf.Max(0.1f, reload));
    }

    private bool IsSprinting()
    {
        return motor != null && motor.IsSprinting;
    }

    private void Cancel()
    {
        stage = 0;
        stageTime = 0f;
    }
}
