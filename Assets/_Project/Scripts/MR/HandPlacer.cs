using System;
using System.Collections.Generic;
using RuneDefense.Gameplay.Combat;
using RuneDefense.Gameplay.Data;
using RuneDefense.Presentation;
using RuneDefense.Runtime;
using UnityEngine;

namespace RuneDefense.MR
{
    public sealed class HandPlacer : MonoBehaviour
    {
        [SerializeField] private GameRuntime runtime;
        [SerializeField] private BoardView boardView;
        [SerializeField] private Transform boardRoot;
        [SerializeField] private OVRHand[] hands = new OVRHand[2];
        [SerializeField] private OVRSkeleton[] skeletons = new OVRSkeleton[2];
        [SerializeField] private ShelfItem[] shelfItems = new ShelfItem[4];
        [SerializeField] private float shelfGrabRadiusMeters = .065f;
        /// <summary>Board-local point on the playing surface; fingertips and pointers are projected onto it.</summary>
        public static readonly Vector3 SurfaceLocalPoint = new Vector3(0f, .004f, 0f);
        public event Action<UnitDefinition> UnitPlaced;
        public event Action<UnitDefinition> GrabStarted;
        public UnitDefinition Held { get; private set; }
        public bool IsHolding => Held != null;
        public int Owner => _owner;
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
            for (int i = 0; i < shelfItems.Length; i++)
            {
                var definition = shelfItems[i].Definition;
                if (definition == null || definition.prefab == null) continue;
                var ghost = Instantiate(definition.prefab, transform);
                ghost.name = "Preview_" + definition.name;
                var unit = ghost.GetComponent<Unit>();
                if (unit != null) unit.enabled = false;
                ghost.SetActive(false); _ghosts[definition] = ghost;
            }
        }

        private void Update()
        {
            if (runtime == null || runtime.Context == null) return;
            PrepareGhosts();
            if (!runtime.CanInteract) { CancelHold(); return; }
            for (int i = 0; i < hands.Length; i++)
            {
                if (hands[i] == null || skeletons[i] == null) continue;
                bool tracked = hands[i].IsTracked && skeletons[i].IsDataValid;
                if (!tracked)
                {
                    _wasPinching[i] = false;
                    if (_owner == i) CancelHold();
                    continue;
                }
                if (_tips[i] == null)
                {
                    var bones = skeletons[i].Bones;
                    for (int b = 0; b < bones.Count; b++)
                        if (bones[b].Id == OVRSkeleton.BoneId.Hand_IndexTip) _tips[i] = bones[b].Transform;
                }
                if (_tips[i] == null) continue;
                bool pinch = hands[i].GetFingerIsPinching(OVRHand.HandFinger.Index);
                bool down = pinch && !_wasPinching[i];
                bool up = !pinch && _wasPinching[i];
                _wasPinching[i] = pinch;
                if (!IsHolding && down) TryGrab(_tips[i].position, i);
                if (!IsHolding || _owner != i) continue;
                UpdateGhost(_tips[i].position);
                if (_requirePinch) { if (down) _requirePinch = false; }
                else if (up) Release(_tips[i].position);
            }
        }

        private void TryGrab(Vector3 tip, int owner)
        {
            ShelfItem best = null;
            float closest = shelfGrabRadiusMeters;
            for (int i = 0; i < shelfItems.Length; i++)
            {
                var item = shelfItems[i];
                if (item == null) continue;
                float d = Vector3.Distance(tip, item.transform.position + boardRoot.up * .035f);
                if (d >= closest) continue;
                closest = d; best = item;
            }
            if (best != null) BeginHold(best.Definition, owner);
        }

        public void BeginHold(UnitDefinition definition, int owner = -1)
        {
            if (definition == null || IsHolding || runtime == null || !runtime.CanInteract || !runtime.CanAfford(definition)) return;
            PrepareGhosts();
            Held = definition; _owner = owner; _requirePinch = false;
            _ghosts.TryGetValue(definition, out _ghost);
            GrabStarted?.Invoke(definition);
        }

        private bool Resolve(Vector3 tip, out Vector3 world, out Vector2Int cell)
        {
            world = Vector3.zero; cell = default;
            if (runtime.Grid == null || boardRoot == null) return false;
            var local = boardRoot.InverseTransformPoint(tip);
            if (local.y < -.02f || local.y > .40f) return false;
            world = boardRoot.TransformPoint(new Vector3(local.x, SurfaceLocalPoint.y, local.z));
            cell = runtime.Grid.WorldToCell(world);
            return runtime.Grid.TryGetCell(cell, out _);
        }

        private void UpdateGhost(Vector3 tip)
        {
            bool inside = Resolve(tip, out var world, out var cell);
            if (_ghost != null)
            {
                _ghost.SetActive(true);
                _ghost.transform.SetPositionAndRotation(inside ? world : tip, boardRoot.rotation);
            }
            if (!inside) { boardView.ClearPreview(); return; }
            bool valid = runtime.Grid.CanPlace(cell);
            if (runtime.Grid.TryGetCell(cell, out var target) && target.occupant is Unit unit)
                valid = unit.Definition == Held && unit.Level < UnitStats.MaxLevel;
            _preview[0] = cell;
            boardView.SetPreview(_preview, valid && runtime.CanAfford(Held));
        }

        private void Release(Vector3 tip)
        {
            var definition = Held;
            bool inside = Resolve(tip, out _, out var cell);
            CancelHold();
            if (inside && runtime.TryPlace(definition, cell)) UnitPlaced?.Invoke(definition);
        }

        public void CancelHold()
        {
            Held = null; _owner = -1; _requirePinch = false;
            if (_ghost != null) _ghost.SetActive(false);
            _ghost = null;
            if (boardView != null) boardView.ClearPreview();
        }
        /// <summary>Picks the shelf figurine closest to a pointer ray (mouse, controller).</summary>
        public bool DesktopGrab(Ray ray)
        {
            if (IsHolding) return false;
            ShelfItem best = null;
            float closest = shelfGrabRadiusMeters;
            for (int i = 0; i < shelfItems.Length; i++)
            {
                var item = shelfItems[i];
                if (item == null) continue;
                var center = item.transform.position + boardRoot.up * .03f;
                var along = Vector3.Dot(center - ray.origin, ray.direction);
                if (along <= 0f) continue;
                float d = Vector3.Distance(center, ray.GetPoint(along));
                if (d >= closest) continue;
                closest = d; best = item;
            }
            if (best == null) return false;
            BeginHold(best.Definition, -1);
            return IsHolding;
        }
        public void DesktopPinchMove(Vector3 world) { if (IsHolding) UpdateGhost(world); }
        public void DesktopPinchUp(Vector3 world) { if (IsHolding) Release(world); }
        public void SummonByRune(string runeName)
        {
            if (IsHolding) return;
            for (int i = 0; i < shelfItems.Length; i++)
            {
                if (!string.Equals(shelfItems[i].RuneName, runeName, StringComparison.OrdinalIgnoreCase)) continue;
                BeginHold(shelfItems[i].Definition, Application.platform == RuntimePlatform.Android ? 1 : -1);
                _requirePinch = _owner >= 0;
                return;
            }
        }
    }
}
