using RuneDefense.UI;
using UnityEngine;

namespace RuneDefense.Runtime
{
    /// <summary>Gold gems floating over a defender: two at level 2, three at level 3, none at level 1.</summary>
    public sealed class UnitBadge : MonoBehaviour
    {
        private Transform[] _gems;
        private Transform _root;

        /// <summary>Local height of the model top (other markers stack above the badge).</summary>
        public float Top { get; private set; } = 0.05f;

        private void Awake()
        {
            var top = 0.05f;
            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
                top = Mathf.Max(top, transform.InverseTransformPoint(renderer.bounds.max).y);
            Top = top;

            _root = new GameObject("LevelBadge").transform;
            _root.SetParent(transform, false);
            _root.localPosition = new Vector3(0f, top + 0.01f, 0f);
            var material = WorldUi.Shared("Fx_LevelGem", new Color(1f, 0.78f, 0.3f), 0.9f, 0.6f);
            _gems = new Transform[3];
            for (var i = 0; i < _gems.Length; i++)
            {
                var go = new GameObject("Gem");
                go.transform.SetParent(_root, false);
                go.transform.localScale = new Vector3(0.008f, 0.011f, 0.008f);
                go.AddComponent<MeshFilter>().sharedMesh = UiMesh.Gem();
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _gems[i] = go.transform;
            }

            SetLevel(1);
        }

        private Renderer _roleRing;
        private static MaterialPropertyBlock s_block;

        /// <summary>Base ring in the role's colour: ranged green, melee red, siege amber, magic violet, control ice.</summary>
        public static Color RoleColor(Gameplay.Data.UnitRole role)
        {
            switch (role)
            {
                case Gameplay.Data.UnitRole.Melee: return new Color(0.9f, 0.3f, 0.22f);
                case Gameplay.Data.UnitRole.Siege: return new Color(1f, 0.62f, 0.18f);
                case Gameplay.Data.UnitRole.Magic: return new Color(0.72f, 0.42f, 1f);
                case Gameplay.Data.UnitRole.Control: return new Color(0.4f, 0.85f, 1f);
                default: return new Color(0.45f, 0.85f, 0.35f);
            }
        }

        public void SetRole(Gameplay.Data.UnitRole role)
        {
            if (_roleRing == null)
            {
                var go = new GameObject("RoleRing");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(0f, 0.0008f, 0f);
                go.transform.localScale = new Vector3(0.046f, 1f, 0.046f);
                go.AddComponent<MeshFilter>().sharedMesh = UiMesh.Circle(0.16f, 24);
                _roleRing = go.AddComponent<MeshRenderer>();
                _roleRing.sharedMaterial = WorldUi.Shared("Fx_RoleRing", Color.white, 1f, 0.4f);
                _roleRing.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            if (s_block == null) s_block = new MaterialPropertyBlock();
            var color = RoleColor(role);
            s_block.Clear();
            s_block.SetColor(Shader.PropertyToID("_BaseColor"), color);
            s_block.SetColor(Shader.PropertyToID("_EmissionColor"), color * 0.9f);
            _roleRing.SetPropertyBlock(s_block);
        }

        public void SetLevel(int level)
        {
            if (_gems == null) return;
            var count = level >= 2 ? level : 0;
            for (var i = 0; i < _gems.Length; i++)
            {
                _gems[i].gameObject.SetActive(i < count);
                _gems[i].localPosition = new Vector3((i - (count - 1) * 0.5f) * 0.012f, 0f, 0f);
            }
        }

        private void Update()
        {
            // Slow spin makes the badge read as magic, not geometry.
            _root.localRotation = Quaternion.Euler(0f, Time.time * 60f, 0f);
        }
    }
}
