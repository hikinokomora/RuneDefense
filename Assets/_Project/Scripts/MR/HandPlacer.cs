using System;
using System.Collections.Generic;
using RuneDefense.Gameplay.Combat;
using RuneDefense.Gameplay.Data;
using RuneDefense.Presentation;
using RuneDefense.Runtime;
using UnityEngine;

namespace RuneDefense.MR
{
    /// <summary>
    /// Carrying with hands and pointers. A pinch near a shelf figurine carries a new unit; a pinch near a
    /// placed unit lifts it (move it or merge it into the same type). The carry belongs to the hand that
    /// started it: the other hand is ignored, losing tracking cancels without spending mana.
    /// </summary>
    public sealed class HandPlacer : MonoBehaviour
    {
        [SerializeField] private GameRuntime runtime;
        [SerializeField] private BoardView boardView;
        [SerializeField] private Transform boardRoot;
        [SerializeField] private OVRHand[] hands = new OVRHand[2];
        [SerializeField] private OVRSkeleton[] skeletons = new OVRSkeleton[2];
        [SerializeField] private ShelfItem[] shelfItems = new ShelfItem[4];
        [SerializeField] private float shelfGrabRadiusMeters = .065f;
        [SerializeField] private float unitGrabRadiusMeters = .045f;

        /// <summary>Board-local point on the playing surface; fingertips and pointers are projected onto it.</summary>
        public static readonly Vector3 SurfaceLocalPoint = new Vector3(0f, .004f, 0f);

        public event Action<UnitDefinition> UnitPlaced;
        public event Action<UnitDefinition> GrabStarted;
        public event Action HoldCancelled;
        public event Action<string> RuneSummoned;

        public UnitDefinition Held { get; private set; }
        public Unit CarriedUnit { get; private set; }
        public bool IsHolding => Held != null;
        public int Owner => _owner;
        public ShelfItem[] ShelfItems => shelfItems;

        private int _owner = -1;
        private readonly Transform[] _tips = new Transform[2];
        private readonly bool[] _wasPinching = new bool[2];
        private readonly Dictionary<UnitDefinition, GameObject> _ghosts = new Dictionary<UnitDefinition, GameObject>();
        private readonly Vector2Int[] _preview = new Vector2Int[1];
        private GameObject _ghost;
        private bool _built;
        private bool _requirePinch;

        private void PrepareGhosts()
        {
            if (_built) return;
            _built = true;
            for (var i = 0; i < shelfItems.Length; i++)
            {
                var definition = shelfItems[i].Definition;
                if (definition == null || definition.prefab == null) continue;
                var ghost = Instantiate(definition.prefab, transform);
                ghost.name = "Preview_" + definition.name;
                var unit = ghost.GetComponent<Unit>();
                if (unit != null) unit.enabled = false;
                ghost.SetActive(false);
                _ghosts[definition] = ghost;
            }
        }

        /// <summary>Fingertip of a tracked hand, or null.</summary>
        public Transform TipOf(int index)
        {
            if (index < 0 || index >= hands.Length || hands[index] == null || skeletons[index] == null) return null;
            if (!hands[index].IsTracked || !skeletons[index].IsDataValid) return null;
            if (_tips[index] == null)
            {
                var bones = skeletons[index].Bones;
                for (var b = 0; b < bones.Count; b++)
                    if (bones[b].Id == OVRSkeleton.BoneId.Hand_IndexTip) _tips[index] = bones[b].Transform;
            }

            return _tips[index];
        }

        private void Update()
        {
            if (runtime == null || runtime.Context == null) return;
            PrepareGhosts();
            if (!runtime.CanInteract)
            {
                if (IsHolding) CancelHold();
                return;
            }

            for (var i = 0; i < hands.Length; i++)
            {
                var tip = TipOf(i);
                if (tip == null)
                {
                    _wasPinching[i] = false;
                    if (_owner == i) CancelHold();
                    continue;
                }

                var pinch = hands[i].GetFingerIsPinching(OVRHand.HandFinger.Index);
                var down = pinch && !_wasPinching[i];
                var up = !pinch && _wasPinching[i];
                _wasPinching[i] = pinch;
                if (!IsHolding && down) TryGrab(tip.position, i);
                if (!IsHolding || _owner != i) continue;
                UpdateCarry(tip.position);
                if (_requirePinch) { if (down) _requirePinch = false; }
                else if (up) Release(tip.position);
            }
        }

        private void TryGrab(Vector3 tip, int owner)
        {
            ShelfItem best = null;
            var closest = shelfGrabRadiusMeters * boardRoot.lossyScale.x;
            for (var i = 0; i < shelfItems.Length; i++)
            {
                var item = shelfItems[i];
                if (item == null) continue;
                var d = Vector3.Distance(tip, ShelfGrabPoint(item));
                if (d >= closest) continue;
                closest = d;
                best = item;
            }

            if (best != null)
            {
                BeginHold(best.Definition, owner);
                return;
            }

            var unit = runtime.FindUnitNear(tip, unitGrabRadiusMeters * boardRoot.lossyScale.x);
            if (unit != null) BeginCarryUnit(unit, owner);
        }

        private Vector3 ShelfGrabPoint(ShelfItem item) => item.transform.position + boardRoot.up * (.03f * boardRoot.lossyScale.x);

        /// <summary>Starts carrying a new figurine of the type (shelf, rune, controller).</summary>
        public void BeginHold(UnitDefinition definition, int owner = -1)
        {
            if (definition == null || IsHolding || runtime == null || !runtime.CanInteract) return;
            if (!runtime.CanAfford(definition))
            {
                runtime.Notify("Не хватает маны: " + definition.displayNameRu + " — " + definition.manaCost);
                return;
            }

            PrepareGhosts();
            Held = definition;
            CarriedUnit = null;
            _owner = owner;
            _requirePinch = false;
            _ghosts.TryGetValue(definition, out _ghost);
            GrabStarted?.Invoke(definition);
        }

        private void BeginCarryUnit(Unit unit, int owner)
        {
            if (!runtime.TryLift(unit)) return;
            Held = unit.Definition;
            CarriedUnit = unit;
            _owner = owner;
            _requirePinch = false;
            _ghost = null;
            GrabStarted?.Invoke(unit.Definition);
        }

        private bool Resolve(Vector3 tip, out Vector3 world, out Vector2Int cell)
        {
            world = Vector3.zero;
            cell = default;
            if (runtime.Grid == null || boardRoot == null) return false;
            var local = boardRoot.InverseTransformPoint(tip);
            if (local.y < -.02f || local.y > .40f) return false;
            world = boardRoot.TransformPoint(new Vector3(local.x, SurfaceLocalPoint.y, local.z));
            cell = runtime.Grid.WorldToCell(world);
            return runtime.Grid.TryGetCell(cell, out _);
        }

        private void UpdateCarry(Vector3 tip)
        {
            var inside = Resolve(tip, out var world, out var cell);
            var visual = CarriedUnit != null ? CarriedUnit.gameObject : _ghost;
            if (visual != null)
            {
                if (!visual.activeSelf) visual.SetActive(true);
                // Lifted a little above the cell so the player sees what is under it.
                var lift = boardRoot.up * (.015f * boardRoot.lossyScale.x);
                visual.transform.SetPositionAndRotation(inside ? world + lift : tip, boardRoot.rotation);
            }

            if (!inside)
            {
                boardView.ClearPreview();
                return;
            }

            var level = CarriedUnit != null ? CarriedUnit.Level : 1;
            var kind = runtime.EvaluateDrop(Held, level, CarriedUnit, cell, out _);
            _preview[0] = cell;
            var home = CarriedUnit != null && cell == CarriedUnit.Cell;
            boardView.SetPreview(_preview, kind != GameRuntime.DropKind.None || home);
        }

        private void Release(Vector3 tip)
        {
            var definition = Held;
            var unit = CarriedUnit;
            var inside = Resolve(tip, out _, out var cell);
            ClearCarryState();

            if (unit != null)
            {
                if (inside) runtime.TryDropCarried(unit, cell);
                else runtime.ReturnCarried(unit);
                return;
            }

            if (inside && runtime.TryPlace(definition, cell)) UnitPlaced?.Invoke(definition);
        }

        public void CancelHold()
        {
            var unit = CarriedUnit;
            var wasHolding = IsHolding;
            ClearCarryState();
            if (unit != null) runtime.ReturnCarried(unit);
            if (wasHolding) HoldCancelled?.Invoke();
        }

        private void ClearCarryState()
        {
            Held = null;
            CarriedUnit = null;
            _owner = -1;
            _requirePinch = false;
            if (_ghost != null) _ghost.SetActive(false);
            _ghost = null;
            if (boardView != null) boardView.ClearPreview();
        }

        /// <summary>Picks the shelf figurine or placed unit closest to a pointer ray (mouse, controller).</summary>
        public bool PointerGrab(Ray ray, int owner = -1)
        {
            if (IsHolding || runtime == null || !runtime.CanInteract) return false;
            ShelfItem best = null;
            var closest = shelfGrabRadiusMeters * boardRoot.lossyScale.x;
            for (var i = 0; i < shelfItems.Length; i++)
            {
                var item = shelfItems[i];
                if (item == null) continue;
                var center = ShelfGrabPoint(item);
                var along = Vector3.Dot(center - ray.origin, ray.direction);
                if (along <= 0f) continue;
                var d = Vector3.Distance(center, ray.GetPoint(along));
                if (d >= closest) continue;
                closest = d;
                best = item;
            }

            if (best != null)
            {
                BeginHold(best.Definition, owner);
                return IsHolding;
            }

            var unit = runtime.FindUnitByRay(ray, unitGrabRadiusMeters * boardRoot.lossyScale.x);
            if (unit != null) BeginCarryUnit(unit, owner);
            return IsHolding;
        }

        public void PointerMove(Vector3 world) { if (IsHolding) UpdateCarry(world); }
        public void PointerUp(Vector3 world) { if (IsHolding) Release(world); }

        /// <summary>A recognized rune puts a figurine of its type into the drawing hand.</summary>
        public bool SummonByRune(string runeName, int owner = -1)
        {
            if (IsHolding) return false;
            for (var i = 0; i < shelfItems.Length; i++)
            {
                if (!string.Equals(shelfItems[i].RuneName, runeName, StringComparison.OrdinalIgnoreCase)) continue;
                BeginHold(shelfItems[i].Definition, owner);
                // The drawing pinch is still held or just released: the next pinch release places it.
                _requirePinch = IsHolding && owner >= 0;
                if (IsHolding) RuneSummoned?.Invoke(runeName);
                return IsHolding;
            }

            return false;
        }
    }
}
