using System;
using System.Collections.Generic;
using RuneDefense.Gameplay.Combat;
using RuneDefense.Gameplay.Data;
using RuneDefense.Presentation;
using RuneDefense.Runtime;
using RuneDefense.UI;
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
        [SerializeField] private SpellCaster caster;
        [SerializeField] private SpellOrb[] spellOrbs = new SpellOrb[3];
        [SerializeField] private float orbGrabRadiusMeters = .04f;

        /// <summary>Board-local point on the playing surface; fingertips and pointers are projected onto it.</summary>
        public static readonly Vector3 SurfaceLocalPoint = new Vector3(0f, .004f, 0f);

        public event Action<UnitDefinition> UnitPlaced;
        public event Action<UnitDefinition> GrabStarted;
        public event Action HoldCancelled;
        public event Action<string> RuneSummoned;

        public UnitDefinition Held { get; private set; }
        public Unit CarriedUnit { get; private set; }
        public bool IsHolding => Held != null;
        /// <summary>Spell taken from the stand (or by key), cast on release over the board.</summary>
        public SpellDefinition HeldSpell { get; private set; }
        public bool IsHoldingSpell => HeldSpell != null;
        public SpellOrb[] SpellOrbs => spellOrbs;
        public event Action<SpellDefinition> SpellTaken;
        public int Owner => _owner;
        public ShelfItem[] ShelfItems => shelfItems;
        /// <summary>The figurine currently hanging from the hand or pointer (ghost or lifted unit).</summary>
        public Transform HeldVisual => CarriedUnit != null ? CarriedUnit.transform : _ghost != null ? _ghost.transform : null;
        public bool RangeVisible => _rangeRing != null && _rangeRing.gameObject.activeSelf;

        private int _owner = -1;
        private readonly Transform[] _tips = new Transform[2];
        private readonly bool[] _wasPinching = new bool[2];
        private readonly Dictionary<UnitDefinition, GameObject> _ghosts = new Dictionary<UnitDefinition, GameObject>();
        private readonly Vector2Int[] _preview = new Vector2Int[1];
        private GameObject _ghost;
        private bool _built;
        private bool _requirePinch;

        // Hanging carry: the figurine hangs by the top of its head from the pinch point like a pendulum.
        private const float HangLength = .085f;
        private const float HangDamping = 2.6f;
        private const float MaxSwingDegrees = 55f;
        private Vector3 _bob;
        private Vector3 _bobVelocity;
        private bool _hanging;
        private Vector3 _lastPosition;
        private Quaternion _lastRotation;

        // Landing after a drop: the figurine drops from its hanging pose onto the cell.
        private const float SettleSeconds = .2f;
        private Unit _settleUnit;
        private Vector3 _settleFrom, _settleTo;
        private Quaternion _settleRotationFrom, _settleRotationTo;
        private float _settleAge;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static readonly Color InvalidRange = new Color(1f, .3f, .25f);
        private Transform _rangeRing;
        private Renderer _rangeRingRenderer;
        private Renderer _rangeFill;
        private MaterialPropertyBlock _block;
        private Renderer _carryShadow;
        private Transform _spellGhost;
        private Renderer _spellGhostRenderer;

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
                var badge = ghost.GetComponent<UnitBadge>();
                if (badge != null) badge.SetRole(definition.role);
                ghost.SetActive(false);
                _ghosts[definition] = ghost;
            }

            for (var i = 0; i < shelfItems.Length; i++)
                if (shelfItems[i] != null) shelfItems[i].SetLocked(!runtime.IsUnitUnlocked(shelfItems[i].Definition));

            _block = new MaterialPropertyBlock();
            var ring = new GameObject("RangePreview");
            ring.transform.SetParent(transform, false);
            ring.AddComponent<MeshFilter>().sharedMesh = UiMesh.Circle(.04f);
            _rangeRingRenderer = ring.AddComponent<MeshRenderer>();
            _rangeRingRenderer.sharedMaterial = WorldUi.Shared("Fx_RangeRing", Color.white, 1.2f, .3f);
            _rangeRingRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _rangeRing = ring.transform;
            _rangeFill = GlowFx.Create(_rangeRing, "RangeFill", Vector3.zero, 1f, Color.black);
            ring.SetActive(false);
            _carryShadow = ShadowFx.Create(transform, "CarryShadow", Vector3.zero, Vector2.one, new Vector2(0.2f, 0.2f), 0.5f);
            _carryShadow.gameObject.SetActive(false);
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
            UpdateSettle();
            if (!runtime.CanInteract)
            {
                if (IsHolding || IsHoldingSpell) CancelHold();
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
                if (!IsHolding && !IsHoldingSpell && down) TryGrab(tip.position, i);
                if ((!IsHolding && !IsHoldingSpell) || _owner != i) continue;
                if (IsHoldingSpell)
                {
                    UpdateSpell(tip.position);
                    if (_requirePinch) { if (down) _requirePinch = false; }
                    else if (up) ReleaseSpell(tip.position);
                    continue;
                }

                UpdateCarry(tip.position);
                if (_requirePinch) { if (down) _requirePinch = false; }
                else if (up) Release(tip.position);
            }
        }

        private void TryGrab(Vector3 tip, int owner)
        {
            var orb = NearestOrb(tip);
            if (orb != null)
            {
                BeginSpell(orb.Spell, owner);
                return;
            }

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
            if (definition == null || IsHolding || IsHoldingSpell || runtime == null || !runtime.CanInteract) return;
            if (!runtime.IsUnitUnlocked(definition))
            {
                runtime.Notify(definition.displayNameRu + " откроется на следующих заставах");
                return;
            }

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
            _hanging = false;
            _ghosts.TryGetValue(definition, out _ghost);
            GrabStarted?.Invoke(definition);
        }

        private void BeginCarryUnit(Unit unit, int owner)
        {
            if (!runtime.TryLift(unit)) return;
            if (_settleUnit == unit) _settleUnit = null;
            Held = unit.Definition;
            CarriedUnit = unit;
            _owner = owner;
            _requirePinch = false;
            _hanging = false;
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
                Hang(visual.transform, tip);
            }

            if (!inside)
            {
                boardView.ClearPreview();
                HideRange();
                return;
            }

            var level = CarriedUnit != null ? CarriedUnit.Level : 1;
            var kind = runtime.EvaluateDrop(Held, level, CarriedUnit, cell, out _);
            _preview[0] = cell;
            var home = CarriedUnit != null && cell == CarriedUnit.Cell;
            var valid = kind != GameRuntime.DropKind.None || home;
            boardView.SetPreview(_preview, valid);

            var result = runtime.DropResult(kind, Held, level, cell, out var resultLevel);
            ShowRange(runtime.Grid.CellToWorld(cell), UnitStats.Radius(result, resultLevel) * runtime.Grid.CellSize, valid);
        }

        /// <summary>
        /// Pendulum hanging from the pinch point: position-based rope of fixed length with damping and a
        /// swing limit, kept above the board surface. No physics engine, no allocations.
        /// </summary>
        private void Hang(Transform visual, Vector3 pivot)
        {
            var up = boardRoot.up;
            var length = HangLength * visual.lossyScale.y;
            var local = boardRoot.InverseTransformPoint(pivot);
            var minY = SurfaceLocalPoint.y + (length + .01f * boardRoot.lossyScale.x) / boardRoot.lossyScale.y;
            if (local.y < minY)
            {
                local.y = minY;
                pivot = boardRoot.TransformPoint(local);
            }

            var dt = Mathf.Min(Time.deltaTime, .05f);
            if (!_hanging || dt <= 0f)
            {
                _hanging = true;
                _bob = pivot - up * length;
                _bobVelocity = Vector3.zero;
            }
            else
            {
                _bobVelocity += -up * (9.81f * boardRoot.lossyScale.x * dt);
                _bobVelocity *= Mathf.Exp(-HangDamping * dt);
                var next = _bob + _bobVelocity * dt;
                var offset = next - pivot;
                var direction = offset.sqrMagnitude > 1e-10f ? offset.normalized : -up;
                direction = Vector3.RotateTowards(-up, direction, MaxSwingDegrees * Mathf.Deg2Rad, 0f);
                next = pivot + direction * length;
                _bobVelocity = (next - _bob) / dt;
                _bob = next;
            }

            var figureUp = (pivot - _bob).normalized;
            var forward = Vector3.ProjectOnPlane(boardRoot.forward, figureUp);
            var rotation = forward.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(forward, figureUp) : boardRoot.rotation;
            visual.SetPositionAndRotation(_bob, rotation);
            _lastPosition = _bob;
            _lastRotation = rotation;

            // Contact shadow straight below the figurine: sharper and darker the closer it hangs to the board.
            if (_carryShadow != null)
            {
                var below = boardRoot.InverseTransformPoint(_bob);
                var height = Mathf.Max(0f, below.y - SurfaceLocalPoint.y) * boardRoot.lossyScale.y;
                below.y = SurfaceLocalPoint.y + .0005f;
                if (!_carryShadow.gameObject.activeSelf) _carryShadow.gameObject.SetActive(true);
                _carryShadow.transform.SetPositionAndRotation(boardRoot.TransformPoint(below), boardRoot.rotation);
                var size = (.05f + height * 0.5f) * boardRoot.lossyScale.x / Mathf.Max(1e-4f, transform.lossyScale.x);
                _carryShadow.transform.localScale = new Vector3(size, 1f, size);
                ShadowFx.Set(_carryShadow, new Vector2(.15f, .15f), Mathf.Lerp(.55f, .15f, Mathf.Clamp01(height / .25f)));
            }
        }

        private void ShowRange(Vector3 center, float radius, bool valid) =>
            ShowRange(center, radius, valid, valid ? GameRuntime.RangeColor : InvalidRange);

        private void ShowRange(Vector3 center, float radius, bool valid, Color tint)
        {
            if (_rangeRing == null) return;
            if (!_rangeRing.gameObject.activeSelf) _rangeRing.gameObject.SetActive(true);
            var parentScale = Mathf.Max(1e-4f, transform.lossyScale.x);
            var diameter = radius * 2f / parentScale;
            _rangeRing.SetPositionAndRotation(center + boardRoot.up * (.003f * boardRoot.lossyScale.x), boardRoot.rotation);
            _rangeRing.localScale = new Vector3(diameter, 1f, diameter);
            var color = valid ? tint : InvalidRange;
            var pulse = .85f + .15f * Mathf.Sin(Time.time * 6f);
            _block.Clear();
            _block.SetColor(BaseColorId, color * pulse);
            _block.SetColor(EmissionId, color * (1.4f * pulse));
            _rangeRingRenderer.SetPropertyBlock(_block);
            GlowFx.SetColor(_rangeFill, color * .22f);
        }

        private void HideRange()
        {
            if (_rangeRing != null && _rangeRing.gameObject.activeSelf) _rangeRing.gameObject.SetActive(false);
        }

        private void BeginSettle(Unit unit)
        {
            if (unit == null || !unit.IsActive || !_hanging) return;
            _settleUnit = unit;
            _settleFrom = _lastPosition;
            _settleRotationFrom = _lastRotation;
            _settleTo = unit.transform.position;
            _settleRotationTo = boardRoot.rotation;
            _settleAge = 0f;
            unit.transform.SetPositionAndRotation(_settleFrom, _settleRotationFrom);
        }

        private void UpdateSettle()
        {
            if (_settleUnit == null) return;
            if (!_settleUnit.IsActive || _settleUnit.IsCarried)
            {
                _settleUnit = null;
                return;
            }

            _settleAge += Time.deltaTime;
            var t = Mathf.Clamp01(_settleAge / SettleSeconds);
            // Falls (ease-in), then a small bounce on the cell.
            var fall = t * t;
            var bounce = Mathf.Sin(Mathf.Clamp01((t - .7f) / .3f) * Mathf.PI) * .004f * boardRoot.lossyScale.x;
            _settleUnit.transform.SetPositionAndRotation(Vector3.Lerp(_settleFrom, _settleTo, fall) + boardRoot.up * bounce,
                Quaternion.Slerp(_settleRotationFrom, _settleRotationTo, 1f - (1f - t) * (1f - t)));
            if (t >= 1f)
            {
                _settleUnit.transform.SetPositionAndRotation(_settleTo, _settleRotationTo);
                _settleUnit = null;
            }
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
                // Moved or sent home: it drops onto its cell. Merged or fused units are gone already.
                if (unit.IsActive && !unit.IsCarried) BeginSettle(unit);
                _hanging = false;
                return;
            }

            if (inside && runtime.TryPlace(definition, cell))
            {
                if (runtime.Grid.TryGetCell(cell, out var data) && data.occupant is Unit placed && placed.Definition == definition &&
                    placed.Level == 1)
                    BeginSettle(placed);
                UnitPlaced?.Invoke(definition);
            }

            _hanging = false;
        }

        public void CancelHold()
        {
            if (IsHoldingSpell)
            {
                ClearSpell();
                HoldCancelled?.Invoke();
                return;
            }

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
            HideRange();
            if (_carryShadow != null) _carryShadow.gameObject.SetActive(false);
        }

        /// <summary>Picks the shelf figurine or placed unit closest to a pointer ray (mouse, controller).</summary>
        public bool PointerGrab(Ray ray, int owner = -1)
        {
            if (IsHolding || IsHoldingSpell || runtime == null || !runtime.CanInteract) return false;
            var orb = OrbByRay(ray);
            if (orb != null)
            {
                BeginSpell(orb.Spell, owner);
                return IsHoldingSpell;
            }

            // The ray from the player's eye to the board passes over the shelf: the candidate nearest to the
            // ray wins, whether it is a figurine or a placed unit.
            var unit = runtime.FindUnitByRay(ray, unitGrabRadiusMeters * boardRoot.lossyScale.x);
            ShelfItem best = null;
            var closest = shelfGrabRadiusMeters * boardRoot.lossyScale.x;
            if (unit != null)
            {
                var center = unit.transform.position + boardRoot.up * (.03f * boardRoot.lossyScale.x);
                closest = Mathf.Min(closest, Vector3.Distance(center, ray.GetPoint(Vector3.Dot(center - ray.origin, ray.direction))));
            }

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

            if (unit != null) BeginCarryUnit(unit, owner);
            return IsHolding;
        }

        public void PointerMove(Vector3 world)
        {
            if (IsHoldingSpell) UpdateSpell(world);
            else if (IsHolding) UpdateCarry(world);
        }

        public void PointerUp(Vector3 world)
        {
            if (IsHoldingSpell) ReleaseSpell(world);
            else if (IsHolding) Release(world);
        }

        /// <summary>Key or controller shortcut: puts spell N from the stand into the hand.</summary>
        public bool SummonSpell(int index, int owner = -1)
        {
            if (IsHolding || IsHoldingSpell || spellOrbs == null || index < 0 || index >= spellOrbs.Length || spellOrbs[index] == null) return false;
            BeginSpell(spellOrbs[index].Spell, owner);
            _requirePinch = IsHoldingSpell && owner >= 0;
            return IsHoldingSpell;
        }

        private void BeginSpell(SpellDefinition spell, int owner)
        {
            if (spell == null || caster == null) return;
            if (!caster.CanCast(spell, out var reason))
            {
                if (reason != null) runtime.Notify(reason);
                return;
            }

            PrepareGhosts();
            HeldSpell = spell;
            _owner = owner;
            _requirePinch = false;
            if (_spellGhost == null) BuildSpellGhost();
            SpellTaken?.Invoke(spell);
        }

        private void BuildSpellGhost()
        {
            var go = new GameObject("HeldSpell");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = UiMesh.Gem();
            _spellGhostRenderer = go.AddComponent<MeshRenderer>();
            _spellGhostRenderer.sharedMaterial = WorldUi.Shared("SpellGem", Color.white, 2f, 0.7f);
            _spellGhostRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _spellGhost = go.transform;
            go.SetActive(false);
        }

        private void UpdateSpell(Vector3 tip)
        {
            var inside = Resolve(tip, out var world, out _);
            var scale = boardRoot.lossyScale.x;
            if (_spellGhost != null)
            {
                if (!_spellGhost.gameObject.activeSelf) _spellGhost.gameObject.SetActive(true);
                // The gem rides on the fingertip (pointer: hovers over the aimed point).
                var local = boardRoot.InverseTransformPoint(tip);
                var at = local.y < .03f ? tip + boardRoot.up * (.04f * scale) : tip;
                _spellGhost.SetPositionAndRotation(at, Quaternion.Euler(0f, Time.time * 120f, 0f));
                var size = .018f * scale / Mathf.Max(1e-4f, transform.lossyScale.x);
                _spellGhost.localScale = new Vector3(size, size * 1.4f, size);
                _block.Clear();
                _block.SetColor(BaseColorId, HeldSpell.color);
                _block.SetColor(EmissionId, HeldSpell.color * 2.2f);
                _spellGhostRenderer.SetPropertyBlock(_block);
            }

            if (!inside)
            {
                HideRange();
                return;
            }

            ShowRange(world, HeldSpell.radiusCells * runtime.Grid.CellSize, true, HeldSpell.color);
        }

        private void ReleaseSpell(Vector3 tip)
        {
            var spell = HeldSpell;
            var inside = Resolve(tip, out var world, out _);
            ClearSpell();
            if (inside) caster.TryCast(spell, world);
        }

        private void ClearSpell()
        {
            HeldSpell = null;
            _owner = -1;
            _requirePinch = false;
            if (_spellGhost != null) _spellGhost.gameObject.SetActive(false);
            HideRange();
        }

        private SpellOrb NearestOrb(Vector3 tip)
        {
            if (spellOrbs == null) return null;
            SpellOrb best = null;
            var closest = orbGrabRadiusMeters * boardRoot.lossyScale.x;
            for (var i = 0; i < spellOrbs.Length; i++)
            {
                var orb = spellOrbs[i];
                if (orb == null) continue;
                var d = Vector3.Distance(tip, orb.GrabPoint);
                if (d >= closest) continue;
                closest = d;
                best = orb;
            }

            return best;
        }

        private SpellOrb OrbByRay(Ray ray)
        {
            if (spellOrbs == null) return null;
            SpellOrb best = null;
            var closest = orbGrabRadiusMeters * boardRoot.lossyScale.x * .8f;
            for (var i = 0; i < spellOrbs.Length; i++)
            {
                var orb = spellOrbs[i];
                if (orb == null) continue;
                var center = orb.GrabPoint;
                var along = Vector3.Dot(center - ray.origin, ray.direction);
                if (along <= 0f) continue;
                var d = Vector3.Distance(center, ray.GetPoint(along));
                if (d >= closest) continue;
                closest = d;
                best = orb;
            }

            return best;
        }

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
