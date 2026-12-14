using RuneDefense.Gameplay.Combat;
using RuneDefense.Gameplay.Core;
using RuneDefense.Gameplay.Data;
using RuneDefense.Runtime;
using RuneDefense.UI;
using UnityEngine;

namespace RuneDefense.MR
{
    /// <summary>
    /// Shows what can be improved. Idle: a rising double chevron over every defender the player can afford
    /// to level up (gold: another of the same type) or to fuse (hybrid colour). While a figurine or unit is
    /// carried: only the defenders it would merge or fuse with keep the chevron and get a pulsing ring.
    /// Pooled per unit slot, evaluated every 0.25 s when idle and every frame while carrying; no allocations.
    /// </summary>
    public sealed class UpgradeHints : MonoBehaviour
    {
        private const float IdleRefreshSeconds = .25f;
        private static readonly Color MergeColor = new Color(1f, .82f, .35f);
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        [SerializeField] private GameRuntime runtime;
        [SerializeField] private HandPlacer placer;

        private struct Marker
        {
            public Transform Root, Ring;
            public Renderer Lower, Upper, RingRenderer;
            public Unit Unit;
            public Color Color;
            public bool Arrow, Target;
        }

        private Marker[] _markers;
        private MaterialPropertyBlock _block;
        private float _refresh;

        private void Build()
        {
            _block = new MaterialPropertyBlock();
            var chevron = UiMesh.Chevron();
            var ring = UiMesh.Circle(.12f, 32);
            var material = WorldUi.Shared("Fx_UpgradeArrow", Color.white, 1.5f, .3f);
            _markers = new Marker[PerformanceBudget.MaxUnits];
            for (var i = 0; i < _markers.Length; i++)
            {
                var root = new GameObject("UpgradeHint").transform;
                root.SetParent(transform, false);
                var marker = new Marker
                {
                    Root = root,
                    Lower = Part(root, chevron, material, "ArrowLower"),
                    Upper = Part(root, chevron, material, "ArrowUpper")
                };
                marker.RingRenderer = Part(transform, ring, material, "TargetRing");
                marker.Ring = marker.RingRenderer.transform;
                root.gameObject.SetActive(false);
                marker.Ring.gameObject.SetActive(false);
                _markers[i] = marker;
            }
        }

        private static Renderer Part(Transform parent, Mesh mesh, Material material, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        /// <summary>The defender currently has a level-up or fusion chevron (verification).</summary>
        public bool ShowsUpgrade(Unit unit) => Find(unit, out var i) && _markers[i].Arrow;

        /// <summary>The defender is highlighted as a merge/fusion target of the carried figurine (verification).</summary>
        public bool ShowsTarget(Unit unit) => Find(unit, out var i) && _markers[i].Target;

        private bool Find(Unit unit, out int index)
        {
            index = -1;
            if (_markers == null || unit == null) return false;
            for (var i = 0; i < _markers.Length; i++)
                if (_markers[i].Unit == unit) { index = i; return true; }
            return false;
        }

        private void Update()
        {
            if (runtime == null || placer == null) return;
            if (_markers == null) Build();
            if (runtime.Context == null || !runtime.CanInteract)
            {
                HideFrom(0);
                return;
            }

            var holding = placer.IsHolding || (placer.Left != null && placer.Left.IsHolding);
            _refresh -= Time.deltaTime;
            var evaluate = holding || _refresh <= 0f;
            if (evaluate) _refresh = IdleRefreshSeconds;

            var units = runtime.Units;
            var count = Mathf.Min(units.Count, _markers.Length);
            var board = runtime.BoardTransform;
            var scale = board.lossyScale.x;
            var camera = Camera.main;
            var time = Time.time;

            for (var i = 0; i < count; i++)
            {
                ref var marker = ref _markers[i];
                var unit = units[i];
                if (unit == null || !unit.IsActive || unit.IsCarried)
                {
                    marker.Unit = null;
                    marker.Arrow = marker.Target = false;
                    Show(ref marker, false, false);
                    continue;
                }

                if (evaluate || marker.Unit != unit)
                {
                    marker.Unit = unit;
                    Evaluate(ref marker, unit, holding);
                }

                Show(ref marker, marker.Arrow, marker.Target);
                if (!marker.Arrow && !marker.Target) continue;

                var up = board.up;
                var badge = unit.GetComponent<UnitBadge>();
                var top = (badge != null ? badge.Top : .07f) * unit.transform.lossyScale.y;
                if (marker.Arrow)
                {
                    var bob = Mathf.Sin(time * 4f + i) * .003f * scale;
                    marker.Root.position = unit.transform.position + up * (top + .028f * scale + bob);
                    var toCamera = camera != null ? Vector3.ProjectOnPlane(camera.transform.position - marker.Root.position, up) : board.forward;
                    if (toCamera.sqrMagnitude < 1e-6f) toCamera = board.forward;
                    marker.Root.rotation = Quaternion.LookRotation(up, toCamera);
                    var size = .016f * scale / Mathf.Max(1e-4f, transform.lossyScale.x);
                    marker.Lower.transform.localScale = new Vector3(size, 1f, size);
                    marker.Upper.transform.localScale = new Vector3(size, 1f, size);
                    marker.Lower.transform.localPosition = Vector3.zero;
                    marker.Upper.transform.localPosition = new Vector3(0f, 0f, size * .7f);
                    // The glow climbs from the lower chevron to the upper one.
                    var phase = Mathf.Repeat(time * 1.6f + i * .37f, 1f);
                    Paint(marker.Lower, marker.Color * (.55f + .45f * Mathf.Clamp01(1f - Mathf.Abs(phase - .25f) * 3f)));
                    Paint(marker.Upper, marker.Color * (.55f + .45f * Mathf.Clamp01(1f - Mathf.Abs(phase - .7f) * 3f)));
                }

                if (marker.Target)
                {
                    var pulse = .5f + .5f * Mathf.Sin(time * 7f);
                    var diameter = runtime.Grid.CellSize * (.8f + .12f * pulse) / Mathf.Max(1e-4f, transform.lossyScale.x);
                    marker.Ring.SetPositionAndRotation(unit.transform.position + up * (.004f * scale), board.rotation);
                    marker.Ring.localScale = new Vector3(diameter, 1f, diameter);
                    Paint(marker.RingRenderer, marker.Color * (.7f + .5f * pulse));
                }
            }

            HideFrom(count);
        }

        private void Evaluate(ref Marker marker, Unit unit, bool holding)
        {
            marker.Arrow = marker.Target = false;
            var definition = unit.Definition;
            if (definition == null) return;

            if (holding)
            {
                for (var i = 0; i < 2; i++)
                {
                    var channel = i == 0 ? placer : placer.Left;
                    if (channel == null || !channel.IsHolding) continue;
                    var level = channel.CarriedUnit != null ? channel.CarriedUnit.Level : 1;
                    var kind = runtime.EvaluateDrop(channel.Held, level, channel.CarriedUnit, unit.Cell, out _);
                    if (kind != GameRuntime.DropKind.Merge && kind != GameRuntime.DropKind.Fuse) continue;
                    marker.Arrow = marker.Target = true;
                    marker.Color = kind == GameRuntime.DropKind.Merge ? MergeColor : HybridColor(definition, channel.Held);
                    break;
                }
                return;
            }

            var mana = runtime.Context.Economy.Mana;
            if (definition.onShelf && unit.Level < UnitStats.MaxLevel && mana >= definition.manaCost)
            {
                marker.Arrow = true;
                marker.Color = MergeColor;
                return;
            }

            var fusion = runtime.Fusion;
            if (fusion == null) return;
            var shelf = runtime.ShelfDefinitions;
            for (var i = 0; i < shelf.Length; i++)
            {
                var other = shelf[i];
                if (other == null || mana < other.manaCost) continue;
                var hybrid = fusion.Find(definition, other);
                if (hybrid == null) continue;
                marker.Arrow = true;
                marker.Color = Bright(hybrid.tint);
                return;
            }
        }

        private Color HybridColor(UnitDefinition a, UnitDefinition b)
        {
            var hybrid = runtime.Fusion != null ? runtime.Fusion.Find(a, b) : null;
            return hybrid != null ? Bright(hybrid.tint) : MergeColor;
        }

        // Hybrid tints are multipliers around 1; push them to a readable glow colour.
        private static Color Bright(Color tint)
        {
            var max = Mathf.Max(tint.r, Mathf.Max(tint.g, tint.b));
            return max > 0f ? new Color(tint.r / max, tint.g / max, tint.b / max) : MergeColor;
        }

        private void Paint(Renderer renderer, Color color)
        {
            _block.Clear();
            _block.SetColor(BaseColorId, color);
            _block.SetColor(EmissionId, color * 1.6f);
            renderer.SetPropertyBlock(_block);
        }

        private static void Show(ref Marker marker, bool arrow, bool target)
        {
            if (marker.Root.gameObject.activeSelf != arrow) marker.Root.gameObject.SetActive(arrow);
            if (marker.Ring.gameObject.activeSelf != target) marker.Ring.gameObject.SetActive(target);
        }

        private void HideFrom(int start)
        {
            if (_markers == null) return;
            for (var i = start; i < _markers.Length; i++)
            {
                _markers[i].Unit = null;
                _markers[i].Arrow = _markers[i].Target = false;
                Show(ref _markers[i], false, false);
            }
        }
    }
}
