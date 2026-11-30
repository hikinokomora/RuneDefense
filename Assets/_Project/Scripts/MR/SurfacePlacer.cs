using System;
using Meta.XR;
using UnityEngine;

namespace RuneDefense.MR
{
    /// <summary>
    /// Places the game board on a real surface using the depth based environment raycast.
    /// Works without a scanned room (no Space Setup): the user aims, pinches to confirm,
    /// then the board is parented to a spatial anchor so it stays put.
    /// </summary>
    public sealed class SurfacePlacer : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private MrRig rig;
        [SerializeField] private EnvironmentRaycastManager environmentRaycast;
        [SerializeField] private Transform aimSource;

        [Header("Board")]
        [Tooltip("Ghost object shown while aiming (same footprint as the real board).")]
        [SerializeField] private Transform ghost;
        [Tooltip("Board object spawned on confirmation (leave empty to move the existing board root).")]
        [SerializeField] private GameObject boardPrefab;
        [Tooltip("Existing board root to attach to the anchor when no prefab is spawned.")]
        [SerializeField] private Transform boardRoot;
        [Tooltip("Board footprint in meters (grid 7 x 0.08 m plus border).")]
        [SerializeField] private float boardSizeMeters = 0.64f;
        [SerializeField] private float boardThicknessMeters = 0.03f;

        [Header("Input")]
        [SerializeField] private OVRHand leftHand;
        [SerializeField] private OVRHand rightHand;
        [SerializeField] private float pinchHoldSeconds = 0.18f;

        [Header("Fallback")]
        [Tooltip("If the surface is not supported or not found, allow manual placement in front of the user.")]
        [SerializeField] private bool allowManualFallback = true;
        [SerializeField] private float manualDistanceMeters = 1.1f;
        [SerializeField] private float manualHeightMeters = 0.75f;

        public event Action<Transform> BoardPlaced;

        public Transform Board { get; private set; }
        public bool IsPlaced => Board != null;

        private enum State
        {
            Searching,
            Placed
        }

        private State _state = State.Searching;
        private float _pinchStartedAt = -1f;
        private bool _manualMode;
        private Vector3 _manualPosition;

        private void Awake()
        {
            if (rig == null) rig = FindAnyObjectByType<MrRig>();
            if (environmentRaycast == null) environmentRaycast = FindAnyObjectByType<EnvironmentRaycastManager>();
            if (aimSource == null && rig != null && rig.CenterEye != null) aimSource = rig.CenterEye;
            if (ghost != null) ghost.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (Application.platform != RuntimePlatform.Android) return;
            if (_state == State.Placed) return;
            TickSearching();
            TickPinch();
        }

        private void TickPinch()
        {
            if (ghost == null || !ghost.gameObject.activeSelf)
            {
                _pinchStartedAt = -1f;
                return;
            }

            if (!IsPinching())
            {
                _pinchStartedAt = -1f;
                return;
            }

            if (_pinchStartedAt < 0f)
            {
                _pinchStartedAt = Time.time;
                return;
            }

            if (Time.time - _pinchStartedAt >= pinchHoldSeconds)
            {
                _pinchStartedAt = -1f;
                Confirm();
            }
        }

        private void TickSearching()
        {
            if (aimSource == null) return;

            var ray = new Ray(aimSource.position, aimSource.forward);
            var boxSize = new Vector3(boardSizeMeters, boardThicknessMeters, boardSizeMeters);

            var found = false;
            var hit = default(EnvironmentRaycastHit);

            if (environmentRaycast != null && EnvironmentRaycastManager.IsSupported)
            {
                found = environmentRaycast.PlaceBox(ray, boxSize, Vector3.up, out hit);
            }

            if (found)
            {
                ShowGhost(hit.point, true);
                return;
            }

            if (!allowManualFallback)
            {
                if (ghost != null && ghost.gameObject.activeSelf) ghost.gameObject.SetActive(false);
                return;
            }

            // Manual fallback: a fixed spot in front of the user, on a typical table height.
            var flatForward = Vector3.ProjectOnPlane(aimSource.forward, Vector3.up).normalized;
            if (flatForward.sqrMagnitude < 0.01f) flatForward = aimSource.forward;
            _manualPosition = aimSource.position + flatForward * manualDistanceMeters;
            _manualPosition.y = manualHeightMeters;
            ShowGhost(_manualPosition, false);
        }

        private void ShowGhost(Vector3 position, bool onSurface)
        {
            if (ghost == null) return;
            if (!ghost.gameObject.activeSelf) ghost.gameObject.SetActive(true);

            _manualMode = !onSurface;

            // Face the player, keep the board flat.
            var toPlayer = aimSource.position - position;
            toPlayer.y = 0f;
            var rotation = toPlayer.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(-toPlayer.normalized, Vector3.up)
                : Quaternion.identity;

            ghost.SetPositionAndRotation(position + Vector3.up * (boardThicknessMeters * 0.5f), rotation);
        }

        private bool IsPinching()
        {
            return IsPinching(rightHand) || IsPinching(leftHand);
        }

        private static bool IsPinching(OVRHand hand)
        {
            return hand != null
                   && hand.IsTracked
                   && hand.GetFingerIsPinching(OVRHand.HandFinger.Index);
        }

        /// <summary>Called from the pinch handler or a UI button.</summary>
        public void Confirm()
        {
            if (_state == State.Placed || ghost == null || !ghost.gameObject.activeSelf) return;

            var anchorGo = new GameObject("BoardAnchor");
            anchorGo.transform.SetPositionAndRotation(ghost.position, ghost.rotation);

            Transform board;
            if (boardPrefab != null)
            {
                var instance = Instantiate(boardPrefab, anchorGo.transform);
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = Quaternion.identity;
                board = instance.transform;
            }
            else if (boardRoot != null)
            {
                board = boardRoot;
                board.SetParent(anchorGo.transform, false);
                board.localPosition = Vector3.zero;
                board.localRotation = Quaternion.identity;
            }
            else
            {
                Debug.LogError("[SurfacePlacer] neither boardPrefab nor boardRoot is assigned");
                return;
            }

            Board = board;
            _state = State.Placed;

            ghost.gameObject.SetActive(false);

            if (!_manualMode) AttachSpatialAnchor(anchorGo);
            BoardPlaced?.Invoke(Board);
            Debug.Log($"[SurfacePlacer] board placed at {board.position} (manual={_manualMode})");
        }

        /// <summary>Moves the board back into aiming mode.</summary>
        public void ResetPlacement()
        {
            if (Board != null)
            {
                var anchor = Board.parent;
                Destroy(anchor != null ? anchor.gameObject : Board.gameObject);
                Board = null;
            }

            _state = State.Searching;
            _manualMode = false;
        }

        /// <summary>Nudges the placed board by a yaw step (used by the "rotate" button).</summary>
        public void RotatePlaced(float degrees)
        {
            if (Board != null && Board.parent != null)
                Board.parent.Rotate(Vector3.up, degrees, Space.World);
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

        private void OnDrawGizmosSelected()
        {
            if (ghost == null) return;
            Gizmos.color = _manualMode ? new Color(1f, 0.6f, 0f, 0.4f) : new Color(0f, 1f, 0.8f, 0.4f);
            Gizmos.DrawWireCube(ghost.position, new Vector3(boardSizeMeters, boardThicknessMeters, boardSizeMeters));
        }
    }
}
