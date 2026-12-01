using RuneDefense.Gameplay.Combat;
using UnityEngine;

namespace RuneDefense.Runtime
{
    /// <summary>
    /// Crystal feedback: a slow pulse that quickens and reddens as health drops, and a flash on every hit.
    /// </summary>
    [RequireComponent(typeof(Crystal))]
    public sealed class CrystalView : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        private Crystal _crystal;
        private Renderer[] _renderers;
        private MaterialPropertyBlock _block;
        private Transform _visual;
        private float _flashUntil;

        private void Awake()
        {
            _crystal = GetComponent<Crystal>();
            _renderers = GetComponentsInChildren<Renderer>(true);
            _block = new MaterialPropertyBlock();
            _visual = transform.childCount > 0 ? transform.GetChild(0) : transform;
            _crystal.HealthChanged += (hp, max) => _flashUntil = Time.time + 0.15f;
        }

        private void Update()
        {
            var health = _crystal.MaxHp > 0 ? _crystal.Hp / (float)_crystal.MaxHp : 1f;
            var danger = 1f - health;
            var speed = Mathf.Lerp(1.6f, 6f, danger);
            var pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * speed);
            _visual.localScale = Vector3.one * (1f + 0.035f * pulse * (0.5f + danger));

            var tint = Color.Lerp(Color.white, new Color(1.4f, 0.55f, 0.5f), danger * (0.6f + 0.4f * pulse));
            if (Time.time < _flashUntil) tint = new Color(1.8f, 1.8f, 1.8f);
            _block.SetColor(BaseColorId, tint);
            _block.SetColor(EmissionId, tint * 0.15f);
            for (var i = 0; i < _renderers.Length; i++) _renderers[i].SetPropertyBlock(_block);
        }
    }
}
