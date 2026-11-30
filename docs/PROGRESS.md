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
| 1 | APK из текущего HEAD | partial | `docs/BUILD.md`: `efb37b9`, 57 727 560 Б, `result=Succeeded errors=0` | запуск на Quest по чеклисту `docs/BUILD.md` (человек) |
