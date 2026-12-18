# Contract — FPS-прототип на Unity 6

Проект разрабатывается двумя людьми. Этот файл читают AI-ассистенты (OpenCode),
чтобы не изучать проект с нуля каждую сессию.

## Технические факты

- Unity **6000.6.8f1** (Unity 6), Windows, Built-in Render Pipeline — уточнять по `ProjectSettings/GraphicsSettings.asset`
- Основная сцена: `Assets/Scenes/MainWorld/SampleScene.unity`
- Язык кода: C#, **без namespace**, один публичный класс на файл
- Комментарии в коде на русском
- Смысл и зона ответственности каждого скрипта — `docs/CODE.md`, раздел **1.1**

## Структура

```
Assets/
  Script/
    Player/
      Movement/        PlayerMotor (движение), PlayerCamera (обзор/тряска),
                       PlayerStamina, PlayerStaminaBar
      Body/            PlayerProceduralBody, PlayerAnimationDriver
      Interaction/     PlayerPickupController (подбор по E), PlayerInventoryToggle (I, курсор)
      Weapons/         PlayerWeaponController (оружие в руках, клавиша 1)
      Health/          PlayerHealth, BodyPartHealth, BodyPartType, MedicalSkill
    Weapons/           Projectile, WeaponShootingController, WeaponReloadController,
                        WeaponAudio, WeaponAnimation (заглушки: процедурный звук и движения)
    Effects/
      Core/            StatType, StatModifier, EffectDefinition, EffectTargetMask,
                       EffectTargets, EffectVisibility, EffectTag, IEffectTarget,
                       DamageType, DamageInfo, PeriodicEffect, PeriodicScope
      Runtime/         EffectReceiver, ActiveEffect, CharacterEffectAggregator,
                       WeaponEffectAggregator, EffectZone, EffectDatabase, EffectSaveController
    Inventory/
      Core/            InventoryCell, InventoryGrid, InventoryManager, InventoryStorage,
                       ItemPlacementValidator, InitializeGrid
      Items/           ItemState, ItemInstance, ItemView, ItemGridPlacement,
                       ConsumableUseService, ConsumableUseController, MedicalTreatmentService, MagazineService
      Items/ItemData/  ItemData, EquippableData, WeaponData, ArmorData, ClothingData,
                       ContainerData, BackpackData, RigData, ConsumableData, ConsumableTarget,
                       MedicalCondition, AmmoData, MagazineData, WeaponModData, ContainerGridData, ContainerGridValidator,
                       Item enums (ItemCategory, FireMode и др.)
      Equipment/       EquipmentSlot, EquipmentSlotData, EquipmentSlotsManager
      UI/              ContainerSizeHandler, ScrollRectNoDrag, UIDragHandler,
                       InventoryResponsiveLayout, InventoryContainerDock, ContainerGridVisuals,
                       EffectsHUD
      ContextMenu/     ContextMenuUI, ItemActions, IItemAction
      Modifications/   WeaponModSlotType, WeaponModdingUI, WeaponModSlotUI
    Editor/
      Items/           ItemPrefabGenerator, ItemPrefabFactory, ItemPrefabPaths,
                       ItemCreationWizard, ContainerGridPacker, ItemIconRenderer
      Effects/         EffectDefinitionEditor
      Scenes/          EffectsTestSceneBuilder, WeaponModSceneSetup, WeaponTargetsBuilder
      Player/          LowPolyPlayerInstaller
  Scenes/MainWorld/    SampleScene.unity + NavMesh
  Prefabs/
    Inventory/         InventoryFrame, EquipmentSlot, InventoryCell, Button
    Items/
      Templates/       ItemTemplate, Item3DTemplate, ContainerTemplate
      Weapons/         AK-47/
      Containers/      KVAZIR/, Razgruzka/
      Mods/            заглушки модов
  Data/
    Items/             Weapons/ (AK-47), Containers/ (Backpack, Razgruzka), Mods/
    Effects/           EffectDefinition (создаются мастером эффектов)
    Equipment/Slots/   WeaponSlotData, RigSlotData и остальные слоты
    Grids/             BackpackGrid, RazgruzkaGrid (ContainerGridData)
  Materials/
    Placeholders/    материалы заглушек
    Player/          материалы модели игрока (Skin, Shirt, Pants, Shoes, Eyes)
    Items/Magazines/ AK_Mag_30.mat — PBR-материал магазина (Standard)
    Items/Weapons/   M_AK_Metal.mat, M_AK_Polymer.mat — материалы АК
  Models/
    Player/          HumanHighPoly.fbx — модель игрока (Generic-риг + клип Walk)
    Items/Magazines/ AK-47_magazine_30.fbx — 3D-модель магазина АК
    Items/Weapons/   AK-47/AK-47.fbx — 3D-модель АК (Body + пустышки Muzzle/MagazineSocket/AimPoint)
  Animations/
    Player/          PlayerLocomotion.controller — контроллер гибридной анимации
  Textures/
    UI/Inventory/      фон, сетка, иконки экипировки
    Items/             иконки контейнеров и оружия
    Placeholders/      иконки заглушек (моды, разгрузка)
  TextMesh Pro/        ресурсы TMP
```

Иерархия сцены (сверху вниз):

- `Player` — CharacterController, PlayerMotor, PlayerCamera, PlayerInventoryToggle,
  PlayerPickupController, PlayerStamina, PlayerStaminaBar, PlayerProceduralBody,
  PlayerHealth, MedicalSkill; внутри `Canvas/Inventory` (UI инвентаря), `GG` и
  `VisualBody` (модель игрока, редактируется в сцене)
- `Player/VisualBody` — невидимый примитивный риг (`Pelvis`, `UpperBody`, `Hip_L/R` и конечности);
  `PlayerProceduralBody` анимирует его части; на каждой части висят `BodyPartHealth` и trigger-коллайдер
- `Player/VisualBody/PlayerModel` — skinned-модель игрока из
  `Assets/Models/Player/HumanHighPoly.fbx` (меш `Human_Body`, материалы `Skin`/`Eyes`,
  Animator с контроллером `PlayerLocomotion`): примитивы скрыты (`MeshRenderer` выключен),
  коллайдеры и `BodyPartHealth` не тронуты. `PlayerProceduralBody` в `LateUpdate` переносит
  позу рига на кости модели (`Торс`, `Бедро`, `Ляжка`, `Ступня`, `Плечо`, `Предплечье`).
  Встраивание/пересборка — меню `Tools/Contract/Apply Low Poly Player Model`
  (`LowPolyPlayerInstaller`): выравнивает модель по стопам и макушке рига
- Гибридная анимация: `PlayerAnimationDriver` на `Player` пишет параметры Animator
  `Speed`, `Strafe`, `Crouch`, `Lean`, `Grounded` и управляет скоростью клипа
  (`drivePlaybackSpeed`); `PlayerProceduralBody` в режиме `syncRigFromModel` ведёт
  коллайдерный риг от костей модели. Режим включается сам при наличии Animator
  на модели — сейчас он активен.
- Соглашение по клипам: in place. Готов `Walk`; ждут `Idle`, `Run`, `CrouchIdle`,
  `CrouchWalk` (опционально `Jump`, `Fall`). Пока клип один, при стоянке он
  замораживается (`animator.speed = 0`).
- Кости рига модели: `spine`, `spine.001…006` (шея/голова), `thigh.L/R`, `shin.L/R`,
  `foot.L/R`, `upper_arm.L/R`, `forearm.L/R`, `hand.L/R` + пальцы, лицевой риг `face`.
  Синк рига использует `spine.001`, `thigh.*`, `shin.*`, `foot.*`, `upper_arm.*`, `forearm.*`.
- `GG/Head` — прицел от первого лица (yaw/pitch мыши); `TargetHand` теперь под `Head`
- `CameraRig` — под `Player`; в нём `Main Camera`: поворот камеры с инерцией догоняет
  `GG/Head` (`cameraLagSpeed`), позиция — из `Head`
- `GG/TargetBackPack` — точка крепления рюкзака (`TargetHand` теперь под `GG/Head`)
- `MainTerrain`, `NavMesh`, `Directional Light`, `EventSystem`
- `TEST_WeaponTargets` — мишени для стрельбы: корень с `PlayerHealth`, зоны
  `Head`/`Torso`/`Leg_L/R` с `BodyPartHealth`; сборка —
  `Tools/Contract/Build Weapon Test Targets`
- `TEST_Content` — тестовые мировые предметы `KVAZIR_3D`, `AK-47_3D`, `AK-47_3D (1)`,
  `AK_Mag_3D`, `AK_Mag_3D (2)`, `Ammo_762x39_3D`: `Rigidbody` + `ItemState`
- `TEST_Effects` — тестовая площадка эффектов и лечения: зоны `Zone_Fire_*`, `Zone_Poison`,
  `Zone_Cold`, `Zone_Electric`, `Anomaly_Fracture_Legs`, `Trap_Bleeding_Legs`,
  `Trap_HeavyBleeding_Legs`; предметы `Test_Bandage_3D`, `Test_Painkiller_3D`,
  `Test_Medkit_3D`, `Test_ThermalSuit_3D`, `Test_Tourniquet_3D`, `Test_Splint_3D`,
  `Test_SurgeryKit_3D`

## Слои (Layer)

| Индекс | Имя |
|---|---|
| 3 | UI Inventory |
| 5 | UI |
| 6 | UI Item |
| 7 | UI Slot |
| 8 | Item |

## Кодировка — важно

Файлы `Assets/Script/**/*.cs` сохранены в **Windows-1251** без BOM, а не в UTF-8.
Если перезаписать файл целиком в UTF-8, все русские комментарии превратятся в «кракозябры».

Правило: править такие файлы точечно (replace, не полная перезапись) и сохранять исходную
кодировку, либо сначала отдельной задачей перевести весь `Assets/Script` в UTF-8 и проверить,
что проект компилируется.

## Язык

- Рассуждать (внутренние рассуждения) и отвечать пользователю — **на русском**.
- Код, имена переменных/классов и пути — на английском.
- Сообщения коммитов — **только на русском**: заголовок и тело.
  Тип коммита тоже пишется по-русски: `функционал`, `исправление`, `рефакторинг`,
  `документация`, `хозяйство`.
- Комментарии в C# — на русском (как уже принято в проекте).

## UI и разрешения

- CanvasScaler инвентаря: **Scale With Screen Size**, reference resolution **2560×1440**,
  **Match Width Or Height = 1 (height)**. Не переключать на `Constant Pixel Size` —
  иначе инвентарь по-разному выглядит на разных мониторах.
- `InventoryResponsiveLayout` на `Player/Canvas/Inventory` масштабирует группу
  `ManagerSlots` на узких пропорциях.
- Каркас инвентаря — префаб `Assets/Prefabs/Inventory/InventoryFrame.prefab`, вставленный
  в сцену под `Player/Canvas/Inventory`: фон, шапка, футер, силуэт, правый док и сетка.
  Карточками дока управляет `InventoryContainerDock` на этом же префабе.
- Карточки контейнеров управляются `InventoryContainerDock` на `InventoryFrame`,
  хранение и выбор контейнера — `InventoryStorage`.
- Правый док показывает надетые контейнеры компактными карточками: свёрнутая — название,
  стрелка и большая иконка; по стрелке карточка расширяется до ~800 px и показывает сетку.
  Рюкзак и разгрузку можно раскрыть одновременно. Пункта «Открыть» больше нет.
- Панели инвентаря полупрозрачные и светло-серые: за интерфейсом видно игровой мир,
  но шапка, подписи и сетка остаются читаемыми.
- Автоматического списка предметов рядом (режим «как в PUBG») больше нет:
  предметы подбираются вручную через `PlayerPickupController`.
- Опорный размер ячейки — 50×50 px. Все размеры предметов задаются в ячейках.
- У разгрузки позиция каждого кармана задаётся в пикселях (`Pocket.pixelPosition`, X/Y
  от левого верхнего угла сетки), поэтому промежуток между любыми карманами настраивается
  отдельно и не зависит от размера ячейки. Карман — единый блок, его ячейки не разрезаются.
- `pocketGapPixels` — только старый общий зазор для уже существующих ассетов; мастер
  переводит их на покамерные позиции при сохранении.
- Эффекты создаются в мастере на вкладке «Эффект»: имя, ID, длительность, политика
  стаков, допустимые цели, видимость, теги и модификаторы статов (`StatType`).
- Эффект крепится к конкретной цели: части тела, оружию, предмету или персонажу.
  У цели свой `EffectReceiver`; `CharacterEffectAggregator` складывает эффекты
  персонажа, частей тела и надетых предметов (два перелома ног дают `-40%` скорости).
- Скрытые эффекты (`InspectTarget`) работают сразу, но не видны, пока цель не осмотрена.
  Осмотр встроен в панель «СОСТОЯНИЕ (H)»: клик по зоне человечка вызывает `InspectPart`
  и раскрывает эффекты этой зоны; позже осмотр будет через 3D-модель.
- У расходников и экипировки есть списки эффектов; у предметов/оружия есть receiver.
- Расходники: `ConsumableTarget.Self/BodyPart`, `cureTags`, `UseAction`,
  `ConsumableUseService` и `ConsumableUseController` (`useTime`, прогресс). Лечение
  выбирается в `EffectsHUD` (H): там же человечек, детали выбранной зоны и «Применить».
- `EffectsHUD` на `Inventory` показывает части тела с HP, известные эффекты, лечение и прогресс; по умолчанию свёрнут в кнопку «СОСТОЯНИЕ (H)». Отдельного осмотра на F1 больше нет.
- `EffectZone` накладывает эффекты из триггеров; для зон нужен `Rigidbody.isKinematic`,
  иначе CharacterController не вызывает trigger-события.
- Сохранение активных эффектов: `EffectSaveController`, клавиши `F8`/`F9`, JSON в
  `Application.persistentDataPath/effects_save.json`; поиск по id идёт через `EffectDatabase`.
- Тестовая площадка: `TEST_Effects` в `SampleScene`, меню
  `Tools/Contract/Build Effects Test Scene`.
- Периодические тики работают: кровотечение/ожог/яд наносят урон с интервалом, лечение идёт
  через healing = true, canKill = false оставляет минимум 1 HP.
- Броня работает как класс против пробития: `CharacterEffectAggregator.ResolveArmor` сравнивает
  `AmmoData.penetration` с `ArmorData.armorClass`. Пробила → урон `× (1 − damageReduction)`;
  не пробила → только тупой урон `× bluntDamageFactor` (тип меняется на Blunt). Попадание
  снижает прочность брони (`AmmoData.armorDamagePerHit`). Одежда/резисты — через
  `GetResistance` по типу урона; покрытие зон — `coveredParts`.
- У иконки `Image` в 2D-префабе предмета должен быть включён **Raycast Target**:
  иначе предмет не начинает drag, а клик уходит в ячейку или `ScrollRect` контейнера.

## Подбор предметов

- `PlayerPickupController` висит на `Player`, смотрит в центр камеры (raycast, слой 8,
  радиус 3 м) и по клавише **E** вызывает `InventoryManager.TryPickupWorldItem`.
- Инвентарь на старте закрыт (сцена могла быть сохранена открытой — `PlayerInventoryToggle.Start`
  закрывает его). Подбор работает и при закрытом инвентаре.
- При подборе предмет сначала пытается попасть в **свободный слот экипировки**
  (оружие, шлем, броня, рюкзак, разгрузка, лёгкое оружие, контейнер).
- Если слот занят/не подходит или предмет стакается (стак > 1) — предмет идёт в
  **разгрузку**, **рюкзак** или **контейнер**.
- Если свободного слота и контейнера нет, подбор не происходит: предмет остаётся в мире,
  игрок видит сообщение «Нет свободного слота или контейнера».
- Общего «главного» инвентаря-сетки больше нет: хранение только в слотах и контейнерах.
- Коллайдеры предметов в мире — минимум **5 см по каждой оси** (`ItemPrefabFactory.Create3D`):
  мелкие предметы (патрон ~1 см) комфортно подбираются прицелом, визуал не меняется.
- Rigidbody предметов — `ContinuousDynamic`: без этого мелкие предметы проскакивали
  сквозь тонкий меш земли и проваливались под карту.
- Squad-механика прицела — каскад «оружие → камера/голова → тело»: мышь доворачивает
  оружие в свободном конусе (`weaponFreeAimYaw/Pitch = 20/10°`) вокруг приклада
  (точка ищется по bounds модели); позиция оружия жёстко следует за рукой, инерция
  только у поворота. Голова — «поводок»: оружие свободно ходит в конусе
  вокруг текущего взгляда, а голова подтягивается только за его краем, поэтому и при
  развороте сначала двигается оружие; камера догоняет голову с инерцией
  (`cameraLagSpeed`), голова модели (`spine.004`) — с мёртвой зоной; тело — после
  `bodyAlignThreshold` (по умолчанию только в движении). При превышении `headYawLimit`
  тело подхватывает остаток. В спринте (Shift) каскад выключается: оружие, голова,
  камера и тело поворачиваются сразу вместе.
- Модель АК-47 подключена: `Models/Items/Weapons/AK-47/AK-47.fbx` (6576 трис,
  материалы `M_AK_Metal`/`M_AK_Polymer`), сгенерированный 3D-префаб используется
  и как мировой предмет, и в руках. Пустышки `Muzzle`/`MagazineSocket`/`AimPoint`
  есть в модели; стрельба идёт из `Muzzle` — если в префабе его нет, точка дула
  создаётся по геометрии модели; направление — в точку под кроссхейром.
- Магазин в оружии (этап 2): drag магазина на иконку оружия (в слоте или в контейнере) —
  проверка калибра, старый магазин уходит в инвентарь. У оружия есть `installedMagazine`,
  `chambered`/`chamberedAmmo` (+1 в патроннике). **R** — перезарядка в две стадии
  (извлечь/вставить), тайминги `ejectTime`/`insertTime` делятся на `ReloadSpeed`;
  если магазина в оружии нет, извлечение пропускается и R сразу вставляет запасной;
  запасной выбирается до извлечения (только что вынутый обратно не ставится), менее
  полный не ставится; спринт на время перезарядки блокируется, выстрел/смена оружия прерывают.
  ПКМ по оружию → «Извлечь магазин».
  Временный счётчик патронов — `OnGUI` в `WeaponShootingController` (полный HUD — этап 4).
- Оружие (этап 3): **ADS** по ПКМ — FOV 60→45, разброс ×0.3, отдача ×0.6, ходьба ×0.5,
  модель оружия уходит в `adsLocalPosition`; **отдача** — камера (`AddRecoil`) + подброс
  модели оружия (сила из `WeaponData.recoil` × эффекты); **прочность** — 5 узлов
  (`WeaponPartType`), за выстрел изнашиваются `WeaponData.wearingParts` на
  `durabilityCostPerShot`; клин, когда любая деталь ниже 50% (`WeaponPartState.JamThreshold`).
  HUD/прицела оружия нет (мил-сим).
- Стрельба: `WeaponShootingController` — ЛКМ, режимы огня из `WeaponData`
  (`fireModes`, `defaultFireMode`, `burstCount`: Single/Auto/Burst), переключение `B`;
  темп и разброс через `WeaponEffectAggregator`; `Projectile` — физическая пуля
  со sweep-проверкой, падением урона с дистанцией (`damageFalloffStart/End`,
  `minDamagePercent`), фрагментацией (`fragmentChance`/`fragmentBonus`), пробитием стен
  и уроном через `BodyPartHealth` (броня/резисты/множители зон работают).
- Оружие в руки: `PlayerWeaponController`, клавиша `1` берёт основное оружие
  (`ItemCategory.Weapon`) из слота, клавиша `2` — пистолет (`ItemCategory.LightWeapon`);
  повторное нажатие убирает, другое оружие переключает; при смене перезарядка отменяется
  (`WeaponReloadController.CancelReload`). Модель ставится на `GG/TargetHand`
  (позиция/поворот — `EquippableData.previewLocalPosition/previewLocalEuler`);
  повторное нажатие той же клавиши убирает оружие.
- Иконки предметов можно рендерить из 3D-модели: выделить ItemData и
  `Tools/Contract/Render Item Icon (selected)` — PNG в `Textures/Items/<категория>/<имя>`.
  Ручные иконки подгоняются под ячейки: `Tools/Contract/Fit Item Icon To Cells (selected)`
  (обрезает прозрачные поля и приводит холст к пропорции ячейки).
- Магазин (`MagazineData`) — предмет с `ammoCapacity` и `caliber`. Патрон перетаскивается
  на иконку магазина — зарядка с проверкой калибра и ёмкости; счётчик «30/30» на иконке.
  ПКМ → «Разгрузить» возвращает патроны в инвентарь (если места нет — остаются в магазине).
  Содержимое хранится в `ItemState.containerItems`; логика — `MagazineService`.

## Здоровье

- 16 зон: голова, шея, торс, таз; по 2 ноги (бедро, голень, стопа) и по 2 руки
  (плечо, предплечье, кисть).
- `PlayerHealth` на `Player` хранит `currentHealth` / `maxHealth` каждой зоны,
  `maxHealthPenalty` (штраф максимума после операции), умеет `ApplyDamage`, `Heal`,
  `SetHealth`, `ResetAll`, `ApplySurgery`; события `HealthChanged`, `PartDied`, `Death`;
  свойство `IsDead`. `GetMaxHealth` учитывает `maxHealthPenalty`, `GetBaseMaxHealth` — исходный максимум.
- Профили зон (`BodyPartProfile`, список `profiles`, настраивается в инспекторе): множитель
  урона (голова ×3, шея ×2.5, торс ×1, конечности ×0.6, кисти/стопы ×0.5), флаг vital
  (голова/шея/торс) и обильность кровотечения. Обнуление vital-зоны = смерть.
- Каскад отбития конечностей: если сегмент получил 0 HP, все сегменты ниже по конечности
  тоже уходят в 0 HP (`LeftThigh → LeftShin → LeftFoot`, `LeftUpperArm → LeftForearm → LeftHand`
  и справа). Конечность считается отбитой, если 0 HP у любого её сегмента (`BrokenArmCount`/
  `BrokenLegCount`). Пока вышележащий сегмент отбит, лечение/хирургия нижележащих запрещены
  (`IsBlockedByProximalBlackout`). Обычный `Heal` не поднимает зону с 0 HP.
- Последствия отбитых конечностей: одна рука — тяжелее целиться (множитель чувствительности
  мыши в `PlayerCamera`), обе руки — нельзя держать оружие и подбирать; одна нога — хромота
  (без спринта, медленнее), обе — только ползком. Интеграция: `PlayerMotor`
  (скорость/спринт/прыжок), `PlayerCamera` (взгляд), `PlayerWeaponController`/`PlayerPickupController` (руки).
- Кровотечение от пули: шанс одинаков для всех зон (`AmmoData.bleedChance`), обильность
  разная (`bleedSeverity` зоны → `ActiveEffect.TickScale`). `test_bleeding` — лёгкое
  (локально по своей зоне), `test_heavybleeding` — тяжёлое (бьёт по всем живым зонам через
  `PeriodicScope.AllBodyParts`, висит до лечения). Оба подтягиваются из `EffectDatabase`
  и видимы сразу (`VisibleOnApply`), поэтому показываются в `EffectsHUD` без осмотра.
- `BodyPartHealth` висит на части тела и связывает её коллайдер с зоной в `PlayerHealth`.
  Коллайдеры частей — **trigger**, чтобы не мешать физике; осмотр и будущий урон
  должны использовать `QueryTriggerInteraction.Collide`.
- Осмотр тела — в панели «СОСТОЯНИЕ (H)» (`EffectsHUD`, временный `OnGUI`): слева
  схематичный человечек из 16 кликабельных зон. Клик по зоне выбирает её и вызывает
  `InspectPart`; зоны окрашены по HP (зелёный → жёлтый → красный, 0 HP — чёрный),
  выбранная обведена белым. Справа HP-бар, повреждения/эффекты выбранной зоны и кнопка
  лечения, если выбран медицинский предмет; общий список видимых эффектов — ниже.
  Отдельного осмотра на F1 нет; полноценный UI медосмотра в uGUI/3D появится позже.

## Лечение

- Медицинские свойства расходника — в `ConsumableData`: `medicalConditions` (флаги
  `MedicalCondition`: `Damage`, `LightBleeding`, `HeavyBleeding`, `Fracture`, `BlackedOut`,
  `Pain`), `useResourcePool`, `resourcePool`, `surgeryQuality`; плюс существующие `cureTags`,
  `effects`, `useTime`, `uses`.
- Аптечки используют пул HP: `ItemState.currentResource` (старт `-1` = не инициализировано,
  инициализируется из `resourcePool` при использовании). Лечение тратит ресурс на
  восстановленное HP; при нуле ресурса тратится стак/предмет. `ItemView` показывает
  счётчик `текущий/максимум` для предметов с пулом.
- Проверка и применение — `MedicalTreatmentService` (вызывается из `ConsumableUseService`):
  нельзя лечить здоровую/отбитую зону, нельзя хирургию при кровотечении на зоне, нельзя
  лечить/оперировать ниже отбитого сегмента; при отказе предмет не тратится, причина
  показывается в HUD. `ConsumableUseService.CanUseOnTarget(item, part, out reason)`.
- Хирургия (`BlackedOut`): возвращает 1 HP при худшем наборе/навыке и до 60% базового
  максимума при лучшем. Формула: `quality = (surgeryQuality + MedicalSkill.Normalized) / 2`;
  `penalty = Lerp(0.6, 0, quality)` (пишется в `BodyPartState.maxHealthPenalty` как максимум
  из существующего и нового); `restore = Lerp(1, baseMax * 0.6, quality)`. Навык —
  `MedicalSkill` на `Player` (уровень 0..10, `MaxLevel`). `ResetAll` сбрасывает штрафы.
- Расходники: `Test_Bandage` — лёгкое кровотечение; `Test_Tourniquet` — тяжёлое;
  `Test_Splint` — перелом (`EffectTag.Fracture`); `Test_SurgeryKit` — отбитые зоны (0 HP)
  и переломы (`surgeryQuality = 0.5`, `medicalConditions = BlackedOut | Fracture`);
  `Test_Medkit` — аптечка с пулом 120 HP; `Test_Painkiller` — прежний принцип (снимает
  `Pain` + бафф). `ConsumableUseController` даёт `LastFailureReason`.
- `EffectsHUD` (H) всегда показывает человечка с окраской зон по HP и статусами, детали
  выбранной зоны, общий список известных эффектов и прогресс использования. В режиме лечения
  в деталях выбранной зоны появляется кнопка «Применить»; после запуска лечения режим
  остаётся открыт, пока предмет существует, чтобы можно было продолжить лечить другие зоны;
  если предмет израсходован/уничтожен — режим закрывается автоматически.
- Тестовая площадка `TEST_Effects` пересобирается меню
  `Tools/Contract/Build Effects Test Scene` (`EffectsTestSceneBuilder`): зоны, предметы и
  `EffectDatabase` создаются заново; добавлена зона `Trap_HeavyBleeding_Legs` и предметы
  жгута/шины/хирургического набора. UI лечения пока debug (`EffectsHUD` — H): показывает HP,
  эффективный максимум, причину отказа, человечка с окраской зон по HP и осмотр выбранной части.

## Верстак и ремонт

- Верстак — объект в сцене (`Workbench` + `WorkbenchUI`, меню `Tools/Contract/Build Workbench`):
  триггер-зона + kinematic Rigidbody, внутри по клавише `F` открывается окно верстака и
  инвентарь игрока рядом.
- Прочность оружия — 5 узлов (`WeaponPartType`: Ствол/Затвор/Подача/УСМ/Оптика). За выстрел
  изнашиваются `WeaponData.wearingParts` на `durabilityCostPerShot`; клин, когда любая деталь
  ниже 50% (`WeaponPartState.JamThreshold`).
- Ремонт: в окно верстака перетаскивается оружие (слот) и расходник (`RepairKitData`) на узел.
  Подходящий расходник чинит узел до 100% и тратится (1 ремонт = 1 расходник).
- 4 расходника (`Assets/Data/Items/RepairKits`): очиститель-смазка (Ствол/Затвор/Подача/УСМ),
  ремнабор (Затвор/Подача/УСМ/Оптика), полироль-паста (Ствол/Затвор/Подача), оптнабор (Оптика).

## Правила работы ассистента

1. **Главное правило:** перед любыми изменениями проекта сначала изучить проект целиком —
   структуру, сцены, префабы, существующие скрипты и их зоны ответственности — и только
   после этого решать, нужен ли новый элемент. Не создавать новый скрипт или компонент,
   если задачу можно решить расширением существующего. Не плодить похожие скрипты:
   у каждого класса должна быть своя зона ответственности, следуем ООП и SRP.
2. После правок C# — читать консоль Unity и убеждаться, что нет ошибок компиляции,
   прежде чем использовать новые типы.
3. Не изменять `Packages/com.coplaydev.unity-mcp/` — это вендорный пакет MCP-моста,
   обновляется заменой папки целиком.
4. Сцены (`*.unity`) и префабы плохо мержатся в git. Не редактировать одну сцену
   одновременно с другим разработчиком; для экспериментов — отдельные сцены/префабы.
5. Сначала читать состояние (ресурсы `mcpforunity://editor/state`, `mcpforunity://project/*`),
   потом менять через инструменты, а не «на глаз».
6. Не коммитить сгенерированное: `Library/`, `Temp/`, `Logs/`, `obj/`, `*.csproj`, `*.sln`.
7. При важных изменениях архитектуры, данных, UI или сцены обновлять `AGENTS.md` и
   `docs/CODE.md` — документация должна соответствовать фактическому коду.
8. Не коммитить и не пушить каждое изменение. Коммит — только по явной просьбе пользователя
   или для крупных, полностью проверенных изменений без ошибок, багов и незавершённых мест.
   Мелкие правки и промежуточные состояния оставлять в рабочем дереве.

## Известные проблемы

- `Serialization depth limit 10 exceeded at 'ItemStateData.data'` — **исправлено**:
  `containerItems` и `installedMods` в `ItemStateData` помечены `[NonSerialized]`;
  это runtime-данные, а не сохраняемое состояние.
- Модификации оружия дают числовые статы: `WeaponModData.statModifiers` (общий
  `StatModifier`: `StatType` + `Add`/`Multiply` + значение) складываются в
  `WeaponEffectAggregator` и влияют на `Damage`/`FireRate`/`Recoil`/`Accuracy`/
  `ReloadSpeed`. Визуальная сборка модов на `Socket_*` пока не сделана (см. ниже).
- Предметы-заглушки модов и разгрузки лежат в сцене в `WeaponMods_Placeholders`;
  после появления настоящих моделей их нужно заменить.
- `EventSystem` использует `StandaloneInputModule` (старый Input Manager). Если проект
  перейдёт на новый Input System — заменить на `InputSystemUIInputModule`, иначе UI не реагирует.
- Модель АК-47 пока в «едином Body» варианте: сокетов под моды (Stock/Grip/Muzzle/Scope
  и т.д.) нет. Для тарковской сборки нужна версия с отдельными деталями и
  `Socket_*`, после чего добавим визуальную сборку модов.
