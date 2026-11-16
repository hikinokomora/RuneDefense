# Rune Defense — техническая установка

## 1. Окружение

| Что | Значение |
|---|---|
| Редактор | Unity **6000.6.4f1** (`D:\UnityALL\6000.6.4f1\Editor\Unity.exe`) |
| Проект | `D:\Projects\Rune defence` (в пути есть пробел — всегда в кавычках) |
| Платформа | Android, Meta Quest 3 |
| Рендер | URP 17.6.0, Mobile RP asset |
| XR | OpenXR Plugin 1.18.0 + Meta XR SDK 209.0.0 (Core, Interaction, MRUK) |

Почему 6000.6.4f1, а не 6000.6.7f1: 6.6.7 установлен вручную в `C:\Program Files\Unity\Hub\Editor`
и не зарегистрирован в Unity Hub, поэтому Hub не может доустановить ему модули. 6.6.4f1
зарегистрирован в Hub (`D:\UnityALL`), модули ставятся из GUI/CLI. Версия 6000.6.4f1 > минимума
Meta SDK (`6000.0.66f2`).

## 2. Пакеты проекта

`Packages/manifest.json` — основное:

```json
"com.unity.xr.openxr": "1.18.0",
"com.meta.xr.sdk.core": "209.0.0",
"com.meta.xr.sdk.interaction": "209.0.0",
"com.meta.xr.mrutilitykit": "209.0.0"
```

Плюс scoped registry Meta:

```json
"scopedRegistries": [
  { "name": "Meta XR", "url": "https://npm.developer.oculus.com/", "scopes": ["com.meta.xr"] }
]
```

Пакеты Meta берутся напрямую из NPM-реестра Meta (не из Asset Store), поэтому установка
воспроизводима и не требует входа в аккаунт Unity. Агрегатор `com.meta.xr.sdk.all` в реестре
не публикуется — ставим модульные пакеты.

## 3. Недостающий модуль Android

В момент создания проекта **ни в одном** редакторе на машине не было Android Build Support.
Устанавливается один раз:

1. Unity Hub → Installs → `6000.6.4f1` → шестерёнка → **Add modules** →
   `Android Build Support` + `Android SDK & NDK Tools` + `OpenJDK` → Install (~3.3 ГБ загрузки).
2. Или CLI (Hub закрыт): 
   `"D:\UnityHUB\Unity Hub\Unity Hub.exe" -- --headless install-modules --version 6000.6.4f1 -m android --childModules`

Проверка: существует `D:\UnityALL\6000.6.4f1\Editor\Data\PlaybackEngines\AndroidPlayer`.

## 4. Настройки Unity (чеклист после импорта пакетов)

**XR Plug-in Management**
- [ ] Android tab → **OpenXR** включён (Oculus XR Plugin не используем — deprecated).
- [ ] OpenXR → Interaction Profiles: Oculus Touch, Meta Quest Touch Plus, Meta Quest Touch Pro.
- [ ] OpenXR Feature Groups → **Meta XR** включить.
- [ ] OpenXR Features: Hand Tracking (Required/Supported), Passthrough, Scene (для MRUK), Anchors.
- [ ] Render Mode: **Single Pass Instanced / Multi-view**.

**Player Settings (Android)**
- [ ] Scripting Backend **IL2CPP**, Target Architectures **ARM64 only**.
- [ ] Minimum API Level **32**, Target API **34+**.
- [ ] Graphics APIs: **Vulkan** (fallback GLES3 допустим, если Vulkan даст артефакты).
- [ ] Internet Access: Auto (не требуется), но оставить как есть.
- [ ] Package name: `ru.mirea.runedefense`.
- [ ] Orientation: Landscape Left (значения не важны для VR, но фиксируем).

**URP**
- [ ] GraphicsSettings/QualitySettings → `Assets/Settings/Mobile_RPAsset.asset` (не PC_RPAsset).
- [ ] MSAA 4x, HDR off, Shadows off, Render Scale 1.0, Depth Texture **on** (нужна для occlusion).
- [ ] SRP Batcher on, GPU instancing on в материалах.

**Meta XR**
- [ ] Meta → Tools → **Project Setup Tool** → Fix All (required), затем проверить, что не осталось
  required-ошибок. Все правки, которые он делает, фиксировать в `DECISIONS.md`.

## 5. Сборка и установка на гарнитуру

```powershell
# сборка APK (headless)
& "D:\UnityALL\6000.6.4f1\Editor\Unity.exe" -batchmode -quit `
  -projectPath "D:\Projects\Rune defence" `
  -executeMethod RuneDefense.Editor.BuildScript.BuildAndroid `
  -logFile "C:\Users\aam85\AppData\Local\Temp\opencode\build.log"

# установка
adb install -r "Builds\RuneDefense.apk"

# лог с устройства
adb logcat -s Unity ActivityManager
```

Путь к adb: `<Editor>/Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb.exe`
(после установки модуля). Гарнитура: Developer Mode включён, USB-кабель, `adb devices` должен
показать устройство.

## 6. Проверка импорта/компиляции без GUI

```powershell
& "D:\UnityALL\6000.6.4f1\Editor\Unity.exe" -batchmode -quit `
  -projectPath "D:\Projects\Rune defence" `
  -logFile "C:\Users\aam85\AppData\Local\Temp\opencode\check.log"
```

Смотреть в логе: `error CS`, `Scripts have compiler errors`, `Failed to resolve`.

## 7. Устройство и тест

- Quest 3 доступен только в вузе → тяжёлые проверки на железе планировать заранее
  (не чаще 1–2 раз в неделю), локально — Editor + тестовый режим без гарнитуры.
- Для быстрой итерации в Editor: `DebugKeyboardInput` (WASD + мышь + клавиши 1–4 вместо рун).
- Опционально: пакет **Meta XR Simulator** (`com.meta.xr.simulator`) для эмуляции рук в Editor.

## 8. Git

```powershell
git init
git add .
git commit -m "chore: initial Unity 6.6 URP project with XR and Meta packages"
```

`.gitignore` — стандартный Unity (Library/, Temp/, Logs/, UserSettings/, Builds/, *.csproj).
Ветки: работа в `main`, крупные эксперименты — в ветках `feat/*`.
