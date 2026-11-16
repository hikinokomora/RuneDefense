using System;
using UnityEngine;

namespace RuneDefense.UI
{
    /// <summary>
    /// Diegetic button pressed by a fingertip. No physics: a fingertip inside the radius for
    /// <see cref="pressDepth"/> triggers once and then needs to leave the radius to re-arm.
    /// </summary>
    public sealed class DiegeticButton : MonoBehaviour
    {
        [SerializeField] private float radiusMeters = 0.018f;
        [SerializeField] private float cooldownSeconds = 0.35f;
        [SerializeField] private Renderer[] highlightRenderers;
        [SerializeField] private Color idleColor = new Color(0.35f, 0.35f, 0.4f);
        [SerializeField] private Color hoverColor = new Color(0.5f, 0.85f, 1f);

        public event Action Pressed;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private MaterialPropertyBlock _block;
        private float _nextPressTime;
        private bool _armed = true;

        private void Awake()
        {
            _block = new MaterialPropertyBlock();
        }

        /// <summary>Assigns the renderers that get tinted on hover (set at build time).</summary>
        public void SetHighlight(Renderer[] renderers)
        {
            highlightRenderers = renderers;
        }

        /// <summary>Called by the hand driver every frame with the fingertip position.</summary>
        public void CheckFingertip(Vector3 tipPosition)
        {
            var inside = (tipPosition - transform.position).sqrMagnitude <= radiusMeters * radiusMeters;

            SetColor(inside ? hoverColor : idleColor);

            if (inside && _armed && Time.time >= _nextPressTime)
            {
                _armed = false;
                _nextPressTime = Time.time + cooldownSeconds;
                Pressed?.Invoke();
            }
            else if (!inside)
            {
                _armed = true;
            }
        }

        private void SetColor(Color color)
        {
            if (highlightRenderers == null) return;

            for (var i = 0; i < highlightRenderers.Length; i++)
            {
                var renderer = highlightRenderers[i];
                if (renderer == null) continue;
                renderer.GetPropertyBlock(_block);
                _block.SetColor(BaseColorId, color);
                renderer.SetPropertyBlock(_block);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.4f, 0.9f, 1f, 0.5f);
            Gizmos.DrawWireSphere(transform.position, radiusMeters);
        }
    }
}
