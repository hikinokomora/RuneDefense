using System;
using System.Collections.Generic;
using RuneDefense.Runtime;
using UnityEngine;

namespace RuneDefense.UI
{
    /// <summary>
    /// Builders for world-space UI in the rune-tablet style: chamfered slate tablets with a glowing inlay
    /// and gold studs, physical rune keys, labels sized by cap height in metres with an engraved shadow.
    /// Labels lie in the parent's XZ plane and read from local +Z (the player side). Uses the bundled
    /// Inter font so Cyrillic never depends on device fonts.
    /// </summary>
    public static class WorldUi
    {
        /// <summary>Cap heights, metres. 7.5 mm is the smallest text, readable at 50–70 cm.</summary>
        public const float Title = 0.016f;
        public const float Large = 0.012f;
        public const float Medium = 0.0095f;
        public const float Small = 0.0075f;

        // Rune-tablet palette (ADR-021): ivory text on dark slate reads over any room in passthrough;
        // gold for labels and keys, mana blue for information. (The parchment variant of ADR-024 read poorly.)
        public static readonly Color TextColor = new Color(0.93f, 0.88f, 0.76f);
        public static readonly Color MutedText = new Color(0.66f, 0.7f, 0.7f);
        public static readonly Color AccentText = new Color(0.96f, 0.78f, 0.42f);
        public static readonly Color KeyText = TextColor;
        public static readonly Color ButtonColor = new Color(0.14f, 0.2f, 0.24f);
        public static readonly Color SlateColor = new Color(0.17f, 0.22f, 0.25f);
        public static readonly Color KeyBaseColor = new Color(0.09f, 0.13f, 0.15f);
        public static readonly Color GoldColor = new Color(0.78f, 0.6f, 0.27f);
        public static readonly Color ManaGlow = new Color(0.25f, 0.76f, 0.94f);
        /// <summary>Default plaque inlay: the glowing mana-blue rune line.</summary>
        public static readonly Color InlayColor = ManaGlow;
        public static readonly Color ManaInk = new Color(0.3f, 0.92f, 0.98f);
        public static readonly Color WarningInk = new Color(1f, 0.55f, 0.45f);

        private const int FontSize = 64;
        private const float TabletThickness = 0.008f;
        private const float KeyBaseHeight = 0.006f;
        private const float KeyCapHeight = 0.006f;

        private static Font s_font;
        private static Font s_titleFont;
        private static bool s_rebuildHooked;
        private static readonly Dictionary<Font, Material> s_textMaterials = new Dictionary<Font, Material>(2);
        private static readonly Dictionary<Font, float> s_caps = new Dictionary<Font, float>(2);
        private static readonly Dictionary<string, Material> s_materials = new Dictionary<string, Material>(16);

        /// <summary>Old-Slavonic display face (Ruslan Display, OFL) for titles; falls back to the body font.</summary>
        public static Font TitleFont
        {
            get
            {
                if (s_titleFont != null) return s_titleFont;
                s_titleFont = Resources.Load<Font>("Fonts/TitleFont");
                if (s_titleFont == null) s_titleFont = Font;
                return s_titleFont;
            }
        }

        private static Font FontFor(float capHeight) => capHeight >= Title ? TitleFont : Font;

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

        /// <summary>
        /// Material shared by every user of the key; one draw state per colour. Cached for the app lifetime
        /// (a bounded set reused by every scene load), so a reload never destroys one still in use.
        /// </summary>
        public static Material Shared(string key, Color color, float emission = 0f, float smoothness = 0.2f)
        {
            if (s_materials.TryGetValue(key, out var material) && material != null) return material;
            material = MaterialLibrary.Create(key, color, emission, smoothness, false);
            // Flat tablets and board pieces: only a hint of the figures' rim light, or it glares at grazing angles.
            material.SetColor("_RimColor", new Color(1f, 0.86f, 0.66f, 0.06f));
            s_materials[key] = material;
            return material;
        }

        public static TextMesh Label(Transform parent, string text, Vector3 local, float capHeight = Medium,
            TextAnchor anchor = TextAnchor.MiddleCenter, Color? color = null, bool? shadow = null)
        {
            var label = CreateText(parent, text, local, capHeight, anchor, color ?? TextColor);
            // Headings get the engraved shadow by default; small text stays single for legibility.
            if (shadow ?? capHeight >= Large) AddShadow(label, capHeight);
            return label;
        }

        private static TextMesh CreateText(Transform parent, string text, Vector3 local, float capHeight, TextAnchor anchor, Color color)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localRotation = Quaternion.Euler(90f, 180f, 0f);
            var label = go.AddComponent<TextMesh>();
            var font = FontFor(capHeight);
            label.font = font;
            label.fontSize = FontSize;
            label.characterSize = capHeight / CapPerCharacterSize(font);
            label.anchor = anchor;
            label.alignment = anchor == TextAnchor.MiddleLeft || anchor == TextAnchor.UpperLeft || anchor == TextAnchor.LowerLeft
                ? TextAlignment.Left
                : anchor == TextAnchor.MiddleRight || anchor == TextAnchor.UpperRight || anchor == TextAnchor.LowerRight
                    ? TextAlignment.Right
                    : TextAlignment.Center;
            label.lineSpacing = 1.05f;
            label.color = color;
            label.text = text;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = TextMaterialFor(font);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return label;
        }

        /// <summary>
        /// Pressed-letter effect: ink on parchment gets a pale highlight below it, light lettering on dark keys
        /// a dark shadow; offset down-right on the page and slightly behind.
        /// </summary>
        private static void AddShadow(TextMesh label, float capHeight)
        {
            var offset = capHeight * 0.09f;
            var ink = label.color;
            var dark = ink.r * 0.3f + ink.g * 0.59f + ink.b * 0.11f < 0.5f;
            var shadowColor = dark ? new Color(1f, 0.97f, 0.88f, 0.55f) : new Color(0f, 0f, 0f, 0.6f);
            var shadow = CreateText(label.transform, label.text, Vector3.zero, capHeight, label.anchor, shadowColor);
            shadow.name = "Shadow";
            shadow.transform.localRotation = Quaternion.identity;
            shadow.transform.localPosition = new Vector3(offset, -offset, 0.0004f);
            shadow.alignment = label.alignment;
            shadow.lineSpacing = label.lineSpacing;
            label.gameObject.AddComponent<TextShadow>().Bind(label, shadow);
        }

        /// <summary>
        /// Physical rune key: dark base, chamfered cap with a gold rim inlay. The rim lights up mana-blue
        /// under a pointer and the cap sinks when pressed (see DiegeticButton).
        /// </summary>
        public static DiegeticButton Button(Transform parent, string name, string text, Vector3 local, Action pressed,
            float width = 0.11f, float depth = 0.045f, float capHeight = Medium)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;

            var chamfer = Mathf.Min(width, depth) * 0.18f;
            MeshPart(go.transform, "Base", UiMesh.Slab(width, depth, KeyBaseHeight, chamfer, 0.0015f),
                Shared("UiKeyBase", KeyBaseColor, 0f, 0.08f), new Vector3(0f, -KeyBaseHeight - 0.006f, 0f));

            var cap = new GameObject("Cap").transform;
            cap.SetParent(go.transform, false);
            var capWidth = width - 0.006f;
            var capDepth = depth - 0.006f;
            var capRenderer = MeshPart(cap, "Top", UiMesh.Slab(capWidth, capDepth, KeyCapHeight, chamfer * 0.8f, 0.002f),
                Shared("UiKeyCap", ButtonColor, 0f, 0.08f), new Vector3(0f, -0.006f, 0f));
            var rim = MeshPart(cap, "Rim", UiMesh.Frame(capWidth - 0.008f, capDepth - 0.008f, chamfer * 0.55f, 0.0016f, 0.0003f),
                Shared("UiKeyRim", GoldColor, 0.6f, 0.5f), Vector3.zero);

            var label = Label(cap, text, new Vector3(0f, 0.0012f, 0f), capHeight, TextAnchor.MiddleCenter, KeyText, true);

            var button = go.AddComponent<DiegeticButton>();
            button.Configure(cap, capRenderer, rim, label, new Vector2(width * 0.5f, depth * 0.5f));
            button.Pressed += pressed;
            return button;
        }

        /// <summary>
        /// Slate tablet tilted up toward the player (rotation about local X) with a glowing inlay frame and
        /// gold corner studs. Children are laid out in the returned transform's XZ plane, top surface at
        /// y = 0: -Z is the top of the tablet, +Z the bottom.
        /// </summary>
        public static Transform Plaque(Transform parent, string name, Vector3 local, Vector2 size, float tiltDegrees,
            Color? glow = null)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.localPosition = local;
            root.localRotation = Quaternion.Euler(tiltDegrees, 0f, 0f);

            var corner = Mathf.Min(size.x, size.y) * 0.12f;
            MeshPart(root, "Tablet", UiMesh.Slab(size.x, size.y, TabletThickness, corner, 0.003f),
                Shared("UiSlate", SlateColor, 0f, 0.3f), new Vector3(0f, -TabletThickness, 0f));

            var glowColor = glow ?? InlayColor;
            var glowKey = "UiInlay_" + ColorUtility.ToHtmlStringRGB(glowColor);
            var inset = Mathf.Min(0.012f, Mathf.Min(size.x, size.y) * 0.12f);
            MeshPart(root, "Inlay", UiMesh.Frame(size.x - inset * 2f, size.y - inset * 2f, corner * 0.6f, 0.0018f, 0.0003f),
                Shared(glowKey, glowColor, 0.9f, 0.6f), Vector3.zero);

            var gold = Shared("UiGold", GoldColor, 0.25f, 0.6f);
            // On the diagonal, just inside the cut corner (the corner itself is chamfered away).
            var sx = size.x * 0.5f - corner * 0.5f - inset * 0.7f;
            var sz = size.y * 0.5f - corner * 0.5f - inset * 0.7f;
            var stud = Mathf.Clamp(inset * 0.75f, 0.005f, 0.009f);
            for (var i = 0; i < 4; i++)
            {
                var part = MeshPart(root, "Stud", UiMesh.Gem(), gold,
                    new Vector3(i % 2 == 0 ? sx : -sx, stud * 0.2f, i < 2 ? sz : -sz));
                part.transform.localScale = new Vector3(stud, stud * 0.8f, stud);
                part.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            }

            return root;
        }

        /// <summary>Thin gold bar separating a heading from the content.</summary>
        public static void Divider(Transform parent, Vector3 local, float width)
        {
            MeshPart(parent, "Divider", UiMesh.Slab(width, 0.0018f, 0.0008f, 0.0006f, 0.0003f),
                Shared("UiGold", GoldColor, 0.25f, 0.6f), local);
            var gem = MeshPart(parent, "DividerGem", UiMesh.Gem(), Shared("UiGold", GoldColor, 0.25f, 0.6f), local + Vector3.up * 0.0008f);
            gem.transform.localScale = new Vector3(0.006f, 0.004f, 0.006f);
            gem.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
        }

        private static Renderer MeshPart(Transform parent, string name, Mesh mesh, Material material, Vector3 local)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        /// <summary>
        /// Depth-tested copy of the font material (RuneDefense/WorldText); the font's own GUI/Text material
        /// would draw labels through the menu and the board.
        /// </summary>
        private static Material TextMaterialFor(Font font)
        {
            if (s_textMaterials.TryGetValue(font, out var cached) && cached != null) return cached;
            var template = Resources.Load<Material>("Fonts/WorldText");
            if (template == null) return font.material;
            var material = new Material(template) { name = "WorldText (" + font.name + ")" };
            material.mainTexture = font.material.mainTexture;
            s_textMaterials[font] = material;
            if (!s_rebuildHooked)
            {
                s_rebuildHooked = true;
                UnityEngine.Font.textureRebuilt += rebuilt =>
                {
                    if (rebuilt != null && s_textMaterials.TryGetValue(rebuilt, out var m) && m != null) m.mainTexture = rebuilt.material.mainTexture;
                };
            }

            return material;
        }

        /// <summary>Cap height of a capital letter for characterSize 1, measured once per font.</summary>
        private static float CapPerCharacterSize(Font font)
        {
            if (s_caps.TryGetValue(font, out var cached) && cached > 0f) return cached;

            var go = new GameObject("FontProbe");
            var probe = go.AddComponent<TextMesh>();
            probe.font = font;
            probe.fontSize = FontSize;
            probe.characterSize = 1f;
            probe.anchor = TextAnchor.MiddleCenter;
            probe.text = "Н";
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = font.material;
            var height = renderer.bounds.size.y;
            ObjectUtility.Destroy(go);

            // Fallback: Unity maps 10 font pixels to one unit; Inter caps are ~0.73 em.
            var cap = height > 0.0001f ? height : FontSize * 0.1f * 0.73f;
            s_caps[font] = cap;
            return cap;
        }
    }
}
