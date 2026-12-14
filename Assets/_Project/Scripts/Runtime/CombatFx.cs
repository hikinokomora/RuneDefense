using RuneDefense.Gameplay.Combat;
using RuneDefense.Gameplay.Core;
using RuneDefense.Gameplay.Data;
using RuneDefense.UI;
using UnityEngine;

namespace RuneDefense.Runtime
{
    /// <summary>
    /// Readable combat feedback at tabletop scale, all pooled: arrows and bolts fly on an arc, catapult
    /// stones on a high lob, meteors fall from the sky onto a glowing target mark, area attacks send a
    /// ground ring, impacts flash a light pool. Presentation only; allocates nothing after Awake.
    /// </summary>
    public sealed class CombatFx : MonoBehaviour
    {
        private const float ArrowSeconds = 0.18f;
        private const float BoltSeconds = 0.12f;
        private const float RingSeconds = 0.35f;
        private const float RangeSeconds = 1.4f;
        private const int BallCount = 10;
        private const int GlowCount = 10;
        private const int RangeCount = 3;

        private struct Arrow
        {
            public Transform Transform;
            public Renderer Tip;
            public Vector3 From, To;
            public float Age, Duration, Arc;
            public bool Active;
        }

        private struct Ball
        {
            public Transform Transform;
            public Renderer Renderer;
            public Transform TrailNear, TrailFar;
            public Vector3 From, To;
            public float Age, Duration, Arc, Size;
            public bool Meteor, Active;
        }

        private struct Ring
        {
            public Transform Transform;
            public Renderer Renderer;
            public float Radius;
            public float Age, Duration;
            public Color Color;
            public bool Active, Static;
        }

        private struct Glow
        {
            public Renderer Renderer;
            public float Diameter, Age, Duration;
            public Color Color;
            public bool Grow, Active;
        }

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        public static readonly Color FireColor = new Color(1f, 0.48f, 0.1f);
        private static readonly Color DustColor = new Color(0.62f, 0.55f, 0.45f);
        private static readonly Color FrostColor = new Color(0.5f, 0.9f, 1f);
        private static readonly Color SteelColor = new Color(0.85f, 0.85f, 0.9f);
        private static readonly Color IronColor = new Color(0.35f, 0.36f, 0.4f);
        private static readonly Color StoneColor = new Color(0.55f, 0.52f, 0.48f);
        private static readonly Color MeteorColor = new Color(1f, 0.42f, 0.12f);

        private Arrow[] _arrows;
        private Ball[] _balls;
        private Ring[] _rings;
        private Ring[] _ranges;
        private Glow[] _glows;
        private MaterialPropertyBlock _block;
        private float _scale = 1f;
        private int _frostSkip;

        private void Awake()
        {
            _block = new MaterialPropertyBlock();
            var arrowMesh = UiMesh.Slab(0.0025f, 0.03f, 0.0025f, 0.0008f, 0.0004f);
            var tipMesh = UiMesh.Gem();
            var shaft = WorldUi.Shared("Fx_ArrowShaft", new Color(0.5f, 0.36f, 0.2f), 0f, 0.2f);
            var tip = WorldUi.Shared("Fx_ArrowTip", SteelColor, 0.3f, 0.6f);

            _arrows = new Arrow[PerformanceBudget.MaxProjectiles];
            for (var i = 0; i < _arrows.Length; i++)
            {
                var root = new GameObject("Arrow").transform;
                root.SetParent(transform, false);
                Part(root, arrowMesh, shaft, new Vector3(0f, -0.00125f, -0.015f), Vector3.one);
                var head = Part(root, tipMesh, tip, new Vector3(0f, 0f, 0.016f), new Vector3(0.006f, 0.006f, 0.008f));
                head.localRotation = Quaternion.Euler(90f, 0f, 0f);
                root.gameObject.SetActive(false);
                _arrows[i] = new Arrow { Transform = root, Tip = head.GetComponent<Renderer>() };
            }

            var ballMaterial = WorldUi.Shared("Fx_Ball", StoneColor, 0.5f, 0.2f);
            var trailMaterial = WorldUi.Shared("Fx_MeteorTrail", MeteorColor, 2.5f, 0.2f);
            _balls = new Ball[BallCount];
            for (var i = 0; i < _balls.Length; i++)
            {
                var part = Part(transform, tipMesh, ballMaterial, Vector3.zero, Vector3.one);
                part.name = "Ball";
                part.gameObject.SetActive(false);
                var near = Part(transform, tipMesh, trailMaterial, Vector3.zero, Vector3.one);
                var far = Part(transform, tipMesh, trailMaterial, Vector3.zero, Vector3.one);
                near.name = far.name = "MeteorTrail";
                near.gameObject.SetActive(false);
                far.gameObject.SetActive(false);
                _balls[i] = new Ball { Transform = part, Renderer = part.GetComponent<Renderer>(), TrailNear = near, TrailFar = far };
            }

            var ringMesh = UiMesh.Frame(1f, 1f, 0.29f, 0.06f, 0f);
            var ringMaterial = WorldUi.Shared("Fx_Ring", Color.white, 1.2f, 0.3f);
            _rings = new Ring[PerformanceBudget.MaxParticleSystems];
            for (var i = 0; i < _rings.Length; i++) _rings[i] = NewRing("Ring", ringMesh, ringMaterial);

            var rangeMesh = UiMesh.Circle(0.035f);
            _ranges = new Ring[RangeCount];
            for (var i = 0; i < _ranges.Length; i++) _ranges[i] = NewRing("RangeFlash", rangeMesh, ringMaterial);

            _glows = new Glow[GlowCount];
            for (var i = 0; i < _glows.Length; i++)
            {
                var renderer = GlowFx.Create(transform, "GlowFlash", Vector3.zero, 1f, Color.black);
                renderer.gameObject.SetActive(false);
                _glows[i] = new Glow { Renderer = renderer };
            }
        }

        private Ring NewRing(string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.SetActive(false);
            return new Ring { Transform = go.transform, Renderer = renderer };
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
        internal void Reposition(Matrix4x4 delta, float ratio)
        {
            _scale *= ratio;
            for (var i = 0; i < _arrows.Length; i++)
            {
                _arrows[i].From = delta.MultiplyPoint3x4(_arrows[i].From);
                _arrows[i].To = delta.MultiplyPoint3x4(_arrows[i].To);
            }
            for (var i = 0; i < _balls.Length; i++)
            {
                _balls[i].From = delta.MultiplyPoint3x4(_balls[i].From);
                _balls[i].To = delta.MultiplyPoint3x4(_balls[i].To);
            }
            for (var i = 0; i < _ranges.Length; i++) _ranges[i].Radius *= ratio;
            for (var i = 0; i < _rings.Length; i++) _rings[i].Radius *= ratio;
            for (var i = 0; i < _glows.Length; i++) _glows[i].Diameter *= ratio;
        }

        public void SetScale(float scale) => _scale = scale;

        /// <summary>Meteors currently falling (verification captures).</summary>
        public int MeteorsInFlight
        {
            get
            {
                var count = 0;
                for (var i = 0; i < _balls.Length; i++)
                    if (_balls[i].Active && _balls[i].Meteor && _balls[i].Age > _balls[i].Duration * 0.5f) count++;
                return count;
            }
        }

        /// <summary>Time.time of the last delayed impact (boulder or meteor).</summary>
        public float LastImpactTime { get; private set; } = -10f;

        /// <summary>Time.time of the last meteor impact.</summary>
        public float LastMeteorImpactTime { get; private set; } = -10f;

        public void OnAttack(Unit unit, float cellSize)
        {
            var definition = unit.Definition;
            if (definition == null) return;
            var origin = unit.transform.position;
            var muzzle = origin + Vector3.up * 0.05f * _scale;
            var target = unit.LastTargetPosition + Vector3.up * 0.025f * _scale;
            switch (definition.fx)
            {
                case UnitFx.Arrow:
                    Shoot(muzzle, target, ArrowSeconds, 0.02f, SteelColor, 0.3f);
                    break;
                case UnitFx.FireArrow:
                    Shoot(muzzle, target, ArrowSeconds, 0.02f, FireColor, 2.5f);
                    break;
                case UnitFx.FrostArrow:
                    Shoot(muzzle, target, ArrowSeconds, 0.02f, FrostColor, 2f);
                    break;
                case UnitFx.Bolt:
                    Shoot(origin + Vector3.up * 0.04f * _scale, target, BoltSeconds, 0.006f, IronColor, 0.2f);
                    break;
                case UnitFx.Thrust:
                    PlayRing(unit.LastTargetPosition, cellSize * 0.3f, SteelColor);
                    break;
                case UnitFx.Slam:
                    PlayRing(unit.LastTargetPosition, cellSize * 0.6f, DustColor);
                    break;
                case UnitFx.Boulder:
                    LobFrom(origin + Vector3.up * 0.07f * _scale, unit.LastTargetPosition, Mathf.Max(0.2f, definition.castDelaySeconds),
                        0.09f, 0.014f, false);
                    break;
                case UnitFx.Meteor:
                    var side = (origin - unit.LastTargetPosition).normalized;
                    Meteor(unit.LastTargetPosition, side, definition.aoeRadiusCells * cellSize, definition.castDelaySeconds, 0.03f);
                    Flash(origin + Vector3.up * 0.002f * _scale, cellSize * 1.2f, new Color(1f, 0.5f, 0.9f), 0.5f, false);
                    break;
                case UnitFx.Fire:
                    PlayRing(origin, UnitStats.Radius(definition, unit.Level) * cellSize, FireColor);
                    Flash(origin, cellSize * 1.6f, FireColor * 0.6f, 0.35f, false);
                    break;
                case UnitFx.Frost:
                    if (++_frostSkip % 3 == 0) PlayRing(origin, UnitStats.Radius(definition, unit.Level) * cellSize, FrostColor);
                    break;
            }
        }

        /// <summary>A delayed area hit landed (boulder, meteor).</summary>
        public void OnImpact(Unit unit, Vector3 point, float cellSize)
        {
            var definition = unit.Definition;
            if (definition == null) return;
            LastImpactTime = Time.time;
            var radius = definition.aoeRadiusCells * cellSize;
            if (definition.fx == UnitFx.Meteor)
            {
                MeteorBlast(point, radius);
            }
            else
            {
                PlayRing(point, radius, new Color(0.85f, 0.75f, 0.55f) * 1.3f);
                PlayRing(point, radius * 0.5f, new Color(0.85f, 0.75f, 0.55f));
                Flash(point, radius * 2.2f, new Color(0.9f, 0.7f, 0.45f) * 1.1f, 0.35f, false);
            }
        }

        /// <summary>Plain arrow between two points (defenders shooting at the dragon).</summary>
        public void ShootArrow(Vector3 from, Vector3 to) => Shoot(from, to, ArrowSeconds * 1.6f, 0.01f, SteelColor, 0.3f);

        /// <summary>Meteor falling onto the point with a swelling target mark; the blast is <see cref="MeteorBlast"/>.</summary>
        public void Meteor(Vector3 target, Vector3 fromSide, float radius, float delay, float size)
        {
            var fall = target + fromSide * (0.08f * _scale) + Vector3.up * (0.4f * _scale);
            var duration = Mathf.Max(0.2f, delay);
            LobFrom(fall, target, duration, 0f, size, true);
            Flash(target, radius * 2.4f, MeteorColor * 1.5f, duration, true);
        }

        public void MeteorBlast(Vector3 point, float radius)
        {
            LastImpactTime = Time.time;
            LastMeteorImpactTime = Time.time;
            PlayRing(point, radius, MeteorColor * 1.4f);
            PlayRing(point, radius * 0.55f, new Color(1f, 0.9f, 0.5f) * 1.4f);
            Flash(point, radius * 3.6f, new Color(1f, 0.5f, 0.15f) * 2.2f, 0.7f, false);
            Flash(point, radius * 1.4f, new Color(1f, 0.9f, 0.6f) * 2f, 0.25f, false);
        }

        private void Shoot(Vector3 from, Vector3 to, float duration, float arc, Color tip, float emission)
        {
            for (var i = 0; i < _arrows.Length; i++)
            {
                if (_arrows[i].Active) continue;
                ref var arrow = ref _arrows[i];
                arrow.From = from;
                arrow.To = to;
                arrow.Age = 0f;
                arrow.Duration = duration;
                arrow.Arc = arc;
                arrow.Active = true;
                arrow.Transform.position = from;
                arrow.Transform.gameObject.SetActive(true);
                _block.Clear();
                _block.SetColor(BaseColorId, tip);
                _block.SetColor(EmissionId, tip * emission);
                arrow.Tip.SetPropertyBlock(_block);
                return;
            }
        }

        private void LobFrom(Vector3 from, Vector3 to, float duration, float arc, float size, bool meteor)
        {
            for (var i = 0; i < _balls.Length; i++)
            {
                if (_balls[i].Active) continue;
                ref var ball = ref _balls[i];
                ball.From = from;
                ball.To = to + Vector3.up * (size * 0.4f * _scale);
                ball.Age = 0f;
                ball.Duration = duration;
                ball.Arc = arc;
                ball.Size = size;
                ball.Meteor = meteor;
                ball.Active = true;
                ball.Transform.position = from;
                var local = size * _scale / Mathf.Max(1e-4f, transform.lossyScale.x);
                ball.Transform.localScale = Vector3.one * local;
                ball.Transform.gameObject.SetActive(true);
                ball.TrailNear.localScale = Vector3.one * (local * 0.7f);
                ball.TrailFar.localScale = Vector3.one * (local * 0.45f);
                ball.TrailNear.gameObject.SetActive(meteor);
                ball.TrailFar.gameObject.SetActive(meteor);
                var color = meteor ? MeteorColor : StoneColor;
                _block.Clear();
                _block.SetColor(BaseColorId, color);
                _block.SetColor(EmissionId, meteor ? color * 3f : Color.black);
                ball.Renderer.SetPropertyBlock(_block);
                return;
            }
        }

        public void PlayRing(Vector3 position, float radius, Color color) => Spawn(_rings, position, radius, color, RingSeconds, false);

        /// <summary>Slow wide ring of light rolling over the whole board (a wave was beaten).</summary>
        public void Sweep(Vector3 position, float radius, Color color) => Spawn(_rings, position, radius, color, 1.2f, false);

        /// <summary>Thin circle showing an attack radius for a moment (after placing or merging).</summary>
        public void ShowRange(Vector3 position, float radius, Color color) => Spawn(_ranges, position, radius, color, RangeSeconds, true);

        private void Spawn(Ring[] pool, Vector3 position, float radius, Color color, float duration, bool isStatic)
        {
            for (var i = 0; i < pool.Length; i++)
            {
                if (pool[i].Active) continue;
                ref var ring = ref pool[i];
                ring.Active = true;
                ring.Age = 0f;
                ring.Duration = duration;
                ring.Static = isStatic;
                ring.Radius = radius;
                ring.Color = color;
                ring.Transform.position = position + Vector3.up * 0.003f * _scale;
                ring.Transform.gameObject.SetActive(true);
                return;
            }
        }

        /// <summary>Light pool on the ground: a burst that fades, or (grow) a mark that swells until the impact.</summary>
        public void Flash(Vector3 position, float diameter, Color color, float duration, bool grow)
        {
            for (var i = 0; i < _glows.Length; i++)
            {
                if (_glows[i].Active) continue;
                ref var glow = ref _glows[i];
                glow.Active = true;
                glow.Age = 0f;
                glow.Duration = duration;
                glow.Diameter = diameter;
                glow.Color = color;
                glow.Grow = grow;
                glow.Renderer.transform.position = position + Vector3.up * 0.002f * _scale;
                glow.Renderer.gameObject.SetActive(true);
                return;
            }
        }

        private void Update()
        {
            var dt = Time.deltaTime;
            var inverseScale = 1f / Mathf.Max(1e-4f, transform.lossyScale.x);
            for (var i = 0; i < _arrows.Length; i++)
            {
                if (!_arrows[i].Active) continue;
                ref var arrow = ref _arrows[i];
                arrow.Age += dt;
                var t = arrow.Age / arrow.Duration;
                if (t >= 1f)
                {
                    arrow.Active = false;
                    arrow.Transform.gameObject.SetActive(false);
                    continue;
                }

                // Shallow arc, nose along the velocity.
                var position = ArcPoint(arrow.From, arrow.To, t, arrow.Arc);
                var ahead = ArcPoint(arrow.From, arrow.To, Mathf.Min(1f, t + 0.05f), arrow.Arc);
                arrow.Transform.position = position;
                var forward = ahead - position;
                if (forward.sqrMagnitude > 1e-8f) arrow.Transform.rotation = Quaternion.LookRotation(forward);
            }

            for (var i = 0; i < _balls.Length; i++)
            {
                if (!_balls[i].Active) continue;
                ref var ball = ref _balls[i];
                ball.Age += dt;
                var t = ball.Age / ball.Duration;
                if (t >= 1f)
                {
                    ball.Active = false;
                    ball.Transform.gameObject.SetActive(false);
                    ball.TrailNear.gameObject.SetActive(false);
                    ball.TrailFar.gameObject.SetActive(false);
                    continue;
                }

                // Meteors accelerate as they fall and drag a glowing tail; stones follow a symmetric lob.
                var k = ball.Meteor ? t * t : t;
                ball.Transform.position = ArcPoint(ball.From, ball.To, k, ball.Arc);
                ball.Transform.rotation = Quaternion.Euler(t * 540f, t * 320f, 0f);
                if (ball.Meteor)
                {
                    var near = Mathf.Max(0f, t - 0.08f);
                    var far = Mathf.Max(0f, t - 0.16f);
                    ball.TrailNear.position = ArcPoint(ball.From, ball.To, near * near, ball.Arc);
                    ball.TrailFar.position = ArcPoint(ball.From, ball.To, far * far, ball.Arc);
                }
            }

            UpdateRings(_rings, dt, inverseScale);
            UpdateRings(_ranges, dt, inverseScale);

            for (var i = 0; i < _glows.Length; i++)
            {
                if (!_glows[i].Active) continue;
                ref var glow = ref _glows[i];
                glow.Age += dt;
                var t = glow.Age / glow.Duration;
                if (t >= 1f)
                {
                    glow.Active = false;
                    glow.Renderer.gameObject.SetActive(false);
                    continue;
                }

                float size, intensity;
                if (glow.Grow)
                {
                    size = Mathf.Lerp(0.3f, 1f, t);
                    intensity = Mathf.Lerp(0.2f, 1f, t * t) * (0.85f + 0.15f * Mathf.Sin(glow.Age * 30f));
                }
                else
                {
                    size = Mathf.Lerp(0.6f, 1f, 1f - (1f - t) * (1f - t));
                    intensity = (1f - t) * (1f - t);
                }

                var diameter = glow.Diameter * size * inverseScale;
                glow.Renderer.transform.localScale = new Vector3(diameter, 1f, diameter);
                GlowFx.SetColor(glow.Renderer, glow.Color * intensity);
            }
        }

        private Vector3 ArcPoint(Vector3 from, Vector3 to, float t, float arc)
        {
            return Vector3.Lerp(from, to, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * arc * _scale);
        }

        private void UpdateRings(Ring[] pool, float dt, float inverseScale)
        {
            for (var i = 0; i < pool.Length; i++)
            {
                if (!pool[i].Active) continue;
                ref var ring = ref pool[i];
                ring.Age += dt;
                var t = ring.Age / ring.Duration;
                if (t >= 1f)
                {
                    ring.Active = false;
                    ring.Transform.gameObject.SetActive(false);
                    continue;
                }

                // Radius is in world metres; the parent (board root) may be scaled.
                var grow = ring.Static ? Mathf.Lerp(0.9f, 1f, Mathf.Min(1f, t * 6f)) : Mathf.Lerp(0.35f, 1f, 1f - (1f - t) * (1f - t));
                var size = ring.Radius * 2f * grow * inverseScale;
                ring.Transform.localScale = new Vector3(size, 1f, size);
                var fade = ring.Static ? 1f - t * t : 1f - t;
                _block.Clear();
                _block.SetColor(BaseColorId, ring.Color * fade);
                _block.SetColor(EmissionId, ring.Color * (1.5f * fade));
                ring.Renderer.SetPropertyBlock(_block);
            }
        }
    }
}
