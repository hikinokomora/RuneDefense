using RuneDefense.Gameplay.Core;
using RuneDefense.Gameplay.Waves;
using RuneDefense.UI;
using UnityEngine;

namespace RuneDefense.Runtime
{
    /// <summary>
    /// Between waves (and before the first one) trains of glowing chevrons run from every portal along
    /// the enemy route to the crystal, every few seconds, so the player sees where the next wave walks.
    /// Fixed pool per route; no allocations after Initialize.
    /// </summary>
    public sealed class PathPreview : MonoBehaviour
    {
        private const int ArrowsPerRoute = 5;
        private const float SpeedCells = 3.2f;
        private const float SpacingCells = 0.75f;
        private const float PauseSeconds = 1.1f;

        private static readonly Color ArrowColor = new Color(1f, 0.72f, 0.3f);

        private GameRuntime _runtime;
        private PathRoute[] _routes;
        private Transform[] _arrows;
        private float _cell;
        private float _period;
        private float _clock;
        private bool _shown;

        /// <summary>Chevrons currently drawn (verification).</summary>
        public int VisibleArrows
        {
            get
            {
                var count = 0;
                if (_arrows != null)
                    for (var i = 0; i < _arrows.Length; i++)
                        if (_arrows[i].gameObject.activeSelf) count++;
                return count;
            }
        }

        public void Initialize(GameRuntime runtime)
        {
            _runtime = runtime;
            var set = runtime.Context.Routes;
            _cell = runtime.Grid.CellSize;
            _routes = new PathRoute[set.Count];
            _arrows = new Transform[set.Count * ArrowsPerRoute];
            var mesh = UiMesh.Chevron();
            var material = WorldUi.Shared("Fx_PathArrow", ArrowColor, 1.6f, 0.3f);
            var scale = _cell * 0.42f / Mathf.Max(1e-4f, transform.lossyScale.x);
            var longest = 0f;

            for (var r = 0; r < set.Count; r++)
            {
                _routes[r] = set.Get(r);
                if (_routes[r] != null) longest = Mathf.Max(longest, _routes[r].Length);
                for (var k = 0; k < ArrowsPerRoute; k++)
                {
                    var go = new GameObject("RouteArrow");
                    go.transform.SetParent(transform, false);
                    go.transform.localScale = new Vector3(scale, 1f, scale);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var renderer = go.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = material;
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                    go.SetActive(false);
                    _arrows[r * ArrowsPerRoute + k] = go.transform;
                }
            }

            var speed = SpeedCells * _cell;
            _period = (longest + SpacingCells * _cell * (ArrowsPerRoute - 1)) / Mathf.Max(1e-4f, speed) + PauseSeconds;
        }

        private bool ShouldShow()
        {
            if (_runtime == null || _runtime.Context == null || _runtime.State != GameRuntime.Flow.Playing) return false;
            return !_runtime.HasStarted || _runtime.Context.Waves.State == WaveController.WaveState.Preparation;
        }

        private void Update()
        {
            if (_arrows == null) return;
            if (!ShouldShow())
            {
                if (_shown) HideAll();
                _clock = 0f;
                return;
            }

            _cell = _runtime.Grid.CellSize;
            _shown = true;
            // Routes are read every frame: the fork lever can switch a portal to its second road.
            var set = _runtime.Context.Routes;
            var longest = 0f;
            for (var r = 0; r < _routes.Length; r++)
            {
                _routes[r] = set.Get(r);
                if (_routes[r] != null) longest = Mathf.Max(longest, _routes[r].Length);
            }

            _period = (longest + SpacingCells * _cell * (ArrowsPerRoute - 1)) / Mathf.Max(1e-4f, SpeedCells * _cell) + PauseSeconds;
            _clock += Time.deltaTime;
            if (_clock > _period) _clock -= _period;

            var speed = SpeedCells * _cell;
            var spacing = SpacingCells * _cell;
            var fade = _cell * 0.6f;
            var up = transform.up * (0.006f * transform.lossyScale.x);
            var baseScale = _cell * 0.42f / Mathf.Max(1e-4f, transform.lossyScale.x);
            var head = _clock * speed;

            for (var r = 0; r < _routes.Length; r++)
            {
                var route = _routes[r];
                for (var k = 0; k < ArrowsPerRoute; k++)
                {
                    var arrow = _arrows[r * ArrowsPerRoute + k];
                    var d = head - k * spacing;
                    if (route == null || d <= 0f || d >= route.Length)
                    {
                        if (arrow.gameObject.activeSelf) arrow.gameObject.SetActive(false);
                        continue;
                    }

                    if (!arrow.gameObject.activeSelf) arrow.gameObject.SetActive(true);
                    var size = Mathf.Clamp01(Mathf.Min(d, route.Length - d) / fade);
                    var forward = route.EvaluateForward(d);
                    arrow.SetPositionAndRotation(route.EvaluatePosition(d) + up, Quaternion.LookRotation(forward, transform.up));
                    var s = baseScale * size;
                    arrow.localScale = new Vector3(s, 1f, s);
                }
            }
        }

        private void HideAll()
        {
            _shown = false;
            for (var i = 0; i < _arrows.Length; i++)
                if (_arrows[i].gameObject.activeSelf) _arrows[i].gameObject.SetActive(false);
        }
    }
}
