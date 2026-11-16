# Rune Defense

MR Tower Defense для Meta Quest 3: настольное поле на реальном столе, управление руками.
Курсовая работа, РТУ МИРЭА, кафедра КБ-9.

## Быстрый старт

| Что | Где |
|---|---|
| Движок | Unity 6000.6.4f1 (`D:\UnityALL\6000.6.4f1\Editor\Unity.exe`) |
| Сцена | `Assets/_Project/Scenes/Bootstrap.unity` (собирается скриптом, руками не правится) |
| Сборка APK | `-executeMethod RuneDefense.Editor.BuildScript.BuildAndroid` → `Builds/RuneDefense.apk` |
| Проверка на устройстве | `docs/DEVICE_TEST.md` |

## Команды (PowerShell)

```powershell
$unity = "D:\UnityALL\6000.6.4f1\Editor\Unity.exe"
$proj  = "D:\Projects\Rune defence"
$log   = "C:\Users\aam85\AppData\Local\Temp\opencode\run.log"

# контент (префабы, материалы, ассеты данных)
& $unity -batchmode -projectPath $proj -executeMethod RuneDefense.Editor.ContentGenerator.GenerateAll -logFile $log

# сцена
& $unity -batchmode -projectPath $proj -executeMethod RuneDefense.Editor.SceneBuilder.BuildBootstrap -logFile $log

# прогон 8 волн с ботом + скриншоты в %TEMP%\opencode\shots
& $unity -batchmode -projectPath $proj -executeMethod RuneDefense.Editor.PlaytestRunner.Run -logFile $log

# APK
& $unity -batchmode -projectPath $proj -executeMethod RuneDefense.Editor.BuildScript.BuildAndroid -logFile $log
```

## Документация

- `docs/PROJECT.md` — рамки, статус.
- `docs/GAMEPLAY.md` — правила, цифры, руны.
- `docs/ARCHITECTURE.md` — классы, слои, правила производительности.
- `docs/TECH_SETUP.md` — настройки Unity, сборка.
- `docs/DEVICE_TEST.md` — чеклист первого запуска на Quest 3.
- `docs/TASKS.md` — план и прогресс.
- `docs/DECISIONS.md` — журнал решений и разбор инцидентов.
- `docs/RESEARCH_MR.md` — справка по Meta XR SDK 209 из исходников пакета.
- `AGENTS.md` — правила для агентов (в том числе про кодировку и concurrency).
