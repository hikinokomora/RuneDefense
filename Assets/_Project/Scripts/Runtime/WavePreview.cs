using System.Collections.Generic;
using System.Text;
using RuneDefense.Gameplay.Data;
using RuneDefense.Gameplay.Waves;
using RuneDefense.UI;
using UnityEngine;

namespace RuneDefense.Runtime
{
    /// <summary>
    /// Before each wave a small parchment over every portal lists who will come out of it ("Гоблин ×6").
    /// Text is rebuilt once per wave; hidden while the wave is on.
    /// </summary>
    public sealed class WavePreview : MonoBehaviour
    {
        private GameRuntime _runtime;
        private Transform[] _plaques;
        private TextMesh[] _texts;
        private int _shownWave = -1;
        private bool _visible;
        private readonly Dictionary<EnemyDefinition, int> _counts = new Dictionary<EnemyDefinition, int>(8);
        private readonly StringBuilder _builder = new StringBuilder(64);

        public int VisiblePlaques
        {
            get
            {
                var count = 0;
                if (_plaques != null) for (var i = 0; i < _plaques.Length; i++) if (_plaques[i].gameObject.activeSelf) count++;
                return count;
            }
        }

        public string TextOf(int portal) => _texts != null && portal >= 0 && portal < _texts.Length ? _texts[portal].text : "";

        public void Initialize(GameRuntime runtime)
        {
            _runtime = runtime;
            var level = runtime.Context.Level;
            var board = runtime.BoardTransform;
            var count = level.portalCells != null ? level.portalCells.Length : 0;
            _plaques = new Transform[count];
            _texts = new TextMesh[count];
            for (var i = 0; i < count; i++)
            {
                var local = board.InverseTransformPoint(runtime.Grid.CellToWorld(level.portalCells[i]));
                // Pushed outward past the wall so the plaque does not hide the portal arch.
                var outward = new Vector3(local.x, 0f, local.z).normalized * 0.05f;
                var plaque = WorldUi.Plaque(board, "WavePreview_" + i, new Vector3(local.x, 0.105f, local.z) + outward,
                    new Vector2(0.13f, 0.058f), 58f, new Color(0.55f, 0.25f, 0.75f));
                _texts[i] = WorldUi.Label(plaque, "", new Vector3(0f, 0.001f, 0f), WorldUi.Medium);
                plaque.gameObject.SetActive(false);
                _plaques[i] = plaque;
            }
        }

        private void Update()
        {
            if (_runtime == null || _plaques == null || _runtime.Context == null) return;
            var waves = _runtime.Context.Waves;
            var show = _runtime.State == GameRuntime.Flow.Playing &&
                       (!_runtime.HasStarted || waves.State == WaveController.WaveState.Preparation);
            if (show && waves.CurrentWaveIndex != _shownWave) Rebuild(waves.CurrentWaveIndex);
            if (show == _visible) return;
            _visible = show;
            for (var i = 0; i < _plaques.Length; i++) _plaques[i].gameObject.SetActive(show && _texts[i].text.Length > 0);
        }

        private void Rebuild(int waveIndex)
        {
            _shownWave = waveIndex;
            _visible = false;
            var wave = _runtime.Context.Waves.GetWave(waveIndex);
            for (var p = 0; p < _plaques.Length; p++)
            {
                _counts.Clear();
                if (wave != null && wave.groups != null)
                    foreach (var group in wave.groups)
                        if (group.portalIndex == p && group.enemy != null)
                            _counts[group.enemy] = (_counts.TryGetValue(group.enemy, out var n) ? n : 0) + group.count;

                _builder.Clear();
                foreach (var pair in _counts)
                {
                    if (_builder.Length > 0) _builder.Append('\n');
                    _builder.Append(pair.Key.displayNameRu).Append(" ×").Append(pair.Value);
                }

                _texts[p].text = _builder.ToString();
            }
        }
    }
}
