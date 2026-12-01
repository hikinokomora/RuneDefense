using UnityEngine;

namespace RuneDefense.UI
{
    /// <summary>
    /// Dark offset copy under a label (engraved look, readable on bright passthrough). Follows the
    /// source text by reference comparison, so it costs nothing while the text does not change.
    /// </summary>
    public sealed class TextShadow : MonoBehaviour
    {
        [SerializeField] private TextMesh source;
        private TextMesh _self;

        public void Bind(TextMesh text, TextMesh shadow)
        {
            source = text;
            _self = shadow;
            _self.text = text.text;
        }

        private void LateUpdate()
        {
            if (source == null || _self == null) return;
            if (!ReferenceEquals(_self.text, source.text)) _self.text = source.text;
        }
    }
}
