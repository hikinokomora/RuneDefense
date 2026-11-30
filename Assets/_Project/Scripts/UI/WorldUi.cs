using System;
using RuneDefense.Runtime;
using UnityEngine;

namespace RuneDefense.UI
{
    public static class WorldUi
    {
        private static Font _font;
        public static TextMesh Label(Transform parent, string text, Vector3 local, float size = 0.009f)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localRotation = Quaternion.Euler(90f, 180f, 0f);
            var label = go.AddComponent<TextMesh>();
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.font = _font; label.fontSize = 64; label.characterSize = size;
            label.anchor = TextAnchor.MiddleCenter; label.alignment = TextAlignment.Center;
            label.color = new Color(0.92f, 0.94f, 0.88f); label.text = text;
            go.GetComponent<MeshRenderer>().sharedMaterial = _font.material;
            return label;
        }
        public static DiegeticButton Button(Transform parent, string name, string text, Vector3 local, Action pressed)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false); go.transform.localPosition = local;
            var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ObjectUtility.Destroy(plate.GetComponent<Collider>());
            plate.transform.SetParent(go.transform, false);
            plate.transform.localScale = new Vector3(0.103f, 0.012f, 0.045f);
            var renderer = plate.GetComponent<Renderer>();
            renderer.sharedMaterial = MaterialLibrary.Create("Button", new Color(0.16f, 0.25f, 0.31f));
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Label(go.transform, text, Vector3.up * 0.008f, 0.008f);
            var button = go.AddComponent<DiegeticButton>();
            button.SetHighlight(new[] { renderer }); button.Pressed += pressed;
            return button;
        }
    }
}
