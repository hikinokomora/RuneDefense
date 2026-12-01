using UnityEngine;

namespace RuneDefense.Runtime
{
    /// <summary>Short white flash on an enemy model when it takes a hit; idle (disabled) otherwise.</summary>
    public sealed class HitFlash : MonoBehaviour
    {
        private const float Duration = 0.09f;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static MaterialPropertyBlock s_block;

        private Renderer[] _renderers;
        private float _until;

        private void Awake()
        {
            _renderers = GetComponentsInChildren<Renderer>(true);
            enabled = false;
        }

        public void Flash()
        {
            if (_renderers == null) return;
            if (s_block == null) s_block = new MaterialPropertyBlock();
            s_block.Clear();
            s_block.SetColor(BaseColorId, new Color(1.6f, 1.6f, 1.6f));
            s_block.SetColor(EmissionId, new Color(0.6f, 0.6f, 0.6f));
            for (var i = 0; i < _renderers.Length; i++) _renderers[i].SetPropertyBlock(s_block);
            _until = Time.time + Duration;
            enabled = true;
        }

        private void Update()
        {
            if (Time.time < _until) return;
            for (var i = 0; i < _renderers.Length; i++) _renderers[i].SetPropertyBlock(null);
            enabled = false;
        }

        private void OnDisable()
        {
            if (_renderers == null) return;
            for (var i = 0; i < _renderers.Length; i++)
                if (_renderers[i] != null) _renderers[i].SetPropertyBlock(null);
        }
    }
}
