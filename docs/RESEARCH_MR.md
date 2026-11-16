# MR / руки / якоря: справка по исходникам установленных пакетов

Все факты — из `D:\Projects\Rune defence\Library\PackageCache\`. Сокращения путей:
`CORE` = `com.meta.xr.sdk.core@0a6ebbc97c87`, `MRUK` = `com.meta.xr.mrutilitykit@13d1c5253cd5`,
`ISDK` = `com.meta.xr.sdk.interaction@3e56b37a21fc`, `HANDS` = `com.unity.xr.hands@aec06f9cdb0b`,
`OXR` = `com.unity.xr.openxr@b5b77b4027be`.

Версии: core 209.0.0, mrutilitykit 209.0.0, sdks.interaction 209.0.0 («Meta XR Interaction SDK Essentials»), xr.hands 1.9.0, xr.openxr 1.18.0. Пакета `com.meta.xr.sdk.interaction.ovr` в PackageCache нет.

## 1. Environment raycast без Space Setup

Класс: `Meta.XR.EnvironmentRaycastManager` (MonoBehaviour, один на сцену) — `MRUK/Core/Scripts/EnvironmentRaycastManager.cs:36`.

| Член | Строка |
|---|---|
| `bool Raycast(Ray ray, out EnvironmentRaycastHit hit, float maxDistance = 100f)` | :203 |
| `bool PlaceBox(Ray ray, Vector3 boxSize, Vector3 upwards, out EnvironmentRaycastHit hit)` | :263 |
| `bool CheckBox(Vector3 center, Vector3 halfExtents, Quaternion orientation)` | :285 |
| `static bool IsSupported` | :187 |
| `Transform CustomTrackingSpace` (переопределить tracking space) | :311 |
| `struct EnvironmentRaycastHit { status, point, normal, normalConfidence }` | :481 |
| `enum EnvironmentRaycastHitStatus` | :496 |

`EnvironmentRaycastHitStatus`: `Hit`, `HitPointOccluded`, `NotReady`, `HitPointOutsideOfCameraFrustum`, `RayOccluded`, `NoHit`, `NotSupported`. `Raycast`/`PlaceBox` возвращают `true` только при `Hit`; «поверхность не найдена» = `false` + `hit.status` (обычно `NoHit`), «ещё не готово» = `NotReady`.

Путь по умолчанию — нативный depth-рейкастер MRUK (`EnvironmentRaycastProviderMeta`, :322), т.е. **Scene API не используется**: комната может быть не размечена.
- поддержка: `OVRPlugin.GetEnvironmentRaycastSupported` (:332), требование «Quest 3 or newer» (:157);
- готовность: `MRUKNativeFuncs.EnvironmentRaycasterStatus() == Ready` (:330), хэндл создаётся асинхронно (`CreateEnvironmentRaycaster`, :371) → первые кадры `NotReady`;
- право: `Permission.HasUserAuthorizedPermission(OVRPermissionsRequester.ScenePermission)` (:342) = `com.oculus.permission.USE_SCENE` (`CORE/Scripts/OVRPermissionsRequester.cs:97`); без права ждёт в корутине (:360);
- нативный контекст MRUK поднимается сам: `[RuntimeInitializeOnLoadMethod(BeforeSplashScreen)]` в `MRUK/MRUK.Shared.cs:56`, компонент `MRUK` не обязателен.

Ветка через `EnvironmentDepthManager` (`EnvironmentRaycastProviderDepthManager`, :115) включается только дефайном `META_USE_DEPTH_MANAGER_RAYCASTING` (:44), который в PackageCache нигде не определён → в этом проекте активна нативная ветка.

Чего нет: `EnvironmentRayCastSample` — не найдено; `MRUK.Instance.Raycast` — не существует (`MRUK.cs` методов Raycast не имеет). Есть `MRUKRoom.Raycast(...)` (`MRUK/MRUKRoom.cs:672,702,716,729`), `RaycastAll` (:645), `GetBestPoseFromRaycast` (:758), `MRUKAnchor.Raycast` (`MRUK/MRUKAnchor.cs:263`) — все требуют загруженной комнаты, т.е. Space Setup.

Признак «пользователь не проходил Space Setup»: `MRUK.LoadSceneFromDevice()` → `MRUK.LoadDeviceResult.NoRoomsFound = 2` («User did not go through space setup», `MRUK/MRUK.cs:115-135`); отдельно `MRUK.HasSceneModel()` (:458).

```csharp
var erm = GetComponent<EnvironmentRaycastManager>();          // один на сцену
if (!EnvironmentRaycastManager.IsSupported) return;            // Quest 3+, XR-сессия
var ray = new Ray(source.position, source.forward);
if (erm.PlaceBox(ray, new Vector3(0.3f, 0.3f, 0.3f), Vector3.up, out var hit))
    transform.SetPositionAndRotation(hit.point, Quaternion.LookRotation(hit.normal, Vector3.up));
else
    Debug.Log(hit.status);   // NoHit / NotReady / RayOccluded / HitPointOutsideOfCameraFrustum
```

## 2. Якоря и фиксация

- `MRUKAnchor.Anchor` — это `OVRAnchor` (`MRUK/MRUKAnchor.cs:139`), `MRUKRoom.Anchor` тоже (`MRUK/MRUKRoom.cs:104`). Поля только для чтения (`get; internal set;`).
- Ставить/фиксировать: компонент `OVRSpatialAnchor` (`CORE/Scripts/OVRSpatialAnchor.cs:68`). Добавление компонента само запускает создание якоря (комментарий :140), дальше:
  - `async OVRTask<bool> WhenCreatedAsync()` :153, `WhenLocalizedAsync()` :206;
  - `OVRTask<OVRResult<OVRAnchor.SaveResult>> SaveAnchorAsync()` :607, `EraseAnchorAsync()` :620, `static SaveAnchorsAsync(IEnumerable<OVRSpatialAnchor>)` :579;
  - `Guid Uuid` :118, `bool Created` :126, `bool PendingCreation` :131, `bool Localized` :170;
  - старые `Save(...)`/`Share(...)`/`Space` помечены `[Obsolete]` (`OVRSpatialAnchor.deprecated.cs:93,140,159`).
- `OVRAnchor` (struct): `CreateSpatialAnchorAsync(Pose)` (`CORE/Scripts/OVRAnchor/OVRAnchor.cs:765`), `SaveAsync()` (:829), `EraseAsync()` (:904), `TryGetComponent<T>()` (:1235), `SupportsComponent<T>()` (:1260). **`TryAddComponent` не существует** (grep по всему PackageCache: только приватный хелпер в MRUK editor-коде).
- World lock (чтобы контент не «плыл» по трекингу): `MRUK.EnableWorldLock` (default `true`, `MRUK/MRUK.cs:314`), `MRUK.IsWorldLockActive` (:323), `MRUK.SetCustomWorldLockAnchor(OVRSpatialAnchor anchor, Pose poseOffset)` (:872). Нативный контекст создаётся с `useScenelessWorldLocking = true` (`MRUK/MRUK.Shared.cs:81`) → работает и без комнаты.
- Готовые компоненты MRUK: `PlaceWithAnchor` (`MRUK/Core/Scripts/BuildingBlocks/InstantContentPlacement/Scripts/PlaceWithAnchor.cs:32`) — создаёт дочерний GO, `AddComponent<OVRSpatialAnchor>()`, парентит цель (:100-105); `PointAndLocate : SpaceLocator` — наводит луч и считает позу через `EnvironmentRaycastManager.PlaceBox` (`SpaceLocator.cs:125`), событие `OnSpaceLocateCompleted` (:61).

```csharp
async Task FixAsync(GameObject obj, Pose pose)
{
    obj.transform.SetPositionAndRotation(pose.position, pose.rotation);
    var anchorGo = new GameObject("SpatialAnchor");
    anchorGo.transform.SetPositionAndRotation(pose.position, pose.rotation);
    var anchor = anchorGo.AddComponent<OVRSpatialAnchor>();   // создание стартует сразу
    if (!await anchor.WhenLocalizedAsync()) { Destroy(anchorGo); return; }
    obj.transform.SetParent(anchorGo.transform, true);
    var res = await anchor.SaveAnchorAsync();                 // переживает перезапуск
    if (res.Success) PlayerPrefs.SetString("anchorUuid", anchor.Uuid.ToString());
}
```

## 3. Interaction SDK для рук

Что установлено: `com.meta.xr.sdk.interaction` 209.0.0 (`package.json`), вариант `.ovr` (`com.meta.xr.sdk.interaction.ovr`) — отсутствует. В этом пакете дефайн `ISDK_OPENXR_HAND` включён всегда (`ISDK/Runtime/Oculus.Interaction.asmdef:14-19`), поэтому:
- основной путь данных — Unity XR Hands / OpenXR: `Oculus.Interaction.Input.UnityXR.FromUnityXRHandDataSource` (`ISDK/Runtime/UnityXR/Scripts/FromUnityXRHandDataSource.cs:34`) : `FromOpenXRHandDataSource` (:31);
- классов `FromOVRHandDataSource`, `OVRHandVisual`, OVR-controller data source нет (grep по всем пакетам — 0 совпадений); OVR-имена суставов живут в `Oculus.Interaction.Input.Compatibility.OVR` (`ISDK/Runtime/Scripts/Input/Hands/OVRHandPrimitives.cs:37-39`).

Компоненты (префабы — `ISDK/Runtime/Prefabs/…`):
- кисть: `Hand` (`IHand`) + `HandRef`; готовый риг `Hands.prefab` = `Hand`, `HandFilter`, `LastKnownGoodHand`, `HandRef`, `JointsRadiusFeature`, `BestHoverInteractorGroup`; визуал `Hands/OVRHandVisualLeft.prefab` = `HandVisual` + `MaterialPropertyBlockEditor` (`ISDK/Runtime/Scripts/Interaction/Visuals/HandVisual.cs:32`); источник данных `FromUnityXRHandDataSource` назначается в сцену/риг.
- захват на руке: `HandGrab/HandGrabInteractor.prefab` → `HandGrabInteractor` (`ISDK/Runtime/Scripts/Interaction/Models/HandGrab/HandGrabInteractor.cs:35`), нужен `IHand` + `HandGrabAPI` (:42,:63).
- тычок на руке: `Poke/HandPokeInteractor.prefab` → класс `PokeInteractor` (`ISDK/.../Models/Poke/PokeInteractor.cs:33`). Класса `HandPokeInteractor` в 209 нет — только префаб с таким именем.
- на объекте для захвата: `HandGrab/HandGrabInteractable.prefab` → `HandGrabInteractable` (`HandGrabInteractable.cs:43`), требует `Rigidbody` (:50) и минимум один `Collider` (:215-218).
- на объекте для тычка: `Poke/PokeInteractable.prefab` → `PokeInteractable` (`PokeInteractable.cs:33`), требует `ISurfacePatch` (:46) + Collider. Класса `HandPokeInteractable` нет.

Поза кончика указательного пальца (ISDK-путь):
- `bool IHand.GetJointPose(HandJointId jointId, out Pose pose)` — `ISDK/Runtime/Scripts/Input/Hands/IHand.cs:104` (реализация `Hand.cs:175`, через ref `HandRef.cs:181`);
- enum: `Oculus.Interaction.Input.HandJointId.HandIndexTip` — `ISDK/Runtime/OpenXR/OpenXRHandPrimitives.cs:218,287`.

OVR-путь (core SDK, независимо от ISDK): `OVRHand` (`IsTracked` :140, `PointerPose` :160, `HandConfidence` :176, `GetFingerIsPinching` :342) и `OVRSkeleton` (`Bones` :445, `BoneId.Hand_IndexTip` :184) — `CORE/Scripts/Util/OVRHand.cs`, `OVRSkeleton.cs`; поза = `Bones[i].Transform.position`.

Скорость кончика: готового `GetJointVelocity` нет.
- `JointDeltaProvider.GetPrevJointPose(HandJointId, out Pose)` (`ISDK/Runtime/Scripts/PoseDetection/JointDeltaProvider.cs:169`) → `(pos - prev)/Time.deltaTime`;
- `HandPoseInputDevice.GetExternalVelocities()` — средняя скорость по кончикам пальцев (`ISDK/Runtime/Scripts/Throw/HandPoseInputDevice.cs:263`);
- OVR-путь: считать вручную по `OVRSkeleton.Bones`.

## 4. Детекция жестов

| Тип | Файл:строка | Что делает |
|---|---|---|
| `HandPose` | `ISDK/.../HandGrab/HandPose.cs` | ассет позы кисти для захвата, не распознавание |
| `ShapeRecognizer` | `ISDK/.../PoseDetection/ShapeRecognizer.cs:43` | ScriptableObject-описание формы кисти (curl/abduction по пальцам) |
| `ShapeRecognizerActiveState` | `.../ShapeRecognizerActiveState.cs:34` (`Active` :125) | распознаёт одну статичную форму |
| `FingerFeatureStateProvider` | `.../FingerFeatureStateProvider.cs:98` | пороги по пальцам, `FingerFeature` (`FingerShapes.cs:28`) |
| `Sequence` / `SequenceActiveState` | `.../Sequence.cs:58`, `SequenceActiveState.cs:32` | последовательность ActiveState с окнами `MinActiveTime`/`MaxStepTime` |
| `JointRotationActiveState` / `JointDistanceActiveState` / `JointVelocityActiveState` | `:32` / `:31` / `:33` | условия по конкретным суставам |
| `TransformRecognizerActiveState` | `.../TransformRecognizerActiveState.cs:81` | ориентация кисти во времени |
| `MicrogestureOpenXRFeature` | `ISDK/Runtime/UnityXR/Scripts/MicrogestureOpenXRFeature.cs:52` | системные жесты: swipe left/right/forward/backward, tapThumb (:95-99) |

`HandPoseDetection`, `HandPoseDetector`, `PoseDetectionFeature` — не найдено ни в одном пакете.

Вывод: всё перечисленное — про статичную форму кисти, ориентацию или дискретные системные жесты. Для произвольных фигур, нарисованных в воздухе, нужен свой алгоритм по траектории `HandIndexTip` (сэмплирование с частотой кадра → ресемплинг до N точек → нормализация масштаба/поворота → сравнение с шаблоном, $1/DTW). Рисование траектории: `PolylineRenderer`, `TransformsPolyline` (`ISDK/Runtime/Scripts/Polyline/`).

## 5. Программное включение hand tracking / passthrough / scene

Hand tracking настраивается НЕ в `OVRManager`, а в проектном ассете `OVRProjectConfig` (`CORE/Editor/OVRProjectConfig.cs`, editor-only):
- `handTrackingSupport` (:157), enum `HandTrackingSupport { ControllersOnly=0, ControllersAndHands=1, HandsOnly=2 }` (:64);
- `handTrackingFrequency` (:74-95: `LOW`, `HIGH`, `MAX`).
Что попадает в манифест (`CORE/Editor/OVRManifestPreprocessor.cs:736-770`): `uses-feature oculus.software.handtracking` (`required=true` только для `HandsOnly`), `uses-permission com.oculus.permission.HAND_TRACKING`, `meta-data com.oculus.handtracking.frequency`.

OpenXR-фичи рук: `MetaHandTrackingDataSourceFeature` (`CORE/Scripts/OpenXRFeatures/MetaHandTrackingDataSourceFeature.cs:51`, `featureId = com.meta.openxr.feature.handtrackingdatasource` :56); рантайм-ручки `SetWideMotionModeHandPoses(bool)` (:128), `SetControllerDrivenHandPoses(bool)` (:165). Со стороны Unity: `HANDS/Runtime/OpenXR/HandTracking.cs`, `MetaHandTrackingAim.cs`, `HandTrackingDataSourceFeature.cs`.

Ручки `OVRManager` (все — public-поля, `OVRManager.instance`):
- `launchSimultaneousHandsControllersOnStartup` :1253 → `OVRPlugin.SetSimultaneousHandsAndControllersEnabled` при старте (:2472);
- `SimultaneousHandsAndControllersEnabled` :2089, `IsSimultaneousHandsAndControllersSupported` :2102;
- `wideMotionModeHandPosesEnabled` :2093, `fastMotionModeHandPosesEnabled` :2100;
- enum `ControllerDrivenHandPosesType { None, ConformingToController, Natural }` :230.

Passthrough:
- `OVRManager.isInsightPassthroughEnabled` (public bool, :1259) — применяется каждый кадр (`UpdateInsightPassthrough(...)`, :3198), т.е. переключается в рантайме;
- `OVRPassthroughLayer` (`CORE/Scripts/OVRPassthroughLayer.cs`): `hidden` :51, `textureOpacity` 0..1 :76, `edgeRenderingEnabled` :95, `edgeColor` :111, `SetBrightnessContrastSaturation(brightness, contrast, saturation)` :281, `SetColorMap` :144, `SetColorLut` :167, `DisableColorMap` :296, `colorMapEditorType` = enum `None/GrayscaleToColor/Custom/Grayscale/ColorAdjustment/ColorLut/InterpolatedColorLut` (:309).
- Размещения (Underlay/Overlay) как поля НЕТ: слой всегда Underlay, `passthroughOverlay.currentOverlayType = OVROverlay.OverlayType.Underlay` и `compositionDepth = int.MaxValue` (:532-535).

Scene и прочие capability (`OVRProjectConfig`): `sceneSupport` :170, `FeatureSupport { None=0, Supported=1, Required=2 }` :135, `anchorSupport` :161 (`AnchorSupport { Disabled=0, Enabled=1 }` :96), `insightPassthroughSupport` :214, `sharedAnchorSupport` :163, `colocationSessionSupport` :169, `boundaryVisibilitySupport` :171.

Манифест (генерируется на билде, `OVRManifestPreprocessor.cs`):
- `com.oculus.permission.USE_SCENE` при `sceneSupport != None` (:1074-1085);
- `com.oculus.permission.USE_ANCHOR_API` при `anchorSupport == Enabled` ИЛИ `sceneSupport != None` (:817-826);
- `uses-feature com.oculus.feature.PASSTHROUGH` + `required` по `insightPassthroughSupport` (:859-868);
- `com.oculus.permission.IMPORT_EXPORT_IOT_MAP_DATA` при `sharedAnchorSupport != None` (:838), `USE_COLOCATION_DISCOVERY_API` (:852), `BOUNDARY_VISIBILITY` (:1094).

Право Scene в рантайме: `OVRManager.requestScenePermissionOnStartup` — `internal` (`OVRManager.cs:1309`), из своего кода не выставить; запрашивать самому `Permission.RequestUserPermission(OVRPermissionsRequester.ScenePermission, callbacks)` (пример: `CORE/Scripts/OVRSceneModelLoader.cs:118-133`, `MRUK/MRUK.cs:619`).

## 6. Автоматизация Project Setup Tool

- `OVRProjectSetup.FixAllAsync(BuildTargetGroup)` — public static (`CORE/Editor/OVRProjectSetup/OVRProjectSetup.cs:584`), гоняет все автофиксы (аналог «Fix All» в GUI). Возвращает `Task`; `LogMessages` — internal, логов не будет.
- `OVRProjectSetup.AddTask(...)` (:483) — регистрация своих тасков; `FixTasks`/`UpdateTasks` — internal.
- CLI: `OVRProjectSetupCLI.GenerateProjectSetupReport()` — public (`CORE/Editor/OVRProjectSetup/OVRProjectSetupCLI.cs:39`), читает `-reportFile` и `-buildTarget`; вызов `-executeMethod OVRProjectSetupCLI.GenerateProjectSetupReport -reportFile report.md`. Только отчёт, ничего не исправляет.
- Прямое изменение настроек кодом: `OVRProjectConfig.CachedProjectConfig` (:276) → править поля → `OVRProjectConfig.CommitProjectConfig(cfg)` (:458) (`EditorUtility.SetDirty`); манифест пересобирается при билде. Editor-only: до `InitializeOnLoad.EditorReady` свойство возвращает `null` (:276-286).
- OpenXR-фичи headless: `OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup)` (`OXR/Runtime/Settings/OpenXRSettings.cs:68`) → `GetFeature<TFeature>()` (`OXR/Runtime/Features/OpenXRFeatureSettings.cs:30`) → `.enabled = true` → `FeatureHelpers.RefreshFeatures(group)` (`OXR/Editor/FeatureSupport/FeatureHelpers.cs:31`). Ровно так делает сам Meta (`CORE/Editor/Rules/OpenXRSettings.cs:91,299`).
- Player settings / build target — обычные `PlayerSettings`, `EditorUserBuildSettings` (PST-таски в `CORE/Editor/OVRProjectSetup/Tasks/Implementations/*` используют их напрямую).
- Хелперы `Meta.XR.Editor.Rules.OpenXRSettings`, `Meta.XR.Editor.Features.FeatureManager` — `internal`, недоступны.

Вывод: GUI не обязателен; связка `OVRProjectConfig` + `FixAllAsync` + `OpenXRSettings/FeatureHelpers` закрывает почти всё, что делает Project Setup Tool.

## 7. Что не найдено / под вопросом

- Не найдено: `EnvironmentRayCastSample`; `MRUK.Instance.Raycast`; `OVRAnchor.TryAddComponent`; классы `HandPokeInteractor`/`HandPokeInteractable`; `HandPoseDetection`, `HandPoseDetector`, `PoseDetectionFeature`.
- `com.meta.xr.sdk.interaction.ovr` не установлен → OVR-путь ISDK (`FromOVRHandDataSource`, `OVRHandVisual`, OVR-controller data source) недоступен. Как это скажется на `Oculus.Interaction.Input.Compatibility.OVR`-типах без пакета — не проверено (нужна компиляция).
- Работают ли `OVRHand`/`OVRSkeleton` под OpenXR-плагином на устройстве — по исходникам не определить (зависит от OVRPlugin-шима в рантайме); не проверено.
- Цена производительности `EnvironmentRaycastManager` — в коде только предупреждение «additional performance cost» (:33-34), цифр нет.
- `FixAllAsync` в `-batchmode -quit`: нужен ли кадр/полный импорт для отработки очереди `OVRConfigurationTaskProcessorQueue` — не проверено.
- `MRUK.LoadDeviceResult`/`EnvironmentRaycastHitStatus` подтверждают независимость depth-рейкаста от Space Setup, но требуют Quest 3+; поведение на Quest 3S/Quest 2 в исходниках только через «not supported» (:157).
