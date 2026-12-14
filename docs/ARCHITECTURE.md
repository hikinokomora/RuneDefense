# Rune Defense — архитектура

## 1. Принципы

1. **Геймплей не знает про MR.** `Gameplay` — чистая логика на `UnityEngine`, без ссылок на Meta SDK.
2. **Нет физической симуляции в геймплее.** Никаких Rigidbody у врагов/юнитов: движение по
   предвычисленным путям, попадания — через пространственный хэш. Коллайдеры есть только там,
   где нужны рукам (фигурки на полке, ячейки доски, кнопки).
3. **Всё, что создаётся в рантайме, — из пула.** Враги, снаряды, эффекты, фигурки.
4. **72 FPS — бюджет, а не пожелание.** Любая фича, ломающая бюджет, режется или упрощается.
5. **Один источник данных — ScriptableObject.** Юниты, враги, волны, уровни правятся в инспекторе
   и не требуют пересборки кода.

## 2. Сборки (asmdef)

| Сборка | Содержимое | Зависимости |
|---|---|---|
| `RuneDefense.Gameplay` | данные, сервисы, логика боя, волны, экономика, сохранения | `UnityEngine.*`, без Meta |
| `RuneDefense.MR` | риг, passthrough, определение поверхности, руки, размещение доски | `RuneDefense.Gameplay`, Meta XR Core/Interaction/MRUK |
| `RuneDefense.UI` | диегетический UI, экраны результата, подсказки | `RuneDefense.Gameplay`, TMP |
| `RuneDefense.Editor` | билд-скрипты, валидаторы, генераторы контента | все + `UnityEditor` |

Правило: `Gameplay` не должен компилироваться без Meta — это проверяется тем, что сборка
не ссылается на пакеты Meta вообще.

## 3. Структура папок

```
Assets/
  _Project/
    Scenes/            Bootstrap.unity, Main.unity
    Scripts/
      Gameplay/        Core/, Data/, Combat/, Waves/, Economy/, Save/
      MR/              Rig/, Placement/, Hands/, Input/
      UI/              Board/, Screens/, Hints/
      Editor/          BuildScript.cs, ContentValidator.cs
    Prefabs/
      Board/           Board.prefab, Cell.prefab, Crystal.prefab, Portal.prefab, PathLine.prefab
      Units/           Archer.prefab, FrostSpirit.prefab, FireTotem.prefab, StoneGolem.prefab
      Enemies/         Goblin.prefab, Orc.prefab, Wraith.prefab, Troll.prefab
      FX/              Hit.prefab, Death.prefab, SummonRune.prefab
      MR/              HandRig.prefab, PlacementGhost.prefab
    Data/              UnitDefinition/*.asset, EnemyDefinition/*.asset, WaveSet/*.asset, LevelConfig/*.asset
    Art/               Models/, Materials/, Textures/, Fonts/
    Audio/             SFX/, Music/
    Settings/          URP assets, volume profiles
  ThirdParty/
```

## 4. Ключевые типы

### Данные (`Gameplay/Data`)
- `UnitDefinition` : ScriptableObject — имя (ru), мана, урон, радиус, темп, тип атаки, префаб, иконка.
- `EnemyDefinition` : HP, скорость, урон кристаллу, награда маны, флаги (`ignoresSlow`), префаб.
- `WaveDefinition` — список `SpawnGroup { enemy, count, interval, portalIndex, delay }`.
- `LevelConfig` — размер сетки, список маршрутов (порталы → кристалл), набор волн, стартовая мана,
  множители сложности.
- `GameSettings` — глобальные константы (тик логики, лимиты).

### Ядро (`Gameplay/Core`)
- `GameContext` — контейнер сервисов, создаётся в `Bootstrap`, живёт всю сессию.
  Сознательно без DI-контейнера: ручной composition root.
- `BoardGrid` — сетка 7×7: `Cell { index, worldPos, state: Free|Path|Occupied|Blocked, unit }`.
  Отвечает за валидацию постановки и поиск ближайшей валидной ячейки.
- `PathRoute` — предвычисленная полилиния (Catmull-Rom → сегменты) с накопленными длинами,
  метод `Vector3 Evaluate(float distance)` и `float Length`.
- `EnemyRegistry` — активные враги + пространственный хэш по ячейкам; запросы
  `IReadOnlyList<Enemy> QueryRadius(Vector3 center, float radius)`, без аллокаций (переиспользуемые буферы).
- `UpdateTicker` — единый `Update`-цикл, который раздаёт тики подписчикам (меньше вызовов движка).

### Бой (`Gameplay/Combat`)
- `Enemy` — pooled MonoBehaviour: `hp`, `routeDistance`, ссылка на `PathRoute`, статусы (slow, burn).
  `Tick(dt)` двигает по маршруту, не использует NavMesh и физику.
- `Unit` — pooled MonoBehaviour: цель из `EnemyRegistry` (прогресс-первый выбор), кулдаун, атака.
- `UnitStats` — вычисляемые характеристики с учётом уровня слияния (×1.6 урон, +10% радиус).
- `SlowAura`, `BurnAura` — компоненты-ауры, применяют статусы без аллокаций.
- `DamageResolver` — статический расчёт урона/статусов.
- `Projectile` — визуал полёта (пул), урон применяется мгновенно при выстреле
  (кроме огня — тик раз в 0.25 с).

### Волны и экономика (`Gameplay/Waves`, `Gameplay/Economy`)
- `WaveController` — машина состояний `Preparation → Combat → Completed`, спавн по `SpawnGroup`,
  ускорение по кнопке, награда за досрочный старт.
- `Spawner` — пул + расписание, без `Instantiate` в бою.
- `EconomyService` — мана, пассивный приток, начисления, событие `OnManaChanged`.
- `Crystal` — HP, урон, события, экран поражения.

### Сохранения (`Gameplay/Save`)
- `SaveService` — `PlayerPrefs` + JSON: открытые уровни, рекорды, флаг онбординга.
  Абстракция `ISaveStorage`, чтобы потом заменить на файл.

### MR (`MR/`)
- `MrRig` — `OVRCameraRig` + `OVRPassthroughLayer` (Underlay), включение Scene/Hands в `OVRManager`.
- `SurfacePlacer` ищет горизонтальную поверхность через MRUK, отдельно проверяет площадь и хранит
  рамку до подтверждения. `ApplyGrip` принимает мировые координаты щипков. Смена числа рук
  заново задаёт исходную позу. При подтверждении создаётся новый корень доски, при доступном
  отслеживании поверхности используется `OVRSpatialAnchor`. Для уже идущей партии
  `GameRuntime.RepositionBoard` переносит сетку, маршруты и состояние боя без смены сцены.
- `SceneBuilder.SetupHand` задаёт стороны `OVRHand` и типы `OVRSkeleton`. Для костей используется
  OVR Hand Skeleton. `HandWireVisual` подсвечивает кисти, `PokeInput` передаёт касания кнопкам.
- `HandPlacer` обрабатывает две руки в фиксированном порядке. Сериализованный компонент отвечает
  за правую руку, контроллер и мышь. Левый экземпляр создаётся в `Start` и обновляется из основного.
  У них раздельные модели, инерция, таймеры потери трекинга и слоты подсветки в `BoardView`.
- `RuneSummonGesture` распознаёт траекторию правого указательного пальца через `UnistrokeRecognizer`.
  `RuneSummonBridge` передаёт результат в `HandPlacer`. На левой ладони открывается `WristMenu`.
- Масштаб, сглаживание и интервалы настраиваются в `Assets/Resources/RuneInteraction.asset`.

### UI (`UI/`)
- Диегетический: `ManaStones`, `WaveBillboard`, `CrystalGauge`, `ResultScreen`, `HintGhostHands`.
- Текст — TMP, обновление только по событиям.

## 5. Поток данных

```
Bootstrap: GameContext (services) → MR placement → LevelConfig chosen
   ↓
Main: BoardGrid built from LevelConfig → WaveController starts
   ↓  руки
BoardInteraction → PlacementService → BoardGrid (валидация) → Unit spawned (pool) → Economy spends mana
   ↓  тик
UpdateTicker → Enemy.Tick → EnemyRegistry → Unit.Tick (targeting) → damage → death → Economy reward
   ↓
Crystal HP → ResultScreen → SaveService
```

## 6. Производительность (жёсткие правила)

- Цель 72 FPS, запас: рендер ≤ 9 мс, скрипты ≤ 4 мс, GC ≈ 0 Б/кадр в бою.
- URP: Mobile RP asset, MSAA 4x, без realtime shadows (blob-декали под объектами),
  без постобработки кроме опционального Bloom; HDR off; resolution scale 1.0.
- Модели без скиннинга: анимация — трансформами (покачивание, повороты) + партиклы. Это главный
  источник экономии: нет SkinnedMeshRenderer.
- Лимиты: врагов одновременно ≤ 40, юнитов ≤ 28, снарядов ≤ 64, партиклов ≤ 8 систем.
- Материалы: один материал на тип, GPU instancing on, SRP Batcher on.
- Никаких `foreach` по интерфейсам в горячем цикле, никаких LINQ в `Tick`, никаких строк в кадре.
- Текст/UI не перестраивается каждый кадр (только по событию).
- Профилировать на устройстве: `adb shell dumpsys gfxinfo`, OVR Metrics Tool.

## 7. Сцены

- `Bootstrap.unity` — сервисы, риг, руки, размещение доски, роутер сцен. Долгоживущая.
- `Main.unity` — загружается аддитивно после подтверждения доски: доска, FX, UI.
- Между уровнями `Main` перезагружается (`SceneManager.LoadScene`), `Bootstrap` остаётся.

## 8. Тестовый режим без гарнитуры

- `DebugKeyboardInput` (только в редакторе/дев-билде): WASD-камера, клик мышью = poke,
  клавиши 1–4 = руны. Позволяет гонять геймплей в Editor без рук.
- `Meta XR Simulator` — если понадобится, подключается отдельным пакетом (не обязателен).
