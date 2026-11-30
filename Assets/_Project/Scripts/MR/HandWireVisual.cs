using RuneDefense.MR.Gestures;
using RuneDefense.Runtime;
using UnityEngine;

namespace RuneDefense.MR
{
    /// <summary>
    /// Procedural hand visual: joint spheres drawn with instancing plus a line mesh along the
    /// tracked bones. Colour and size encode the current action (idle, pinch, carrying, drawing).
    /// Needs no Meta hand meshes or materials.
    /// </summary>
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
        private MeshFilter _lineFilter;
        private MeshRenderer _lineRenderer;
        private Mesh _lineMesh;
        private Vector3[] _vertices;
        private int[] _indices;
        private readonly Matrix4x4[] _matrices = new Matrix4x4[32];
        private bool _built;

        private Material _idleMaterial;
        private Material _activeMaterial;
        private Material _idleLineMaterial;
        private Material _activeLineMaterial;

        private static Mesh _jointMesh;

        private void Awake()
        {
            _skeleton = GetComponent<OVRSkeleton>();
            if (hand == null) hand = GetComponent<OVRHand>();
        }

        private void LateUpdate()
        {
            bool tracked = hand != null && hand.IsTracked && _skeleton != null && _skeleton.IsDataValid;
            if (_lineRenderer != null) _lineRenderer.enabled = tracked;
            if (!tracked || !_skeleton.IsInitialized) return;
            if (!TryBuild()) return;

            var state = ResolveState(out var color);
            UpdateMatrices(state, color);
            UpdateLines(state, color);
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
            if (gesture != null && gesture.IsDrawing)
            {
                color = drawColor;
                return HandState.Draw;
            }

            if (placer != null && placer.IsHolding)
            {
                color = carryColor;
                return HandState.Carry;
            }

            if (hand != null && hand.IsTracked && hand.GetFingerIsPinching(OVRHand.HandFinger.Index))
            {
                color = pinchColor;
                return HandState.Pinch;
            }

            color = idleColor;
            return HandState.Idle;
        }

        private bool TryBuild()
        {
            if (_built) return true;
            if (_skeleton.Bones == null || _skeleton.Bones.Count == 0) return false;

            _jointMesh = GetJointMesh();
            _idleMaterial = MaterialLibrary.Create("Hand_Idle", idleColor, idleEmission, 0.1f);
            _activeMaterial = MaterialLibrary.Create("Hand_Active", Color.white, activeEmission, 0.1f);
            _idleLineMaterial = MaterialLibrary.Create("HandLine_Idle", idleColor, idleEmission, 0.1f);
            _activeLineMaterial = MaterialLibrary.Create("HandLine_Active", Color.white, activeEmission, 0.1f);

            _vertices = new Vector3[_skeleton.Bones.Count * 2];
            _indices = new int[_skeleton.Bones.Count * 2];
            for (var i = 0; i < _indices.Length; i++) _indices[i] = i;

            var lineGo = new GameObject("WireLines");
            lineGo.transform.SetParent(transform, false);
            _lineFilter = lineGo.AddComponent<MeshFilter>();
            _lineRenderer = lineGo.AddComponent<MeshRenderer>();
            _lineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _lineRenderer.receiveShadows = false;

            _lineMesh = new Mesh { name = "HandWireLines", indexFormat = UnityEngine.Rendering.IndexFormat.UInt16 };
            _lineMesh.MarkDynamic();
            _lineMesh.SetVertices(_vertices);
            _lineMesh.SetIndices(_indices, MeshTopology.Lines, 0, true);
            _lineFilter.sharedMesh = _lineMesh;
            _lineRenderer.sharedMaterial = _idleLineMaterial;

            _built = true;
            return true;
        }

        private void UpdateMatrices(HandState state, Color color)
        {
            var bones = _skeleton.Bones;
            var count = Mathf.Min(bones.Count, 32);
            var matrices = _matrices;
            var radius = (state == HandState.Idle ? idleRadius : activeRadius) * 2f;

            for (var i = 0; i < count; i++)
            {
                var boneTransform = bones[i].Transform;
                if (boneTransform == null)
                {
                    matrices[i] = Matrix4x4.identity;
                    continue;
                }

                matrices[i] = Matrix4x4.TRS(boneTransform.position,
                    boneTransform.rotation, Vector3.one * radius);
            }

            var material = state == HandState.Idle ? _idleMaterial : _activeMaterial;
            ApplyColor(material, color);

            Graphics.DrawMeshInstanced(_jointMesh, 0, material, matrices, count, null,
                UnityEngine.Rendering.ShadowCastingMode.Off, false);
        }

        private void UpdateLines(HandState state, Color color)
        {
            var bones = _skeleton.Bones;
            var vertex = 0;

            for (var i = 0; i < bones.Count; i++)
            {
                var boneTransform = bones[i].Transform;
                if (boneTransform == null) continue;

                var parent = boneTransform.parent;
                if (parent == null) continue;

                _vertices[vertex++] = transform.InverseTransformPoint(parent.position);
                _vertices[vertex++] = transform.InverseTransformPoint(boneTransform.position);
            }

            for (var i = vertex; i < _vertices.Length; i++) _vertices[i] = _vertices[Mathf.Max(0, vertex - 1)];

            _lineMesh.SetVertices(_vertices);
            _lineMesh.RecalculateBounds();
            var material = state == HandState.Idle ? _idleLineMaterial : _activeLineMaterial;
            ApplyColor(material, color);
            _lineRenderer.sharedMaterial = material;
        }

        private static void ApplyColor(Material material, Color color)
        {
            if (material == null) return;
            material.SetColor(Shader.PropertyToID("_BaseColor"), color);
            material.SetColor("_EmissionColor", color * 1.6f);
        }

        private static Mesh GetJointMesh()
        {
            if (_jointMesh != null) return _jointMesh;

            var temp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _jointMesh = temp.GetComponent<MeshFilter>().sharedMesh;
            ObjectUtility.Destroy(temp);
            return _jointMesh;
        }

        private void OnDestroy()
        {
            ObjectUtility.Destroy(_lineMesh);
        }
    }
}
