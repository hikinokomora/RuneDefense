using System;
using Meta.XR;
using RuneDefense.Runtime;
using RuneDefense.UI;
using UnityEngine;

namespace RuneDefense.MR
{
    /// <summary>Acquire a surface, freeze on pinch, then edit a preview independently of gaze.</summary>
    public sealed class SurfacePlacer : MonoBehaviour
    {
        public enum Mode
        {
            Surface,
            SurfaceScaled,
            Partial,
            Manual,
            NoPermission
        }

        [Header("References")]
        [SerializeField] private MrRig rig;
        [SerializeField] private EnvironmentRaycastManager environmentRaycast;
        [SerializeField] private Transform aimSource;
        [SerializeField] private Transform ghost;
        [Tooltip("Root moved onto the confirmed pose (board, crystal, units, UI).")]
        [SerializeField] private Transform boardRoot;

        [Header("Board")]
        [Tooltip("Board footprint in meters: 7 cells x 0.08 m plus the border.")]
        [SerializeField] private float boardSizeMeters = 0.63f;
        [SerializeField] private float boardThicknessMeters = 0.03f;
        [SerializeField] private float reducedScale = 0.8f;

        [Header("Input")]
        [SerializeField] private OVRHand leftHand;
        [SerializeField] private OVRHand rightHand;
        private InteractionSettings Settings => InteractionSettings.Current;

        [Header("Fallback")]
        [SerializeField] private float manualDistanceMeters = 0.75f;
        [SerializeField] private float manualBelowHeadMeters = 0.55f;

        [Header("Editor")]
        [Tooltip("Run the placement step in the desktop editor (mouse aims at a virtual table).")]
        [SerializeField] private bool placeInEditor = true;
        [SerializeField] private float editorTableHeight = 0.75f;

        public event Action<Transform> BoardPlaced;

        public bool IsPlaced { get; private set; }
        public Mode CurrentMode { get; private set; } = Mode.Manual;
        public bool Adjusting { get; private set; }
        public bool Repositioning { get; private set; }
        private HandPlacer _hands;
        private GameRuntime _runtime;
        private Transform _anchor, _controls;
        private TextMesh _instruction, _dimensions, _confirmHint;
        private DiegeticButton _back;
        private float _nextSample, _lastSurface, _tableY;
        private bool _hasPose, _hasSurface;
        private int _grip, _shownSize = -1;
        private Vector3 _startCenter, _startSpan;
        private Pose _startPose;
        private float _startScale;
        private Mode _startMode;
        private bool _pointing;
        private float _touchAfter;
        private int _pointHand = -1;
        private DiegeticButton _calibrate, _accept;
        private bool _warningShown;
        private readonly NumberText.Template _checkedSize = new NumberText.Template("Поле  ", " см    •    На столе");
        private readonly NumberText.Template _manualSize = new NumberText.Template("Поле  ", " см    •    Проверьте края");
        private float _changedHeightAt = -1f;
        private static Mode s_mode;

        /// <summary>True when the session must wait for a confirmed board pose.</summary>
        public bool RequiresPlacement =>
            Application.platform == RuntimePlatform.Android || (Application.isEditor && placeInEditor);

        private static bool s_hasPose;
        private static Pose s_pose;
        private static float s_scale = 1f;

        private bool _pinchArmed;
        private Ray _externalRay;
        private int _externalRayFrame = -1;
        private Pose _pose;
        private float _scale = 1f;
        private Renderer[] _ghostRenderers;
        private readonly System.Collections.Generic.List<Renderer> _hidden = new System.Collections.Generic.List<Renderer>();
        private Material _surfaceMaterial, _scaledMaterial, _manualMaterial;
        private TextMesh _status, _action;
        private Mode _shownMode = (Mode)(-1);

        /// <summary>Drops the remembered pose; the next scene load asks for placement again.</summary>
        public static void ForgetPose() => s_hasPose = false;

        private void Awake()
        {
            _hands = FindAnyObjectByType<HandPlacer>();
            _runtime = FindAnyObjectByType<GameRuntime>();
            if (rig == null) rig = FindAnyObjectByType<MrRig>();
            if (environmentRaycast == null) environmentRaycast = FindAnyObjectByType<EnvironmentRaycastManager>();
            if (aimSource == null && rig != null && rig.CenterEye != null) aimSource = rig.CenterEye;
            if (ghost != null) ghost.gameObject.SetActive(false);
        }

        private void Start()
        {
            if (!RequiresPlacement)
            {
                enabled = false;
                return;
            }

            if (s_hasPose)
            {
                _pose = s_pose;
                _scale = s_scale;
                CurrentMode = s_mode;
                PlaceAt(s_pose, s_scale);
                return;
            }

            BuildGhost();
        }

        private void Update()
        {
            if (IsPlaced) return;

            if (!Adjusting && TryGetAimRay(out var ray)) UpdatePose(ray);
            if (!_hasPose) return;
            if (Application.platform == RuntimePlatform.Android) TickHands();
            if (!IsPlaced) ShowGhost(true);
        }

        internal bool CanTouch(Transform button) =>
            Adjusting && _grip == 0 && Time.unscaledTime >= _touchAfter &&
            _controls != null && button.IsChildOf(_controls);

        public void BeginAdjustment()
        {
            if (!IsPlaced || !RequiresPlacement || boardRoot == null || ghost == null) return;
            if (_runtime != null && _runtime.State != GameRuntime.Flow.Menu && !_runtime.IsPaused) return;
            BuildGhost();
            _pose = new Pose(boardRoot.position, boardRoot.rotation);
            _scale = boardRoot.lossyScale.x;
            _hasPose = true;
            _hasSurface = CurrentMode == Mode.Surface || CurrentMode == Mode.SurfaceScaled || CurrentMode == Mode.Partial;
            _tableY = _pose.position.y - boardThicknessMeters * _scale;
            boardRoot.GetComponentsInChildren(true, _hidden);
            for (var i = _hidden.Count - 1; i >= 0; i--)
            {
                if (_hidden[i].forceRenderingOff) _hidden.RemoveAt(i);
                else _hidden[i].forceRenderingOff = true;
            }
            Repositioning = true;
            IsPlaced = false;
            _pinchArmed = false;
            if (Application.platform == RuntimePlatform.Android &&
                (OVRInput.GetActiveController() & OVRInput.Controller.Touch) == 0) LockPreview();
            ShowGhost(true);
        }

        public void CancelAdjustment()
        {
            if (!Repositioning) return;
            IsPlaced = true;
            CurrentMode = s_mode;
            EndAdjustment();
        }

        private void EndAdjustment()
        {
            foreach (var renderer in _hidden)
                if (renderer != null) renderer.forceRenderingOff = false;
            _hidden.Clear();
            Adjusting = Repositioning = _pointing = false;
            _grip = 0;
            if (_controls != null) _controls.gameObject.SetActive(false);
            if (ghost != null) ghost.gameObject.SetActive(false);
        }

        private void SearchAgain()
        {
            Adjusting = _hasPose = _hasSurface = _pinchArmed = _pointing = false;
            _changedHeightAt = -1f;
            _nextSample = 0f;
            _grip = 0;
            _controls.gameObject.SetActive(false);
        }

        /// <summary>Aims the ghost with an external ray this frame (mouse or controller).</summary>
        public void AimWithRay(Ray ray)
        {
            if (Adjusting) return;
            _externalRay = ray;
            _externalRayFrame = Time.frameCount;
        }

        /// <summary>Commits the preview via the confirmation key, controller trigger or mouse.</summary>
        public void Confirm()
        {
            if (IsPlaced || ghost == null || !ghost.gameObject.activeSelf) return;
            if (!_hasPose || boardRoot == null || _pointing) return;
            s_mode = CurrentMode;
            s_pose = _pose;
            s_scale = _scale;
            s_hasPose = true;
            PlaceAt(_pose, _scale);
        }

        private void PlaceAt(Pose pose, float scale)
        {
            if (boardRoot == null)
            {
                Debug.LogError("[SurfacePlacer] boardRoot is not assigned");
                return;
            }

            var previous = _anchor;
            var inverse = boardRoot.worldToLocalMatrix;
            var ratio = scale / boardRoot.lossyScale.x;
            var anchorGo = new GameObject("BoardAnchor");
            _anchor = anchorGo.transform;
            anchorGo.transform.SetPositionAndRotation(pose.position, pose.rotation);
            boardRoot.SetParent(anchorGo.transform, false);
            boardRoot.localPosition = Vector3.zero;
            boardRoot.localRotation = Quaternion.identity;
            boardRoot.localScale = Vector3.one * scale;

            IsPlaced = true;
            var moving = Repositioning;
            EndAdjustment();
            if (moving && _runtime != null) _runtime.RepositionBoard(boardRoot.localToWorldMatrix * inverse, ratio);
            if (previous != null) Destroy(previous.gameObject);
            if (Application.platform == RuntimePlatform.Android && CurrentMode != Mode.Manual &&
                CurrentMode != Mode.NoPermission)
                AttachSpatialAnchor(anchorGo);

            Debug.Log($"[SurfacePlacer] board placed at {pose.position} scale={scale} mode={CurrentMode}");
            if (!moving) BoardPlaced?.Invoke(boardRoot);
            if (_runtime != null) _runtime.GetComponent<AudioDirector>()?.Play(AudioDirector.Sfx.Place, pose.position);
        }

        private bool TryGetAimRay(out Ray ray)
        {
            if (_externalRayFrame >= 0 && _externalRayFrame >= Time.frameCount - 1)
            {
                ray = _externalRay;
                return true;
            }

            if (aimSource != null)
            {
                ray = new Ray(aimSource.position, aimSource.forward);
                return true;
            }

            ray = default;
            return false;
        }

        private void UpdatePose(Ray ray)
        {
            var flatForward = Vector3.ProjectOnPlane(ray.direction, Vector3.up);
            if (flatForward.sqrMagnitude < 0.0001f) flatForward = Vector3.forward;
            flatForward.Normalize();
            // The shelf side (local +Z) faces the player.
            var rotation = Quaternion.LookRotation(-flatForward, Vector3.up);

            if (Application.platform != RuntimePlatform.Android)
            {
                var table = new Plane(Vector3.up, new Vector3(0f, editorTableHeight, 0f));
                if (table.Raycast(ray, out var distance) && distance < 3f)
                {
                    SetPose(ray.GetPoint(distance), rotation, 1f, Mode.Surface);
                    return;
                }

                SetManualPose(ray.origin, flatForward, rotation, Mode.Manual);
                return;
            }

            var now = Time.unscaledTime;
            if (now < _nextSample) return;
            _nextSample = now + Settings.sampleInterval;
            var allowed = OVRPermissionsRequester.IsPermissionGranted(OVRPermissionsRequester.Permission.Scene);
            var head = aimSource != null ? aimSource.position : ray.origin;
            var facing = aimSource != null ? Vector3.ProjectOnPlane(aimSource.forward, Vector3.up).normalized : flatForward;
            if (facing.sqrMagnitude < .01f) facing = flatForward;
            rotation = Quaternion.LookRotation(-facing, Vector3.up);

            if (allowed && environmentRaycast != null && environmentRaycast.isActiveAndEnabled &&
                EnvironmentRaycastManager.IsSupported && TryHorizontal(ref ray, head, out var hit))
            {
                // A failed footprint check must not discard a valid tabletop hit.
                var point = hit.point;
                var scale = reducedScale;
                var mode = Mode.Partial;
                if (TryPlaceBox(ray, facing, 1f, out var full))
                {
                    point = full;
                    scale = 1f;
                    mode = Mode.Surface;
                }
                else if (TryPlaceBox(ray, facing, reducedScale, out var small))
                {
                    point = small;
                    mode = Mode.SurfaceScaled;
                }

                if (mode != Mode.Partial) _lastSurface = now;
                if (_hasSurface)
                {
                    var previous = _pose.position - Vector3.up * (boardThicknessMeters * _scale);
                    var blend = 1f - Mathf.Exp(-Settings.smoothing * Settings.sampleInterval);
                    var heightChange = Mathf.Abs(point.y - previous.y);
                    if (heightChange > Settings.heightJump)
                    {
                        // Reject a brief glimpse of the floor, a sleeve or the user's hand.
                        if (_changedHeightAt < 0f) _changedHeightAt = now;
                        if (now - _changedHeightAt < Settings.heightDelay) return;
                    }
                    else _changedHeightAt = -1f;
                    if (heightChange < Settings.snapHeight) point.y = previous.y;
                    point = Vector3.Lerp(previous, point, blend);
                    rotation = Quaternion.Slerp(_pose.rotation, rotation, blend);
                    if (mode == Mode.Partial && now - _lastSurface < Settings.surfaceMemory && (point - previous).sqrMagnitude < .0025f)
                    {
                        scale = _scale;
                        mode = CurrentMode;
                    }
                }
                _tableY = point.y;
                _hasSurface = true;
                _lastHit = now;
                SetPose(point, rotation, scale, mode);
                return;
            }

            if (_hasSurface && now - _lastHit < Settings.surfaceMemory) return;
            _hasSurface = false;
            _changedHeightAt = -1f;
            SetManualPose(head, facing, rotation, allowed ? Mode.Manual : Mode.NoPermission);
        }

        private float _lastHit;

        private bool TryHorizontal(ref Ray ray, Vector3 head, out EnvironmentRaycastHit hit)
        {
            var side = Vector3.Cross(Vector3.up, ray.direction).normalized * Settings.probeSpread;
            // Keep the central aim when possible; sample either side of holes in the depth image.
            for (var i = 0; i < 3; i++)
            {
                var probe = i == 0 ? ray : new Ray(ray.origin, ray.direction + (i == 1 ? side : -side));
                if (!environmentRaycast.Raycast(probe, out hit, Settings.maxDistance)) continue;
                if (hit.normal.y < Settings.minNormalY || hit.point.y > head.y - Settings.minDrop) continue;
                ray = probe;
                return true;
            }
            hit = default;
            return false;
        }

        private bool TryPlaceBox(Ray ray, Vector3 flatForward, float scale, out Vector3 point)
        {
            var size = boardSizeMeters * scale;
            // PlaceBox aligns box.forward with the surface normal, so the footprint is x/y and z is clearance.
            var box = new Vector3(size, size, 0.02f);
            point = default;
            if (!environmentRaycast.PlaceBox(ray, box, flatForward, out var hit)) return false;
            if (hit.normal.y < Settings.minNormalY || Vector3.Distance(ray.origin, hit.point) > Settings.maxDistance) return false;
            point = hit.point;
            return true;
        }

        private void SetManualPose(Vector3 head, Vector3 flatForward, Quaternion rotation, Mode mode)
        {
            var position = head + flatForward * manualDistanceMeters;
            position.y = Mathf.Clamp(head.y - manualBelowHeadMeters, 0.45f, 1.2f);
            SetPose(position, rotation, 1f, mode);
        }

        private void SetPose(Vector3 surfacePoint, Quaternion rotation, float scale, Mode mode)
        {
            // Board origin is the top of the slab; the slab sits on the surface.
            _hasPose = true;
            _pose = new Pose(surfacePoint + Vector3.up * (boardThicknessMeters * scale), rotation);
            _scale = scale;
            CurrentMode = mode;
        }

        private void ShowGhost(bool visible)
        {
            if (ghost == null) return;
            if (ghost.gameObject.activeSelf != visible) ghost.gameObject.SetActive(visible);
            if (!visible) return;

            ghost.SetPositionAndRotation(_pose.position, _pose.rotation);
            ghost.localScale = Vector3.one * _scale;
            if (_status != null && _status.gameObject.activeSelf == Adjusting) _status.gameObject.SetActive(!Adjusting);
            if (!Adjusting && _action != null && Application.platform == RuntimePlatform.Android)
            {
                var hint = _externalRayFrame >= 0 && _externalRayFrame >= Time.frameCount - 1
                    ? "Наведите луч на стол и нажмите курок"
                    : "Сведите большой и указательный пальцы, затем отпустите";
                if (_action.text != hint) _action.text = hint;
            }
            if (_action != null && _action.gameObject.activeSelf == Adjusting) _action.gameObject.SetActive(!Adjusting);
            if (_controls != null && Adjusting)
            {
                var cm = Mathf.RoundToInt(boardSizeMeters * _scale * 100f);
                var uncheckedEdges = CurrentMode == Mode.Partial || CurrentMode == Mode.Manual || CurrentMode == Mode.NoPermission;
                if (_warningShown != uncheckedEdges)
                {
                    _warningShown = uncheckedEdges;
                    _shownSize = -1;
                }
                if (cm != _shownSize)
                {
                    _shownSize = cm;
                    _dimensions.text = (uncheckedEdges ? _manualSize : _checkedSize).Get(cm);
                }
            }
            if (_shownMode == CurrentMode) return;

            _shownMode = CurrentMode;
            var material = CurrentMode == Mode.Surface ? _surfaceMaterial
                : CurrentMode == Mode.SurfaceScaled ? _scaledMaterial : _manualMaterial;
            if (_ghostRenderers != null)
                for (var i = 0; i < _ghostRenderers.Length; i++) _ghostRenderers[i].sharedMaterial = material;

            if (_status == null) return;
            switch (CurrentMode)
            {
                case Mode.Surface:
                    _status.text = "Поверхность найдена";
                    break;
                case Mode.SurfaceScaled:
                    _status.text = "На поверхности помещается 80 %";
                    break;
                case Mode.Partial:
                    _status.text = "Проверьте края поля";
                    break;
                case Mode.NoPermission:
                    _status.text = "Без доступа к комнате поставьте поле вручную";
                    break;
                default:
                    _status.text = "Посмотрите на стол. Поле можно двигать вручную.";
                    break;
            }
        }

        private void TickHands()
        {
            if (_hands == null) return;
            var left = _hands.PinchPoint(0, out var a);
            var right = _hands.PinchPoint(1, out var b);
            var mask = (left && IsPinching(leftHand) ? 1 : 0) | (right && IsPinching(rightHand) ? 2 : 0);
            if (!_pinchArmed)
            {
                if ((left || right) && mask == 0) _pinchArmed = true;
                return;
            }
            if (Adjusting && _controls != null && (Vector3.Distance(_controls.position, aimSource.position) > Settings.panelReach * 1.8f ||
                Vector3.Angle(aimSource.forward, _controls.position - aimSource.position) > 75f)) PositionPanel();
            if (_pointing)
            {
                if (_pointHand < 0) _pointHand = right ? 1 : left ? 0 : -1;
                if (_pointHand < 0) return;
                var tip = _hands.TipOf(_pointHand);
                if (tip == null) return;
                if (mask == 0)
                {
                    SetPose(tip.position, _pose.rotation, _scale, Mode.Partial);
                    _tableY = tip.position.y;
                    _hasSurface = true;
                }
                else
                {
                    // Freeze the last open-finger sample, before the index curls into the pinch.
                    _pinchArmed = false;
                    SetPointing(false);
                }
                return;
            }
            if (mask != 0 && !Adjusting) LockPreview();
            if (!Adjusting) return;
            if (mask != _grip) _instruction.text = mask == 0 ? "Один щипок двигает поле, два меняют угол и размер"
                : mask == 3 ? "Сведите руки, чтобы уменьшить поле. Поверните их вместе." : "Двигайте руку вверх, вниз или в сторону. Отпустите.";
            ApplyGrip(mask == 1 || mask == 3 ? (Vector3?)a : null, mask >= 2 ? (Vector3?)b : null);

        }

        private static bool IsPinching(OVRHand hand) =>
            hand != null && hand.IsTracked && hand.GetFingerIsPinching(OVRHand.HandFinger.Index);

        /// <summary>World-space pinch positions. A null hand is released or untracked.</summary>
        public void ApplyGrip(Vector3? leftGrip, Vector3? rightGrip)
        {
            if (IsPlaced || !_hasPose || _pointing) return;
            var mask = (leftGrip.HasValue ? 1 : 0) | (rightGrip.HasValue ? 2 : 0);
            if (mask == 0 && !Adjusting) return;
            if (!Adjusting) LockPreview();
            var left = leftGrip.GetValueOrDefault();
            var right = rightGrip.GetValueOrDefault();
            if (_grip != 0 && mask == 0) _touchAfter = Time.unscaledTime + Settings.touchDelay;
            var span = Vector3.ProjectOnPlane(right - left, Vector3.up);
            if (mask == 0 || (mask == 3 && span.magnitude < Settings.minHandSpan))
            {
                _grip = 0;
                return;
            }
            var center = mask == 3 ? (left + right) * .5f : mask == 1 ? left : right;
            // Rebasing on every hand transition also prevents a jump on tracking recovery.
            if (_grip != mask)
            {
                _grip = mask;
                _startCenter = center;
                _startSpan = span;
                _startPose = _pose;
                _startScale = _scale;
                _startMode = CurrentMode;
                return;
            }

            var turn = Quaternion.identity;
            var scale = _startScale;
            if (mask == 3)
            {
                scale = Mathf.Clamp(_startScale * span.magnitude / _startSpan.magnitude, Settings.minScale, Settings.maxScale);
                turn = Quaternion.AngleAxis(Vector3.SignedAngle(_startSpan, span, Vector3.up), Vector3.up);
            }

            var offset = Vector3.ProjectOnPlane(_startPose.position - _startCenter, Vector3.up);
            var target = center + turn * offset * (scale / _startScale);
            var baseY = _startPose.position.y - boardThicknessMeters * _startScale + center.y - _startCenter.y;
            var snapped = _hasSurface && Mathf.Abs(baseY - _tableY) < Settings.snapHeight;
            target.y = (snapped ? _tableY : baseY) + boardThicknessMeters * scale;
            var blend = 1f - Mathf.Exp(-Settings.smoothing * Time.unscaledDeltaTime);
            _pose.position = Vector3.Lerp(_pose.position, target, blend);
            _pose.rotation = Quaternion.Slerp(_pose.rotation, turn * _startPose.rotation, blend);
            _scale = Mathf.Lerp(_scale, scale, blend);
            CurrentMode = !snapped ? Mode.Manual :
                (target - _startPose.position).sqrMagnitude > .0004f || scale > _startScale || Quaternion.Angle(turn, Quaternion.identity) > 2f
                    ? Mode.Partial : _startMode;
        }

        private void LockPreview()
        {
            Adjusting = true;
            _grip = 0;
            if (_runtime != null) _runtime.GetComponent<AudioDirector>()?.Play(AudioDirector.Sfx.Click);
            if (_controls == null)
            {
                var first = Mathf.FloorToInt(boardSizeMeters * Settings.minScale * 100f);
                var last = Mathf.CeilToInt(boardSizeMeters * Settings.maxScale * 100f);
                for (var i = first; i <= last; i++) { _checkedSize.Get(i); _manualSize.Get(i); }
                _controls = WorldUi.Plaque(transform, "PlacementControls", Vector3.zero, new Vector2(.41f, .16f), 0f);
                _dimensions = WorldUi.Label(_controls, "", new Vector3(0f, .002f, -.057f), WorldUi.Medium,
                    TextAnchor.MiddleCenter, WorldUi.AccentText);
                _instruction = WorldUi.Label(_controls, "", new Vector3(0f, .002f, -.031f), WorldUi.Small);
                _confirmHint = WorldUi.Label(_controls, "", new Vector3(0f, .002f, .059f),
                    WorldUi.Small, TextAnchor.MiddleCenter, WorldUi.ManaInk);
                _accept = WorldUi.Button(_controls, "Confirm", "Готово", new Vector3(-.136f, .005f, .013f),
                    Confirm, .085f, .044f, WorldUi.Small);
                _accept.SetPulse(true);
                WorldUi.Button(_controls, "Scan", "Поиск", new Vector3(-.045f, .005f, .013f),
                    SearchAgain, .085f, .044f, WorldUi.Small);
                _calibrate = WorldUi.Button(_controls, "Calibrate", "Пальцем", new Vector3(.045f, .005f, .013f),
                    () => SetPointing(!_pointing), .085f, .044f, WorldUi.Small);
                _back = WorldUi.Button(_controls, "Back", "Отмена", new Vector3(.136f, .005f, .013f),
                    () => { if (Repositioning) CancelAdjustment(); else CenterInFront(); }, .085f, .044f, WorldUi.Small);
            }
            _back.SetText(Repositioning ? "Отмена" : "К себе");
            SetPointing(false);
            _controls.gameObject.SetActive(true);
            PositionPanel();
        }

        private void SetPointing(bool active)
        {
            _pointing = active;
            _pointHand = -1;
            if (active && _hands != null)
            {
                var a = _hands.TipOf(0);
                var b = _hands.TipOf(1);
                var key = _calibrate.transform.position;
                if (a != null && (b == null || (a.position - key).sqrMagnitude < (b.position - key).sqrMagnitude)) _pointHand = 0;
                else if (b != null) _pointHand = 1;
            }
            _touchAfter = Time.unscaledTime + Settings.touchDelay;
            _calibrate.SetText(active ? "Назад" : "Пальцем");
            _accept.Interactable = !active;
            _confirmHint.text = active ? "Чтобы отменить выбор точки, нажмите «Назад»"
                : "Отпустите щипок и коснитесь «Готово» пальцем";
            _instruction.text = active ? "Коснитесь центра стола. Другой рукой сделайте щипок."
                : "Один щипок двигает поле, два меняют угол и размер";
        }

        private void CenterInFront()
        {
            SetPointing(false);
            _hasSurface = false;
            var forward = Vector3.ProjectOnPlane(aimSource.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < .01f) forward = _pose.rotation * Vector3.back;
            SetManualPose(aimSource.position, forward, Quaternion.LookRotation(-forward), Mode.Manual);
        }

        private void PositionPanel()
        {
            var forward = Vector3.ProjectOnPlane(aimSource.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < .01f) forward = _pose.rotation * Vector3.back;
            _touchAfter = Time.unscaledTime + Settings.touchDelay;
            _controls.SetPositionAndRotation(aimSource.position + forward * Settings.panelReach - Vector3.up * Settings.panelDrop,
                Quaternion.LookRotation(-forward) * Quaternion.Euler(68f, 0f, 0f));
        }

        private void BuildGhost()
        {
            if (ghost == null || (_ghostRenderers != null && _ghostRenderers.Length > 0 && _ghostRenderers[0] != null)) return;
            _shownMode = (Mode)(-1);

            _surfaceMaterial = MaterialLibrary.Create("Ghost_Surface", new Color(0.3f, 0.95f, 0.6f), 1.2f);
            _scaledMaterial = MaterialLibrary.Create("Ghost_Scaled", new Color(0.95f, 0.85f, 0.3f), 1.2f);
            _manualMaterial = MaterialLibrary.Create("Ghost_Manual", new Color(1f, 0.55f, 0.2f), 1.2f);

            _ghostRenderers = new[]
            {
                PreviewMesh("BoardOutline", UiMesh.Frame(boardSizeMeters, boardSizeMeters, .032f, .008f, 0f),
                    Vector3.zero, Vector3.one),
                PreviewMesh("CrystalSeat", UiMesh.Circle(.05f), Vector3.zero, Vector3.one * .104f),
                PreviewMesh("Crystal", UiMesh.Gem(), Vector3.up * .016f, new Vector3(.045f, .064f, .045f))
            };

            var shelf = boardRoot.Find("Board/Shelf/ShelfPlank");
            if (shelf != null)
            {
                var outline = PreviewMesh("ShelfOutline", UiMesh.Frame(shelf.localScale.x, shelf.localScale.z, .024f, .005f, 0f),
                    shelf.localPosition, Vector3.one);
                outline.sharedMaterial = WorldUi.Shared("PreviewGold", WorldUi.AccentText, .75f);
                WorldUi.Label(outline.transform, "ПОЛКА", new Vector3(0f, .004f, 0f), WorldUi.Medium,
                    TextAnchor.MiddleCenter, WorldUi.AccentText);
            }
            _status = WorldUi.Label(ghost, "", new Vector3(0f, 0.01f, 0.12f), 0.006f);
            _action = WorldUi.Label(ghost, Application.platform == RuntimePlatform.Android
                    ? "Сведите большой и указательный пальцы, затем отпустите"
                    : "Клик — поставить доску", new Vector3(0f, 0.01f, 0.2f), 0.007f);
            _action.color = new Color(1f, 0.95f, 0.75f);
        }

        private Renderer PreviewMesh(string part, Mesh mesh, Vector3 local, Vector3 size)
        {
            var go = new GameObject(part);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>();
            go.transform.SetParent(ghost, false);
            go.transform.localPosition = local;
            go.transform.localScale = size;
            var renderer = go.GetComponent<Renderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        private async void AttachSpatialAnchor(GameObject anchorGo)
        {
            try
            {
                var anchor = anchorGo.AddComponent<OVRSpatialAnchor>();
                if (!await anchor.WhenLocalizedAsync())
                {
                    Debug.LogWarning("[SurfacePlacer] anchor did not localize, board stays in world space");
                    return;
                }

                if (anchorGo == null) return;
                Debug.Log("[SurfacePlacer] session anchor localized");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SurfacePlacer] anchor creation failed: {e.Message}");
            }
        }
    }
}
