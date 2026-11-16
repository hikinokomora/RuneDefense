using UnityEngine;

namespace RuneDefense.Runtime
{
    /// <summary>
    /// Tiny pooled burst effect (no particle systems): a few emissive cubes that expand and fade.
    /// Used for hits and enemy deaths, so combat reads at tabletop scale.
    /// </summary>
    public sealed class FxPool : MonoBehaviour
    {
        private const int Capacity = 24;
        private const float Lifetime = 0.22f;

        [SerializeField] private Color hitColor = new Color(1f, 0.85f, 0.4f);
        [SerializeField] private Color deathColor = new Color(0.65f, 0.65f, 0.7f);

        private struct Burst
        {
            public Transform Transform;
            public Renderer Renderer;
            public Vector3 Velocity;
            public float Age;
            public float Size;
            public bool Active;
        }

        private Burst[] _bursts;
        private MaterialPropertyBlock _block;
        private Material _material;
        private Mesh _mesh;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private void Awake()
        {
            _block = new MaterialPropertyBlock();
            _mesh = BuildCubeMesh();
            _material = MaterialLibrary.Create("Fx_Burst", Color.white, 1.4f, 0.1f);
            _bursts = new Burst[Capacity];

            for (var i = 0; i < Capacity; i++)
            {
                var go = new GameObject($"Fx{i}");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = _mesh;

                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = _material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;

                go.SetActive(false);
                _bursts[i] = new Burst { Transform = go.transform, Renderer = renderer };
            }
        }

        /// <summary>Spawns a small burst at a world position.</summary>
        public void Play(Vector3 position, bool death)
        {
            if (_bursts == null) return;

            var count = death ? 4 : 2;
            for (var i = 0; i < count; i++)
            {
                var index = FindFree();
                if (index < 0) return;

                var burst = _bursts[index];
                burst.Active = true;
                burst.Age = 0f;
                burst.Size = death ? 0.009f : 0.006f;
                burst.Velocity = Random.onUnitSphere * (death ? 0.09f : 0.05f);
                burst.Transform.position = position;
                burst.Transform.localScale = Vector3.one * burst.Size;
                burst.Transform.gameObject.SetActive(true);

                burst.Renderer.GetPropertyBlock(_block);
                _block.SetColor(BaseColorId, death ? deathColor : hitColor);
                burst.Renderer.SetPropertyBlock(_block);

                _bursts[index] = burst;
            }
        }

        private int FindFree()
        {
            for (var i = 0; i < _bursts.Length; i++)
            {
                if (!_bursts[i].Active) return i;
            }

            return -1;
        }

        private void Update()
        {
            if (_bursts == null) return;

            var dt = Time.deltaTime;
            for (var i = 0; i < _bursts.Length; i++)
            {
                var burst = _bursts[i];
                if (!burst.Active) continue;

                burst.Age += dt;
                if (burst.Age >= Lifetime)
                {
                    burst.Active = false;
                    burst.Transform.gameObject.SetActive(false);
                    _bursts[i] = burst;
                    continue;
                }

                var t = burst.Age / Lifetime;
                burst.Transform.position += burst.Velocity * dt;
                burst.Transform.localScale = Vector3.one * burst.Size * (1f - t);
                _bursts[i] = burst;
            }
        }

        private static Mesh BuildCubeMesh()
        {
            var temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var mesh = temp.GetComponent<MeshFilter>().sharedMesh;
            ObjectUtility.Destroy(temp);
            return mesh;
        }
    }
}
