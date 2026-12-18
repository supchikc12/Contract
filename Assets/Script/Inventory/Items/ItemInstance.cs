using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

// ItemInstance теперь координатор между данными (ItemState) и представлением (ItemView)
// Управляет логикой предмета, но делегирует визуализацию и проверки другим компонентам
public class ItemInstance : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IInventoryClickHandler, IEffectTarget
{
    [Header("Компоненты")]
    private ItemState itemState;
    private ItemView itemView;
    private InitializeGrid itemGrid;
    private ItemGridPlacement placement;

    [Header("Состояние")]
    [SerializeField] private Vector3 savedPosition;
    [SerializeField] private Transform savedParent;
    private bool isInitialized = false;
    private bool dropHandled = false;
    private EffectReceiver effects;

    public EffectReceiver Effects => effects ?? (effects = new EffectReceiver(this));

    public EffectTargetMask TargetMask
    {
        get
        {
            ItemState state = GetItemState();
            ItemData data = state != null ? state.data : null;
            if (data == null) return EffectTargetMask.Item;

            if ((data.category & (ItemCategory.Weapon | ItemCategory.SecondaryWeapons | ItemCategory.LightWeapon)) != 0)
                return EffectTargetMask.Weapon;

            if ((data.category & (ItemCategory.Container | ItemCategory.Backpack | ItemCategory.Rig)) != 0)
                return EffectTargetMask.Item | EffectTargetMask.Container;

            return EffectTargetMask.Item;
        }
    }

    public EffectTargetMask CoveredParts
    {
        get
        {
            ItemState state = GetItemState();
            EquippableData equip = state != null ? state.data as EquippableData : null;
            return equip != null ? equip.GetCoveredParts() : EffectTargetMask.None;
        }
    }

    public bool CoversPart(BodyPartType part)
    {
        return (CoveredParts & EffectTargets.ForBodyPart(part)) != 0;
    }

    public Transform GetSavedParent() => savedParent;
    public void ReleaseCells() => placement?.ReleaseCells();

    private void Awake()
    {
        // Получаем ссылки на компоненты
        itemState = GetComponent<ItemState>();
        if (itemState == null)
        {
            Debug.LogError("ItemInstance requires ItemState component!");
        }

        itemView = GetComponent<ItemView>();
        if (itemView == null)
        {
            itemView = gameObject.AddComponent<ItemView>();
        }

        itemGrid = GetComponentInChildren<InitializeGrid>();

        placement = new ItemGridPlacement(this, itemState, itemView);
        placement.BindGrid(itemGrid);
    }

    private void Start()
    {
        if (itemState != null && itemState.data != null)
        {
            Init(); // Вызовется автоматически, если не был вызван вручную
        }
    }

    public void Init()
    {
        if (isInitialized) return;
        isInitialized = true;

        itemGrid = GetComponentInChildren<InitializeGrid>();
        if (placement != null) placement.BindGrid(itemGrid);
        if (itemGrid != null)
        {
            itemGrid.TryInit();
            HideItemGridVisuals();
        }

        UpdateStackUI();

        Transform container = transform.Find("Conteyner");
        if (container != null)
        {
            container.gameObject.SetActive(false); // Полностью выключаем внутренности рюкзака
        }
    }

    public void UpdateStackUI()
    {
        if (itemView == null || itemState == null) return;

        MagazineData magazine = itemState.data as MagazineData;
        if (magazine != null)
        {
            itemView.UpdateMagazineDisplay(MagazineService.GetRounds(itemState), magazine.ammoCapacity);
            return;
        }

        ConsumableData consumable = itemState.data as ConsumableData;
        if (consumable != null && consumable.useResourcePool && consumable.resourcePool > 0f)
        {
            float current = ConsumableUseService.GetRemainingResource(itemState, consumable);
            itemView.UpdateCounterDisplay(Mathf.CeilToInt(current) + "/" + Mathf.CeilToInt(consumable.resourcePool), true);
            return;
        }

        itemView.UpdateStackDisplay(itemState.currentStack);
    }

    public void ReturnToStart()
    {
        ReturnToStart(savedPosition, savedParent);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
            HandleLeftClick();
        else if (eventData.button == PointerEventData.InputButton.Right)
            HandleRightClick();
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        HandleBeginDrag();
    }

    public void OnDrag(PointerEventData eventData)
    {
        HandleDrag();
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        // Если предмет уже обработан слотом модификации, не возвращаем его в инвентарь
        if (dropHandled)
        {
            dropHandled = false;
            return;
        }

        GameObject target = eventData.pointerCurrentRaycast.gameObject;
        HandleEndDrag(target);
    }

    // Сообщает, что предмет уже обработан другим обработчиком (например, слотом модификации)
    public void MarkDropHandled()
    {
        dropHandled = true;
    }

    // IInventoryClickHandler
    public void HandleLeftClick() { InventoryManager.Instance.HandleLeftClick(this); }
    public void HandleRightClick() { InventoryManager.Instance.HandleRightClick(this); }
    public void HandleBeginDrag() 
    {
        OnDragStart();
        InventoryManager.Instance.HandleBeginDrag(this); 
    }
    public void HandleDrag() { InventoryManager.Instance.HandleDrag(this); }
    public void HandleEndDrag(GameObject target) 
    {
        InventoryManager.Instance.HandleEndDrag(this, target); 
    }
    // --- Публичные методы для InventoryManager ---

    public bool CanStartDrag()
    {
        return itemState != null && itemState.IsValid();
    }

    public ItemState GetItemState()
    {
        return itemState;
    }

    public void OnDragStart()
    {
        // Сохраняем текущую позицию
        savedPosition = transform.localPosition;
        savedParent = transform.parent;

        // Запоминаем поворот и ячейки, чтобы вернуть предмет на место
        placement.CaptureStartState();
        placement.ReleaseCells();

        // Визуальные эффекты начала перетаскивания
        if (itemView != null)
        {
            itemView.StartDragVisuals();
        }

        transform.SetParent(GetComponentInParent<InventoryManager>().transform);
    }

    public void UpdateDragPosition(Vector2 screenPosition)
    {
        if (itemView != null)
        {
            itemView.SetPosition(screenPosition);
        }
    }

    public void OnDragEnd()
    {
        if (itemView != null)
        {
            itemView.EndDragVisuals();
        }
    }

    // Пытается положить предмет в слот, стак или сетку под курсором.
    public bool TryPlaceOn(GameObject target)
    {
        if (target == null) return false;

        // 1. Слот экипировки
        EquipmentSlot equipmentSlot = target.GetComponentInParent<EquipmentSlot>();
        if (equipmentSlot != null && equipmentSlot.CanEquip(itemState))
        {
            EquipFromDrag(equipmentSlot);
            return true;
        }

        // 2. Зарядка магазина, установка в оружие или стак
        // includeInactive: предмет может лежать в свёрнутой панели контейнера
        ItemInstance targetItem = target.GetComponentInParent<ItemInstance>(true);

        // Дропнули на иконку слота экипировки — цель может быть предмет в слоте
        if (targetItem == null)
        {
            EquipmentSlot slotOnTarget = target.GetComponentInParent<EquipmentSlot>();
            if (slotOnTarget != null) targetItem = slotOnTarget.GetEquippedInstance();
        }

        if (targetItem != null && targetItem != this)
        {
            if (TryInstallMagazine(targetItem)) return true;
            if (TryLoadMagazine(targetItem)) return true;

            ItemState targetState = targetItem.GetItemState();
            ItemState sourceState = itemState;

            if (targetState != null && sourceState != null &&
                targetState.data == sourceState.data && targetState.data.maxStackSize > 1)
            {
                int spaceLeft = targetState.data.maxStackSize - targetState.currentStack;

                if (spaceLeft > 0)
                {
                    int amountToMove = Mathf.Min(sourceState.currentStack, spaceLeft);

                    targetState.currentStack += amountToMove;
                    sourceState.currentStack -= amountToMove;
                    targetItem.UpdateStackUI();

                    if (sourceState.currentStack <= 0)
                    {
                        ReleaseOwnerSlot();
                        Destroy(gameObject);
                        return true;
                    }

                    UpdateStackUI();
                }
            }
        }

        // 3. Сетка
        InventoryGrid grid = target.GetComponentInParent<InventoryGrid>();
        if (grid != null && CanPlaceInGrid(target, grid))
        {
            PlaceInGrid(target);
            return true;
        }

        return false;
    }

    // Установка магазина: магазин перетащили на иконку оружия
    private bool TryInstallMagazine(ItemInstance weaponItem)
    {
        ItemState weaponState = weaponItem.GetItemState();
        ItemState sourceState = itemState;
        if (weaponState == null || sourceState == null) return false;
        if (weaponState.data == null || sourceState.data == null) return false;

        WeaponData weapon = weaponState.data as WeaponData;
        MagazineData magazine = sourceState.data as MagazineData;
        if (weapon == null || magazine == null) return false;

        if (!MagazineService.CanInstall(weapon, magazine))
        {
            Debug.LogWarning("Магазин не подходит к этому оружию.");
            return false;
        }

        if (!MagazineService.Install(weaponState, this))
        {
            Debug.LogWarning("Не удалось установить магазин (нет места для старого).");
            return false;
        }

        ReleaseOwnerSlot();
        Destroy(gameObject);
        return true;
    }

    // Зарядка магазина: патрон перетащили на иконку магазина
    private bool TryLoadMagazine(ItemInstance magazineItem)
    {
        ItemState magazineState = magazineItem.GetItemState();
        ItemState sourceState = itemState;
        if (magazineState == null || sourceState == null) return false;
        if (magazineState.data == null || sourceState.data == null) return false;

        MagazineData magazine = magazineState.data as MagazineData;
        AmmoData ammo = sourceState.data as AmmoData;
        if (magazine == null || ammo == null) return false;

        if (!MagazineService.CanAccept(magazine, ammo))
        {
            Debug.LogWarning("Магазин не принимает этот калибр.");
            return false;
        }

        int free = magazine.ammoCapacity - MagazineService.GetRounds(magazineState);
        if (free <= 0)
        {
            Debug.LogWarning("Магазин полон.");
            return false;
        }

        int move = Mathf.Min(free, sourceState.currentStack);
        MagazineService.AddRounds(magazineState, ammo, move);
        sourceState.currentStack -= move;

        magazineItem.UpdateStackUI();

        if (sourceState.currentStack <= 0)
        {
            ReleaseOwnerSlot();
            Destroy(gameObject);
            return true;
        }

        UpdateStackUI();
        return true;
    }

    private void EquipFromDrag(EquipmentSlot slot)
    {
        slot.EquipItem(this);

        if (transform.parent != slot.transform)
        {
            ReturnToStart();
        }

    }

    // Сообщает слоту, что предмет больше не принадлежит ему.
    public void ReleaseOwnerSlot()
    {
        if (transform.parent == null) return;

        EquipmentSlot slot = transform.parent.GetComponent<EquipmentSlot>();
        if (slot != null) slot.NotifyItemRemoved(this);
    }

    public void RequestRotate()
    {
        if (placement != null) placement.RequestRotate();
    }

    public bool CanPlaceInGrid(GameObject targetCell, InventoryGrid grid)
    {
        return placement != null && placement.CanPlaceInGrid(targetCell, grid);
    }

    public void PlaceInGrid(GameObject targetCell)
    {
        if (placement != null) placement.PlaceInGrid(targetCell);
    }

    public void ReturnToStart(Vector3 startPosition, Transform startParent)
    {
        // Возвращаем поворот, если он был изменен
        if (placement != null) placement.RestoreStartRotation();

        // Визуальный эффект тряски и возврат
        if (itemView != null)
        {
            itemView.PlayShakeEffect(() =>
            {
                transform.SetParent(startParent, false);
                transform.localPosition = startPosition;
                itemView.EndDragVisuals();
                if (placement != null) placement.RestoreSavedCells();
            });
        }
        else
        {
            transform.SetParent(startParent, false);
            transform.localPosition = startPosition;

            if (placement != null)
            {
                placement.ApplyReturnOffset();
                placement.RestoreSavedCells();
            }
        }
    }

    // --- Приватные вспомогательные методы ---

    // Скрывает служебную сетку предмета, чтобы она не перекрывала иконку
    private void HideItemGridVisuals()
    {
        if (itemGrid == null) return;

        foreach (GameObject cellObj in itemGrid.listGrid)
        {
            if (cellObj == null) continue;

            Image cellImage = cellObj.GetComponent<Image>();
            if (cellImage != null) cellImage.enabled = false;
        }
    }

    // Возвращает центр блока ячеек, которые занимает предмет
    public bool TryGetOccupiedCellsCenter(out Vector3 center)
    {
        if (placement != null) return placement.TryGetOccupiedCellsCenter(out center);

        center = Vector3.zero;
        return false;
    }

    // Отделяет от стака указанное количество предметов в отдельную копию.
    // Исходный стак уменьшается, копия сразу инициализируется.
    public ItemInstance CreateStackCopy(int amount)
    {
        ItemState sourceState = GetItemState();
        if (sourceState == null || amount <= 0 || sourceState.currentStack <= 1) return null;

        if (amount > sourceState.currentStack - 1)
            amount = sourceState.currentStack - 1;

        GameObject cloneObj = Instantiate(gameObject, transform.parent, false);
        cloneObj.name = gameObject.name;

        ItemInstance clone = cloneObj.GetComponent<ItemInstance>();
        if (clone == null)
        {
            Destroy(cloneObj);
            return null;
        }

        ItemState cloneState = clone.GetItemState();
        cloneState.currentStack = amount;
        cloneState.uniqueId = System.Guid.NewGuid().ToString();

        // Исходный стак уменьшается на отделенное количество
        sourceState.currentStack -= amount;
        UpdateStackUI();

        clone.Init();
        return clone;
    }

    // Метод для получения данных состояния (для экипировки)
    public ItemStateData GetStateData()
    {
        return itemState != null ? itemState.GetStateData() : default;
    }

    // Пассивные эффекты предмета, пока он надет.
    public void ApplyEquippedEffects()
    {
        EquippableData equip = GetItemState() != null ? GetItemState().data as EquippableData : null;
        if (equip == null || equip.effects == null) return;

        for (int i = 0; i < equip.effects.Count; i++)
        {
            EffectDefinition effect = equip.effects[i];
            if (effect != null) Effects.Apply(effect, this);
        }
    }

    public void RemoveEquippedEffects()
    {
        EquippableData equip = GetItemState() != null ? GetItemState().data as EquippableData : null;
        if (equip == null || equip.effects == null) return;

        for (int i = 0; i < equip.effects.Count; i++)
        {
            EffectDefinition effect = equip.effects[i];
            if (effect != null) Effects.Remove(effect, this);
        }
    }

    private void OnDestroy()
    {
        if (placement != null) placement.ReleaseCells();
    }
}
