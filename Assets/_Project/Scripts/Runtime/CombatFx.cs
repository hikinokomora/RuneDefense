using RuneDefense.Gameplay.Combat;
using RuneDefense.Gameplay.Core;
using RuneDefense.Gameplay.Data;
using RuneDefense.UI;
using UnityEngine;

namespace RuneDefense.Runtime
{
    /// <summary>
    /// Readable combat feedback at tabletop scale, all pooled: arrows fly from archers to their target on
    /// an arc, fire totems and golems send a ground ring, frost spirits a cold ring. Damage stays instant
    /// in the logic; this is presentation only and allocates nothing after Awake.
    /// </summary>
    public sealed class CombatFx : MonoBehaviour
    {
        private const float ArrowSeconds = 0.18f;
        private const float RingSeconds = 0.35f;

        private struct Arrow
        {
            public Transform Transform;
            public Vector3 From, To;
            public float Age;
            public bool Active;
        }

        private struct Ring
        {
            public Transform Transform;
            public Renderer Renderer;
            public float Radius;
            public float Age;
            public Color Color;
            public bool Active;
        }

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static readonly Color FireColor = new Color(1f, 0.48f, 0.1f);
        private static readonly Color DustColor = new Color(0.62f, 0.55f, 0.45f);
        private static readonly Color FrostColor = new Color(0.5f, 0.9f, 1f);

        private Arrow[] _arrows;
        private Ring[] _rings;
        private MaterialPropertyBlock _block;
        private float _scale = 1f;
        private int _frostSkip;

        private void Awake()
        {
            _block = new MaterialPropertyBlock();
            var arrowMesh = UiMesh.Slab(0.0025f, 0.03f, 0.0025f, 0.0008f, 0.0004f);
            var tipMesh = UiMesh.Gem();
            var shaft = WorldUi.Shared("Fx_ArrowShaft", new Color(0.5f, 0.36f, 0.2f), 0f, 0.2f);
            var tip = WorldUi.Shared("Fx_ArrowTip", new Color(0.85f, 0.85f, 0.9f), 0.3f, 0.6f);

            _arrows = new Arrow[PerformanceBudget.MaxProjectiles];
            for (var i = 0; i < _arrows.Length; i++)
            {
                var root = new GameObject("Arrow").transform;
                root.SetParent(transform, false);
                Part(root, arrowMesh, shaft, new Vector3(0f, -0.00125f, -0.015f), Vector3.one);
                var head = Part(root, tipMesh, tip, new Vector3(0f, 0f, 0.016f), new Vector3(0.006f, 0.006f, 0.008f));
                head.localRotation = Quaternion.Euler(90f, 0f, 0f);
                root.gameObject.SetActive(false);
                _arrows[i] = new Arrow { Transform = root };
            }

            var ringMesh = UiMesh.Frame(1f, 1f, 0.29f, 0.06f, 0f);
            var ringMaterial = WorldUi.Shared("Fx_Ring", Color.white, 1.2f, 0.3f);
            _rings = new Ring[PerformanceBudget.MaxParticleSystems];
            for (var i = 0; i < _rings.Length; i++)
            {
                var go = new GameObject("Ring");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = ringMesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = ringMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                go.SetActive(false);
                _rings[i] = new Ring { Transform = go.transform, Renderer = renderer };
            }
        }

        private static Transform Part(Transform parent, Mesh mesh, Material material, Vector3 local, Vector3 scale)
        {
            var go = new GameObject("Part");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        /// <summary>Board scale (small tables) applied to effect sizes.</summary>
        public void SetScale(float scale) => _scale = scale;

        public void OnAttack(Unit unit, float cellSize)
        {
            var definition = unit.Definition;
            if (definition == null) return;
            var origin = unit.transform.position;
            switch (definition.attackKind)
            {
                case UnitAttackKind.SingleTarget when definition.damage < 30f:
                    Shoot(origin + Vector3.up * 0.05f * _scale, unit.LastTargetPosition + Vector3.up * 0.025f * _scale);
                    break;
                case UnitAttackKind.SingleTarget:
                    PlayRing(unit.LastTargetPosition, cellSize * 0.6f, DustColor);
                    break;
                case UnitAttackKind.AreaOfEffect:
                    PlayRing(origin, UnitStats.Radius(definition, unit.Level) * cellSize, FireColor);
                    break;
                case UnitAttackKind.SlowAura:
                    if (++_frostSkip % 3 == 0) PlayRing(origin, UnitStats.Radius(definition, unit.Level) * cellSize, FrostColor);
                    break;
            }
        }

        private void Shoot(Vector3 from, Vector3 to)
        {
            for (var i = 0; i < _arrows.Length; i++)
            {
                if (_arrows[i].Active) continue;
                _arrows[i].From = from;
                _arrows[i].To = to;
                _arrows[i].Age = 0f;
                _arrows[i].Active = true;
                _arrows[i].Transform.position = from;
                _arrows[i].Transform.gameObject.SetActive(true);
                return;
            }
        }

        public void PlayRing(Vector3 position, float radius, Color color)
        {
            for (var i = 0; i < _rings.Length; i++)
            {
                if (_rings[i].Active) continue;
                _rings[i].Active = true;
                _rings[i].Age = 0f;
                _rings[i].Radius = radius;
                _rings[i].Color = color;
                _rings[i].Transform.position = position + Vector3.up * 0.003f * _scale;
                _rings[i].Transform.gameObject.SetActive(true);
                return;
            }
        }

        private void Update()
        {
            var dt = Time.deltaTime;
            for (var i = 0; i < _arrows.Length; i++)
            {
                if (!_arrows[i].Active) continue;
                var arrow = _arrows[i];
                arrow.Age += dt;
                var t = arrow.Age / ArrowSeconds;
                if (t >= 1f)
                {
                    arrow.Active = false;
                    arrow.Transform.gameObject.SetActive(false);
                    _arrows[i] = arrow;
                    continue;
                }

                // Shallow arc, nose along the velocity.
                var height = Vector3.up * (Mathf.Sin(t * Mathf.PI) * 0.02f * _scale);
                var position = Vector3.Lerp(arrow.From, arrow.To, t) + height;
                var ahead = Vector3.Lerp(arrow.From, arrow.To, Mathf.Min(1f, t + 0.05f)) +
                            Vector3.up * (Mathf.Sin(Mathf.Min(1f, t + 0.05f) * Mathf.PI) * 0.02f * _scale);
                arrow.Transform.position = position;
                var forward = ahead - position;
                if (forward.sqrMagnitude > 1e-8f) arrow.Transform.rotation = Quaternion.LookRotation(forward);
                _arrows[i] = arrow;
            }

            for (var i = 0; i < _rings.Length; i++)
            {
                if (!_rings[i].Active) continue;
                var ring = _rings[i];
                ring.Age += dt;
                var t = ring.Age / RingSeconds;
                if (t >= 1f)
                {
                    ring.Active = false;
                    ring.Transform.gameObject.SetActive(false);
                    _rings[i] = ring;
                    continue;
                }

                // Radius is in world metres; the parent (board root) may be scaled.
                var size = ring.Radius * 2f * Mathf.Lerp(0.35f, 1f, 1f - (1f - t) * (1f - t)) / transform.lossyScale.x;
                ring.Transform.localScale = new Vector3(size, 1f, size);
                var fade = 1f - t;
                _block.SetColor(BaseColorId, ring.Color * fade);
                _block.SetColor(EmissionId, ring.Color * (1.5f * fade));
                ring.Renderer.SetPropertyBlock(_block);
                _rings[i] = ring;
            }
        }
    }
}
