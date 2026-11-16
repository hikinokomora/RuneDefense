using UnityEngine;

namespace RuneDefense.UI
{
    /// <summary>
    /// Minimal diegetic FPS readout for on-device performance checks.
    /// Updates text at most 4 times per second and allocates nothing steady-state.
    /// </summary>
    [RequireComponent(typeof(TextMesh))]
    public sealed class FpsCounter : MonoBehaviour
    {
        [SerializeField] private float updateInterval = 0.25f;
        [SerializeField] private bool showOnDeviceOnly = true;

        private TextMesh _text;
        private float _accumulated;
        private int _frames;
        private float _nextUpdate;
        private readonly System.Text.StringBuilder _builder = new System.Text.StringBuilder(24);

        private void Awake()
        {
            _text = GetComponent<TextMesh>();
            if (showOnDeviceOnly && Application.isEditor)
                gameObject.SetActive(false);
        }

        private void Update()
        {
            _accumulated += Time.unscaledDeltaTime;
            _frames++;

            if (Time.unscaledTime < _nextUpdate) return;

            _nextUpdate = Time.unscaledTime + updateInterval;
            var fps = _frames / Mathf.Max(_accumulated, 0.0001f);
            _accumulated = 0f;
            _frames = 0;

            _builder.Clear();
            _builder.Append(Mathf.RoundToInt(fps));
            _builder.Append(" FPS");
            _text.text = _builder.ToString();
        }
    }
}
