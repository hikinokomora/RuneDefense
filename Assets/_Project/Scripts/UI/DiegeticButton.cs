using System;
using System.Collections.Generic;
using UnityEngine;

namespace RuneDefense.UI
{
    /// <summary>
    /// Physical key on the board. Fingertips (all tracked hands) are aggregated per frame: the key fires
    /// once when a touch begins and re-arms only after every finger left it. Pointer rays (mouse,
    /// controller) press it directly. Visual state changes only when it actually changes.
    /// </summary>
    public sealed class DiegeticButton : MonoBehaviour
    {
        public static readonly List<DiegeticButton> Active = new List<DiegeticButton>(32);

        /// <summary>Raised after any key fired (click sound, haptics).</summary>
        public static event Action<DiegeticButton> AnyPressed;

        [SerializeField] private float cooldownSeconds = 0.4f;

        private Transform _plate;
        private Renderer _plateRenderer;
        private TextMesh _label;
        private Vector2 _half = new Vector2(0.055f, 0.0225f);
        private MaterialPropertyBlock _block;
        private float _nextPress;
        private bool _armed = true;
        private int _contactFrame = -1;
        private bool _interactable = true;
        private bool _pulse;
        private int _visual = -1;
        private bool _hover;
        private int _hoverFrame = -1;

        private static readonly int ColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static readonly Color HoverColor = new Color(0.32f, 0.62f, 0.72f);
        private static readonly Color PressedColor = new Color(0.4f, 0.9f, 0.95f);
        private static readonly Color DisabledColor = new Color(0.12f, 0.13f, 0.14f);
        private static readonly Color PulseColor = new Color(0.95f, 0.7f, 0.25f);

        public event Action Pressed;

        public bool Interactable
        {
            get => _interactable;
            set
            {
                _interactable = value;
                if (_label != null) _label.color = value ? WorldUi.TextColor : WorldUi.MutedText;
            }
        }

        public void Configure(Transform plate, TextMesh label, Vector2 halfExtents)
        {
            _plate = plate;
            _plateRenderer = plate != null ? plate.GetComponent<Renderer>() : null;
            _label = label;
            _half = halfExtents;
        }

        public void SetText(string text)
        {
            if (_label != null && _label.text != text) _label.text = text;
        }

        /// <summary>Draws attention to the key (tutorial).</summary>
        public void SetPulse(bool pulse) => _pulse = pulse;

        /// <summary>Marks the key as aimed at by a pointer this frame.</summary>
        public void Hover() => _hoverFrame = Time.frameCount;

        private void Awake() => _block = new MaterialPropertyBlock();
        private void OnEnable() { if (!Active.Contains(this)) Active.Add(this); }
        private void OnDisable() => Active.Remove(this);

        /// <summary>Reports a tracked fingertip; call once per hand per frame.</summary>
        public void CheckFingertip(Vector3 world)
        {
            var local = transform.InverseTransformPoint(world);
            if (Mathf.Abs(local.x) > _half.x + 0.006f || Mathf.Abs(local.z) > _half.y + 0.006f) return;
            if (local.y < -0.012f || local.y > 0.02f) return;
            _contactFrame = Time.frameCount;
        }

        private void LateUpdate()
        {
            var touching = _contactFrame == Time.frameCount;
            if (!touching) _armed = true;
            else if (_armed) Press();

            _hover = _hoverFrame >= Time.frameCount - 1;
            var pulseOn = _pulse && Mathf.Repeat(Time.unscaledTime, 0.9f) < 0.55f;
            var visual = !_interactable ? 0 : touching ? 1 : _hover ? 2 : pulseOn ? 3 : 4;
            if (visual == _visual || _plateRenderer == null) return;

            _visual = visual;
            var color = visual == 0 ? DisabledColor : visual == 1 ? PressedColor : visual == 2 ? HoverColor
                : visual == 3 ? PulseColor : WorldUi.ButtonColor;
            _block.SetColor(ColorId, color);
            _block.SetColor(EmissionId, visual == 1 || visual == 3 ? color * 0.4f : Color.black);
            _plateRenderer.SetPropertyBlock(_block);
            if (_plate != null) _plate.localPosition = new Vector3(0f, visual == 1 ? -0.003f : 0f, 0f);
        }

        public void Press()
        {
            if (!isActiveAndEnabled || !_interactable || Time.unscaledTime < _nextPress) return;
            _armed = false;
            _nextPress = Time.unscaledTime + cooldownSeconds;
            Pressed?.Invoke();
            AnyPressed?.Invoke(this);
        }

        /// <summary>Key under a pointer ray, or null.</summary>
        public static DiegeticButton Raycast(Ray ray)
        {
            DiegeticButton nearest = null;
            var closest = float.MaxValue;
            for (var i = 0; i < Active.Count; i++)
            {
                var button = Active[i];
                if (button == null || !button.isActiveAndEnabled) continue;
                var plane = new Plane(button.transform.up, button.transform.position);
                if (!plane.Raycast(ray, out var distance) || distance >= closest) continue;
                var local = button.transform.InverseTransformPoint(ray.GetPoint(distance));
                if (Mathf.Abs(local.x) > button._half.x || Mathf.Abs(local.z) > button._half.y) continue;
                nearest = button;
                closest = distance;
            }

            return nearest;
        }

        public static bool TryPressRay(Ray ray)
        {
            var button = Raycast(ray);
            if (button == null) return false;
            button.Press();
            return true;
        }
    }
}
