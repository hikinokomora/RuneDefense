using System;
using Meta.XR;
using RuneDefense.Runtime;
using RuneDefense.UI;
using UnityEngine;

namespace RuneDefense.MR
{
    /// <summary>
    /// Places the game board before a session. On the headset the head ray (or a controller ray)
    /// hits a real surface through the depth based environment raycast; without a scanned room,
    /// a permission or a big enough table the board falls back to 80 % scale or to a spot in front of
    /// the player. In the editor the mouse aims at a virtual table so the same flow can be tested.
    /// The confirmed pose is kept for the rest of the app session, so restarts do not ask again.
    /// </summary>
    public sealed class SurfacePlacer : MonoBehaviour
    {
        public enum Mode
        {
            Surface,
            SurfaceScaled,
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
        [SerializeField] private float pinchHoldSeconds = 0.35f;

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
        public float PinchProgress => _pinchStartedAt < 0f ? 0f : Mathf.Clamp01((Time.time - _pinchStartedAt) / pinchHoldSeconds);

        /// <summary>True when the session must wait for a confirmed board pose.</summary>
        public bool RequiresPlacement =>
            Application.platform == RuntimePlatform.Android || (Application.isEditor && placeInEditor);

        private static bool s_hasPose;
        private static Pose s_pose;
        private static float s_scale = 1f;

        private float _pinchStartedAt = -1f;
        private bool _pinchArmed;
        private Ray _externalRay;
        private int _externalRayFrame = -1;
        private Pose _pose;
        private float _scale = 1f;
        private Renderer[] _ghostRenderers;
        private Material _surfaceMaterial, _scaledMaterial, _manualMaterial;
        private TextMesh _status, _action;
        private Mode _shownMode = (Mode)(-1);

        /// <summary>Drops the remembered pose; the next scene load asks for placement again.</summary>
        public static void ForgetPose() => s_hasPose = false;

        private void Awake()
        {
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
                PlaceAt(s_pose, s_scale);
                return;
            }

            BuildGhost();
        }

        private void Update()
        {
            if (IsPlaced) return;

            var hasRay = TryGetAimRay(out var ray);
            if (hasRay) UpdatePose(ray);
            ShowGhost(hasRay);
            TickPinch();
        }

        /// <summary>Aims the ghost with an external ray this frame (mouse or controller).</summary>
        public void AimWithRay(Ray ray)
        {
            _externalRay = ray;
            _externalRayFrame = Time.frameCount;
        }

        /// <summary>Confirms the current ghost pose (pinch hold, controller trigger, mouse click).</summary>
        public void Confirm()
        {
            if (IsPlaced || ghost == null || !ghost.gameObject.activeSelf) return;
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

            var anchorGo = new GameObject("BoardAnchor");
            anchorGo.transform.SetPositionAndRotation(pose.position, pose.rotation);
            boardRoot.SetParent(anchorGo.transform, false);
            boardRoot.localPosition = Vector3.zero;
            boardRoot.localRotation = Quaternion.identity;
            boardRoot.localScale = Vector3.one * scale;

            IsPlaced = true;
            if (ghost != null) ghost.gameObject.SetActive(false);
            if (Application.platform == RuntimePlatform.Android && CurrentMode != Mode.Manual &&
                CurrentMode != Mode.NoPermission)
                AttachSpatialAnchor(anchorGo);

            Debug.Log($"[SurfacePlacer] board placed at {pose.position} scale={scale} mode={CurrentMode}");
            BoardPlaced?.Invoke(boardRoot);
        }

        private bool TryGetAimRay(out Ray ray)
        {
            if (_externalRayFrame >= Time.frameCount - 1)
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

            if (!OVRPermissionsRequester.IsPermissionGranted(OVRPermissionsRequester.Permission.Scene))
            {
                SetManualPose(ray.origin, flatForward, rotation, Mode.NoPermission);
                return;
            }

            if (environmentRaycast != null && EnvironmentRaycastManager.IsSupported)
            {
                if (TryPlaceBox(ray, flatForward, 1f, out var point))
                {
                    SetPose(point, rotation, 1f, Mode.Surface);
                    return;
                }

                if (TryPlaceBox(ray, flatForward, reducedScale, out point))
                {
                    SetPose(point, rotation, reducedScale, Mode.SurfaceScaled);
                    return;
                }
            }

            SetManualPose(ray.origin, flatForward, rotation, Mode.Manual);
        }

        private bool TryPlaceBox(Ray ray, Vector3 flatForward, float scale, out Vector3 point)
        {
            var size = boardSizeMeters * scale;
            // PlaceBox aligns box.forward with the surface normal, so the footprint is x/y and z is clearance.
            var box = new Vector3(size, size, 0.02f);
            point = default;
            if (!environmentRaycast.PlaceBox(ray, box, flatForward, out var hit)) return false;
            if (hit.normal.y < 0.85f) return false;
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
                    _status.text = "Стол найден";
                    break;
                case Mode.SurfaceScaled:
                    _status.text = "Стол мал — доска 80 %";
                    break;
                case Mode.NoPermission:
                    _status.text = "Нет доступа к пространству — доска перед вами";
                    break;
                default:
                    _status.text = "Посмотрите на стол или поставьте здесь";
                    break;
            }
        }

        private void TickPinch()
        {
            if (ghost == null || !ghost.gameObject.activeSelf) return;

            var pinching = IsPinching(rightHand) || IsPinching(leftHand);
            // A pinch that was already held when the ghost appeared does not count.
            if (!pinching)
            {
                _pinchArmed = true;
                _pinchStartedAt = -1f;
                return;
            }

            if (!_pinchArmed) return;
            if (_pinchStartedAt < 0f) _pinchStartedAt = Time.time;
            if (Time.time - _pinchStartedAt < pinchHoldSeconds) return;

            _pinchStartedAt = -1f;
            Confirm();
        }

        private static bool IsPinching(OVRHand hand)
        {
            return hand != null && hand.IsTracked && hand.GetFingerIsPinching(OVRHand.HandFinger.Index);
        }

        private void BuildGhost()
        {
            if (ghost == null || _ghostRenderers != null) return;

            _surfaceMaterial = MaterialLibrary.Create("Ghost_Surface", new Color(0.3f, 0.95f, 0.6f), 1.2f);
            _scaledMaterial = MaterialLibrary.Create("Ghost_Scaled", new Color(0.95f, 0.85f, 0.3f), 1.2f);
            _manualMaterial = MaterialLibrary.Create("Ghost_Manual", new Color(1f, 0.55f, 0.2f), 1.2f);

            var half = boardSizeMeters * 0.5f;
            const float bar = 0.012f;
            _ghostRenderers = new[]
            {
                GhostBar(new Vector3(0f, 0f, half), new Vector3(boardSizeMeters, bar, bar)),
                GhostBar(new Vector3(0f, 0f, -half), new Vector3(boardSizeMeters, bar, bar)),
                GhostBar(new Vector3(half, 0f, 0f), new Vector3(bar, bar, boardSizeMeters)),
                GhostBar(new Vector3(-half, 0f, 0f), new Vector3(bar, bar, boardSizeMeters)),
                GhostBar(Vector3.zero, new Vector3(0.05f, 0.05f, 0.05f))
            };

            _status = WorldUi.Label(ghost, "", new Vector3(0f, 0.01f, 0.12f), 0.006f);
            _action = WorldUi.Label(ghost, Application.platform == RuntimePlatform.Android
                    ? "Сожмите пальцы — поставить доску"
                    : "Клик — поставить доску", new Vector3(0f, 0.01f, 0.2f), 0.007f);
            _action.color = new Color(1f, 0.95f, 0.75f);
        }

        private Renderer GhostBar(Vector3 local, Vector3 size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ObjectUtility.Destroy(go.GetComponent<Collider>());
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
