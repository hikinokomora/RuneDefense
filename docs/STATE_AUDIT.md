# Rune Defense — аудит фактического состояния (Фаза 0)

Дата: 01.12.2026. Ветка `claude/polish`, база — коммит `7498d4f` (зафиксированная незавершённая работа от 22.11
поверх `a6de691`). Проверка: чтение кода, Play Mode в открытом редакторе через Unity MCP, чтение
`Logs/Editor.log`, сверка ассетов через `execute_code`. Скриншоты: `%TEMP%\opencode\rune_shots\p0_start.png`,
`p0_combat.png`.

## 1. Окружение

| Факт | Значение | Источник |
|---|---|---|
| Unity | 6000.6.4f1, GUI-редактор открыт пользователем (PID 13532) | `Get-CimInstance Win32_Process` |
| Unity MCP | отсутствовал; добавлен `com.coplaydev.unity-mcp#main` (v10.3.0) по согласованию | `Packages/manifest.json`, ADR-015 |
| Компиляция | без ошибок, 1 warning `CS0414 GameRuntime.debugInputEnabled` | MCP `read_console` |
| Input | `activeInputHandler: 1` (только Input System); legacy `Input.*` в коде не найден | `ProjectSettings.asset`, grep |
| URP | HDR off, MSAA 4, shadows off, SRP Batcher on, depth texture off | `Mobile_RPAsset.asset` |
| APK | 57 649 472 Б, 16.11.2026 22:09 — старше HEAD `a6de691` (23:37) и всей работы 22.11 | `Builds/RuneDefense.apk` |
| Незакоммиченное до аудита | 21 изменённый файл + FBX-миниатюры, `Tools/*.py`, `ROADMAP_REVIEW.md` | `git status` |

Работа 22.11 сделана скриптами-патчами `Tools/upgrade_runtime.py` и `Tools/upgrade_presentation.py`: код
поменян, но **генераторы не перезапускались** — сцена и префабы остались старыми.

## 2. Статус дефектов аудита 22.11

`confirmed` — дефект есть сейчас; `code-fixed` — исправлено в коде, но не доказано в рабочей сцене/APK;
`fixed` — исправлено и подтверждено; `stale` — формулировка устарела.

| ID | Статус | Факт |
|---|---|---|
| B01 | confirmed | В сцене `SurfacePlacer`: `aimSource/ghost/leftHand/rightHand: {fileID: 0}` (`Bootstrap.unity:1359–1366`). `SceneBuilder.cs:123–133` их уже назначает, но сцена не пересобрана. Состояний «нет разрешения / мало места» нет (`SurfacePlacer.cs:100–133`). |
| B02 | fixed + регрессия | Play Mode: дети Board после старта — `Shelf, Hud, ResultPanel, OnboardingHints, Geometry`. Новая ошибка: `BoardView.cs:38` создаёт `MaterialPropertyBlock` в инициализаторе поля → `UnityException: CreateImpl is not allowed...` при загрузке сцены (`Logs/Editor.log:373`). |
| B03 | code-fixed | `SurfacePlacer.cs:183–185` переносит `App` в якорь с нулевой локальной позой; Grid строится после `BoardPlaced` (`GameRuntime.cs:70–75`). Не проверено. Призрак ставится на `hit + 0.015` (`SurfacePlacer.cs:149`), а доска уходит плитой на 1.5 см в стол. |
| B04 | code-fixed | Один desktop-драйвер на Input System (`DesktopHandDriver.cs`), отключён на Android (`:18`). Плоскость курсора +0.08 м, `HandPlacer.Resolve` проецирует в +0.004 (`HandPlacer.cs:112–116`) — согласовано. В сцене у драйвера `runtime: {fileID: 0}` (`Bootstrap.unity:697`) → ранний return, мышь сейчас не работает. |
| B05 | code-fixed | `PlaytestRunner.cs:116,125` различает VICTORY/DEFEAT/TIMEOUT, `VerificationMode` не пишет сейвы. Но раннер по-прежнему edit-mode симуляция `TickSession` — нарушает правило «только Play Mode». |
| B06 | confirmed | Пустые `m_Mesh: {fileID: 0}`: `Crystal.prefab:43,181,271`, `Archer.prefab:273`, `FireTotem.prefab:43`, `FrostSpirit.prefab:452`. Play Mode: у кристалла меши `Gem/GemSmall/GemSmall2 = NULL`, виден только цилиндр. Генератор уже переключён на FBX (`ContentGenerator.cs:184,196,209`), но не перезапускался. |
| B07 | code-fixed, риск | `MaterialLibrary.cs:22` включает instancing у клонов, линии в локальных координатах (`HandWireVisual.cs:168–169`), скрытие при потере трекинга (`:53–55`). Риск: базовый `Runtime_Lit.mat:17` `m_EnableInstancingVariants: 0` → instancing-вариант шейдера может быть вырезан из APK. |
| I01 | code-fixed | `HandPlacer` хранит `_owner`, вторая рука игнорируется, потеря трекинга = `CancelHold` без списания (`HandPlacer.cs:59–63,77`). |
| I02 | code-fixed частично | Руна блокируется при переносе и вне игры, требует кончик пальца ≥16 см над доской (`RuneSummonGesture.cs:68,100`). Нет отклика успех/провал: `RuneRejected` ни на что не подписан. |
| I03 | code-fixed | Агрегация касаний по кадру `_contactFrame`, повтор после выхода (`DiegeticButton.cs:25–37`). |
| I04 | confirmed | `ControllerDriver.cs` написан, но в сцене отсутствует (сцена не пересобрана). Размещение доски — только взгляд + trigger. |
| I05 | confirmed | Нет меню и карточек уровней. Скриншот `p0_start.png`: подписи HUD, кнопок и полки перекрываются и нечитаемы. |
| I06 | code-fixed частично | `RestartLevel` проверяет открытые уровни (`GameRuntime.cs:54`); экрана завершения кампании нет. |
| I07 | confirmed | `OnboardingHints` только пульсирует полкой. |
| I08 | code-fixed | Проверка префаба/лимита до списания (`GameRuntime.cs:217–219`); `CanInteract` блокирует после GameOver; подсветка учитывает улучшение (`HandPlacer.cs:128–130`). |
| I09 | confirmed | Улучшение = покупка той же фигурки с полки. `Unit.TryMerge` не вызывается. |
| I10 | confirmed | Все уровни: в волнах только `portalIndex 0,1` (сверка ассетов). Доля призраков L3: 22/142 = 15 %. |
| I11 | частично | Огонь 8 урона / 0.25 с = 32 DPS (ассет). Радиус AoE теперь от уровня (`Unit.cs:164`), таргетинг по остатку маршрута (`EnemyRegistry.cs:60`). |
| I12 | частично | `Prewarm` накапливает (`Spawner.cs:68–77`). Юниты создаются `Instantiate` в бою (`GameRuntime.cs:231`); лимит врагов не ограничен. |
| I13 | частично | Буферы `HandWireVisual`/`BoardView` переиспользуются, HUD обновляется по изменению. `WorldUi.Button` создаёт отдельный материал на каждую кнопку (`WorldUi.cs:33`). |
| I14 | stale | `RotatePlaced/ResetPlacement` ни к чему не подключены. Ограничение остаётся: не подключать без согласования координат. |
| I15 | code-fixed | `RuntimeResources` уничтожает материалы и клипы; `GameRuntime.OnDestroy` → `Context.Dispose`. Не измерено. |
| I16 | confirmed | Валидатор принимает длинные сегменты, но `BuildScript` его не вызывает. |

## 3. Новые дефекты

| ID | Факт |
|---|---|
| N01 | `BoardView.cs:38`: `MaterialPropertyBlock` в инициализаторе поля → исключение при загрузке сцены. |
| N02 | `MrRig.cs:53`: `NullReferenceException` на `OVRManager.instance` в редакторе (XR выключен `XrRigGate`). |
| N03 | HUD нечитаем: заголовок, «УРОВЕНЬ N/ЗАКРЫТО», подписи полки и кнопок лежат друг на друге (`DiegeticHud.cs:31–55`). |
| N04 | До нажатия «ВОЛНА» `HasStarted=false`, сессия не тикает: нет пассивной маны, HUD показывает застывшие «15 с». |
| N05 | Meta Project Setup Tool сам правит сцену (passthrough в OVRManager, прозрачный фон камеры рига) — этого нет в `SceneBuilder`, пересборка потеряет. |
| N06 | `OnApplicationPause` ставит игру на паузу при потере фокуса редактора; для тестов нужен `runInBackground`. |
| N07 | UI на `TextMesh` + `LegacyRuntime.ttf`, документы заявляют TMP. |
| N08 | Враги в Play Mode — старые капсулы из `ModelFactory`; FBX-миниатюры (`Art/Models/Miniatures`) лежат, но в префабах не используются. |

## 4. Фактический баланс (ассеты)

| Юнит | Мана | Урон | Радиус | Интервал | Тип |
|---|---|---|---|---|---|
| Лучник | 30 | 14 | 1.6 | 1.0 с | одиночный |
| Ледяной дух | 45 | — | 1.3 | 0.5 с | замедление 45 % |
| Огненный тотем | 60 | 8 | 1.0 | 0.25 с (32 DPS) | AoE |
| Каменный голем | 80 | 35 | 1.4 | 1.6 с | одиночный |

| Враг | HP | Скорость, кл/с | Урон кристаллу | Награда | Иммунитет к замедлению |
|---|---|---|---|---|---|
| Гоблин | 55 | 0.6 | 5 | 5 | нет |
| Орк | 160 | 0.4 | 10 | 10 | нет |
| Призрак | 70 | 0.85 | 8 | 7 | да |
| Тролль | 700 | 0.35 | 30 | 50 | нет |

| Уровень | Старт | Пассив | Порталы | Задействовано | Врагов | Призраков |
|---|---|---|---|---|---|---|
| Лесная застава | 100 | 1.0/с | 2 | 0,1 | 109 | 16 |
| Пепельная пустошь | 120 | 1.15/с | 3 | 0,1 | 123 | 16 |
| Ледяная цитадель | 140 | 1.3/с | 4 | 0,1 | 142 | 22 |

## 5. Расхождения документов с кодом

| Документ | Пишет | Факт |
|---|---|---|
| GAMEPLAY §5 | цены 40/60/80/100, урон лучника 12 | 30/45/60/80, урон 14 |
| GAMEPLAY §6 | старт 60, пассив 0.6 | 100/1.0, 120/1.15, 140/1.3 |
| GAMEPLAY §4 | гоблин 60 HP, скорости в см/с, награды 6/12/8/60 | 55 HP, клетки/с, награды 5/10/7/50 |
| GAMEPLAY §5 | огонь 8 DPS | 32 DPS |
| GAMEPLAY §5 | слияние двух юнитов | покупка улучшения с полки |
| GAMEPLAY §2 | кристалл 4×4 (текст) / 2×2 (схема) | одна центральная клетка |
| GAMEPLAY §9 | онбординг призрачными руками 40 с | пульс полки |
| ARCHITECTURE §2,7 | 4 asmdef, `Main.unity` аддитивно | asmdef нет, одна сцена `Bootstrap` |
| ARCHITECTURE §4 | spatial hash, `UpdateTicker`, `PlacementService`, `DamageResolver`, `Projectile` | линейный `EnemyRegistry`, тик в `GameRuntime`, остальных классов нет |
| ARCHITECTURE §4 UI | TMP, `ManaStones`, `WaveBillboard` | `TextMesh`, всё в `DiegeticHud` |
| TASKS неделя 1 | depth texture on | off |
| TASKS неделя 4 | `[x]` гейт 72 FPS, финальный APK | не измерялось; APK старый |
| PROJECT | `[x]` первый запуск на устройстве | не подтверждён |
| ART_BRIEF / GAMEPLAY §11 | Blender/Meshy | `ModelFactory` в префабах; Blender-миниатюры есть, но не подключены |

## 6. Инвентаризация систем

| Система | Состояние |
|---|---|
| `GameContext`, `BoardGrid`, `PathRoute`, `EnemyRegistry`, `WaveController`, `EconomyService` | работают в Play Mode (волна 1 стартовала, враги идут, лучники стреляют) |
| `GameRuntime` | работает; есть пауза, рестарт, VerificationMode; неиспользуемое поле `debugInputEnabled` |
| `SaveService` | работает; ключи `rd_unlocked_levels`, `rd_best_crystal_hp`, `rd_selected_level`; рекорд один на все уровни |
| `HandPlacer`, `RuneSummonGesture`, `HandWireVisual` | код обновлён, проверка только на устройстве |
| `SurfacePlacer` | в сцене нерабочий (B01) |
| `DesktopHandDriver` | в сцене нерабочий (`runtime` = null) |
| `ControllerDriver` | в сцене отсутствует |
| `DiegeticHud`, `ResultPanel`, `WorldUi` | работают, но нечитаемы (N03) |
| `OnboardingHints` | заглушка (пульс) |
| `AudioDirector`, `FxPool` | работают; 8 клипов, 24 куба-вспышки |
| `ModelFactory` | фактически мёртв после переключения на `MiniatureAssets`, но его меши ещё в префабах |
| `SceneBuilder`, `ContentGenerator` | код новее ассетов; не перезапускались |
| `BuildScript` | без валидации контента |
| `PlaytestRunner` | edit-mode симуляция — заменить на Play Mode |

## 7. План Фазы 1

1. N01, N02 — убрать исключения при загрузке.
2. B06 — перегенерировать контент из FBX, сохранять процедурные меши, проверка пустых `MeshFilter` в генераторе.
3. B01/B03 — `SurfacePlacer`: состояния поиска, ручной установки и отказа в разрешении; призрак-доска;
   посадка плиты на поверхность; desktop-эмуляция размещения мышью для проверки в редакторе.
4. N05 — внести правки Project Setup Tool в `SceneBuilder`; пересобрать сцену; 0 пустых ссылок.
5. B04 — проверить мышью настоящий Play Mode: захват, перенос, отмена вне поля, кнопки.
6. B05 — Play Mode-раннер сценария (без edit-mode тиков), исход и длительность в логе.
7. B07 — instancing на базовом материале, проверка варианта в сборке.
8. APK из текущего HEAD, `docs/BUILD.md`, инструкция запуска.
