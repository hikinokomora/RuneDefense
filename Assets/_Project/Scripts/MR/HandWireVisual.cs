using RuneDefense.MR.Gestures;
using RuneDefense.Runtime;
using RuneDefense.UI;
using UnityEngine;
using UnityEngine.Rendering;
using Bone = OVRSkeleton.BoneId;

namespace RuneDefense.MR
{
    /// <summary>Articulated rune gauntlet. Three instanced batches, no skinning or per-frame mesh uploads.</summary>
    [RequireComponent(typeof(OVRSkeleton))]
    public sealed class HandWireVisual : MonoBehaviour
    {
        [SerializeField] private OVRHand hand;
        [SerializeField] private HandPlacer placer;
        [SerializeField] private RuneSummonGesture gesture;

        [Header("Look")]
        [SerializeField] private Color idleColor = new Color(0.55f, 0.85f, 1f);
        [SerializeField] private Color pinchColor = new Color(1f, 0.78f, 0.25f);
        [SerializeField] private Color carryColor = new Color(0.4f, 1f, 0.6f);
        [SerializeField] private Color drawColor = new Color(0.75f, 0.5f, 1f);
        [SerializeField] private float idleRadius = 0.0045f;
        [SerializeField] private float activeRadius = 0.0068f;
        [SerializeField] private float idleEmission = 0.25f;
        [SerializeField] private float activeEmission = 1.6f;

        private OVRSkeleton _skeleton;
        [SerializeField] private Color enamel = new Color(.055f, .115f, .17f);
        [SerializeField] private Color gold = new Color(.92f, .58f, .19f);
        [SerializeField, Range(0f, .2f)] private float dropoutSeconds = .085f;

        // Wrist, then four landmarks per finger, starting with the thumb.
        private static readonly Bone[] Landmarks =
        {
            Bone.Hand_WristRoot,
            Bone.Hand_Thumb1, Bone.Hand_Thumb2, Bone.Hand_Thumb3, Bone.Hand_ThumbTip,
            Bone.Hand_Index1, Bone.Hand_Index2, Bone.Hand_Index3, Bone.Hand_IndexTip,
            Bone.Hand_Middle1, Bone.Hand_Middle2, Bone.Hand_Middle3, Bone.Hand_MiddleTip,
            Bone.Hand_Ring1, Bone.Hand_Ring2, Bone.Hand_Ring3, Bone.Hand_RingTip,
            Bone.Hand_Pinky1, Bone.Hand_Pinky2, Bone.Hand_Pinky3, Bone.Hand_PinkyTip
        };

        private readonly Transform[] _joints = new Transform[21];
        private readonly Vector3[] _points = new Vector3[21];
        private readonly Matrix4x4[] _shell = new Matrix4x4[32];
        private readonly Matrix4x4[] _trim = new Matrix4x4[36];
        private readonly Matrix4x4[] _light = new Matrix4x4[24];
        private int _shellCount, _trimCount, _lightCount;
        private Material _armor, _edging, _rune;
        private Mesh _plate;
        private float _lastValid = float.NegativeInfinity;
        private bool _bound;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int Emission = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            _skeleton = GetComponent<OVRSkeleton>();
            if (hand == null) hand = GetComponent<OVRHand>();
        }

        private bool ReadPose()
        {
            if (hand == null || !hand.IsTracked || !_skeleton.IsInitialized || !_skeleton.IsDataValid) return false;
            if (!_bound)
            {
                var bones = _skeleton.Bones;
                for (var i = 0; i < _joints.Length; i++)
                {
                    _joints[i] = null;
                    for (var j = 0; j < bones.Count; j++)
                        if (bones[j].Id == Landmarks[i]) { _joints[i] = bones[j].Transform; break; }
                    if (_joints[i] == null) return false;
                }
                _bound = true;
            }
            for (var i = 0; i < _joints.Length; i++)
                if (_joints[i] == null) { _bound = false; return false; }
            for (var i = 0; i < _joints.Length; i++) _points[i] = _joints[i].position;
            return true;
        }

        private void LateUpdate()
        {
            if (ReadPose())
            {
                DrawPose(_points);
                _lastValid = Time.unscaledTime;
            }
            else if (Time.unscaledTime - _lastValid < dropoutSeconds && _plate != null)
            {
                // A short visual hold never feeds stale coordinates into interaction.
                Submit();
            }
        }

        private void OnDisable()
        {
            _bound = false;
            _lastValid = float.NegativeInfinity;
        }

        private enum HandState
        {
            Idle,
            Pinch,
            Carry,
            Draw
        }

        private HandState ResolveState(out Color color)
        {
            var side = placer != null ? placer.IndexOf(hand) : 1;
            if (side == 1 && gesture != null && gesture.IsDrawing)
            {
                color = drawColor;
                return HandState.Draw;
            }

            if (placer != null && placer.Busy(side))
            {
                color = carryColor;
                return HandState.Carry;
            }

            if (hand != null && hand.IsTracked && hand.GetFingerIsPinching(OVRHand.HandFinger.Index))
            {
                color = pinchColor;
                return HandState.Pinch;
            }

            if (placer != null && placer.Hovering(side))
            {
                color = Color.Lerp(idleColor, pinchColor, .65f + .25f * Mathf.Sin(Time.time * 8f));
                return HandState.Pinch;
            }
            color = idleColor;
            return HandState.Idle;
        }

        private void DrawPose(Vector3[] p)
        {
            var across = p[17] - p[5];
            var forward = ((p[5] + p[9] + p[13] + p[17]) * .25f - p[0]).normalized;
            var back = Vector3.Cross(forward, across).normalized;
            if (back.sqrMagnitude < .5f) return;
            if (_skeleton != null && _skeleton.GetSkeletonType() == OVRSkeleton.SkeletonType.HandLeft) back = -back;

            if (_plate == null)
            {
                _plate = UiMesh.Slab(1f, 1f, 1f, .26f, .16f);
                _armor = MaterialLibrary.Create("Gauntlet_Enamel", enamel, .24f, .56f);
                _edging = MaterialLibrary.Create("Gauntlet_Gold", gold, .32f, .67f);
                _rune = MaterialLibrary.Create("Gauntlet_Rune", idleColor, 1f, .4f);
            }

            var state = ResolveState(out var color);
            var active = state != HandState.Idle;
            var pulse = .9f + .1f * Mathf.Sin(Time.unscaledTime * (active ? 9f : 3f));
            _rune.SetColor(BaseColor, color);
            _rune.SetColor(Emission, color * (active ? activeEmission : idleEmission) * pulse);
            _shellCount = _trimCount = _lightCount = 0;

            var size = Mathf.Clamp(across.magnitude / .058f, .78f, 1.24f);
            var basis = Quaternion.LookRotation(forward, back);
            var side = basis * Vector3.right;
            var center = Vector3.Lerp(p[0], (p[5] + p[17]) * .5f, .56f);
            var face = center + back * (.015f * size);
            // Narrow wrist band, flared back plate and a raised gold bezel.
            Shell(p[0] + forward * (.006f * size), basis, new Vector3(.061f,.032f,.024f) * size);
            Trim(p[0] - forward * (.002f * size), basis, new Vector3(.063f,.034f,.003f) * size);
            Trim(p[0] + forward * (.014f * size), basis, new Vector3(.064f,.034f,.003f) * size);
            Shell(center, basis, new Vector3(.062f,.027f,.069f) * size);
            Trim(face, basis, new Vector3(.055f,.004f,.059f) * size);
            Shell(face + back * (.002f * size), basis, new Vector3(.050f,.005f,.054f) * size);
            var seal = face + back * (.006f * size);
            var diamond = basis * Quaternion.Euler(0f,45f,0f);
            Trim(seal, diamond, new Vector3(.029f,.003f,.029f) * size);
            Shell(seal + back * (.0015f * size), diamond, new Vector3(.025f,.003f,.025f) * size);
            seal += back * (.004f * size);
            Light(seal, basis, new Vector3(.0026f,.002f,.029f) * size);
            for (var sign = -1; sign <= 1; sign += 2)
            {
                var offset = side * (sign * .0038f * size);
                Light(seal + offset + forward * (.0038f * size), basis * Quaternion.Euler(0f,-sign * 45f,0f),
                    new Vector3(.0023f,.002f,.012f) * size);
                Light(seal + offset - forward * (.0038f * size), basis * Quaternion.Euler(0f,sign * 45f,0f),
                    new Vector3(.0023f,.002f,.012f) * size);
            }

            for (var finger = 0; finger < 5; finger++)
            {
                var first = 1 + finger * 4;
                var width = (finger == 0 ? .019f : finger == 4 ? .013f : .016f) * size;
                // Overlap the back plate and the first phalanx even with fingers spread apart.
                var knuckle = p[first];
                var socket = Vector3.Lerp(p[0], knuckle, finger == 0 ? .12f : .52f);
                var bridge = knuckle - socket;
                if (bridge.sqrMagnitude > .000001f)
                    Shell((knuckle + socket) * .5f, Quaternion.LookRotation(bridge, back),
                        new Vector3(width * 1.08f, width, bridge.magnitude + width * .65f));
                var hinge = side;
                for (var joint = 0; joint < 3; joint++)
                {
                    var a = p[first + joint];
                    var b = p[first + joint + 1];
                    var length = (b - a).magnitude;
                    if (length < .001f) continue;
                    var axis = (b - a) / length;
                    // Carry the hinge along the chain so curled fingers keep their dorsal side.
                    var up = Vector3.Cross(axis, hinge);
                    if (up.sqrMagnitude < .01f) up = Vector3.ProjectOnPlane(back, axis);
                    if (up.sqrMagnitude < .01f) up = Vector3.ProjectOnPlane(forward, axis);
                    var rotation = Quaternion.LookRotation(axis, up);
                    hinge = rotation * Vector3.right;
                    up = rotation * Vector3.up;
                    var mid = (a + b) * .5f;
                    Shell(mid, rotation, new Vector3(width, width * .92f, length * 1.04f));
                    Trim(a + axis * (length * .12f), rotation, new Vector3(width * 1.07f, width, length * .13f));
                    if (joint == 0)
                        Light(mid + up * (width * .465f), rotation, new Vector3(width * .16f, .0015f, length * .47f));
                    if (joint == 2)
                    {
                        var radius = (active && finger < 2 ? activeRadius : idleRadius) * size;
                        Light(mid + up * (width * .465f), rotation, new Vector3(radius, .0015f, radius * 1.3f));
                        Light(b - axis * (radius * .48f), rotation, new Vector3(radius * 1.8f, radius * 1.7f, radius * 1.55f));
                    }
                    width *= .91f;
                }
            }
            Submit();
        }

        private static Matrix4x4 Plate(Vector3 center, Quaternion rotation, Vector3 size) =>
            Matrix4x4.TRS(center - rotation * Vector3.up * (size.y * .5f), rotation, size);

        private void Shell(Vector3 center, Quaternion rotation, Vector3 size) =>
            _shell[_shellCount++] = Plate(center, rotation, size);
        private void Trim(Vector3 center, Quaternion rotation, Vector3 size) =>
            _trim[_trimCount++] = Plate(center, rotation, size);
        private void Light(Vector3 center, Quaternion rotation, Vector3 size) =>
            _light[_lightCount++] = Plate(center, rotation, size);

        private void Submit()
        {
            Graphics.DrawMeshInstanced(_plate, 0, _armor, _shell, _shellCount, null, ShadowCastingMode.Off, false);
            Graphics.DrawMeshInstanced(_plate, 0, _edging, _trim, _trimCount, null, ShadowCastingMode.Off, false);
            Graphics.DrawMeshInstanced(_plate, 0, _rune, _light, _lightCount, null, ShadowCastingMode.Off, false);
        }
    }
}
