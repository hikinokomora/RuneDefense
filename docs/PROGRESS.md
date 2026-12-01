# Rune Defense — прогресс

Статусы: `done` — проверено доказательством; `partial` — часть сделана, остаток указан; `blocked` — нельзя
закрыть без внешнего условия. Логи и скриншоты прогонов: `%TEMP%\opencode\rune_runs\`,
`%TEMP%\opencode\rune_shots\`.

| Фаза | Задача | Статус | Доказательство | Осталось |
|---|---|---|---|---|
| 0 | Аудит фактического состояния | done | `docs/STATE_AUDIT.md`, `rune_shots/p0_start.png`, `p0_combat.png` | — |
| 0 | Доступ к редактору (Unity MCP) | done | ADR-015, `Logs/Editor.log`: `StdioBridgeHost started on port 6400` | — |
| 1 | N01 исключение `BoardView` при загрузке | done | консоль после загрузки сцены и Play Mode: 0 ошибок | — |
| 1 | N02 NRE `MrRig.Awake` в редакторе | done | консоль Play Mode: 0 ошибок | — |
| 1 | B06 пустые меши в префабах | done | генератор из FBX; `ContentValidator`: OK; кристалл виден на `rune_runs/L1_mixed_t30.png` | — |
| 1 | B01 размещение доски | partial | `SurfacePlacer` с режимами Surface/80 %/Manual/NoPermission, призрак-рамка; `rune_runs/L1_mixed_placement.png`; `desktop_input.log`: board placed by click | проверка на Quest (человек) |
| 1 | B02 доска не удаляет полку/HUD | done | Play Mode после старта и рестарта: дети Board `Shelf, Hud, ResultPanel, OnboardingHints, Geometry` | — |
| 1 | B03 подтверждение переносит всё поле | done (редактор) | `App` под `BoardAnchor`, Grid строится после размещения; `L1_mixed_start.png` | проверка на столе (человек) |
| 1 | B04 desktop-ввод | done | `rune_runs/desktop_input.log`: 11/11 PASS через события Input System | — |
| 1 | B05 честный исход прогона | done | `ScenarioRunner` в Play Mode; `rune_runs/L1_mixed.log`: `OUTCOME DEFEAT ... wave=3/8` | баланс — Фаза 3 |
| 1 | B07 instancing рук | done (редактор) | Play Mode: `DrawMeshInstanced OK`, `Runtime_Lit.mat enableInstancing=True` | отображение рук — на Quest |
| 1 | N05 правки Project Setup Tool в генераторе | done | `SceneBuilder`: passthrough в OVRManager, прозрачный фон камер рига | — |
| 1 | Нет `AudioListener` в сцене (APK без звука) | done | `SceneBuilder` добавляет listener на CenterEye и превью-камеру; предупреждение исчезло | — |
| 1 | Валидатор контента перед сборкой (I16, часть) | partial | `ContentValidator` + вызов в `BuildScript` | искусственная поломка — Фаза 4 |
| 2 | I01 перенос закреплён за рукой, потеря трекинга = отмена без списания | partial | `HandPlacer`: `_owner`, `TipOf()==null → CancelHold`; desktop-сценарий: отмена не списывает ману | проверка руками на Quest |
| 2 | I02 взаимоисключающие режимы, руна только по свежему щипку | partial | `RuneSummonGesture`: старт по фронту, блок при переносе/меню; отклик успех/провал (`RuneSummonBridge`) | распознавание — на Quest |
| 2 | I03 агрегация касаний кнопок | done (код) | `DiegeticButton`: один отклик на касание, повтор после выхода всех пальцев, дебаунс 0.4 с; `PokeInput` не жмёт рукой с фигуркой | касание пальцем — на Quest |
| 2 | I04 контроллеры | partial | `ControllerDriver` на `OVRInput`: луч, курок = щипок, A/B, вибрация | полный проход на Quest (человек) |
| 2 | I05 меню, пауза, уровни, результат | done | `desktop_input.log` 25/25 PASS; `eye_menu.png`, `eye_levels.png`, `eye_pause.png`, `L1_mixed_eye_end.png` | — |
| 2 | I06 кампания: выбор только открытых, завершение после 3-й карты | done (код) | `level cards follow saved unlocks`; `MenuPanel.HandleFinished`: «Кампания пройдена» | победа на 3-й карте — Фаза 3 |
| 2 | I07 обучение 5 шагов, пропуск, повтор | done | `desktop_input.log`: шаги 1→5 и «Дальше»; `eye_tutorial.png` | — |
| 2 | I08 атомарная постановка, блок после GameOver, подсветка слияния | done | `EvaluateDrop` до списания; `CanInteract` только в `Playing`; сценарий: drop on road returns | — |
| 2 | I09 настоящее слияние | done | сценарий: `shelf drop on same unit merges (level 2)`, `lifted unit moves to a free cell`; ADR-016 | — |
| 2 | Текст сквозь геометрию, шрифт без кириллицы на Android | done | шейдер `RuneDefense/WorldText`, `Resources/Fonts/UiFont.ttf` (Inter, OFL); `eye_menu.png` без просвечивания | — |
| 3 | I10 все порталы задействованы | done | `LevelValidator`: «portal N never spawns» — OK для 3 карт; таблицы волн в `ContentGenerator` (Spread по всем порталам) | — |
| 3 | I11 огонь: урон за тик и DPS | done | 6 урона / 0.5 с = 12 DPS на цель по площади (не 8 и не 32), радиус растёт с уровнем; ADR-019 | — |
| 3 | Роли юнитов (броня) | partial | `smart1`: только лучники, победа везде → броня; `smart4`: L1–L3 победа с огнём, големом и лучником (кристалл 40/74/66) | лёд не выбирает бот; L1 смягчён после smart4 — перепроверить |
| 3 | Эндлесс «Бесконечная осада» | partial (код) | `EndlessWaveGenerator`, `EndlessConfig` (HP ×1.12/волна, босс каждые 5), рекорд `rd_endless_best_wave`, карточка после кампании | прогон в Play Mode |
| 3 | Шлепок по врагу | partial (код) | `GameRuntime.TrySlap`, `SlapSettings` (15 маны, 2 с, босс 5 %); палец без щипка, кончик контроллера с вибрацией, ПКМ на ПК | прогон и проверка экономики |
| 3 | Поражение достижимо | partial | `L1_mixed`: DEFEAT на волне 3 (старый баланс) | повторить на текущих числах ленивым ботом |
| 3 | Эндлесс | done | `smart5_summary.log`: осада растёт, поражение на 10-й волне (отбито 9) | — |
| 3 | Шлепок | done | `desktop_input.log`: `slap kills a goblin for 15 mana` (ПКМ через виртуальную мышь) | палец/контроллер — на Quest |
| 3 | Поражение достижимо | done | `lazy_L0.log`: DEFEAT на 3-й волне (дешёвый юнит раз в 8 с) | — |
| 4 | I12 пул юнитов | done | `GameRuntime.PrewarmUnits`: 28 юнитов при старте, постановка без `Instantiate`; сценарий управления PASS | замер GC — дальше |
| 4 | Ресурсы при перезагрузке сцены | done | дефект: старый `RuntimeResources.OnDestroy` уничтожал материалы новой сцены (всё пурпурное, `smart5_L0_eye_start.png` до фикса); теперь владение посценное, общие кэши живут всё время приложения | — |
| 5 | Средневековая диорама поля | done | `BoardView`: земля, трава, мощёная дорога, стена с зубцами, башни с факелами, помост кристалла; 4 темы (`smart5_L*_eye_start.png`) | L3: мало клеток под постройку |
| 5 | Эффекты боя | done | `CombatFx`: стрелы по дуге, кольца огня/удара/мороза, вспышка попадания, кольца постановки/слияния/шлепка; юниты смотрят на цель (`fx_L0_eye_t45.png`) | — |
| 5 | Атмосфера passthrough | partial (код) | `PassthroughMood`: сумерки во время волны, теплее после победы, блеклость после поражения | проверка на Quest |
| 4 | I13 аллокации в бою | partial | `perf_L2.log`: 16.1 КБ/кадр в редакторе против базовой линии 14.8 КБ (`perf_base.log`, тот же уровень без бота) → вклад игры с ботом ≈ 1.4 КБ/кадр; горячие пути (тики, эффекты, HUD, кнопки) без аллокаций по коду | профайлер dev-сборки на Quest |
| 4 | Время кадра (редактор) | partial | главный поток 3.56 мс в среднем на L3 с 36 действиями бота (вместе с редактором) | OVR Metrics на Quest (чеклист `docs/BUILD.md` п. 19) |
| 4 | I16 валидатор останавливает сборку | done | искусственная поломка в памяти: портал вне сетки, юнит без префаба, пустой меш → 4 ошибки; после отката 0; `BuildScript` прерывается при ошибках | — |
| 5 | Полоски HP, камни уровня, пульс кристалла | done | `smart6_L2_eye_t120.png`: три камня над слитыми юнитами, красный кристалл на 10 HP | — |
| 6 | Звук | done | синтез: эмбиент 89 мс, эффекты 20 мс (ПК); пики ≤ 0.81, шов петли 0.014 при шаге 0.255; 15 событий, ограничитель повторов; приглушение на паузе и результате | громкость на Quest |
| 6 | Баланс после правок | done | `smart6`: L1 победа 50 HP, L3 победа 10 HP; `lazy_L0`: поражение | — |
| 1 | APK из текущего HEAD | done (сборка) | `docs/BUILD.md`: `146774e`, 58 015 788 Б | запуск на Quest по чеклисту |
| 1 | APK (старый) | partial | `docs/BUILD.md`: `efb37b9`, 57 727 560 Б, `result=Succeeded errors=0` | запуск на Quest по чеклисту `docs/BUILD.md` (человек) |
| 7 | Ещё 4 защитника с разными радиусами (копейщик 1.2, арбалетчик 2.6, катапульта 3.2, маг 2.4) | done | `ContentGenerator`, модели `Spearman/Crossbowman/Catapult/Mage.fbx` (`docs/art/miniatures-v2.png`); полка 8 фигурок (`eye_shelf.png`); ADR-022 | - |
| 7 | Метеориты мага, камни катапульты (удар с задержкой) | done | `Unit.TickMeteor`/`LandImpact`, `CombatFx` (хвост, метка, вспышка); `show13_L0_eye_meteor0.png`, `show13_L0_eye_meteorhit0.png` | - |
| 7 | Скрещивание (4 рецепта, `FusionBook`) | done | `desktop_input.log`: `fire totem on archer fuses into FireArcher`; `eye_fusion.png` | - |
| 7 | Круг радиуса при переносе и после постановки | done | `desktop_input.log`: `range circle shown at the target cell`; `eye_drag.png` | на Quest не проверено |
| 7 | Фигурка висит на щипке маятником | done (ПК) | `desktop_input.log`: hangs y 0.050, swings 55°, затухает до 1.4° за 2.5 с | руками на Quest не проверено |
| 7 | Стрелки маршрута между волнами | done | `desktop_input.log`: до 20 шевронов до волны, 0 во время волны; `eye_route.png` | - |
| 7 | Анимация удара по кристаллу | done | `CrystalView`: отдача, качание, осколки, взрыв; `show13_L0_eye_crystal1.png` | - |
| 7 | Свет: тёплое солнце, trilight ambient, световые пятна `RuneDefense/Glow` | done (редактор) | факелы, кристалл, порталы, удары (`show10_L0_eye_impact0.png`) | стоимость на Quest не замерена |
| 7 | Баланс после новых юнитов | partial | `smart10`: L1 победа 70 HP, L2 победа 77 HP, L3 поражение (бот берёт одних арбалетчиков); `classic10_L2`: L3 победа 55 HP старыми юнитами; `lazy10_L0`: поражение; арбалетчик 55/34/1.8 → 60/32/2.0 после `smart7` | бот завышает дальнобойных; живой плейтест |
| 7 | Индикация «можно улучшить» (`UpgradeHints`) | done | `desktop_input.log`: `upgrade chevron over the archer`, `carried archer highlights the archer as merge target`; `eye_upgrade_idle.png`, `eye_upgrade_target.png` | - |
| 8 | Живые миниатюры (`MiniatureMotion`) | done (редактор) | походки врагов, отдача юнитов, ликование; баг импортного поворота найден по снимку `juice1_L1_eye_t120.png` и исправлен (заодно перевёрнутый кристалл) | на Quest не смотрено |
| 8 | Смерть врага: осколки и капли маны (`DeathFx`) | done | `juice1_*` прогоны, снимки | - |
| 8 | Биомы поля и погода | done | лес/пустошь/цитадель: `juice1_L0_eye_finale.png`, `juice1_L1_eye_t120.png`, `juice1_L2_eye_finale.png` | стоимость частиц на Quest не замерена |
| 8 | Финалы: салют / гаснущие факелы | done | `juice1_L0_eye_finale.png` (салют), `juice1_L2_eye_finale.png` (факелы погасли) | - |
| 8 | Заклинания: метеор, лёд, цепная молния (ADR-023) | done (ПК) | `desktop_input.log`: key 8 ice cast, lightning hits (28 → 0), meteor dragged from the stand, cooldown refused; `eye_spell_ice.png`, `eye_spell_lightning.png`, `eye_spell_meteor.png` | щипок сферы рукой - на Quest |
| 8 | Драконий налёт (ADR-023) | done (ПК) | `desktop_input.log`: летит на 0.31 м, ПКМ-шлепок 320 → 275, пике, горят 2 клетки, сбит +47 маны; `eye_dragon.png`, `eye_dragon_dive.png`; `raid1`: 5 налётов за прогоны, L1 70 HP / L2 77 HP как до налётов | шлепок пальцем - на Quest |
| 9 | Шейдер «расписные миниатюры», роли-кольца, сборка доски, волна света, заголовки Ruslan Display (ADR-024) | done (редактор) | `eye_menu.png`, `eye_route.png`; A/B шейдера с URP Lit: кадр 4.0 / 3.5–4.6 мс, разницы нет | вид на Quest |
| 9 | Пергамент + ткань + рама | откачено | пользователь: цвета странные, текст нечитаем, подложку не надо; возвращены скрижали ADR-021 | - |
| 9 | MR: контактные тени на реальном столе (доска, фигурка в руке, дракон) | done (код) | шейдер `RuneDefense/ContactShadow` | видно только в passthrough - проверить на Quest |
| 9 | Открытие по картам, звёзды, таланты, сложность | done | `deep2`: L1 победа 40 HP (было 20 до +15 маны), L2 победа 35 HP с летучими мышами и развилкой | - |
| 9 | Летучая мышь, щитоносец, состав волны над порталами, развилка | done | `desktop_input.log` PASS: wave preview over portals (4); развилка - клавиша на L2 | развилку руками - на Quest |
| 9 | L3 боты | open | `deep2c` (старые 4 юнита) и `deep1` (умный) проигрывают на 3-й волне: бот берёт голема/арбалетчика против щитоносцев | живой плейтест L3 |
| 9 | Нагрузка в редакторе | open | скрипты 0.16 мс/кадр; кадр в бою 12–21 мс против 3.3 раньше, не шейдер и не подсказки (A/B) | OVR Metrics на Quest |
