using System;
using System.Collections.Generic;
using UnityEngine;

namespace RuneDefense.UI
{
    public sealed class DiegeticButton : MonoBehaviour
    {
        public static readonly List<DiegeticButton> Active = new List<DiegeticButton>(32);
        [SerializeField] private float radiusMeters = 0.025f;
        [SerializeField] private float cooldownSeconds = 0.4f;
        [SerializeField] private Renderer[] highlightRenderers;
        private MaterialPropertyBlock _block;
        private float _nextPress;
        private bool _armed = true;
        private int _contactFrame = -1;
        private Color _idleColor = new Color(0.16f, 0.25f, 0.31f);
        private static readonly int ColorId = Shader.PropertyToID("_BaseColor");
        public event Action Pressed;
        private void Awake() { _block = new MaterialPropertyBlock(); }
        private void OnEnable() { if (!Active.Contains(this)) Active.Add(this); }
        private void OnDisable() { Active.Remove(this); }
        public void SetHighlight(Renderer[] renderers) { highlightRenderers = renderers; }
        public void SetColor(Color color) { _idleColor = color; }
        public void CheckFingertip(Vector3 position)
        {
            if ((position - transform.position).sqrMagnitude <= radiusMeters * radiusMeters) _contactFrame = Time.frameCount;
        }
        private void LateUpdate()
        {
            bool touching = _contactFrame == Time.frameCount;
            if (!touching) _armed = true; else if (_armed) Press();
            if (highlightRenderers == null) return;
            _block.SetColor(ColorId, touching ? new Color(0.35f, 0.85f, 0.9f) : _idleColor);
            for (int i = 0; i < highlightRenderers.Length; i++)
                if (highlightRenderers[i] != null) highlightRenderers[i].SetPropertyBlock(_block);
        }
        public void Press()
        {
            if (!isActiveAndEnabled || Time.unscaledTime < _nextPress) return;
            _armed = false;
            _nextPress = Time.unscaledTime + cooldownSeconds;
            Pressed?.Invoke();
        }
        public static bool TryPressRay(Ray ray)
        {
            DiegeticButton nearest = null;
            float closest = float.MaxValue;
            for (int i = 0; i < Active.Count; i++)
            {
                var button = Active[i];
                if (button == null || !button.isActiveAndEnabled) continue;
                var plane = new Plane(button.transform.up, button.transform.position);
                if (!plane.Raycast(ray, out float distance) || distance >= closest) continue;
                var local = button.transform.InverseTransformPoint(ray.GetPoint(distance));
                if (Mathf.Abs(local.x) > 0.052f || Mathf.Abs(local.z) > 0.024f) continue;
                nearest = button; closest = distance;
            }
            if (nearest == null) return false;
            nearest.Press(); return true;
        }
    }
}
