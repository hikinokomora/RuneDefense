using RuneDefense.UI;
using UnityEngine;

namespace RuneDefense.Runtime
{
    /// <summary>
    /// Thin health bar over an enemy, shown only once it is wounded (so a full board stays clean) and
    /// turned toward the viewer. Updated on damage, not every frame.
    /// </summary>
    public sealed class EnemyHealthBar : MonoBehaviour
    {
        private const float Width = 0.04f;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static MaterialPropertyBlock s_block;

        private Transform _root;
        private Transform _fill;
        private Renderer _fillRenderer;
        private Camera _camera;

        private void Awake()
        {
            var top = 0.05f;
            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
                top = Mathf.Max(top, transform.InverseTransformPoint(renderer.bounds.max).y);

            _root = new GameObject("HealthBar").transform;
            _root.SetParent(transform, false);
            _root.localPosition = new Vector3(0f, top + 0.012f, 0f);

            var bar = UiMesh.Slab(1f, 1f, 1f, 0.15f, 0.05f);
            var back = Part("Back", bar, WorldUi.Shared("Fx_BarBack", new Color(0.08f, 0.06f, 0.06f)));
            back.localScale = new Vector3(Width + 0.003f, 0.003f, 0.006f);
            back.localPosition = new Vector3(0f, -0.0015f, 0.0005f);

            var pivot = new GameObject("Fill").transform;
            pivot.SetParent(_root, false);
            pivot.localPosition = new Vector3(-Width * 0.5f, 0f, 0f);
            var fill = Part("FillMesh", bar, WorldUi.Shared("Fx_BarFill", Color.white, 0.6f));
            fill.SetParent(pivot, false);
            fill.localPosition = new Vector3(0.5f, -0.5f, 0f);
            fill.localScale = Vector3.one;
            pivot.localScale = new Vector3(Width, 0.003f, 0.004f);
            _fill = pivot;
            _fillRenderer = fill.GetComponent<Renderer>();
            _root.gameObject.SetActive(false);
        }

        private Transform Part(string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go.transform;
        }

        private void OnEnable()
        {
            if (_root != null) _root.gameObject.SetActive(false);
        }

        public void Refresh(float fraction)
        {
            if (_root == null) return;
            fraction = Mathf.Clamp01(fraction);
            var show = fraction < 0.999f && fraction > 0f;
            if (_root.gameObject.activeSelf != show) _root.gameObject.SetActive(show);
            if (!show) return;

            _fill.localScale = new Vector3(Width * Mathf.Max(0.02f, fraction), 0.003f, 0.004f);
            if (s_block == null) s_block = new MaterialPropertyBlock();
            var color = fraction > 0.5f ? Color.Lerp(new Color(1f, 0.8f, 0.2f), new Color(0.4f, 0.9f, 0.3f), (fraction - 0.5f) * 2f)
                : Color.Lerp(new Color(0.95f, 0.2f, 0.15f), new Color(1f, 0.8f, 0.2f), fraction * 2f);
            s_block.SetColor(BaseColorId, color);
            s_block.SetColor(EmissionId, color * 0.6f);
            _fillRenderer.SetPropertyBlock(s_block);
        }

        private void LateUpdate()
        {
            if (_root == null || !_root.gameObject.activeSelf) return;
            if (_camera == null || !_camera.isActiveAndEnabled) _camera = Camera.main;
            if (_camera == null) return;
            // Upright bar facing the viewer, independent of the enemy's walking direction.
            var toCamera = _camera.transform.position - _root.position;
            toCamera.y = 0f;
            if (toCamera.sqrMagnitude > 1e-6f) _root.rotation = Quaternion.LookRotation(-toCamera, Vector3.up);
        }
    }
}
