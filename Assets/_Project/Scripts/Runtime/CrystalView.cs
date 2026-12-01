using RuneDefense.Gameplay.Combat;
using RuneDefense.UI;
using UnityEngine;

namespace RuneDefense.Runtime
{
    /// <summary>
    /// Crystal feedback: a slow pulse that quickens and reddens as health drops; on every hit it recoils,
    /// wobbles and squashes, flashes and sheds glowing shards; when destroyed it bursts and shrinks away.
    /// A light pool under it glows blue and turns red with danger. Pooled, no allocations per hit.
    /// </summary>
    [RequireComponent(typeof(Crystal))]
    public sealed class CrystalView : MonoBehaviour
    {
        private const int ShardCount = 10;
        private const float ShardSeconds = 0.7f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static readonly Color CalmGlow = new Color(0.2f, 0.55f, 1f);
        private static readonly Color DangerGlow = new Color(1f, 0.2f, 0.15f);

        private struct Shard
        {
            public Transform Transform;
            public Vector3 Velocity;
            public Vector3 Spin;
            public float Age;
            public bool Active;
        }

        private Crystal _crystal;
        private Renderer[] _renderers;
        private MaterialPropertyBlock _block;
        private Transform _visual;
        private Vector3 _visualBase;
        private Quaternion _visualRotation = Quaternion.identity;
        private Vector3 _visualScale = Vector3.one;
        private Renderer _glow;
        private Shard[] _shards;
        private Vector3 _hitDirection = Vector3.forward;
        private float _hitAge = 10f;
        private float _hitStrength;
        private float _deathAge = -1f;
        private int _lastHp = int.MaxValue;
        private float _spawnTime;
        private float _flashUntil;
        private System.Random _random;

        private void Awake()
        {
            _crystal = GetComponent<Crystal>();
            _renderers = GetComponentsInChildren<Renderer>(true);
            _block = new MaterialPropertyBlock();
            _visual = transform.childCount > 0 ? transform.GetChild(0) : transform;
            _visualBase = _visual.localPosition;
            _visualRotation = _visual.localRotation;
            _visualScale = _visual.localScale;
            _random = new System.Random(7919);
            _spawnTime = Time.time;
            _crystal.HealthChanged += HandleHit;
            _crystal.Destroyed += HandleDestroyed;

            _glow = GlowFx.Create(transform, "CrystalGlow", new Vector3(0f, 0.001f, 0f), 0.16f, CalmGlow);
            BuildShards();
        }

        private void BuildShards()
        {
            var mesh = UiMesh.Gem();
            var material = WorldUi.Shared("Fx_CrystalShard", new Color(0.55f, 0.85f, 1f), 1.6f, 0.8f);
            _shards = new Shard[ShardCount];
            for (var i = 0; i < _shards.Length; i++)
            {
                var go = new GameObject("Shard");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                go.SetActive(false);
                _shards[i] = new Shard { Transform = go.transform };
            }
        }

        private void HandleHit(int hp, int max)
        {
            if (hp >= max) return;
            _flashUntil = Time.time + 0.15f;
            _hitAge = 0f;
            var angle = (float)_random.NextDouble() * Mathf.PI * 2f;
            _hitDirection = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            // Bigger hits (troll) shake harder.
            var lost = _lastHp == int.MaxValue ? 0 : _lastHp - hp;
            _hitStrength = Mathf.Clamp01(0.45f + (max > 0 ? 6f * lost / max : 0f));
            _lastHp = hp;
            Burst(3 + Mathf.RoundToInt(_hitStrength * 3f), 0.18f);
        }

        private void HandleDestroyed()
        {
            _deathAge = 0f;
            Burst(ShardCount, 0.32f);
        }

        private void Burst(int count, float speed)
        {
            var scale = transform.lossyScale.x;
            var origin = _visual.position + transform.up * (0.04f * scale);
            for (var n = 0; n < count; n++)
            {
                for (var i = 0; i < _shards.Length; i++)
                {
                    if (_shards[i].Active) continue;
                    ref var shard = ref _shards[i];
                    var angle = (float)_random.NextDouble() * Mathf.PI * 2f;
                    var outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    shard.Velocity = (outward * (0.6f + (float)_random.NextDouble() * 0.6f) + Vector3.up * (0.8f + (float)_random.NextDouble() * 0.7f)) *
                                     (speed * scale);
                    shard.Spin = new Vector3((float)_random.NextDouble() * 720f, (float)_random.NextDouble() * 720f, 0f);
                    shard.Age = 0f;
                    shard.Active = true;
                    shard.Transform.position = origin;
                    shard.Transform.gameObject.SetActive(true);
                    break;
                }
            }
        }

        private void Update()
        {
            var dt = Time.deltaTime;
            var health = _crystal.MaxHp > 0 ? _crystal.Hp / (float)_crystal.MaxHp : 1f;
            if (_lastHp == int.MaxValue) _lastHp = _crystal.Hp;
            var danger = 1f - health;
            var speed = Mathf.Lerp(1.6f, 6f, danger);
            var pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * speed);
            var scale = 1f + 0.035f * pulse * (0.5f + danger);

            // Hit reaction: recoil away from the blow, damped wobble and a squash.
            _hitAge += dt;
            var decay = Mathf.Exp(-_hitAge * 9f) * _hitStrength;
            var wobble = Mathf.Sin(_hitAge * 55f) * decay;
            var squash = 1f - 0.16f * Mathf.Exp(-_hitAge * 14f) * _hitStrength * Mathf.Cos(_hitAge * 40f);
            var tiltAxis = Vector3.Cross(Vector3.up, _hitDirection);

            if (_deathAge >= 0f)
            {
                _deathAge += dt;
                scale *= Mathf.Clamp01(1f - _deathAge / 0.35f);
            }

            // Rises out of the dais after the board has assembled.
            var appear = Mathf.Clamp01((Time.time - _spawnTime - 0.6f) / 0.5f);
            if (appear < 1f) scale *= Mathf.Max(0.001f, 1f - Mathf.Pow(1f - appear, 3f) + Mathf.Sin(appear * Mathf.PI) * 0.12f);

            _visual.localPosition = _visualBase + _hitDirection * (0.006f * wobble);
            _visual.localRotation = Quaternion.AngleAxis(14f * wobble, tiltAxis) * _visualRotation;
            // Squash only vertically in parent space; the model axes may be rotated by the importer.
            var up = Quaternion.Inverse(_visualRotation) * Vector3.up;
            var factor = new Vector3(Mathf.Lerp(2f - squash, squash, Mathf.Abs(up.x)), Mathf.Lerp(2f - squash, squash, Mathf.Abs(up.y)),
                Mathf.Lerp(2f - squash, squash, Mathf.Abs(up.z)));
            _visual.localScale = Vector3.Scale(_visualScale, factor * scale);

            var tint = Color.Lerp(Color.white, new Color(1.4f, 0.55f, 0.5f), danger * (0.6f + 0.4f * pulse));
            if (Time.time < _flashUntil) tint = new Color(1.8f, 1.2f, 1.2f);
            _block.SetColor(BaseColorId, tint);
            _block.SetColor(EmissionId, tint * 0.15f);
            for (var i = 0; i < _renderers.Length; i++) _renderers[i].SetPropertyBlock(_block);

            var glow = Color.Lerp(CalmGlow, DangerGlow, danger) * (0.55f + 0.25f * pulse + 1.2f * decay);
            if (_deathAge >= 0f) glow *= Mathf.Clamp01(1f - _deathAge);
            GlowFx.SetColor(_glow, glow);

            UpdateShards(dt);
        }

        private void UpdateShards(float dt)
        {
            var gravity = Vector3.down * (0.9f * transform.lossyScale.x);
            var size = 0.008f;
            for (var i = 0; i < _shards.Length; i++)
            {
                if (!_shards[i].Active) continue;
                ref var shard = ref _shards[i];
                shard.Age += dt;
                if (shard.Age >= ShardSeconds)
                {
                    shard.Active = false;
                    shard.Transform.gameObject.SetActive(false);
                    continue;
                }

                shard.Velocity += gravity * dt;
                shard.Transform.position += shard.Velocity * dt;
                shard.Transform.localRotation = Quaternion.Euler(shard.Spin * shard.Age);
                var s = size * (1f - shard.Age / ShardSeconds);
                shard.Transform.localScale = new Vector3(s, s * 1.6f, s);
            }
        }
    }
}
