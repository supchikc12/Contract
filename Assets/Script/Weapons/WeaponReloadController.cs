using UnityEngine;

// ѕерезар€дка в две стадии: извлечь магазин, затем вставить запасной.
// —тади€ 1 необратима (магазин уже вынут), стади€ 2 при прерывании
// начинаетс€ заново. ѕатрон в патроннике не трогаетс€.
[DisallowMultipleComponent]
public class WeaponReloadController : MonoBehaviour
{
    [SerializeField] private KeyCode reloadKey = KeyCode.R;

    private PlayerWeaponController weaponController;
    private CharacterEffectAggregator effects;
    private PlayerMotor motor;

    private int stage;      // 0 Ч нет, 1 Ч извлечение, 2 Ч вставка
    private float stageTime;

    // «апасной магазин выбираетс€ до извлечени€, чтобы после извлечени€
    // не вставить обратно только что вынутый магазин.
    private ItemInstance reloadMagazine;

    private WeaponAudio weaponAudio;

    public bool IsReloading => stage != 0;
    public int Stage => stage;

    public void CancelReload()
    {
        Cancel();
    }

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
        weaponAudio = WeaponAudio.Ensure(gameObject);
    }

    private void Update()
    {
        if (weaponController == null || !weaponController.IsInHands)
        {
            if (stage == 0 && Input.GetKeyDown(reloadKey))
                Debug.Log("ѕерезар€дка: оружие не в руках (нажми 1).");
            Cancel();
            return;
        }

        ItemInstance weapon = weaponController.CurrentWeapon;
        ItemState state = weapon != null ? weapon.GetItemState() : null;
        WeaponData data = state != null ? state.data as WeaponData : null;
        if (weapon == null || data == null)
        {
            if (stage == 0 && Input.GetKeyDown(reloadKey))
                Debug.Log("ѕерезар€дка: оружие не найдено.");
            Cancel();
            return;
        }

        if (stage == 0)
        {
            if (Input.GetKeyDown(reloadKey))
                TryStart(weapon, data);
            return;
        }

        // ѕрерывание выстрелом: стади€ 1 отмен€етс€ целиком,
        // стади€ 2 начинаетс€ заново. —принт на врем€ перезар€дки
        // блокируетс€, чтобы R работал и во врем€ бега.
        if (Input.GetMouseButtonDown(0))
        {
            if (stage == 1) Cancel();
            else { stageTime = 0f; }
            return;
        }

        // ќграничиваем шаг времени: фриз кадра не должен проскакивать стадии
        stageTime += Mathf.Min(Time.deltaTime, 0.1f);
        if (stageTime < CurrentStageDuration()) return;

        if (stage == 1)
        {
            // »звлечь магазин; если некуда Ч отмен€ем перезар€дку.
            // ≈сли магазина в оружии нет, сразу переходим к вставке.
            if (!MagazineService.EjectInstalled(state))
            {
                if (state.installedMagazine.data != null)
                {
                    Debug.LogWarning("ѕерезар€дка: не удалось извлечь магазин Ч нет места в инвентаре.");
                    Cancel();
                    return;
                }

                stage = 2;
                stageTime = 0f;
                return;
            }

            stage = 2;
            stageTime = 0f;
            return;
        }

        // —тади€ 2: вставить заранее выбранный запасной магазин.
        // ≈сли он пропал за врем€ перезар€дки Ч ищем другой.
        ItemInstance spare = reloadMagazine;
        if (spare == null || spare.GetItemState() == null)
            spare = FindSpareMagazine(data);

        if (spare != null)
        {
            ItemState spareState = spare.GetItemState();
            int rounds = MagazineService.GetRounds(spareState);

            state.installedMagazine = spare.GetStateData();
            spare.ReleaseOwnerSlot();
            Destroy(spare.gameObject);

            Debug.Log("ѕерезар€дка: вставлен магазин, патронов " + rounds + ".");

            if (weaponAudio != null) weaponAudio.PlayReloadInsert();
            if (weaponController != null && weaponController.WeaponAnimation != null)
                weaponController.WeaponAnimation.PlayReloadInsert();
        }

        Cancel();
    }

    private void TryStart(ItemInstance weapon, WeaponData data)
    {
        reloadMagazine = FindSpareMagazine(data);
        if (reloadMagazine == null)
        {
            Debug.Log("Ќет запасного магазина.");
            return;
        }

        ItemState weaponState = weapon.GetItemState();
        bool hasInstalled = weaponState != null && weaponState.installedMagazine.data != null;

        // Ќе мен€ем зар€женный магазин на менее полный.
        int installedRounds = hasInstalled ? MagazineService.GetInstalledRounds(weaponState) : 0;
        int spareRounds = MagazineService.GetRounds(reloadMagazine.GetItemState());
        if (hasInstalled && spareRounds < installedRounds)
        {
            Debug.Log("ѕерезар€дка: запасной магазин менее полный ("
                + spareRounds + "/" + installedRounds + "), отменено.");
            reloadMagazine = null;
            return;
        }

        Debug.Log("ѕерезар€дка: выбран магазин, патронов " + spareRounds + ".");

        // ≈сли магазина в оружии нет, стади€ извлечени€ не нужна.
        stage = hasInstalled ? 1 : 2;
        stageTime = 0f;
        if (motor != null) motor.SprintBlocked = true;

        Debug.Log(hasInstalled
            ? "ѕерезар€дка: извлечение магазина..."
            : "ѕерезар€дка: вставка магазина...");

        if (weaponAudio != null) weaponAudio.PlayReloadStart();
        if (weaponController != null && weaponController.WeaponAnimation != null)
            weaponController.WeaponAnimation.PlayReloadStart();
    }

    // «апасной магазин: совместимый калибр, с патронами, не оружие в руках.
    // ¬ыбираетс€ самый полный.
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

    private void Cancel()
    {
        if (motor != null) motor.SprintBlocked = false;
        reloadMagazine = null;
        stage = 0;
        stageTime = 0f;
    }

    private void OnDisable()
    {
        Cancel();
    }
}
