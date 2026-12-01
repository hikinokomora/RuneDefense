using System;
using System.Collections.Generic;
using RuneDefense.Runtime;
using UnityEngine;

namespace RuneDefense.UI
{
    /// <summary>
    /// Builders for world-space UI on the board: labels sized by cap height in metres, physical
    /// buttons and tilted plaques. Labels lie in the parent's XZ plane and read from local +Z
    /// (the player side). Uses the bundled Inter font so Cyrillic never depends on device fonts.
    /// </summary>
    public static class WorldUi
    {
        /// <summary>Cap heights, metres. 7.5 mm is the smallest text, readable at 50–70 cm.</summary>
        public const float Title = 0.016f;
        public const float Large = 0.012f;
        public const float Medium = 0.0095f;
        public const float Small = 0.0075f;

        public static readonly Color TextColor = new Color(0.95f, 0.93f, 0.86f);
        public static readonly Color MutedText = new Color(0.62f, 0.64f, 0.66f);
        public static readonly Color AccentText = new Color(1f, 0.84f, 0.45f);
        public static readonly Color ButtonColor = new Color(0.18f, 0.29f, 0.36f);
        public static readonly Color PlaqueColor = new Color(0.13f, 0.11f, 0.10f);

        private const int FontSize = 64;
        private static Font s_font;
        private static Material s_textMaterial;
        private static bool s_rebuildHooked;
        private static float s_capPerCharacterSize;
        private static readonly Dictionary<string, Material> s_materials = new Dictionary<string, Material>(16);

        public static Font Font
        {
            get
            {
                if (s_font != null) return s_font;
                s_font = Resources.Load<Font>("Fonts/UiFont");
                if (s_font == null) s_font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return s_font;
            }
        }

        /// <summary>Material shared by every user of the key; one draw state per colour.</summary>
        public static Material Shared(string key, Color color, float emission = 0f)
        {
            if (s_materials.TryGetValue(key, out var material) && material != null) return material;
            material = MaterialLibrary.Create(key, color, emission);
            s_materials[key] = material;
            return material;
        }

        public static TextMesh Label(Transform parent, string text, Vector3 local, float capHeight = Medium,
            TextAnchor anchor = TextAnchor.MiddleCenter, Color? color = null)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localRotation = Quaternion.Euler(90f, 180f, 0f);
            var label = go.AddComponent<TextMesh>();
            label.font = Font;
            label.fontSize = FontSize;
            label.characterSize = capHeight / CapPerCharacterSize();
            label.anchor = anchor;
            label.alignment = anchor == TextAnchor.MiddleLeft || anchor == TextAnchor.UpperLeft || anchor == TextAnchor.LowerLeft
                ? TextAlignment.Left
                : anchor == TextAnchor.MiddleRight || anchor == TextAnchor.UpperRight || anchor == TextAnchor.LowerRight
                    ? TextAlignment.Right
                    : TextAlignment.Center;
            label.lineSpacing = 1.05f;
            label.color = color ?? TextColor;
            label.text = text;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = TextMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return label;
        }

        /// <summary>
        /// Depth-tested copy of the font material (RuneDefense/WorldText); the font's own GUI/Text material
        /// would draw labels through the menu and the board.
        /// </summary>
        private static Material TextMaterial
        {
            get
            {
                if (s_textMaterial != null) return s_textMaterial;
                var template = Resources.Load<Material>("Fonts/WorldText");
                if (template == null) return Font.material;
                s_textMaterial = new Material(template) { name = "WorldText (runtime)" };
                s_textMaterial.mainTexture = Font.material.mainTexture;
                RuntimeResources.Track(s_textMaterial);
                if (!s_rebuildHooked)
                {
                    s_rebuildHooked = true;
                    UnityEngine.Font.textureRebuilt += font =>
                    {
                        if (font == s_font && s_textMaterial != null) s_textMaterial.mainTexture = font.material.mainTexture;
                    };
                }

                return s_textMaterial;
            }
        }

        public static DiegeticButton Button(Transform parent, string name, string text, Vector3 local, Action pressed,
            float width = 0.11f, float depth = 0.045f, float capHeight = Medium)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;

            var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plate.name = "Plate";
            ObjectUtility.Destroy(plate.GetComponent<Collider>());
            plate.transform.SetParent(go.transform, false);
            plate.transform.localScale = new Vector3(width, 0.012f, depth);
            var renderer = plate.GetComponent<Renderer>();
            renderer.sharedMaterial = Shared("Button", ButtonColor);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            var label = Label(go.transform, text, new Vector3(0f, 0.0075f, 0f), capHeight);

            var button = go.AddComponent<DiegeticButton>();
            button.Configure(plate.transform, label, new Vector2(width * 0.5f, depth * 0.5f));
            button.Pressed += pressed;
            return button;
        }

        /// <summary>
        /// Backing slab tilted up toward the player (rotation about local X). Children laid out in the
        /// returned transform's XZ plane: -Z is the top of the plaque, +Z the bottom.
        /// </summary>
        public static Transform Plaque(Transform parent, string name, Vector3 local, Vector2 size, float tiltDegrees,
            Color? color = null)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.localPosition = local;
            root.localRotation = Quaternion.Euler(tiltDegrees, 0f, 0f);

            var slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slab.name = "Backing";
            ObjectUtility.Destroy(slab.GetComponent<Collider>());
            slab.transform.SetParent(root, false);
            slab.transform.localPosition = new Vector3(0f, -0.005f, 0f);
            slab.transform.localScale = new Vector3(size.x, 0.006f, size.y);
            var renderer = slab.GetComponent<Renderer>();
            renderer.sharedMaterial = Shared("Plaque", color ?? PlaqueColor);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return root;
        }

        /// <summary>Cap height of a capital letter for characterSize 1, measured once from the font.</summary>
        private static float CapPerCharacterSize()
        {
            if (s_capPerCharacterSize > 0f) return s_capPerCharacterSize;

            var go = new GameObject("FontProbe");
            var probe = go.AddComponent<TextMesh>();
            probe.font = Font;
            probe.fontSize = FontSize;
            probe.characterSize = 1f;
            probe.anchor = TextAnchor.MiddleCenter;
            probe.text = "Н";
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = Font.material;
            var height = renderer.bounds.size.y;
            ObjectUtility.Destroy(go);

            // Fallback: Unity maps 10 font pixels to one unit; Inter caps are ~0.73 em.
            s_capPerCharacterSize = height > 0.0001f ? height : FontSize * 0.1f * 0.73f;
            return s_capPerCharacterSize;
        }
    }
}
