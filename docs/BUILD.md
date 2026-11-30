# Rune Defense — сборки

## Журнал

| Дата | Коммит | Файл | Размер, Б | SHA-256 | Лог |
|---|---|---|---|---|---|
| 01.12.2026 02:43 | `efb37b9` | `Builds/RuneDefense.apk` | 57 727 560 | `64F84D9628BA46CE91F1747467CD4876CC51ED2B50B9E7141341C9962426372F` | `Logs/Editor.log`: `[Build] result=Succeeded errors=0 warnings=4 time=00:03:35`, `[ContentValidator] OK` |

Предыдущий APK (16.11.2026, 57 649 472 Б) собран до `a6de691` и устарел.

## Как собрать

Из открытого редактора: меню **Rune Defense → Build Android APK**. Без редактора:

```powershell
& "D:\UnityALL\6000.6.4f1\Editor\Unity.exe" -batchmode -quit `
  -projectPath "D:\Projects\Rune defence" `
  -executeMethod RuneDefense.Editor.BuildScript.BuildAndroid `
  -logFile "$env:TEMP\opencode\build.log"
```

Перед сборкой `BuildScript` вызывает `ContentValidator`; при любой ошибке контента сборка прерывается
(код выхода 5).

## Проверка запуска на Quest 3 (после Фазы 1)

```powershell
$adb = "D:\UnityALL\6000.6.4f1\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe"
& $adb install -r "D:\Projects\Rune defence\Builds\RuneDefense.apk"
& $adb logcat -c
& $adb logcat -s Unity:V > "$env:TEMP\opencode\quest_run.log"
```

| # | Действие | Ожидание |
|---|---|---|
| 1 | Запустить приложение, разрешить доступ к пространству | Passthrough, перед вами рамка доски с подписью |
| 2 | Посмотреть на стол | Рамка ложится на стол, зелёная, «Стол найден» (маленький стол — жёлтая, «80 %») |
| 3 | Посмотреть в сторону от стола | Рамка оранжевая, стоит перед вами |
| 4 | Сжать большой и указательный пальцы на ~0.4 с | Доска встаёт на место рамки, полка с фигурками у ближнего края, кристалл в центре |
| 5 | Отказать в разрешении при первом запуске (переустановка) | Рамка оранжевая, «Нет доступа к пространству — доска перед вами», игра ставится |
| 6 | Пошевелить руками | Проволочные руки видны, при уходе руки из поля зрения исчезают |
| 7 | Кнопка «ЗАНОВО» | Доска остаётся на месте без повторной установки |

В логе не должно быть `Exception`. Если доска не появилась — прислать `quest_run.log`.
