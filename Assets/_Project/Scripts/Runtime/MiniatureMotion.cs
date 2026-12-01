using System.Collections.Generic;
using UnityEngine;

namespace RuneDefense.Runtime
{
    /// <summary>
    /// Procedural life for the rigid miniatures (no skinning): defenders breathe and sway, recoil when they
    /// attack; goblins hop, orcs waddle, wraiths float, trolls stomp; everyone can cheer. Only the model
    /// child ("Visual") moves, so gameplay positions are untouched. Ticked by <see cref="TickAll"/> from one
    /// place instead of one Update per figurine.
    /// </summary>
    public sealed class MiniatureMotion : MonoBehaviour
    {
        public enum Gait
        {
            Idle,
            Hop,
            Waddle,
            Float,
            Stomp
        }

        private static readonly List<MiniatureMotion> s_active = new List<MiniatureMotion>(128);
        private static int s_seed;

        [SerializeField] private Gait gait = Gait.Idle;

        private Transform _visual;
        private Vector3 _base;
        private Quaternion _baseRotation = Quaternion.identity;
        private Vector3 _baseScale = Vector3.one;
        private int _upAxis = 1;
        private float _phase;
        private float _kick;
        private float _cheerUntil;

        public Gait Kind => gait;

        /// <summary>Editor setup (ContentGenerator).</summary>
        public void Configure(Gait value) => gait = value;

        private void Awake()
        {
            _visual = transform.childCount > 0 ? transform.GetChild(0) : null;
            if (_visual == null) return;
            // The imported model carries its own axis-conversion rotation and scale: motion is applied on top.
            _base = _visual.localPosition;
            _baseRotation = _visual.localRotation;
            _baseScale = _visual.localScale;
            var up = Quaternion.Inverse(_baseRotation) * Vector3.up;
            _upAxis = Mathf.Abs(up.x) > Mathf.Abs(up.y) ? (Mathf.Abs(up.x) > Mathf.Abs(up.z) ? 0 : 2) : (Mathf.Abs(up.y) > Mathf.Abs(up.z) ? 1 : 2);
            _phase = (s_seed++ % 17) * 1.37f;
        }

        private void OnEnable()
        {
            _kick = 0f;
            _cheerUntil = 0f;
            s_active.Add(this);
        }

        private void OnDisable()
        {
            s_active.Remove(this);
            if (_visual == null) return;
            _visual.localPosition = _base;
            _visual.localRotation = _baseRotation;
            _visual.localScale = _baseScale;
        }

        /// <summary>Recoil (attack) or flinch (hit); 1 is a full kick.</summary>
        public void Kick(float strength) => _kick = Mathf.Max(_kick, strength);

        /// <summary>Victory/defeat celebration: high hops for a few seconds.</summary>
        public void Cheer(float seconds) => _cheerUntil = Time.time + seconds;

        public static void CheerAll(float seconds, bool enemies)
        {
            for (var i = 0; i < s_active.Count; i++)
                if ((s_active[i].gait != Gait.Idle) == enemies) s_active[i].Cheer(seconds);
        }

        public static void TickAll(float time, float deltaTime)
        {
            for (var i = 0; i < s_active.Count; i++) s_active[i].Tick(time, deltaTime);
        }

        private void Tick(float time, float dt)
        {
            if (_visual == null) return;
            var t = time + _phase;
            float y, pitch = 0f, roll = 0f, squash = 0f;

            switch (gait)
            {
                case Gait.Hop:
                    var hop = Mathf.Abs(Mathf.Sin(t * 9f));
                    y = 0.006f * hop;
                    pitch = 7f;
                    squash = 0.12f * (1f - Mathf.Clamp01(hop * 4f));
                    break;
                case Gait.Waddle:
                    y = 0.002f * Mathf.Abs(Mathf.Sin(t * 10f));
                    roll = 7f * Mathf.Sin(t * 5f);
                    break;
                case Gait.Float:
                    y = 0.006f + 0.004f * Mathf.Sin(t * 2.5f);
                    pitch = 4f * Mathf.Sin(t * 1.7f);
                    roll = 3f * Mathf.Sin(t * 1.3f);
                    break;
                case Gait.Stomp:
                    var step = Mathf.Abs(Mathf.Sin(t * 3.2f));
                    y = 0.003f * step;
                    roll = 4f * Mathf.Sin(t * 3.2f);
                    squash = 0.06f * (1f - Mathf.Clamp01(step * 5f));
                    break;
                default:
                    y = 0.0012f * Mathf.Sin(t * 2f);
                    roll = 1.6f * Mathf.Sin(t * 1.3f);
                    squash = -0.012f * Mathf.Sin(t * 2f);
                    break;
            }

            if (time < _cheerUntil)
            {
                var jump = Mathf.Abs(Mathf.Sin(t * 11f));
                y += 0.012f * jump;
                roll += 8f * Mathf.Sin(t * 5.5f);
            }

            // Recoil: back and up-tilted, squashed, settling quickly.
            _kick *= Mathf.Exp(-11f * dt);
            var back = -0.005f * _kick;
            pitch -= 14f * _kick;
            squash += 0.1f * _kick;

            _visual.localPosition = _base + new Vector3(0f, y, back);
            _visual.localRotation = Quaternion.Euler(pitch, 0f, roll) * _baseRotation;
            // Squash along the model axis that points up, whatever the model's own axes are.
            var wide = 1f + squash * 0.5f;
            var factor = new Vector3(wide, wide, wide);
            factor[_upAxis] = 1f - squash;
            _visual.localScale = Vector3.Scale(_baseScale, factor);
        }
    }
}
