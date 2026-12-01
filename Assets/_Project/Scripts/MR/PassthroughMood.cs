using RuneDefense.Gameplay.Waves;
using RuneDefense.Runtime;
using UnityEngine;

namespace RuneDefense.MR
{
    /// <summary>
    /// Colours the real room through passthrough by game state: dusk while a wave attacks, normal light
    /// while preparing or in menus, warmer after a victory, drained after a defeat. Changes are eased and
    /// only pushed to the layer when the value actually moves.
    /// </summary>
    public sealed class PassthroughMood : MonoBehaviour
    {
        [SerializeField] private OVRPassthroughLayer layer;
        [SerializeField] private GameRuntime runtime;
        [SerializeField] private float easeSeconds = 1.5f;

        [Header("Wave (dusk)")]
        [SerializeField, Range(-1f, 1f)] private float waveBrightness = -0.28f;
        [SerializeField, Range(-1f, 1f)] private float waveContrast = 0.12f;
        [SerializeField, Range(-1f, 1f)] private float waveSaturation = -0.45f;

        [Header("Defeat")]
        [SerializeField, Range(-1f, 1f)] private float defeatBrightness = -0.4f;
        [SerializeField, Range(-1f, 1f)] private float defeatSaturation = -0.8f;

        [Header("Victory")]
        [SerializeField, Range(-1f, 1f)] private float victoryBrightness = 0.05f;
        [SerializeField, Range(-1f, 1f)] private float victorySaturation = 0.2f;

        private Vector3 _current;
        private Vector3 _applied = new Vector3(99f, 0f, 0f);

        private void Update()
        {
            if (layer == null || runtime == null) return;
            var target = Target();
            _current = Vector3.MoveTowards(_current, target, Time.unscaledDeltaTime / Mathf.Max(0.05f, easeSeconds));
            if ((_current - _applied).sqrMagnitude < 0.00002f) return;
            _applied = _current;
            layer.SetBrightnessContrastSaturation(_current.x, _current.y, _current.z);
        }

        private Vector3 Target()
        {
            if (runtime.Context == null) return Vector3.zero;
            if (runtime.State == GameRuntime.Flow.Result)
                return runtime.Won ? new Vector3(victoryBrightness, 0f, victorySaturation)
                    : new Vector3(defeatBrightness, 0.1f, defeatSaturation);
            var combat = runtime.HasStarted && runtime.Context.Waves.State == WaveController.WaveState.Combat;
            return combat && runtime.State != GameRuntime.Flow.Menu
                ? new Vector3(waveBrightness, waveContrast, waveSaturation)
                : Vector3.zero;
        }
    }
}
