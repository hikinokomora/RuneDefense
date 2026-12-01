using RuneDefense.Gameplay.Data;
using RuneDefense.Runtime;
using UnityEngine;

namespace RuneDefense.MR
{
    /// <summary>
    /// A figurine standing on the summoning shelf. Pinching near it starts carrying its unit type.
    /// </summary>
    public sealed class ShelfItem : MonoBehaviour
    {
        [SerializeField] private UnitDefinition definition;
        [SerializeField] private string runeName;

        public UnitDefinition Definition => definition;
        public string RuneName => runeName;
        public bool Locked { get; private set; }

        private Renderer[] _renderers;
        private MaterialPropertyBlock _block;

        private void Start()
        {
            if (definition == null) return;
            var badge = GetComponentInChildren<UnitBadge>();
            if (badge != null) badge.SetRole(definition.role);
            if (Locked) SetLocked(true);
        }

        /// <summary>Locked figurines (opened on a later map) turn to grey stone and cannot be taken.</summary>
        public void SetLocked(bool locked)
        {
            Locked = locked;
            _renderers = GetComponentsInChildren<Renderer>(true);
            if (_block == null) _block = new MaterialPropertyBlock();
            _block.Clear();
            if (locked)
            {
                _block.SetColor(Shader.PropertyToID("_BaseColor"), new Color(0.38f, 0.37f, 0.36f));
                _block.SetColor(Shader.PropertyToID("_EmissionColor"), Color.black);
            }

            for (var i = 0; i < _renderers.Length; i++)
                if (_renderers[i] != null) _renderers[i].SetPropertyBlock(locked ? _block : null);
        }

        public void Configure(UnitDefinition unitDefinition, string rune)
        {
            definition = unitDefinition;
            runeName = rune;
        }

        /// <summary>Rebuilds the visual model from the unit prefab (editor and runtime).</summary>
        public void BuildVisual()
        {
            for (var i = transform.childCount - 1; i >= 0; i--)
                ObjectUtility.Destroy(transform.GetChild(i).gameObject);

            if (definition == null || definition.prefab == null) return;

            var visual = Instantiate(definition.prefab, transform);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;

            var colliders = visual.GetComponentsInChildren<Collider>(true);
            for (var i = 0; i < colliders.Length; i++) ObjectUtility.Destroy(colliders[i]);
        }
    }
}
