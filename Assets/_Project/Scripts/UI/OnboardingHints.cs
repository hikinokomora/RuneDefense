using RuneDefense.MR;
using UnityEngine;

namespace RuneDefense.UI
{
    /// <summary>
    /// First-run guidance without text: shelf figurines pulse until the player places the first unit,
    /// then the pulse stops. Purely visual, no localized strings involved.
    /// </summary>
    public sealed class OnboardingHints : MonoBehaviour
    {
        [SerializeField] private HandPlacer placer;
        [SerializeField] private ShelfItem[] shelfItems = new ShelfItem[4];
        [SerializeField] private float pulseSpeed = 2.4f;
        [SerializeField] private Color pulseColor = new Color(1f, 0.85f, 0.35f);

        private Renderer[] _renderers;
        private MaterialPropertyBlock _block;
        private bool _done;
        private bool _built;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            if (placer == null) placer = FindAnyObjectByType<HandPlacer>();
            if (placer != null) placer.UnitPlaced += OnUnitPlaced;
        }

        private void OnDestroy()
        {
            if (placer != null) placer.UnitPlaced -= OnUnitPlaced;
        }

        private void OnUnitPlaced(Gameplay.Data.UnitDefinition definition)
        {
            _done = true;
            ClearHighlight();
        }

        private void Update()
        {
            if (_done) return;
            if (!_built) Build();
            if (_renderers == null) return;

            var intensity = 0.35f + 0.35f * (0.5f + 0.5f * Mathf.Sin(Time.time * pulseSpeed));
            for (var i = 0; i < _renderers.Length; i++)
            {
                var renderer = _renderers[i];
                if (renderer == null) continue;

                renderer.GetPropertyBlock(_block);
                _block.SetColor(BaseColorId, pulseColor);
                _block.SetColor(EmissionColorId, pulseColor * intensity);
                renderer.SetPropertyBlock(_block);
            }
        }

        private void Build()
        {
            _block = new MaterialPropertyBlock();
            if (shelfItems == null || shelfItems.Length == 0) return;

            var list = new System.Collections.Generic.List<Renderer>(16);
            for (var i = 0; i < shelfItems.Length; i++)
            {
                var item = shelfItems[i];
                if (item == null) continue;
                list.AddRange(item.GetComponentsInChildren<Renderer>(true));
            }

            _renderers = list.ToArray();
            _built = true;
        }

        private void ClearHighlight()
        {
            if (_renderers == null) return;
            for (var i = 0; i < _renderers.Length; i++)
                _renderers[i]?.SetPropertyBlock(null);
        }
    }
}
