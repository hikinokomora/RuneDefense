using RuneDefense.Gameplay.Combat;
using RuneDefense.Gameplay.Core;
using RuneDefense.Gameplay.Data;
using RuneDefense.UI;
using UnityEngine;

namespace RuneDefense.Runtime
{
    /// <summary>
    /// Dragon raid. At set waves a dragon flies in over the table, circles the board and twice dives along
    /// the road near the crystal breathing fire: burning road cells make enemies run faster for a while.
    /// It can be brought down by fingertip slaps, spells, and by defenders when it dives within their
    /// range; a kill pays mana. Flight is scripted in board space (scales and turns with the board), wings
    /// flap by transform rotation, no physics, pooled effects.
    /// </summary>
    public sealed class DragonEvent : MonoBehaviour
    {
        private const int FlameCount = 20;
        private const int MaxBurn = 6;
        private const int FlamesPerCell = 3;

        public enum Phase
        {
            Idle,
            Entering,
            Orbiting,
            Diving,
            Leaving,
            Falling
        }

        private struct Flame
        {
            public Transform Transform;
            public Vector3 Velocity;
            public float Age;
            public bool Active;
        }

        private struct Burn
        {
            public Vector3 Position;
            public float Until;
            public Renderer Glow;
            public bool Active;
        }

        private GameRuntime _runtime;
        private DragonSettings _settings;
        private Transform _dragon;
        private Transform _wingLeft, _wingRight;
        private Quaternion _wingLeftBase, _wingRightBase;
        private HitFlash _flash;
        private EnemyHealthBar _bar;
        private Vector3 _mouthLocal;
        private float _bodyHeight;
        private Renderer _shadow;
        private AudioSource _wings;

        private Phase _phase;
        private float _hp;
        private float _phaseTime;
        private float _angle;
        private float _travelled;
        private int _divesDone;
        private Vector3 _from, _p1, _p2, _to;
        private float _resumeAngle;
        private readonly Vector3[] _diveCells = new Vector3[8];
        private int _ignited;
        private Vector3 _lastPosition;
        private float _nextVolley;
        private float _nextSlap;
        private float _nextFlame;
        private float _roll;

        private Flame[] _flames;
        private Transform[] _burnFlames;
        private Burn[] _burns;
        private MaterialPropertyBlock _block;
        private System.Random _random = new System.Random(808);
        private CombatFx _combat;
        private DeathFx _death;
        private AudioDirector _audio;

        public Phase State => _phase;
        public bool IsActive => _phase != Phase.Idle;
        public bool IsFlying => _phase == Phase.Entering || _phase == Phase.Orbiting || _phase == Phase.Diving || _phase == Phase.Leaving;
        public float Hp => _hp;
        public float MaxHp => _settings != null ? _settings.maxHealth : 1f;
        public Vector3 Position => _dragon != null ? _dragon.position : transform.position;
        public int Kills { get; private set; }

        public int BurningCells
        {
            get
            {
                var count = 0;
                if (_burns != null) for (var i = 0; i < _burns.Length; i++) if (_burns[i].Active) count++;
                return count;
            }
        }
        public int Arrivals { get; private set; }

        private float _bonus;

        /// <summary>Talent: slap damage and reward ×(1 + bonus).</summary>
        public void SetBonus(float bonus) => _bonus = Mathf.Max(0f, bonus);

        private Transform Board => _runtime.BoardTransform;
        private float Scale => Board.lossyScale.x;

        public void Initialize(GameRuntime runtime, DragonSettings settings, GameObject prefab)
        {
            _runtime = runtime;
            _settings = settings;
            _combat = GetComponent<CombatFx>();
            _death = GetComponent<DeathFx>();
            _audio = GetComponent<AudioDirector>();
            _block = new MaterialPropertyBlock();
            if (prefab == null || settings == null) return;

            _dragon = Instantiate(prefab, transform).transform;
            _dragon.name = "Dragon";
            _wingRight = _dragon.Find("WingR");
            _wingLeft = _dragon.Find("WingL");
            var body = _dragon.Find("Body");
            _flash = _dragon.GetComponent<HitFlash>();
            _bar = _dragon.GetComponent<EnemyHealthBar>();
            AttachWings(body);
            BuildPools();
            _dragon.gameObject.SetActive(false);
            _shadow = ShadowFx.Create(transform, "DragonShadow", Vector3.zero, Vector2.one, new Vector2(0.25f, 0.1f), 0.4f);
            _shadow.gameObject.SetActive(false);
            if (_audio != null) _wings = _audio.AttachWingLoop(_dragon);

            runtime.Context.Waves.WaveStarted += HandleWave;
        }

        // Wings hang from the shoulders, found from the body's bounds (model scale comes from the importer).
        private void AttachWings(Transform body)
        {
            if (body == null) return;
            var renderer = body.GetComponentInChildren<MeshFilter>();
            if (renderer == null || renderer.sharedMesh == null) return;
            var bounds = renderer.sharedMesh.bounds;
            var toRoot = _dragon.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
            var min = Vector3.positiveInfinity;
            var max = Vector3.negativeInfinity;
            for (var i = 0; i < 8; i++)
            {
                var corner = bounds.center + Vector3.Scale(bounds.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var p = toRoot.MultiplyPoint3x4(corner);
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
            }

            var size = max - min;
            var centre = (min + max) * 0.5f;
            _bodyHeight = size.y;
            var shoulderY = min.y + size.y * 0.58f;
            var shoulderZ = centre.z + size.z * 0.13f;
            if (_wingRight != null) _wingRight.localPosition = new Vector3(size.x * 0.32f, shoulderY, shoulderZ);
            if (_wingLeft != null) _wingLeft.localPosition = new Vector3(-size.x * 0.32f, shoulderY, shoulderZ);
            if (_wingRight != null) _wingRightBase = _wingRight.localRotation;
            if (_wingLeft != null) _wingLeftBase = _wingLeft.localRotation;
            _mouthLocal = new Vector3(0f, min.y + size.y * 0.68f, max.z);
        }

        private void BuildPools()
        {
            var gem = UiMesh.Gem();
            var fire = WorldUi.Shared("Fx_DragonFire", new Color(1f, 0.45f, 0.1f), 3f, 0.3f);
            _flames = new Flame[FlameCount];
            for (var i = 0; i < _flames.Length; i++) _flames[i] = new Flame { Transform = Part("DragonFlame", gem, fire) };
            _burns = new Burn[MaxBurn];
            _burnFlames = new Transform[MaxBurn * FlamesPerCell];
            for (var i = 0; i < _burnFlames.Length; i++) _burnFlames[i] = Part("RoadFire", gem, fire);
            for (var i = 0; i < _burns.Length; i++)
            {
                var glow = GlowFx.Create(transform, "RoadFireGlow", Vector3.zero, 1f, Color.black);
                glow.gameObject.SetActive(false);
                _burns[i] = new Burn { Glow = glow };
            }
        }

        private Transform Part(string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            go.SetActive(false);
            return go.transform;
        }

        private float Rand() => (float)_random.NextDouble();

        private void HandleWave(int waveIndex)
        {
            if (_settings == null || IsActive) return;
            var number = waveIndex + 1;
            var due = false;
            if (_runtime.Context.Waves.IsEndless) due = number % _settings.endlessEvery == 0;
            else
                for (var i = 0; i < _settings.campaignWaves.Length; i++)
                    if (_settings.campaignWaves[i] == number) due = true;
            if (due) LaunchNow();
        }

        /// <summary>Starts a raid now (wave trigger, scripted tests).</summary>
        public void LaunchNow()
        {
            if (_dragon == null || IsActive) return;
            _hp = _settings.maxHealth;
            _divesDone = 0;
            _travelled = 0f;
            _angle = Mathf.PI;
            _from = Local(new Vector3(-0.2f, 0.75f, -1.4f));
            _to = OrbitPoint(_angle);
            SetPhase(Phase.Entering);
            _dragon.localScale = Vector3.one * _settings.sizeScale;
            _dragon.position = _from;
            _lastPosition = _from;
            _dragon.gameObject.SetActive(true);
            if (_wings != null) _wings.Play();
            _bar?.Refresh(1f);
            Arrivals++;
            _audio?.Play(AudioDirector.Sfx.DragonRoar, _from);
            Debug.Log("[Dragon] raid begins");
        }

        private void SetPhase(Phase phase)
        {
            _phase = phase;
            _phaseTime = 0f;
        }

        internal void Reposition(Matrix4x4 delta)
        {
            _from = delta.MultiplyPoint3x4(_from);
            _p1 = delta.MultiplyPoint3x4(_p1);
            _p2 = delta.MultiplyPoint3x4(_p2);
            _to = delta.MultiplyPoint3x4(_to);
            _lastPosition = delta.MultiplyPoint3x4(_lastPosition);
            for (var i = 0; i < _diveCells.Length; i++) _diveCells[i] = delta.MultiplyPoint3x4(_diveCells[i]);
            if (_burns != null)
                for (var i = 0; i < _burns.Length; i++) _burns[i].Position = delta.MultiplyPoint3x4(_burns[i].Position);
            if (_flames != null)
                for (var i = 0; i < _flames.Length; i++) _flames[i].Velocity = delta.MultiplyVector(_flames[i].Velocity);
        }

        private Vector3 Local(Vector3 boardLocal) => Board.TransformPoint(boardLocal);

        private Vector3 OrbitPoint(float angle)
        {
            return Local(new Vector3(Mathf.Cos(angle) * _settings.orbitRadius.x, _settings.orbitHeight,
                _settings.orbitCentreZ + Mathf.Sin(angle) * _settings.orbitRadius.y));
        }

        private void Update()
        {
            if (_dragon == null) return;
            var dt = Time.deltaTime;
            UpdateFlames(dt);
            UpdateBurns();
            if (_phase == Phase.Idle) return;

            if (_runtime.State == GameRuntime.Flow.Paused) return;
            if (_runtime.State != GameRuntime.Flow.Playing && IsFlying && _phase != Phase.Leaving) BeginLeaving();

            _phaseTime += dt;
            var lap = Mathf.PI * 2f / _settings.lapSeconds;
            Vector3 position;
            switch (_phase)
            {
                case Phase.Entering:
                {
                    var t = Mathf.Clamp01(_phaseTime / 2.5f);
                    var k = t * t * (3f - 2f * t);
                    position = Vector3.Lerp(_from, _to, k) + Board.up * (Mathf.Sin(t * Mathf.PI) * 0.12f * Scale);
                    if (t >= 1f) SetPhase(Phase.Orbiting);
                    break;
                }
                case Phase.Orbiting:
                {
                    _angle += lap * dt;
                    _travelled += lap * dt;
                    position = OrbitPoint(_angle) + Board.up * (Mathf.Sin(_phaseTime * 1.3f) * 0.015f * Scale);
                    var diveAt = Mathf.PI * (0.8f + _divesDone * 1.8f);
                    if (_divesDone < 2 && _travelled >= diveAt && PlanDive()) SetPhase(Phase.Diving);
                    else if (_travelled >= Mathf.PI * 2f * _settings.laps) BeginLeaving();
                    break;
                }
                case Phase.Diving:
                {
                    var t = Mathf.Clamp01(_phaseTime / _settings.diveSeconds);
                    position = Bezier(_from, _p1, _p2, _to, t);
                    Breathe(t, dt);
                    if (t >= 1f)
                    {
                        _divesDone++;
                        _angle = _resumeAngle;
                        SetPhase(Phase.Orbiting);
                    }
                    break;
                }
                case Phase.Leaving:
                {
                    var t = Mathf.Clamp01(_phaseTime / 2.5f);
                    position = Vector3.Lerp(_from, _to, t * t);
                    if (t >= 1f)
                    {
                        Hide();
                        return;
                    }
                    break;
                }
                default:
                {
                    // Shot down: spins and drops onto the board, then bursts.
                    var t = Mathf.Clamp01(_phaseTime / 0.7f);
                    position = Vector3.Lerp(_from, _to, t * t);
                    _dragon.Rotate(0f, 0f, 720f * dt, Space.Self);
                    _dragon.position = position;
                    if (t >= 1f) Explode();
                    return;
                }
            }

            Orient(position, dt);
            Flap(dt);
            UpdateShadow();
            if (_phase != Phase.Leaving) Volley();
        }

        private void Orient(Vector3 position, float dt)
        {
            var velocity = (position - _lastPosition) / Mathf.Max(1e-4f, dt);
            _lastPosition = position;
            _dragon.position = position;
            if (velocity.sqrMagnitude < 1e-6f) return;
            var forward = velocity.normalized;
            var flat = Vector3.ProjectOnPlane(forward, Board.up);
            // Bank into turns: roll follows the change of heading.
            var turn = Vector3.SignedAngle(Vector3.ProjectOnPlane(_dragon.forward, Board.up), flat, Board.up) / Mathf.Max(1e-4f, dt);
            _roll = Mathf.Lerp(_roll, Mathf.Clamp(-turn * 0.25f, -35f, 35f), 1f - Mathf.Exp(-4f * dt));
            var look = Quaternion.LookRotation(forward, Board.up);
            _dragon.rotation = Quaternion.Slerp(_dragon.rotation, look * Quaternion.Euler(0f, 0f, _roll), 1f - Mathf.Exp(-8f * dt));
        }

        // The dragon's shadow sweeps over the board and the real table under it.
        private void UpdateShadow()
        {
            if (_shadow == null) return;
            var local = Board.InverseTransformPoint(_dragon.position);
            var height = Mathf.Max(0f, local.y) * Scale;
            var onBoard = Mathf.Abs(local.x) < 0.31f && Mathf.Abs(local.z) < 0.31f;
            local.y = onBoard ? 0.001f : -0.0295f;
            if (!_shadow.gameObject.activeSelf) _shadow.gameObject.SetActive(true);
            var flatForward = Vector3.ProjectOnPlane(_dragon.forward, Board.up);
            var rotation = flatForward.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(flatForward, Board.up) : Board.rotation;
            _shadow.transform.SetPositionAndRotation(Board.TransformPoint(local), rotation);
            var size = (0.22f + height * 0.4f) * _settings.sizeScale * Scale / Mathf.Max(1e-4f, transform.lossyScale.x);
            _shadow.transform.localScale = new Vector3(size * 1.4f, 1f, size);
            ShadowFx.Set(_shadow, new Vector2(0.25f, 0.12f), Mathf.Lerp(0.5f, 0.12f, Mathf.Clamp01(height / 0.6f)));
        }

        private void Flap(float dt)
        {
            if (_wingLeft == null || _wingRight == null) return;
            var gliding = _phase == Phase.Diving;
            var speed = gliding ? 16f : 8.5f;
            var amplitude = gliding ? 6f : 38f;
            var angle = Mathf.Sin(Time.time * speed) * amplitude + (gliding ? -8f : 6f);
            _wingRight.localRotation = _wingRightBase * Quaternion.Euler(0f, 0f, angle);
            _wingLeft.localRotation = _wingLeftBase * Quaternion.Euler(0f, 0f, -angle);
        }

        // Dive along the last road cells of a route before the crystal.
        private bool PlanDive()
        {
            var routes = _runtime.Context.Routes;
            if (routes == null || routes.Count == 0) return false;
            var route = routes.Get(_random.Next(routes.Count));
            if (route == null || route.Length <= 0f) return false;
            var cell = _runtime.Grid.CellSize;
            var count = Mathf.Min(_settings.burnCells, _diveCells.Length);
            for (var k = 0; k < count; k++)
                _diveCells[k] = route.EvaluatePosition(Mathf.Max(0f, route.Length - cell * (1.3f + (count - 1 - k))));
            var height = Board.up * (_settings.diveHeight * Scale);
            _from = _dragon.position;
            _p1 = _diveCells[0] + height - (_diveCells[count - 1] - _diveCells[0]) * 0.6f + Board.up * (0.08f * Scale);
            _p2 = _diveCells[count - 1] + height;
            _resumeAngle = _angle + Mathf.PI * 0.6f;
            _to = OrbitPoint(_resumeAngle);
            _ignited = 0;
            _audio?.Play(AudioDirector.Sfx.DragonRoar, _dragon.position);
            return true;
        }

        private void Breathe(float t, float dt)
        {
            var count = Mathf.Min(_settings.burnCells, _diveCells.Length);
            while (_ignited < count && t >= 0.32f + _ignited * 0.14f) Ignite(_diveCells[_ignited++]);
            if (t < 0.25f || t > 0.8f) return;
            _audio?.Play(AudioDirector.Sfx.DragonFire, _dragon.position);
            if (Time.time < _nextFlame) return;
            _nextFlame = Time.time + 0.025f;
            var mouth = _dragon.TransformPoint(_mouthLocal);
            var target = _diveCells[Mathf.Clamp(_ignited, 0, count - 1)];
            for (var i = 0; i < _flames.Length; i++)
            {
                if (_flames[i].Active) continue;
                ref var flame = ref _flames[i];
                var spread = new Vector3(Rand() - 0.5f, Rand() * 0.3f, Rand() - 0.5f) * (0.05f * Scale);
                flame.Velocity = (target + spread - mouth) / 0.32f;
                flame.Age = 0f;
                flame.Active = true;
                flame.Transform.position = mouth;
                flame.Transform.gameObject.SetActive(true);
                return;
            }
        }

        private void Ignite(Vector3 position)
        {
            for (var i = 0; i < _burns.Length; i++)
            {
                if (_burns[i].Active) continue;
                _burns[i].Position = position;
                _burns[i].Until = Time.time + _settings.burnSeconds;
                _burns[i].Active = true;
                var glow = _burns[i].Glow;
                glow.transform.position = position + Board.up * (0.002f * Scale);
                var diameter = _runtime.Grid.CellSize * 1.5f / Mathf.Max(1e-4f, transform.lossyScale.x);
                glow.transform.localScale = new Vector3(diameter, 1f, diameter);
                glow.gameObject.SetActive(true);
                for (var f = 0; f < FlamesPerCell; f++) _burnFlames[i * FlamesPerCell + f].gameObject.SetActive(true);
                _combat?.Flash(position, _runtime.Grid.CellSize * 2f, CombatFx.FireColor * 1.5f, 0.4f, false);
                return;
            }
        }

        private void UpdateBurns()
        {
            if (_burns == null) return;
            var now = Time.time;
            var cell = _runtime.Grid.CellSize;
            var local = 1f / Mathf.Max(1e-4f, transform.lossyScale.x);
            var playing = _runtime.State == GameRuntime.Flow.Playing && _runtime.Context != null;
            var active = playing ? _runtime.Context.Registry.Active : null;
            for (var i = 0; i < _burns.Length; i++)
            {
                if (!_burns[i].Active) continue;
                var burn = _burns[i];
                var left = burn.Until - now;
                if (left <= 0f || _runtime.State == GameRuntime.Flow.Result)
                {
                    _burns[i].Active = false;
                    burn.Glow.gameObject.SetActive(false);
                    for (var f = 0; f < FlamesPerCell; f++) _burnFlames[i * FlamesPerCell + f].gameObject.SetActive(false);
                    continue;
                }

                var fade = Mathf.Clamp01(left / 1f);
                GlowFx.SetColor(burn.Glow, CombatFx.FireColor * ((0.7f + 0.3f * Mathf.PerlinNoise(now * 8f, i)) * fade));
                for (var f = 0; f < FlamesPerCell; f++)
                {
                    var flame = _burnFlames[i * FlamesPerCell + f];
                    var angle = f / (float)FlamesPerCell * Mathf.PI * 2f + i;
                    var offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (cell * 0.22f);
                    var height = (0.016f + 0.01f * Mathf.PerlinNoise(now * 7f + f, i)) * Scale * fade;
                    flame.position = burn.Position + offset + Board.up * (height * 0.25f);
                    flame.localScale = new Vector3(0.01f * Scale * local, height * local, 0.01f * Scale * local);
                }

                if (active == null) continue;
                var sqr = cell * 0.55f * cell * 0.55f;
                for (var e = 0; e < active.Count; e++)
                {
                    var enemy = active[e];
                    if (enemy == null || !enemy.IsAlive) continue;
                    var d = enemy.transform.position - burn.Position;
                    d.y = 0f;
                    if (d.sqrMagnitude <= sqr) enemy.ApplyHaste(_settings.burnHasteBonus, 0.4f);
                }
            }
        }

        private void UpdateFlames(float dt)
        {
            if (_flames == null) return;
            var local = 1f / Mathf.Max(1e-4f, transform.lossyScale.x);
            for (var i = 0; i < _flames.Length; i++)
            {
                if (!_flames[i].Active) continue;
                ref var flame = ref _flames[i];
                flame.Age += dt;
                if (flame.Age >= 0.32f)
                {
                    flame.Active = false;
                    flame.Transform.gameObject.SetActive(false);
                    continue;
                }

                flame.Transform.position += flame.Velocity * dt;
                var s = (0.006f + 0.016f * flame.Age / 0.32f) * Scale * local;
                flame.Transform.localScale = new Vector3(s, s * 1.4f, s);
                flame.Transform.rotation = Quaternion.Euler(flame.Age * 900f, flame.Age * 600f, 0f);
            }
        }

        // Defenders shoot at the dragon while it is low enough and within their range.
        private void Volley()
        {
            if (Time.time < _nextVolley) return;
            _nextVolley = Time.time + _settings.volleyIntervalSeconds;
            var height = Board.InverseTransformPoint(_dragon.position).y * Scale;
            if (height > _settings.volleyMaxHeight * Scale) return;
            var units = _runtime.Units;
            var cell = _runtime.Grid.CellSize;
            var total = 0f;
            var arrows = 0;
            for (var i = 0; i < units.Count; i++)
            {
                var unit = units[i];
                if (unit == null || !unit.IsActive || unit.IsCarried || unit.Definition == null) continue;
                if (unit.Definition.attackKind == UnitAttackKind.SlowAura) continue;
                var range = UnitStats.Radius(unit.Definition, unit.Level) * cell;
                var d = _dragon.position - unit.transform.position;
                var flat = Vector3.ProjectOnPlane(d, Board.up);
                if (flat.sqrMagnitude > range * range) continue;
                total += UnitStats.Damage(unit.Definition, unit.Level) * _settings.volleyDamageShare;
                if (arrows++ < 6) _combat?.ShootArrow(unit.transform.position + Board.up * (0.05f * Scale), _dragon.position);
            }

            if (total > 0f) Damage(total);
        }

        private void Damage(float amount)
        {
            if (!IsFlying || amount <= 0f) return;
            _hp -= amount;
            _flash?.Flash();
            _bar?.Refresh(_hp / _settings.maxHealth);
            if (_hp <= 0f) Die();
        }

        /// <summary>Fingertip (or controller tip) touching the dragon's body.</summary>
        public bool TrySlap(Vector3 tip)
        {
            if (!IsFlying || Time.time < _nextSlap) return false;
            var reach = 0.05f * Scale * _settings.sizeScale;
            var centre = _dragon.position + Board.up * (_bodyHeight * 0.5f * _dragon.lossyScale.y);
            if ((tip - centre).sqrMagnitude > reach * reach) return false;
            Slapped(tip);
            return true;
        }

        /// <summary>Pointer slap (mouse right click, controller ray).</summary>
        public bool TrySlapRay(Ray ray)
        {
            if (!IsFlying || Time.time < _nextSlap) return false;
            var centre = _dragon.position + Board.up * (_bodyHeight * 0.5f * _dragon.lossyScale.y);
            var along = Vector3.Dot(centre - ray.origin, ray.direction);
            if (along <= 0f) return false;
            var reach = 0.06f * Scale * _settings.sizeScale;
            if ((ray.GetPoint(along) - centre).sqrMagnitude > reach * reach) return false;
            Slapped(centre);
            return true;
        }

        private void Slapped(Vector3 at)
        {
            _nextSlap = Time.time + _settings.slapCooldownSeconds;
            _audio?.Play(AudioDirector.Sfx.Hit, at);
            _combat?.PlayRing(at, 0.03f * Scale, Color.white);
            Damage(_settings.slapDamage * (1f + _bonus));
        }

        /// <summary>Spell hit: the dragon's ground shadow within the radius of the point.</summary>
        public bool TryHit(Vector3 point, float radius, float damage)
        {
            if (!IsFlying) return false;
            var flat = Vector3.ProjectOnPlane(_dragon.position - point, Board.up);
            if (flat.sqrMagnitude > radius * radius) return false;
            Damage(damage);
            return true;
        }

        private void Die()
        {
            Kills++;
            _from = _dragon.position;
            var down = Board.InverseTransformPoint(_dragon.position);
            down.y = 0.01f;
            _to = Board.TransformPoint(down);
            SetPhase(Phase.Falling);
            _bar?.Refresh(1f);
            _audio?.Play(AudioDirector.Sfx.DragonRoar, _dragon.position);
            var reward = Mathf.RoundToInt(_settings.manaReward * (1f + _bonus));
            _runtime.Context.Economy.Add(reward);
            Debug.Log($"[Dragon] shot down, +{reward} mana");
        }

        private void Explode()
        {
            var at = _dragon.position;
            _death?.Play(at, new Color(0.72f, 0.32f, 0.22f), _settings.manaReward, 2.6f);
            _combat?.PlayRing(at, _runtime.Grid.CellSize * 1.2f, CombatFx.FireColor);
            _combat?.Flash(at, _runtime.Grid.CellSize * 3.5f, CombatFx.FireColor * 2f, 0.6f, false);
            _audio?.Play(AudioDirector.Sfx.MeteorImpact, at);
            Hide();
        }

        private void BeginLeaving()
        {
            _from = _dragon.position;
            _to = Local(new Vector3(0.3f, 0.85f, -1.5f));
            SetPhase(Phase.Leaving);
        }

        private void Hide()
        {
            _phase = Phase.Idle;
            _dragon.gameObject.SetActive(false);
            if (_shadow != null) _shadow.gameObject.SetActive(false);
        }

        private static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
        {
            var u = 1f - t;
            return u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d;
        }

        private void OnDestroy()
        {
            if (_runtime != null && _runtime.Context != null && _runtime.Context.Waves != null)
                _runtime.Context.Waves.WaveStarted -= HandleWave;
        }
    }
}
