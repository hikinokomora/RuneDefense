using System;
using RuneDefense.Gameplay.Data;
using RuneDefense.Presentation;
using RuneDefense.Runtime;
using UnityEngine;

namespace RuneDefense.MR
{
    /// <summary>
    /// Hands-only placement. Pinching near a shelf figurine picks that unit up, the ghost follows
    /// the fingertip, valid cells light up, releasing over the board places the unit.
    /// Also accepts rune summons from <see cref="Gestures.RuneSummonGesture"/>.
    /// </summary>
    public sealed class HandPlacer : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private GameRuntime runtime;
        [SerializeField] private BoardView boardView;
        [SerializeField] private Transform boardRoot;

        [Header("Hands")]
        [SerializeField] private OVRHand[] hands = new OVRHand[2];
        [SerializeField] private OVRSkeleton[] skeletons = new OVRSkeleton[2];

        [Header("Shelf")]
        [SerializeField] private ShelfItem[] shelfItems = new ShelfItem[4];
        [SerializeField] private float shelfGrabRadiusMeters = 0.05f;

        [Header("Placement")]
        [SerializeField] private float placementRayLength = 1.2f;
        [SerializeField] private float maxSnapCells = 1.2f;

        public event Action<UnitDefinition> UnitPlaced;
        public event Action<UnitDefinition> GrabStarted;

        public UnitDefinition Held { get; private set; }
        public bool IsHolding => Held != null;

        private readonly Transform[] _tips = new Transform[2];
        private readonly bool[] _pinching = new bool[2];
        private readonly bool[] _wasPinching = new bool[2];
        private GameObject _ghost;
        private Vector3 _ghostWorldPosition;

        private void Awake()
        {
            if (runtime == null) runtime = FindAnyObjectByType<GameRuntime>();
            if (boardView == null) boardView = FindAnyObjectByType<BoardView>();
            if (hands == null) hands = new OVRHand[2];
            if (skeletons == null) skeletons = new OVRSkeleton[2];
        }

        private void Update()
        {
            if (runtime == null || runtime.Context == null) return;

            for (var handIndex = 0; handIndex < hands.Length; handIndex++)
            {
                var hand = hands[handIndex];
                if (hand == null) continue;

                if (_tips[handIndex] == null) _tips[handIndex] = ResolveIndexTip(handIndex);

                _pinching[handIndex] = hand.IsTracked && hand.GetFingerIsPinching(OVRHand.HandFinger.Index);
                var pinchDown = _pinching[handIndex] && !_wasPinching[handIndex];
                var pinchUp = !_pinching[handIndex] && _wasPinching[handIndex];
                _wasPinching[handIndex] = _pinching[handIndex];

                var tip = _tips[handIndex];
                if (tip == null) continue;

                if (!IsHolding)
                {
                    if (pinchDown) TryGrabShelfItem(tip.position);
                    continue;
                }

                UpdateGhost(tip.position);

                if (pinchUp) Release(tip.position);
            }
        }

        private Transform ResolveIndexTip(int handIndex)
        {
            var skeleton = handIndex < skeletons.Length ? skeletons[handIndex] : null;
            if (skeleton == null || skeleton.Bones == null) return null;

            var bones = skeleton.Bones;
            for (var i = 0; i < bones.Count; i++)
            {
                if (bones[i].Id == OVRSkeleton.BoneId.Hand_IndexTip) return bones[i].Transform;
            }

            return null;
        }

        private void TryGrabShelfItem(Vector3 tipPosition)
        {
            if (shelfItems == null) return;

            ShelfItem closest = null;
            var bestDistance = shelfGrabRadiusMeters;

            for (var i = 0; i < shelfItems.Length; i++)
            {
                var item = shelfItems[i];
                if (item == null || item.Definition == null) continue;

                var delta = tipPosition - item.transform.position;
                delta.y = 0f;
                var distance = delta.magnitude;
                if (distance > bestDistance) continue;
                bestDistance = distance;
                closest = item;
            }

            if (closest == null) return;
            BeginHold(closest.Definition);
        }

        /// <summary>Starts carrying a unit type (from the shelf or from a rune).</summary>
        public void BeginHold(UnitDefinition definition)
        {
            if (definition == null || IsHolding) return;
            if (!runtime.CanAfford(definition))
            {
                Debug.Log($"[HandPlacer] not enough mana for {definition.displayNameRu}");
                return;
            }

            Held = definition;
            if (definition.prefab != null)
            {
                _ghost = Instantiate(definition.prefab);
                _ghost.name = $"Ghost_{definition.name}";
                var colliders = _ghost.GetComponentsInChildren<Collider>(true);
                for (var i = 0; i < colliders.Length; i++) ObjectUtility.Destroy(colliders[i]);
            }

            GrabStarted?.Invoke(definition);
        }

        private void UpdateGhost(Vector3 tipPosition)
        {
            if (!TryResolveBoardPoint(tipPosition, out var world, out var cell)) return;

            _ghostWorldPosition = world;
            if (_ghost != null)
                _ghost.transform.SetPositionAndRotation(world, Quaternion.LookRotation(
                    Vector3.ProjectOnPlane(world - tipPosition, Vector3.up).normalized.magnitude > 0.01f
                        ? Vector3.ProjectOnPlane(world - tipPosition, Vector3.up).normalized
                        : Vector3.forward));

            var valid = runtime.Grid != null && runtime.Grid.CanPlace(cell);
            if (boardView != null && valid)
            {
                _validCells[0] = cell;
                boardView.SetPreview(_validCells, true);
            }
            else if (boardView != null)
            {
                _validCells[0] = cell;
                boardView.SetPreview(_validCells, false);
            }
        }

        private readonly Vector2Int[] _validCells = new Vector2Int[1];

        private bool TryResolveBoardPoint(Vector3 tipPosition, out Vector3 world, out Vector2Int cell)
        {
            world = default;
            cell = default;
            if (runtime.Grid == null || boardRoot == null) return false;

            var boardTop = new Plane(boardRoot.up, boardRoot.position + boardRoot.up * 0.03f);
            var ray = new Ray(tipPosition, Vector3.down);
            if (!boardTop.Raycast(ray, out var distance) || distance > placementRayLength) return false;

            world = ray.GetPoint(distance);
            cell = runtime.Grid.WorldToCell(world);
            return runtime.Grid.TryGetCell(cell, out _);
        }

        private void Release(Vector3 tipPosition)
        {
            var definition = Held;
            ClearGhost();

            if (definition == null) return;

            if (TryResolveBoardPoint(tipPosition, out _, out var cell) && runtime.TryPlace(definition, cell))
            {
                UnitPlaced?.Invoke(definition);
            }
            else
            {
                runtime.TryPlaceAtWorld(definition, tipPosition, maxSnapCells);
            }
        }

        /// <summary>Cancels the current carry (e.g. on wave start).</summary>
        public void CancelHold()
        {
            Held = null;
            ClearGhost();
        }

        /// <summary>Desktop testing: pinch started at a world point (mouse driver).</summary>
        public void DesktopPinchDown(Vector3 worldPoint)
        {
            if (IsHolding) return;
            TryGrabShelfItem(worldPoint);
        }

        /// <summary>Desktop testing: pinch moved to a world point.</summary>
        public void DesktopPinchMove(Vector3 worldPoint)
        {
            if (IsHolding) UpdateGhost(worldPoint);
        }

        /// <summary>Desktop testing: pinch released at a world point.</summary>
        public void DesktopPinchUp(Vector3 worldPoint)
        {
            if (IsHolding) Release(worldPoint);
        }

        private void ClearGhost()
        {
            Held = null;
            if (_ghost != null) ObjectUtility.Destroy(_ghost);
            _ghost = null;
            if (boardView != null) boardView.ClearPreview();
        }

        /// <summary>Called by the rune recognizer: summon a unit by its rune name.</summary>
        public void SummonByRune(string runeName)
        {
            if (string.IsNullOrEmpty(runeName) || IsHolding) return;
            if (shelfItems == null) return;

            for (var i = 0; i < shelfItems.Length; i++)
            {
                var item = shelfItems[i];
                if (item == null || item.Definition == null) continue;
                if (!string.Equals(item.RuneName, runeName, StringComparison.OrdinalIgnoreCase)) continue;
                BeginHold(item.Definition);
                return;
            }
        }
    }
}
