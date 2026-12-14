using RuneDefense.Gameplay.Data;
using RuneDefense.Runtime;
using RuneDefense.UI;
using UnityEngine;

namespace RuneDefense.MR
{
    /// <summary>
    /// A spell on the stand by the right-hand keys: a floating gem over a small rune pedestal. Pinch it (or
    /// click it) to take the spell, release over the board to cast. Bright and spinning when ready, dim with a
    /// shrinking ring while it recharges, grey when mana is short. Visuals are built at runtime.
    /// </summary>
    public sealed class SpellOrb : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        [SerializeField] private SpellDefinition spell;
        [SerializeField] private SpellCaster caster;
        [SerializeField] private GameRuntime runtime;

        private Transform _gem;
        private Renderer _gemRenderer;
        private Transform _ring;
        private Renderer _ringRenderer;
        private TextMesh _label;
        private MaterialPropertyBlock _block;
        private int _shownCooldown = -2;

        public SpellDefinition Spell => spell;

        /// <summary>World point the hand must pinch near.</summary>
        public Vector3 GrabPoint => _gem != null ? _gem.position : transform.position + transform.up * 0.03f;

        public void Configure(SpellDefinition definition, SpellCaster spellCaster, GameRuntime gameRuntime, bool compactOrb = false)
        {
            spell = definition;
            caster = spellCaster;
            runtime = gameRuntime;
            compact = compactOrb;
        }

        [Tooltip("Wrist version: no pedestal, smaller gem, the label shows only the cost.")]
        [SerializeField] private bool compact;
        private float _gemHeight = 0.03f;

        private void Start()
        {
            if (spell == null) return;
            _block = new MaterialPropertyBlock();
            if (!compact)
            {
                var stone = WorldUi.Shared("SpellPedestal", WorldUi.SlateColor, 0f, 0.2f);
                var pedestal = new GameObject("Pedestal");
                pedestal.transform.SetParent(transform, false);
                pedestal.AddComponent<MeshFilter>().sharedMesh = UiMesh.Slab(0.034f, 0.034f, 0.008f, 0.01f, 0.002f);
                pedestal.AddComponent<MeshRenderer>().sharedMaterial = stone;
            }

            _gemHeight = compact ? 0.004f : 0.03f;
            var gem = new GameObject("SpellGem");
            gem.transform.SetParent(transform, false);
            gem.transform.localPosition = new Vector3(0f, _gemHeight, 0f);
            gem.transform.localScale = compact ? new Vector3(0.014f, 0.02f, 0.014f) : new Vector3(0.018f, 0.026f, 0.018f);
            gem.AddComponent<MeshFilter>().sharedMesh = UiMesh.Gem();
            _gemRenderer = gem.AddComponent<MeshRenderer>();
            _gemRenderer.sharedMaterial = WorldUi.Shared("SpellGem", Color.white, 2f, 0.7f);
            _gemRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _gem = gem.transform;

            var ring = new GameObject("CooldownRing");
            ring.transform.SetParent(transform, false);
            ring.transform.localPosition = new Vector3(0f, compact ? 0f : 0.0085f, 0f);
            ring.AddComponent<MeshFilter>().sharedMesh = UiMesh.Circle(0.14f, 32);
            _ringRenderer = ring.AddComponent<MeshRenderer>();
            _ringRenderer.sharedMaterial = WorldUi.Shared("SpellRing", Color.white, 1.5f, 0.3f);
            _ring = ring.transform;

            _label = WorldUi.Label(transform, spell.displayNameRu + "\n" + spell.manaCost,
                compact ? new Vector3(0f, 0.001f, 0.019f) : new Vector3(0f, 0.009f, 0.03f), WorldUi.Small, TextAnchor.UpperCenter, WorldUi.KeyText);
        }

        private void Update()
        {
            if (_gem == null || caster == null || runtime == null) return;
            var open = caster.IsOpen(spell);
            var cooldown = caster.CooldownLeft(spell);
            var affordable = open && runtime.CanAfford(caster.Cost(spell));
            var ready = cooldown <= 0f && affordable;
            var t = Time.time;

            _gem.localRotation = Quaternion.Euler(0f, t * (ready ? 90f : 25f), 0f);
            _gem.localPosition = new Vector3(0f, _gemHeight + (ready ? 0.003f * Mathf.Sin(t * 3f) : 0f), 0f);
            var color = ready ? spell.color : affordable ? spell.color * 0.35f : new Color(0.3f, 0.32f, 0.34f);
            _block.Clear();
            _block.SetColor(BaseColorId, color);
            _block.SetColor(EmissionId, color * (ready ? 2f : 0.5f));
            _gemRenderer.SetPropertyBlock(_block);

            // Recharge ring shrinks to nothing; a ready spell gets a slow pulse instead.
            var fraction = spell.cooldownSeconds > 0f ? cooldown / spell.cooldownSeconds : 0f;
            var size = cooldown > 0f ? 0.03f + 0.02f * fraction : 0.044f + 0.004f * Mathf.Sin(t * 4f);
            if (compact) size *= 0.7f;
            _ring.localScale = new Vector3(size, 1f, size);
            var ringColor = cooldown > 0f ? spell.color * 0.6f : ready ? spell.color : new Color(0.25f, 0.27f, 0.3f);
            _block.Clear();
            _block.SetColor(BaseColorId, ringColor);
            _block.SetColor(EmissionId, ringColor * 1.4f);
            _ringRenderer.SetPropertyBlock(_block);

            var seconds = open ? Mathf.CeilToInt(cooldown) : -1;
            if (seconds == _shownCooldown) return;
            _shownCooldown = seconds;
            if (compact)
            {
                _label.text = !open ? "—" : seconds > 0 ? NumberText.Get(seconds) + " с" : NumberText.Get(caster.Cost(spell));
                return;
            }

            _label.text = !open ? spell.displayNameRu + "\nпозже"
                : seconds > 0 ? spell.displayNameRu + "\n" + NumberText.Get(seconds) + " с"
                : spell.displayNameRu + "\n" + NumberText.Get(caster.Cost(spell));
        }
    }
}
