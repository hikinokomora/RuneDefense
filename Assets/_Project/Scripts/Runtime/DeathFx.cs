using RuneDefense.UI;
using UnityEngine;

namespace RuneDefense.Runtime
{
    /// <summary>
    /// Enemy death: the figurine breaks into chunks of its colour that bounce on the board and shrink away,
    /// and drops of mana fly in an arc to the mana tablet. Presentation only (mana is credited at once);
    /// fixed pools, no allocations after Awake.
    /// </summary>
    public sealed class DeathFx : MonoBehaviour
    {
        private const int ChunkCount = 40;
        private const int DropCount = 20;
        private const float ChunkSeconds = 0.9f;
        private const float DropSeconds = 0.75f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly Color ManaColor = new Color(0.3f, 0.85f, 1f);

        private struct Chunk
        {
            public Transform Transform;
            public Renderer Renderer;
            public Vector3 Velocity, Spin;
            public float Age, Size;
            public bool Active;
        }

        private struct Drop
        {
            public Transform Transform;
            public Vector3 From, Control;
            public float Age, Delay;
            public bool Active;
        }

        private Chunk[] _chunks;
        private Drop[] _drops;
        private MaterialPropertyBlock _block;
        private System.Random _random = new System.Random(4242);
        private Transform _manaAnchor;
        private bool _anchorSearched;
        private float _scale = 1f;
        private float _floorY;

        public void Initialize(float boardScale, float floorY)
        {
            _scale = boardScale;
            _floorY = floorY;
        }

        private void Awake()
        {
            _block = new MaterialPropertyBlock();
            var mesh = UiMesh.Gem();
            var chunkMaterial = WorldUi.Shared("Fx_Chunk", Color.white, 0f, 0.2f);
            var dropMaterial = WorldUi.Shared("Fx_ManaDrop", ManaColor, 2f, 0.6f);
            _chunks = new Chunk[ChunkCount];
            for (var i = 0; i < _chunks.Length; i++)
            {
                var go = Part("Chunk", mesh, chunkMaterial);
                _chunks[i] = new Chunk { Transform = go.transform, Renderer = go.GetComponent<Renderer>() };
            }

            _drops = new Drop[DropCount];
            for (var i = 0; i < _drops.Length; i++) _drops[i] = new Drop { Transform = Part("ManaDrop", mesh, dropMaterial).transform };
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

        private float Rand() => (float)_random.NextDouble();

        /// <summary>Burst at the enemy's feet; <paramref name="size"/> ~1 for a goblin, bigger for a troll.</summary>
        public void Play(Vector3 position, Color color, int manaReward, float size)
        {
            var count = Mathf.Clamp(Mathf.RoundToInt(4 + size * 2f), 4, 9);
            var origin = position + Vector3.up * (0.02f * _scale * size);
            for (var n = 0; n < count; n++)
            {
                var i = FreeChunk();
                if (i < 0) break;
                ref var chunk = ref _chunks[i];
                var angle = Rand() * Mathf.PI * 2f;
                var outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                chunk.Velocity = (outward * (0.25f + Rand() * 0.25f) + Vector3.up * (0.35f + Rand() * 0.35f)) * _scale;
                chunk.Spin = new Vector3(Rand() * 900f - 450f, Rand() * 900f - 450f, 0f);
                chunk.Size = (0.007f + Rand() * 0.005f) * size * _scale / Mathf.Max(1e-4f, transform.lossyScale.x);
                chunk.Age = 0f;
                chunk.Active = true;
                chunk.Transform.position = origin + outward * (0.005f * _scale);
                chunk.Transform.gameObject.SetActive(true);
                // Slight shade variation per chunk keeps the burst from looking flat.
                _block.Clear();
                _block.SetColor(BaseColorId, color * (0.8f + Rand() * 0.35f));
                chunk.Renderer.SetPropertyBlock(_block);
            }

            if (!ResolveAnchor()) return;
            var drops = Mathf.Clamp(manaReward / 4, 1, 5);
            for (var n = 0; n < drops; n++)
            {
                var i = FreeDrop();
                if (i < 0) break;
                ref var drop = ref _drops[i];
                drop.From = origin;
                var mid = Vector3.Lerp(origin, _manaAnchor.position, 0.5f);
                drop.Control = mid + Vector3.up * (0.18f * _scale) + new Vector3(Rand() - 0.5f, 0f, Rand() - 0.5f) * (0.08f * _scale);
                drop.Age = 0f;
                drop.Delay = n * 0.07f;
                drop.Active = true;
                drop.Transform.position = origin;
                drop.Transform.localScale = Vector3.zero;
                drop.Transform.gameObject.SetActive(true);
            }
        }

        private bool ResolveAnchor()
        {
            if (_manaAnchor != null) return true;
            if (_anchorSearched && Time.frameCount % 60 != 0) return false;
            _anchorSearched = true;
            var hud = FindAnyObjectByType<UI.DiegeticHud>();
            if (hud != null) _manaAnchor = hud.ManaAnchor;
            return _manaAnchor != null;
        }

        private int FreeChunk()
        {
            for (var i = 0; i < _chunks.Length; i++) if (!_chunks[i].Active) return i;
            return -1;
        }

        private int FreeDrop()
        {
            for (var i = 0; i < _drops.Length; i++) if (!_drops[i].Active) return i;
            return -1;
        }

        private void Update()
        {
            var dt = Time.deltaTime;
            var gravity = 1.6f * _scale;
            for (var i = 0; i < _chunks.Length; i++)
            {
                if (!_chunks[i].Active) continue;
                ref var chunk = ref _chunks[i];
                chunk.Age += dt;
                if (chunk.Age >= ChunkSeconds)
                {
                    chunk.Active = false;
                    chunk.Transform.gameObject.SetActive(false);
                    continue;
                }

                chunk.Velocity.y -= gravity * dt;
                var p = chunk.Transform.position + chunk.Velocity * dt;
                if (p.y < _floorY)
                {
                    // Bounce on the board, losing most of the energy.
                    p.y = _floorY;
                    chunk.Velocity = new Vector3(chunk.Velocity.x * 0.5f, -chunk.Velocity.y * 0.35f, chunk.Velocity.z * 0.5f);
                    chunk.Spin *= 0.5f;
                }

                chunk.Transform.position = p;
                chunk.Transform.localRotation = Quaternion.Euler(chunk.Spin * chunk.Age);
                var fade = Mathf.Clamp01((ChunkSeconds - chunk.Age) / 0.3f);
                var s = chunk.Size * fade;
                chunk.Transform.localScale = new Vector3(s, s * 1.3f, s);
            }

            if (_manaAnchor == null) return;
            var target = _manaAnchor.position;
            for (var i = 0; i < _drops.Length; i++)
            {
                if (!_drops[i].Active) continue;
                ref var drop = ref _drops[i];
                drop.Age += dt;
                var t = (drop.Age - drop.Delay) / DropSeconds;
                if (t < 0f) continue;
                if (t >= 1f)
                {
                    drop.Active = false;
                    drop.Transform.gameObject.SetActive(false);
                    continue;
                }

                // Quadratic Bezier, easing in so the drop is sucked into the tablet.
                var k = t * t * (3f - 2f * t);
                var a = Vector3.Lerp(drop.From, drop.Control, k);
                var b = Vector3.Lerp(drop.Control, target, k);
                drop.Transform.position = Vector3.Lerp(a, b, k);
                var size = 0.007f * _scale / Mathf.Max(1e-4f, transform.lossyScale.x) * Mathf.Sin(Mathf.Min(1f, t * 1.2f) * Mathf.PI * 0.5f + 0.3f);
                drop.Transform.localScale = new Vector3(size, size * 1.4f, size);
            }
        }
    }
}
