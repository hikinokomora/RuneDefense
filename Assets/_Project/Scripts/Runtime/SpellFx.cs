using RuneDefense.UI;
using UnityEngine;

namespace RuneDefense.Runtime
{
    /// <summary>
    /// Visuals of player spells that CombatFx does not cover: jagged lightning bolts (thin emissive boxes
    /// per segment) and ice spike fields that rise, hold and sink. Pooled, no allocations after Awake.
    /// </summary>
    public sealed class SpellFx : MonoBehaviour
    {
        private const int SegmentsPerBolt = 4;
        private const int BoltCount = 8;
        private const float BoltSeconds = 0.35f;
        private const int SpikesPerField = 9;
        private const int FieldCount = 3;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        private struct Bolt
        {
            public Vector3 From, To;
            public float Age;
            public Color Color;
            public bool Active;
        }

        private struct Field
        {
            public Vector3 Center;
            public float Radius, Age, Duration;
            public Renderer Glow;
            public Color Color;
            public bool Active;
        }

        private Bolt[] _bolts;
        private Transform[] _segments;
        private Renderer[] _segmentRenderers;
        private Field[] _fields;
        private Transform[] _spikes;
        private Vector3[] _spikeOffsets;
        private float[] _spikeHeights;
        private MaterialPropertyBlock _block;
        private System.Random _random = new System.Random(31);
        private float _scale = 1f;

        internal void Reposition(Matrix4x4 delta, float ratio)
        {
            _scale *= ratio;
            for (var i = 0; i < _fields.Length; i++)
            {
                _fields[i].Center = delta.MultiplyPoint3x4(_fields[i].Center);
                _fields[i].Radius *= ratio;
            }
            for (var i = 0; i < _spikeOffsets.Length; i++)
            {
                _spikeOffsets[i] = delta.MultiplyVector(_spikeOffsets[i]);
                _spikeHeights[i] *= ratio;
            }
            for (var i = 0; i < _bolts.Length; i++)
            {
                _bolts[i].From = delta.MultiplyPoint3x4(_bolts[i].From);
                _bolts[i].To = delta.MultiplyPoint3x4(_bolts[i].To);
            }
        }

        public void SetScale(float scale) => _scale = scale;

        private void Awake()
        {
            _block = new MaterialPropertyBlock();
            var cube = CubeMesh();
            var boltMaterial = WorldUi.Shared("Fx_Lightning", new Color(0.75f, 0.85f, 1f), 3f, 0.5f);
            _bolts = new Bolt[BoltCount];
            _segments = new Transform[BoltCount * SegmentsPerBolt];
            _segmentRenderers = new Renderer[_segments.Length];
            for (var i = 0; i < _segments.Length; i++)
            {
                var go = Part("BoltSegment", cube, boltMaterial);
                _segments[i] = go.transform;
                _segmentRenderers[i] = go.GetComponent<Renderer>();
            }

            var spikeMaterial = WorldUi.Shared("Fx_IceSpike", new Color(0.7f, 0.92f, 1f), 0.8f, 0.8f);
            _fields = new Field[FieldCount];
            _spikes = new Transform[FieldCount * SpikesPerField];
            _spikeOffsets = new Vector3[_spikes.Length];
            _spikeHeights = new float[_spikes.Length];
            for (var i = 0; i < _spikes.Length; i++) _spikes[i] = Part("IceSpike", UiMesh.Gem(), spikeMaterial).transform;
            for (var f = 0; f < _fields.Length; f++)
            {
                var glow = GlowFx.Create(transform, "IceGlow", Vector3.zero, 1f, Color.black);
                glow.gameObject.SetActive(false);
                _fields[f] = new Field { Glow = glow };
            }
        }

        private GameObject Part(string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            go.SetActive(false);
            return go;
        }

        private static Mesh CubeMesh()
        {
            var temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var mesh = temp.GetComponent<MeshFilter>().sharedMesh;
            ObjectUtility.Destroy(temp);
            return mesh;
        }

        private float Rand() => (float)_random.NextDouble();

        /// <summary>One jagged bolt between two points (a strike from the sky or a jump between enemies).</summary>
        public void Lightning(Vector3 from, Vector3 to, Color color)
        {
            for (var b = 0; b < _bolts.Length; b++)
            {
                if (_bolts[b].Active) continue;
                _bolts[b] = new Bolt { From = from, To = to, Age = 0f, Color = color, Active = true };
                // Jagged polyline: inner points pushed sideways and up at random.
                var direction = to - from;
                var side = Vector3.Cross(direction, Vector3.up);
                if (side.sqrMagnitude < 1e-8f) side = Vector3.right;
                side.Normalize();
                var previous = from;
                var amplitude = direction.magnitude * 0.12f;
                for (var s = 0; s < SegmentsPerBolt; s++)
                {
                    var t = (s + 1f) / SegmentsPerBolt;
                    var next = s == SegmentsPerBolt - 1
                        ? to
                        : Vector3.Lerp(from, to, t) + side * ((Rand() - 0.5f) * 2f * amplitude) + Vector3.up * ((Rand() - 0.3f) * amplitude);
                    var segment = _segments[b * SegmentsPerBolt + s];
                    var delta = next - previous;
                    var length = delta.magnitude;
                    segment.position = (previous + next) * 0.5f;
                    segment.rotation = length > 1e-6f ? Quaternion.LookRotation(delta / length) : Quaternion.identity;
                    var local = 1f / Mathf.Max(1e-4f, transform.lossyScale.x);
                    segment.localScale = new Vector3(0.0022f * _scale * local, 0.0022f * _scale * local, length * local);
                    segment.gameObject.SetActive(true);
                    previous = next;
                }

                return;
            }
        }

        /// <summary>Field of ice spikes over the radius for the duration.</summary>
        public void IceField(Vector3 center, float radius, float duration, Color color)
        {
            for (var f = 0; f < _fields.Length; f++)
            {
                if (_fields[f].Active) continue;
                ref var field = ref _fields[f];
                field.Center = center;
                field.Radius = radius;
                field.Age = 0f;
                field.Duration = duration;
                field.Color = color;
                field.Active = true;
                field.Glow.transform.position = center + Vector3.up * (0.002f * _scale);
                var diameter = radius * 2.6f / Mathf.Max(1e-4f, transform.lossyScale.x);
                field.Glow.transform.localScale = new Vector3(diameter, 1f, diameter);
                field.Glow.gameObject.SetActive(true);
                for (var s = 0; s < SpikesPerField; s++)
                {
                    var index = f * SpikesPerField + s;
                    // Ring of six plus three in the middle.
                    var angle = s < 6 ? s / 6f * Mathf.PI * 2f + Rand() * 0.4f : Rand() * Mathf.PI * 2f;
                    var distance = s < 6 ? radius * (0.75f + Rand() * 0.2f) : radius * (0.1f + Rand() * 0.3f);
                    _spikeOffsets[index] = new Vector3(Mathf.Cos(angle) * distance, 0f, Mathf.Sin(angle) * distance);
                    _spikeHeights[index] = (0.03f + Rand() * 0.02f) * _scale;
                    var spike = _spikes[index];
                    spike.position = center + _spikeOffsets[index];
                    spike.rotation = Quaternion.Euler((Rand() - 0.5f) * 30f, Rand() * 360f, (Rand() - 0.5f) * 30f);
                    spike.localScale = Vector3.zero;
                    spike.gameObject.SetActive(true);
                }

                return;
            }
        }

        private void Update()
        {
            var dt = Time.deltaTime;
            var local = 1f / Mathf.Max(1e-4f, transform.lossyScale.x);
            for (var b = 0; b < _bolts.Length; b++)
            {
                if (!_bolts[b].Active) continue;
                ref var bolt = ref _bolts[b];
                bolt.Age += dt;
                var t = bolt.Age / BoltSeconds;
                var done = t >= 1f;
                if (done) bolt.Active = false;
                // Flickers twice before fading.
                var flicker = (Mathf.Repeat(bolt.Age * 30f, 1f) > 0.3f ? 1f : 0.35f) * (1f - t);
                for (var s = 0; s < SegmentsPerBolt; s++)
                {
                    var index = b * SegmentsPerBolt + s;
                    if (done)
                    {
                        _segments[index].gameObject.SetActive(false);
                        continue;
                    }

                    _block.Clear();
                    _block.SetColor(BaseColorId, bolt.Color * flicker);
                    _block.SetColor(EmissionId, bolt.Color * (3f * flicker));
                    _segmentRenderers[index].SetPropertyBlock(_block);
                }
            }

            for (var f = 0; f < _fields.Length; f++)
            {
                if (!_fields[f].Active) continue;
                ref var field = ref _fields[f];
                field.Age += dt;
                var grow = Mathf.Clamp01(field.Age / 0.15f);
                var sink = Mathf.Clamp01((field.Duration - field.Age) / 0.35f);
                var k = Mathf.Min(grow, sink);
                if (field.Age >= field.Duration)
                {
                    field.Active = false;
                    field.Glow.gameObject.SetActive(false);
                }

                GlowFx.SetColor(field.Glow, field.Color * (0.6f * k));
                for (var s = 0; s < SpikesPerField; s++)
                {
                    var index = f * SpikesPerField + s;
                    var spike = _spikes[index];
                    if (!field.Active)
                    {
                        spike.gameObject.SetActive(false);
                        continue;
                    }

                    var height = _spikeHeights[index] * k;
                    spike.position = field.Center + _spikeOffsets[index] + Vector3.up * (height * 0.25f);
                    var width = 0.011f * _scale * local * Mathf.Max(0.2f, k);
                    spike.localScale = new Vector3(width, height * local, width);
                }
            }
        }
    }
}
