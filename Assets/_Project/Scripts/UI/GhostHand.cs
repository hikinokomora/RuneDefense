using RuneDefense.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace RuneDefense.UI
{
    /// <summary>
    /// Tutorial ghost hand: a glowing amber joint skeleton that demonstrates a gesture in a loop —
    /// pinch a shelf figurine and carry it to a cell, or draw the triangle rune in the air.
    /// Additive RuneDefense/Glow (adds light over passthrough), one instanced draw call,
    /// no allocations per frame. Real-world size: it shows the player's own hand, not a miniature.
    /// </summary>
    public sealed class GhostHand : MonoBehaviour
    {
        private enum Mode
        {
            Off,
            Grab,
            Rune,
            Touch
        }

        [SerializeField] private Color color = new Color(1f, 0.7f, 0.28f);
        [SerializeField] private float jointSize = 0.012f;
        [SerializeField] private float boneWidth = 0.008f;
        [SerializeField] private float grabPeriod = 4.2f;
        [SerializeField] private float runePeriod = 4.8f;
        [Tooltip("Metres per rune template unit (templates span about 200 units).")]
        [SerializeField] private float runeScale = 0.0007f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        // Right hand, palm down, fingers along +Z. 0 wrist; thumb 1-4; index 5-8; middle 9-12; ring 13-16; pinky 17-20.
        private static readonly Vector3[] OpenPose =
        {
            new Vector3(0f, 0f, 0f),
            new Vector3(-0.025f, -0.010f, 0.025f), new Vector3(-0.045f, -0.015f, 0.050f), new Vector3(-0.055f, -0.020f, 0.070f), new Vector3(-0.060f, -0.025f, 0.088f),
            new Vector3(-0.020f, 0f, 0.085f), new Vector3(-0.022f, -0.005f, 0.120f), new Vector3(-0.023f, -0.010f, 0.142f), new Vector3(-0.024f, -0.015f, 0.160f),
            new Vector3(0f, 0f, 0.088f), new Vector3(0f, -0.005f, 0.127f), new Vector3(0f, -0.010f, 0.152f), new Vector3(0f, -0.015f, 0.172f),
            new Vector3(0.019f, 0f, 0.083f), new Vector3(0.020f, -0.005f, 0.117f), new Vector3(0.021f, -0.010f, 0.140f), new Vector3(0.022f, -0.015f, 0.157f),
            new Vector3(0.036f, -0.003f, 0.074f), new Vector3(0.040f, -0.008f, 0.100f), new Vector3(0.042f, -0.013f, 0.117f), new Vector3(0.044f, -0.018f, 0.132f)
        };

        // Thumb and index tips meet at PinchPoint, the other fingers curl.
        private static readonly Vector3[] PinchPose =
        {
            new Vector3(0f, 0f, 0f),
            new Vector3(-0.025f, -0.010f, 0.025f), new Vector3(-0.042f, -0.022f, 0.055f), new Vector3(-0.042f, -0.035f, 0.085f), new Vector3(-0.036f, -0.045f, 0.112f),
            new Vector3(-0.020f, 0f, 0.085f), new Vector3(-0.025f, -0.015f, 0.115f), new Vector3(-0.030f, -0.035f, 0.125f), new Vector3(-0.034f, -0.045f, 0.117f),
            new Vector3(0f, 0f, 0.088f), new Vector3(0f, -0.012f, 0.122f), new Vector3(0f, -0.030f, 0.135f), new Vector3(0f, -0.042f, 0.128f),
            new Vector3(0.019f, 0f, 0.083f), new Vector3(0.020f, -0.012f, 0.114f), new Vector3(0.021f, -0.028f, 0.124f), new Vector3(0.022f, -0.038f, 0.117f),
            new Vector3(0.036f, -0.003f, 0.074f), new Vector3(0.039f, -0.012f, 0.096f), new Vector3(0.041f, -0.024f, 0.104f), new Vector3(0.042f, -0.033f, 0.098f)
        };

        private static readonly Vector3 PinchPoint = new Vector3(-0.035f, -0.045f, 0.115f);

        private static readonly int[] Bones =
        {
            0, 1, 1, 2, 2, 3, 3, 4,
            0, 5, 5, 6, 6, 7, 7, 8,
            0, 9, 9, 10, 10, 11, 11, 12,
            0, 13, 13, 14, 14, 15, 15, 16,
            0, 17, 17, 18, 18, 19, 19, 20,
            5, 9, 9, 13, 13, 17
        };

        // Triangle rune (RuneTemplates.Archer): top, bottom-left, bottom-right, back to top.
        private static readonly Vector2[] RunePath =
        {
            new Vector2(0f, 100f), new Vector2(-90f, -70f), new Vector2(90f, -70f), new Vector2(0f, 100f)
        };

        private const int JointCount = 21;
        private const int BoneCount = 23;
        private const int OrbIndex = JointCount + BoneCount;
        private const int InstanceCount = OrbIndex + 1;
        private const int TrailPerSegment = 12;
        private const int TrailCount = TrailPerSegment * 3 + 1;

        private readonly Matrix4x4[] _matrices = new Matrix4x4[InstanceCount];
        private readonly Vector3[] _world = new Vector3[JointCount];
        private readonly Vector3[] _trail = new Vector3[TrailCount];

        private Transform _touchTarget;
        private Vector3 _touchOffset;
        private Mode _mode = Mode.Off;
        private bool _visible = true;
        private float _started;
        private Vector3 _from, _to;
        private Vector3 _runeCenter, _runeRight, _runeUp;
        private Material _material;
        private Mesh _mesh;
        private MaterialPropertyBlock _block;
        private LineRenderer _trailLine;
        private bool _ready;

        public bool IsShowing => _mode != Mode.Off && _visible;

        /// <summary>Loop: hover over the figurine, pinch, carry along an arc, release over the cell.</summary>
        public void ShowGrab(Vector3 pickWorld, Vector3 dropWorld)
        {
            if (!EnsureReady()) return;
            _from = pickWorld;
            _to = dropWorld;
            Begin(Mode.Grab);
        }

        /// <summary>Loop: pinch in the air and trace the triangle rune on a plane facing the camera.</summary>
        public void ShowRune(Vector3 centerWorld)
        {
            if (!EnsureReady()) return;
            var normal = CameraForward();
            _runeUp = Vector3.ProjectOnPlane(Vector3.up, normal).normalized;
            _runeRight = Vector3.Cross(_runeUp, normal).normalized;
            _runeCenter = centerWorld;
            for (var i = 0; i < TrailCount; i++)
            {
                var segment = Mathf.Min(i / TrailPerSegment, 2);
                var k = (i - segment * TrailPerSegment) / (float)TrailPerSegment;
                _trail[i] = RuneWorld(Vector2.Lerp(RunePath[segment], RunePath[segment + 1], k));
            }

            Begin(Mode.Rune);
        }

        public void ShowTouch(Transform target, Vector3 offset)
        {
            if (target == null || !EnsureReady()) return;
            _touchTarget = target;
            _touchOffset = offset;
            Begin(Mode.Touch);
        }

        public void Hide()
        {
            _mode = Mode.Off;
            ClearTrail();
        }

        /// <summary>Temporarily hides the demo (pause, menus) without forgetting it.</summary>
        public void SetVisible(bool visible)
        {
            if (_visible == visible) return;
            _visible = visible;
            if (!visible) ClearTrail();
        }

        private void Begin(Mode mode)
        {
            _mode = mode;
            _started = Time.unscaledTime;
            ClearTrail();
        }

        private bool EnsureReady()
        {
            if (_ready) return _material != null;
            _ready = true;
            if (GlowFx.Material == null) return false;

            _material = new Material(GlowFx.Material) { name = "GhostHand_Glow", enableInstancing = true };
            _block = new MaterialPropertyBlock();
            var temp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _mesh = temp.GetComponent<MeshFilter>().sharedMesh;
            ObjectUtility.Destroy(temp);

            _trailLine = gameObject.AddComponent<LineRenderer>();
            _trailLine.sharedMaterial = MaterialLibrary.Create("GhostRuneTrail", color, 1.2f);
            _trailLine.startWidth = 0.004f;
            _trailLine.endWidth = 0.002f;
            _trailLine.useWorldSpace = true;
            _trailLine.positionCount = 0;
            _trailLine.shadowCastingMode = ShadowCastingMode.Off;
            _trailLine.receiveShadows = false;
            return true;
        }

        private void LateUpdate()
        {
            if (_mode == Mode.Off || !_visible || _material == null) return;

            if (_mode == Mode.Touch)
            {
                if (_touchTarget == null || !_touchTarget.gameObject.activeInHierarchy) return;
                var target = _touchTarget.position + _touchOffset;
                var k = Mathf.Repeat((Time.unscaledTime - _started) / (grabPeriod * .55f), 1f);
                var contact = Smooth(Mathf.Clamp01(1.25f - Mathf.Abs(k - .48f) * 3f));
                var angle = Quaternion.LookRotation(Flat(target - CameraPosition()), Vector3.up) * Quaternion.Euler(58f, 0f, 0f);
                var tip = target + Vector3.up * (.075f * (1f - contact));
                Draw(tip + angle * (PinchPoint - OpenPose[8]), angle, 0f, Mathf.Sin(k * Mathf.PI) * .78f, 0f);
                return;
            }

            var period = _mode == Mode.Grab ? grabPeriod : runePeriod;
            var t = (Time.unscaledTime - _started) % period;
            Vector3 point;
            float pinch, fade, orb;
            Quaternion rotation;
            if (_mode == Mode.Grab)
            {
                EvaluateGrab(t, out point, out pinch, out fade, out orb);
                rotation = Quaternion.LookRotation(Flat((_from + _to) * 0.5f - CameraPosition()), Vector3.up) * Quaternion.Euler(35f, 0f, 0f);
            }
            else
            {
                EvaluateRune(t, out point, out pinch, out fade);
                orb = 0f;
                rotation = Quaternion.LookRotation(Flat(CameraForward()), Vector3.up) * Quaternion.Euler(20f, 0f, 0f);
            }

            if (fade <= 0.001f) return;
            Draw(point, rotation, pinch, fade, orb);
        }

        private void EvaluateGrab(float t, out Vector3 point, out float pinch, out float fade, out float orb)
        {
            const float hover = 0.07f;
            const float lift = 0.09f;
            pinch = 0f;
            fade = 1f;
            orb = 0f;
            if (t < 0.8f)
            {
                point = _from + Vector3.up * (hover * (1f - Smooth(t / 0.8f)));
                fade = Mathf.Clamp01(t / 0.35f);
            }
            else if (t < 1.1f)
            {
                point = _from;
                pinch = Smooth((t - 0.8f) / 0.3f);
                orb = pinch;
            }
            else if (t < 2.6f)
            {
                var k = Smooth((t - 1.1f) / 1.5f);
                point = Vector3.Lerp(_from, _to, k) + Vector3.up * (lift * 4f * k * (1f - k));
                pinch = 1f;
                orb = 1f;
            }
            else if (t < 2.9f)
            {
                point = _to;
                pinch = 1f - Smooth((t - 2.6f) / 0.3f);
                orb = pinch;
            }
            else if (t < 3.5f)
            {
                var k = (t - 2.9f) / 0.6f;
                point = _to + Vector3.up * (0.05f * Smooth(k));
                fade = 1f - k;
            }
            else
            {
                point = _from;
                fade = 0f;
            }
        }

        private void EvaluateRune(float t, out Vector3 point, out float pinch, out float fade)
        {
            const float draw = 2.2f;
            pinch = 1f;
            fade = 1f;
            point = _trail[0];
            if (t < 0.4f)
            {
                pinch = 0f;
                fade = t / 0.4f;
            }
            else if (t < 0.7f)
            {
                pinch = Smooth((t - 0.4f) / 0.3f);
            }
            else if (t < 0.7f + draw)
            {
                var u = (t - 0.7f) / draw * (TrailCount - 1);
                var index = Mathf.Min((int)u, TrailCount - 2);
                point = Vector3.Lerp(_trail[index], _trail[index + 1], u - index);
                SetTrail(index + 1, point);
            }
            else if (t < 3.2f)
            {
                pinch = 1f - Smooth((t - 0.7f - draw) / 0.3f);
                SetTrail(TrailCount - 1, point);
            }
            else if (t < 3.8f)
            {
                pinch = 0f;
                fade = 1f - (t - 3.2f) / 0.6f;
                point += Vector3.up * (0.04f * (1f - fade));
                SetTrail(TrailCount - 1, _trail[0]);
            }
            else
            {
                fade = 0f;
                ClearTrail();
            }
        }

        private void Draw(Vector3 point, Quaternion rotation, float pinch, float fade, float orb)
        {
            var wrist = point - rotation * PinchPoint;
            for (var i = 0; i < JointCount; i++)
            {
                // Curl the other three fingers to make the index contact unambiguous.
                var bend = _mode == Mode.Touch && i >= 9 ? 1f : pinch;
                _world[i] = wrist + rotation * Vector3.Lerp(OpenPose[i], PinchPose[i], bend);
                var tip = i % 4 == 0 && i > 0;
                _matrices[i] = Matrix4x4.TRS(_world[i], rotation, Vector3.one * (tip ? jointSize * 0.8f : jointSize));
            }

            var up = rotation * Vector3.up;
            for (var b = 0; b < BoneCount; b++)
            {
                var a = _world[Bones[b * 2]];
                var c = _world[Bones[b * 2 + 1]];
                var dir = c - a;
                var length = dir.magnitude;
                _matrices[JointCount + b] = length < 1e-5f
                    ? Matrix4x4.TRS(a, rotation, Vector3.zero)
                    : Matrix4x4.TRS((a + c) * 0.5f, Quaternion.LookRotation(dir / length, up), new Vector3(boneWidth, boneWidth, length * 1.2f));
            }

            // A small glowing "figurine" between the fingers while carrying.
            _matrices[OrbIndex] = Matrix4x4.TRS(point, Quaternion.identity, Vector3.one * (0.028f * orb));

            _block.SetColor(BaseColorId, color * (fade * (0.85f + 0.45f * pinch)));
            Graphics.DrawMeshInstanced(_mesh, 0, _material, _matrices, InstanceCount, _block,
                ShadowCastingMode.Off, false, gameObject.layer);
        }

        private void SetTrail(int fixedPoints, Vector3 head)
        {
            if (_trailLine == null) return;
            var count = fixedPoints + 1;
            if (_trailLine.positionCount != count) _trailLine.positionCount = count;
            for (var i = 0; i < fixedPoints; i++) _trailLine.SetPosition(i, _trail[i]);
            _trailLine.SetPosition(fixedPoints, head);
        }

        private void ClearTrail()
        {
            if (_trailLine != null && _trailLine.positionCount != 0) _trailLine.positionCount = 0;
        }

        private Vector3 RuneWorld(Vector2 template) => _runeCenter + (_runeRight * template.x + _runeUp * template.y) * runeScale;

        private static float Smooth(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude < 1e-6f ? Vector3.forward : v.normalized;
        }

        private static Vector3 CameraPosition()
        {
            var cam = Camera.main;
            return cam != null ? cam.transform.position : Vector3.zero;
        }

        private static Vector3 CameraForward()
        {
            var cam = Camera.main;
            return cam != null ? cam.transform.forward : Vector3.forward;
        }

        private void OnDestroy()
        {
            ObjectUtility.Destroy(_material);
        }
    }
}
