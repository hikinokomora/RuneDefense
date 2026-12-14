using RuneDefense.UI;
using UnityEngine;

namespace RuneDefense.Runtime
{
    /// <summary>
    /// Victory fireworks over the crystal: rockets climb on a wobbling trail and burst into a sphere of
    /// sparks that fall and fade, colours cycling gold, cyan, magenta, green. Pooled, no allocations.
    /// </summary>
    public sealed class FinaleFx : MonoBehaviour
    {
        private const int RocketCount = 6;
        private const int SparksPerBurst = 16;
        private const float RocketSeconds = 0.7f;
        private const float SparkSeconds = 1.2f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static readonly Color[] Palette =
        {
            new Color(1f, 0.8f, 0.3f), new Color(0.35f, 0.9f, 1f), new Color(1f, 0.4f, 0.85f), new Color(0.5f, 1f, 0.45f)
        };

        private struct Rocket
        {
            public Transform Transform;
            public Vector3 From, To;
            public float Age;
            public int Color;
            public bool Active;
        }

        private struct Spark
        {
            public Transform Transform;
            public Renderer Renderer;
            public Vector3 Velocity;
            public float Age;
            public Color Color;
            public bool Active;
        }

        private Rocket[] _rockets;
        private Spark[] _sparks;
        private MaterialPropertyBlock _block;
        private System.Random _random = new System.Random(99);
        private Vector3 _origin;
        private float _scale = 1f;
        private float _showUntil = -1f;
        private float _nextLaunch;
        private int _launched;
        private AudioDirector _audio;

        public bool Playing => Time.time < _showUntil;

        private void Awake()
        {
            _block = new MaterialPropertyBlock();
            var mesh = UiMesh.Gem();
            var material = WorldUi.Shared("Fx_Firework", Color.white, 2.5f, 0.5f);
            _rockets = new Rocket[RocketCount];
            for (var i = 0; i < _rockets.Length; i++) _rockets[i] = new Rocket { Transform = Part(mesh, material).transform };
            _sparks = new Spark[RocketCount * SparksPerBurst];
            for (var i = 0; i < _sparks.Length; i++)
            {
                var go = Part(mesh, material);
                _sparks[i] = new Spark { Transform = go.transform, Renderer = go.GetComponent<Renderer>() };
            }

            _audio = GetComponent<AudioDirector>();
        }

        private GameObject Part(Mesh mesh, Material material)
        {
            var go = new GameObject("Firework");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.SetActive(false);
            return go;
        }

        private float Rand() => (float)_random.NextDouble();

        /// <summary>Starts a show of a few seconds over the point (crystal).</summary>
        public void Play(Vector3 origin, float boardScale, float seconds = 3.5f)
        {
            _origin = origin;
            _scale = boardScale;
            _showUntil = Time.time + seconds;
            _nextLaunch = Time.time;
            _launched = 0;
        }

        private void Update()
        {
            var now = Time.time;
            var dt = Time.deltaTime;
            if (now < _showUntil && now >= _nextLaunch) Launch();

            var local = 1f / Mathf.Max(1e-4f, transform.lossyScale.x);
            for (var i = 0; i < _rockets.Length; i++)
            {
                if (!_rockets[i].Active) continue;
                ref var rocket = ref _rockets[i];
                rocket.Age += dt;
                var t = rocket.Age / RocketSeconds;
                if (t >= 1f)
                {
                    rocket.Active = false;
                    rocket.Transform.gameObject.SetActive(false);
                    Burst(rocket.To, Palette[rocket.Color]);
                    continue;
                }

                var ease = 1f - (1f - t) * (1f - t);
                var wobble = new Vector3(Mathf.Sin(t * 30f + i), 0f, Mathf.Cos(t * 27f + i)) * (0.004f * _scale);
                rocket.Transform.position = Vector3.Lerp(rocket.From, rocket.To, ease) + wobble;
                var s = 0.006f * _scale * local;
                rocket.Transform.localScale = new Vector3(s, s * 2.2f, s);
            }

            var gravity = 0.25f * _scale;
            for (var i = 0; i < _sparks.Length; i++)
            {
                if (!_sparks[i].Active) continue;
                ref var spark = ref _sparks[i];
                spark.Age += dt;
                var t = spark.Age / SparkSeconds;
                if (t >= 1f)
                {
                    spark.Active = false;
                    spark.Transform.gameObject.SetActive(false);
                    continue;
                }

                spark.Velocity.y -= gravity * dt;
                spark.Velocity *= Mathf.Exp(-1.8f * dt);
                spark.Transform.position += spark.Velocity * dt;
                var s = 0.005f * _scale * local * (1f - t * 0.7f);
                spark.Transform.localScale = new Vector3(s, s, s);
                var fade = (1f - t) * (1f - t);
                _block.Clear();
                _block.SetColor(BaseColorId, spark.Color * fade);
                _block.SetColor(EmissionId, spark.Color * (2.5f * fade));
                spark.Renderer.SetPropertyBlock(_block);
            }
        }

        private void Launch()
        {
            _nextLaunch = Time.time + 0.32f + Rand() * 0.2f;
            for (var i = 0; i < _rockets.Length; i++)
            {
                if (_rockets[i].Active) continue;
                ref var rocket = ref _rockets[i];
                rocket.From = _origin + Vector3.up * (0.06f * _scale);
                rocket.To = _origin + new Vector3(Rand() - 0.5f, 0f, Rand() - 0.5f) * (0.3f * _scale) +
                            Vector3.up * ((0.22f + Rand() * 0.15f) * _scale);
                rocket.Age = 0f;
                rocket.Color = _launched++ % Palette.Length;
                rocket.Active = true;
                rocket.Transform.position = rocket.From;
                rocket.Transform.gameObject.SetActive(true);
                return;
            }
        }

        private void Burst(Vector3 at, Color color)
        {
            if (_audio != null) _audio.Play(AudioDirector.Sfx.Firework, at);
            var made = 0;
            for (var i = 0; i < _sparks.Length && made < SparksPerBurst; i++)
            {
                if (_sparks[i].Active) continue;
                ref var spark = ref _sparks[i];
                // Even spread on a sphere (golden spiral), slightly randomised speed.
                var k = (made + 0.5f) / SparksPerBurst;
                var phi = Mathf.Acos(1f - 2f * k);
                var theta = Mathf.PI * (1f + Mathf.Sqrt(5f)) * made;
                var direction = new Vector3(Mathf.Sin(phi) * Mathf.Cos(theta), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(theta));
                spark.Velocity = direction * ((0.16f + Rand() * 0.05f) * _scale);
                spark.Age = 0f;
                spark.Color = color;
                spark.Active = true;
                spark.Transform.position = at;
                spark.Transform.gameObject.SetActive(true);
                made++;
            }
        }
    }
}
