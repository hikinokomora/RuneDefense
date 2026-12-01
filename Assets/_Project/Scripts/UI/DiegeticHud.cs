using RuneDefense.Gameplay.Waves;
using RuneDefense.MR;
using RuneDefense.Presentation;
using RuneDefense.Runtime;
using UnityEngine;

namespace RuneDefense.UI
{
    /// <summary>
    /// Board-mounted status, all in board space (player at local +Z): info plaque behind the board
    /// (level, wave, status), mana and crystal plaque on the left, WAVE/PAUSE keys on the right,
    /// names and prices under the shelf figurines, a notice line at the near edge. Text changes only
    /// when the shown value changes; numbers come from cached strings.
    /// </summary>
    public sealed class DiegeticHud : MonoBehaviour
    {
        [SerializeField] private GameRuntime runtime;
        [SerializeField] private BoardView boardView;
        [SerializeField] private HandPlacer placer;

        private const float NoticeSeconds = 2.8f;
        /// <summary>Board-local X of the side columns as seen by the player.</summary>
        public const float RightX = -0.415f;
        public const float LeftX = 0.415f;
        // Shelf plank top is at -0.020; a tag tablet is 8 mm thick.
        private const float ShelfTagY = -0.010f;
        private static readonly Color Lit = new Color(0.3f, 0.92f, 0.98f);
        private static readonly Color Unlit = new Color(0.1f, 0.16f, 0.19f);
        private static readonly Color Warning = WorldUi.WarningInk;
        private static readonly int ColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        private readonly NumberText.Template _prepText = new NumberText.Template("Следующая волна через ", " с");
        private readonly NumberText.Template _enemiesText = new NumberText.Template("Врагов на поле: ");
        private NumberText.Template _waveText;

        private TextMesh _level, _wave, _status, _mana, _crystal, _notice;
        private TextMesh[] _prices;
        private Transform _noticeRoot;
        private Renderer[] _stones;
        private Transform _crystalBar;
        private DiegeticButton _waveKey, _pauseKey;
        private MaterialPropertyBlock _block;
        private bool _built;
        private int _shownMana = -1, _shownHp = -1, _shownWave = -1, _shownSeconds = -2, _shownEnemies = -1;
        private int _shownState = -1;
        private float _noticeUntil;

        /// <summary>Mana number on the status tablet (target of flying mana drops); null before Build.</summary>
        public Transform ManaAnchor => _mana != null ? _mana.transform : null;
        public DiegeticButton WaveKey => _waveKey;
        public DiegeticButton PauseKey => _pauseKey;

        private void Update()
        {
            if (!_built) Build();
            if (!_built) return;
            Refresh();
            if (_noticeUntil > 0f && Time.unscaledTime > _noticeUntil)
            {
                _noticeUntil = 0f;
                _noticeRoot.gameObject.SetActive(false);
            }
        }

        public void Build()
        {
            if (_built || runtime == null || runtime.Context == null) return;
            _built = true;
            _block = new MaterialPropertyBlock();
            var context = runtime.Context;
            _waveText = context.Waves.IsEndless
                ? new NumberText.Template("Волна ")
                : new NumberText.Template("Волна ", " из " + NumberText.Get(context.Waves.WaveCount));

            // Info plaque behind the far edge.
            // ~0.95 m from the eyes: 12-16 mm caps keep the lines above ~0.7 degrees.
            var info = WorldUi.Plaque(transform, "InfoPlaque", new Vector3(0f, 0.06f, -0.38f), new Vector2(0.5f, 0.14f), 68f);
            _level = WorldUi.Label(info, context.Level.displayNameRu, new Vector3(0f, 0.001f, -0.046f), WorldUi.Medium,
                TextAnchor.MiddleCenter, WorldUi.MutedText);
            WorldUi.Divider(info, new Vector3(0f, 0.0005f, -0.034f), 0.18f);
            _wave = WorldUi.Label(info, "", new Vector3(0f, 0.001f, -0.01f), WorldUi.Title, TextAnchor.MiddleCenter, WorldUi.AccentText);
            _status = WorldUi.Label(info, "", new Vector3(0f, 0.001f, 0.036f), WorldUi.Large);

            // The player faces local -Z, so the player's left is local +X and the right is local -X.
            // Mana and crystal plaque on the player's left.
            var side = WorldUi.Plaque(transform, "StatusPlaque", new Vector3(LeftX, 0.03f, 0.13f), new Vector2(0.16f, 0.2f), 40f);
            WorldUi.Label(side, "МАНА", new Vector3(0f, 0.001f, -0.08f), WorldUi.Small, TextAnchor.MiddleCenter, WorldUi.MutedText);
            _mana = WorldUi.Label(side, "", new Vector3(0f, 0.001f, -0.058f), WorldUi.Large, TextAnchor.MiddleCenter, WorldUi.ManaInk);
            BuildStones(side);
            WorldUi.Divider(side, new Vector3(0f, 0.0005f, 0.012f), 0.11f);
            WorldUi.Label(side, "КРИСТАЛЛ", new Vector3(0f, 0.001f, 0.025f), WorldUi.Small, TextAnchor.MiddleCenter, WorldUi.MutedText);
            _crystal = WorldUi.Label(side, "", new Vector3(0f, 0.001f, 0.048f), WorldUi.Large);
            BuildCrystalBar(side);

            // Keys on the player's right, within reach of the right hand.
            _waveKey = WorldUi.Button(transform, "Wave", "ВОЛНА", new Vector3(RightX, 0.006f, 0.04f), runtime.BeginWaves, 0.12f, 0.06f, WorldUi.Large);
            _pauseKey = WorldUi.Button(transform, "Pause", "ПАУЗА", new Vector3(RightX, 0.006f, 0.13f), runtime.TogglePause, 0.12f, 0.06f, WorldUi.Large);

            BuildShelfLabels();

            // Fork lever on the player's left, below the status tablet (maps with a second road only).
            if (runtime.HasFork)
            {
                _forkKey = WorldUi.Button(transform, "Fork", "", new Vector3(LeftX, 0.006f, 0.27f), ToggleFork, 0.14f, 0.05f, WorldUi.Small);
                UpdateForkText();
            }

            // Warning tablet at the near edge; hidden until there is something to say.
            _noticeRoot = WorldUi.Plaque(transform, "Notice", new Vector3(0f, -0.022f, 0.555f), new Vector2(0.46f, 0.042f), 22f, Warning);
            _notice = WorldUi.Label(_noticeRoot, "", new Vector3(0f, 0.001f, 0f), WorldUi.Medium, TextAnchor.MiddleCenter, Warning);
            _noticeRoot.gameObject.SetActive(false);
            runtime.Notice += ShowNotice;
            runtime.FlowChanged += _ => Refresh();
        }

        private void OnDestroy()
        {
            if (runtime != null) runtime.Notice -= ShowNotice;
        }

        private void BuildStones(Transform parent)
        {
            _stones = new Renderer[10];
            var material = WorldUi.Shared("ManaStone", Unlit, 0.2f);
            for (var i = 0; i < _stones.Length; i++)
            {
                var stone = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ObjectUtility.Destroy(stone.GetComponent<Collider>());
                stone.transform.SetParent(parent, false);
                var row = i / 5;
                stone.transform.localPosition = new Vector3((i % 5 - 2) * 0.024f, 0.004f, -0.03f + row * 0.024f);
                stone.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
                stone.transform.localScale = new Vector3(0.012f, 0.008f, 0.012f);
                _stones[i] = stone.GetComponent<Renderer>();
                _stones[i].sharedMaterial = material;
                _stones[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private void BuildCrystalBar(Transform parent)
        {
            var back = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ObjectUtility.Destroy(back.GetComponent<Collider>());
            back.transform.SetParent(parent, false);
            back.transform.localPosition = new Vector3(0f, 0.001f, 0.072f);
            back.transform.localScale = new Vector3(0.12f, 0.003f, 0.01f);
            back.GetComponent<Renderer>().sharedMaterial = WorldUi.Shared("BarBack", Unlit);

            var fill = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ObjectUtility.Destroy(fill.GetComponent<Collider>());
            var pivot = new GameObject("CrystalBar").transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = new Vector3(-0.06f, 0.003f, 0.072f);
            fill.transform.SetParent(pivot, false);
            fill.transform.localPosition = new Vector3(0.5f, 0f, 0f);
            fill.transform.localScale = Vector3.one;
            fill.GetComponent<Renderer>().sharedMaterial = WorldUi.Shared("BarFill", new Color(0.35f, 0.75f, 1f), 0.6f);
            pivot.localScale = new Vector3(0.12f, 0.003f, 0.01f);
            _crystalBar = pivot;
        }

        private void BuildShelfLabels()
        {
            var shelf = placer != null ? placer.ShelfItems : runtime.GetComponentsInChildren<ShelfItem>();
            _prices = new TextMesh[shelf.Length];
            for (var i = 0; i < shelf.Length; i++)
            {
                var item = shelf[i];
                if (item == null || item.Definition == null) continue;
                var local = transform.InverseTransformPoint(item.transform.position);
                // Small tablet lying on the shelf plank in front of the figurine; neighbours alternate
                // between two lines because the tags are wider than the figurine spacing.
                var row = i % 2 == 0 ? 0.062f : 0.112f;
                var tag = WorldUi.Plaque(transform, "Tag_" + item.Definition.name,
                    new Vector3(local.x, ShelfTagY, local.z + row), new Vector2(0.128f, 0.046f), 18f, WorldUi.GoldColor);
                WorldUi.Label(tag, item.Definition.displayNameRu, new Vector3(0f, 0.001f, -0.009f), WorldUi.Small);
                var open = runtime.IsUnitUnlocked(item.Definition);
                _prices[i] = WorldUi.Label(tag, open ? NumberText.Get(item.Definition.manaCost) + " маны" : "откроется позже",
                    new Vector3(0f, 0.001f, 0.01f), WorldUi.Small, TextAnchor.MiddleCenter, open ? WorldUi.AccentText : WorldUi.MutedText);
                if (!open) _prices[i] = null;
            }
        }

        private DiegeticButton _forkKey;

        public DiegeticButton ForkKey => _forkKey;

        private void ToggleFork()
        {
            runtime.ToggleFork();
            UpdateForkText();
        }

        private void UpdateForkText()
        {
            if (_forkKey != null) _forkKey.SetText(runtime.ForkActive ? "Развилка: обход" : "Развилка: прямо");
        }

        private void ShowNotice(string message)
        {
            if (!_built) return;
            _notice.text = message;
            _noticeRoot.gameObject.SetActive(true);
            _noticeUntil = Time.unscaledTime + NoticeSeconds;
        }

        public void Refresh()
        {
            if (!_built || runtime.Context == null) return;
            var context = runtime.Context;

            var mana = context.Economy.Mana;
            if (mana != _shownMana)
            {
                _shownMana = mana;
                _mana.text = NumberText.Get(mana);
                for (var i = 0; i < _stones.Length; i++)
                {
                    var on = mana >= (i + 1) * 10;
                    _block.SetColor(ColorId, on ? Lit : Unlit);
                    _block.SetColor(EmissionId, on ? Lit * 0.6f : Color.black);
                    _stones[i].SetPropertyBlock(_block);
                }

                var shelf = placer != null ? placer.ShelfItems : null;
                if (shelf != null)
                    for (var i = 0; i < _prices.Length && i < shelf.Length; i++)
                        if (_prices[i] != null && shelf[i] != null)
                            _prices[i].color = mana >= shelf[i].Definition.manaCost ? WorldUi.AccentText : WorldUi.MutedText;
            }

            var crystal = context.Crystal;
            var hp = crystal != null ? crystal.Hp : 0;
            if (hp != _shownHp)
            {
                _shownHp = hp;
                var max = crystal != null ? crystal.MaxHp : 1;
                _crystal.text = NumberText.Get(hp) + " / " + NumberText.Get(max);
                _crystal.color = hp * 3 < max ? Warning : WorldUi.TextColor;
                var fraction = Mathf.Clamp01(hp / (float)max);
                _crystalBar.localScale = new Vector3(0.12f * Mathf.Max(0.001f, fraction), 0.003f, 0.01f);
            }

            var waves = context.Waves;
            var wave = waves.CurrentWaveIndex + 1;
            if (wave != _shownWave)
            {
                _shownWave = wave;
                _wave.text = _waveText.Get(wave);
            }

            var state = (int)runtime.State;
            var seconds = !runtime.HasStarted ? -1
                : waves.State == WaveController.WaveState.Preparation ? Mathf.CeilToInt(waves.PrepTimeLeft) : -2;
            var enemies = context.Registry.ActiveCount;
            if (seconds != _shownSeconds || state != _shownState || (seconds == -2 && enemies != _shownEnemies))
            {
                _shownSeconds = seconds;
                _shownState = state;
                _shownEnemies = enemies;
                _status.text = runtime.State == GameRuntime.Flow.Menu ? "Меню"
                    : runtime.State == GameRuntime.Flow.Paused ? "Пауза"
                    : runtime.State == GameRuntime.Flow.Result ? (runtime.Won ? "Победа" : "Поражение")
                    : seconds == -1 ? "Расставьте защитников и нажмите ВОЛНА"
                    : seconds >= 0 ? _prepText.Get(seconds)
                    : _enemiesText.Get(enemies);
                var playing = runtime.State == GameRuntime.Flow.Playing || runtime.State == GameRuntime.Flow.Paused;
                _waveKey.Interactable = runtime.State == GameRuntime.Flow.Playing && waves.State == WaveController.WaveState.Preparation;
                _pauseKey.Interactable = playing;
                _pauseKey.SetText(runtime.State == GameRuntime.Flow.Paused ? "ДАЛЬШЕ" : "ПАУЗА");
            }
        }
    }
}
