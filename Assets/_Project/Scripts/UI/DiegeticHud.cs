using System;
using RuneDefense.Gameplay.Combat;
using RuneDefense.Gameplay.Core;
using RuneDefense.Gameplay.Economy;
using RuneDefense.Gameplay.Waves;
using RuneDefense.Presentation;
using RuneDefense.Runtime;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RuneDefense.UI
{
    /// <summary>
    /// Diegetic interface built in code: mana stones along the near border, wave and crystal
    /// readouts above the far border, and two fingertip buttons (start wave, restart).
    /// Everything is physical world-space geometry, no screen-space canvas.
    /// </summary>
    public sealed class DiegeticHud : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private GameRuntime runtime;
        [SerializeField] private BoardView boardView;

        [Header("Hands (for buttons)")]
        [SerializeField] private OVRHand[] hands = new OVRHand[2];
        [SerializeField] private OVRSkeleton[] skeletons = new OVRSkeleton[2];

        [Header("Look")]
        [SerializeField] private Color manaColor = new Color(0.25f, 0.76f, 0.94f);
        [SerializeField] private Color manaEmptyColor = new Color(0.18f, 0.2f, 0.24f);
        [SerializeField] private int manaStones = 10;

        private Renderer[] _manaRenderers;
        private Renderer[] _wavePips;
        private TextMesh _waveLabel;
        private TextMesh _hpLabel;
        private TextMesh _manaLabel;
        private readonly System.Collections.Generic.List<TextMesh> _labels = new System.Collections.Generic.List<TextMesh>(8);
        private DiegeticButton _waveButton;
        private DiegeticButton _restartButton;
        private MaterialPropertyBlock _block;
        private Crystal _crystal;
        private bool _built;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        public void Build()
        {
            if (runtime == null) runtime = FindAnyObjectByType<GameRuntime>();
            if (boardView == null) boardView = FindAnyObjectByType<BoardView>();
            if (runtime == null || boardView == null)
            {
                Debug.LogWarning("[Hud] missing runtime or board view");
                return;
            }

            _block = new MaterialPropertyBlock();

            var half = boardView.BoardSizeMeters * 0.5f;
            var borderZ = half + 0.05f;

            BuildManaStones(half, borderZ);
            BuildWavePips(half);
            _waveLabel = CreateLabel("WaveLabel", new Vector3(0f, 0.09f, -borderZ),
                new Vector3(0.0025f, 0.0025f, 0.0025f), Color.white);
            _hpLabel = CreateLabel("HpLabel", new Vector3(0f, 0.075f, 0f),
                new Vector3(0.0022f, 0.0022f, 0.0022f), new Color(0.6f, 0.9f, 1f));
            _manaLabel = CreateLabel("ManaLabel", new Vector3(-half - 0.04f, 0.05f, borderZ - 0.03f),
                new Vector3(0.0018f, 0.0018f, 0.0018f), Color.white);

            _waveButton = CreateButton("WaveButton", new Vector3(half * 0.55f, 0.012f, borderZ), "ВОЛНА");
            _waveButton.Pressed += OnWavePressed;
            _restartButton = CreateButton("RestartButton", new Vector3(-half * 0.55f, 0.012f, borderZ), "ЗАНОВО");
            _restartButton.Pressed += OnRestartPressed;

            _built = true;
            Debug.Log("[Hud] built");
        }

        private void Start()
        {
            if (!_built) Build();
            if (runtime != null) _crystal = runtime.GetComponentInChildren<Crystal>();
        }

        private void Update()
        {
            Refresh();
        }

        /// <summary>Pulls fresh values from the session; also callable from headless tooling.</summary>
        public void Refresh()
        {
            if (!_built || runtime == null || runtime.Context == null) return;

            var context = runtime.Context;
            UpdateMana(context.Economy);
            UpdateWave(context.Waves);
            UpdateCrystal();
            FaceLabels();

            FeedButtons();
        }

        private void FaceLabels()
        {
            var camera = Camera.main;
            if (camera == null) return;

            var cameraPosition = camera.transform.position;
            for (var i = 0; i < _labels.Count; i++)
            {
                var label = _labels[i];
                if (label == null) continue;
                var forward = label.transform.position - cameraPosition;
                if (forward.sqrMagnitude < 0.0001f) continue;
                label.transform.rotation = Quaternion.LookRotation(forward.normalized, Vector3.up);
            }
        }

        private void UpdateMana(EconomyService economy)
        {
            if (_manaRenderers == null) return;

            var mana = economy.Mana;
            var perStone = 10;
            for (var i = 0; i < _manaRenderers.Length; i++)
            {
                var filled = mana >= (i + 1) * perStone;
                var renderer = _manaRenderers[i];
                renderer.GetPropertyBlock(_block);
                _block.SetColor(BaseColorId, filled ? manaColor : manaEmptyColor);
                renderer.SetPropertyBlock(_block);
            }

            if (_manaLabel != null) _manaLabel.text = mana.ToString();
        }

        private void UpdateWave(WaveController waves)
        {
            UpdateWavePips(waves);

            if (_waveLabel == null) return;

            if (waves.IsFinished)
            {
                _waveLabel.text = "ПОБЕДА";
                return;
            }

            var state = waves.State == WaveController.WaveState.Preparation
                ? $"ГОТОВЬСЯ {Mathf.CeilToInt(waves.PrepTimeLeft)}"
                : $"ВОЛНА {waves.CurrentWaveIndex + 1}/{waves.WaveCount}";

            _waveLabel.text = state;
        }

        private void UpdateCrystal()
        {
            if (_hpLabel == null) return;

            var crystal = runtime.Context.Crystal;
            if (crystal == null)
            {
                _hpLabel.text = string.Empty;
                return;
            }

            _hpLabel.text = crystal.Hp.ToString();
            _hpLabel.color = Color.Lerp(new Color(1f, 0.35f, 0.3f), new Color(0.6f, 0.9f, 1f),
                crystal.Hp / Mathf.Max(1f, crystal.MaxHp));
        }

        private void FeedButtons()
        {
            if (hands == null) return;

            for (var i = 0; i < hands.Length; i++)
            {
                var tip = GetTip(i);
                if (tip == null) continue;
                var position = tip.position;
                _waveButton?.CheckFingertip(position);
                _restartButton?.CheckFingertip(position);
            }
        }

        private Transform GetTip(int index)
        {
            var skeleton = skeletons != null && index < skeletons.Length ? skeletons[index] : null;
            if (skeleton == null || skeleton.Bones == null) return null;

            var bones = skeleton.Bones;
            for (var b = 0; b < bones.Count; b++)
            {
                if (bones[b].Id == OVRSkeleton.BoneId.Hand_IndexTip) return bones[b].Transform;
            }

            return null;
        }

        private void OnWavePressed()
        {
            if (runtime?.Context == null) return;
            runtime.Context.Waves.StartWaveEarly();
        }

        private void OnRestartPressed()
        {
            var scene = SceneManager.GetActiveScene();
            SceneManager.LoadScene(scene.buildIndex);
        }

        private void BuildManaStones(float half, float borderZ)
        {
            _manaRenderers = new Renderer[manaStones];
            var spacing = boardView.BoardSizeMeters / (manaStones + 1);

            for (var i = 0; i < manaStones; i++)
            {
                var x = -half + spacing * (i + 1);
                var stone = GameObject.CreatePrimitive(PrimitiveType.Cube);
                stone.name = $"ManaStone{i}";
                Destroy(stone.GetComponent<Collider>());
                stone.transform.SetParent(transform, false);
                stone.transform.localPosition = new Vector3(x, 0.008f, borderZ);
                stone.transform.localScale = new Vector3(0.016f, 0.014f, 0.016f);
                stone.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);

                var renderer = stone.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = CreateMaterial("Hud_Stone", manaEmptyColor, 0.3f);
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _manaRenderers[i] = renderer;
            }
        }

        private TextMesh CreateLabel(string name, Vector3 localPosition, Vector3 scale, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = scale;
            go.transform.localRotation = Quaternion.Euler(90f, 180f, 0f);

            var text = go.AddComponent<TextMesh>();
            text.text = string.Empty;
            text.font = DefaultFont();
            text.fontSize = 64;
            text.characterSize = 0.02f;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = color;
            _labels.Add(text);
            return text;
        }

        private DiegeticButton CreateButton(string name, Vector3 localPosition, string label)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPosition;

            var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plate.name = "Plate";
            Destroy(plate.GetComponent<Collider>());
            plate.transform.SetParent(go.transform, false);
            plate.transform.localScale = new Vector3(0.07f, 0.012f, 0.03f);

            var renderer = plate.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = CreateMaterial($"Hud_{name}", new Color(0.35f, 0.35f, 0.4f), 0f);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var labelGo = new GameObject("Label");
            labelGo.transform.SetParent(go.transform, false);
            labelGo.transform.localPosition = new Vector3(0f, 0.008f, 0f);
            labelGo.transform.localScale = new Vector3(0.0018f, 0.0018f, 0.0018f);
            labelGo.transform.localRotation = Quaternion.Euler(90f, 180f, 0f);

            var text = labelGo.AddComponent<TextMesh>();
            text.text = label;
            text.font = DefaultFont();
            text.fontSize = 64;
            text.characterSize = 0.012f;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = Color.white;
            _labels.Add(text);

            var button = go.AddComponent<DiegeticButton>();
            button.SetHighlight(new[] { renderer });
            return button;
        }

        private void BuildWavePips(float half)
        {
            const int count = 8;
            _wavePips = new Renderer[count];
            var spacing = boardView.BoardSizeMeters / (count + 1);

            for (var i = 0; i < count; i++)
            {
                var x = -half + spacing * (i + 1);
                var pip = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pip.name = $"WavePip{i}";
                Destroy(pip.GetComponent<Collider>());
                pip.transform.SetParent(transform, false);
                pip.transform.localPosition = new Vector3(x, 0.042f, -half - 0.035f);
                pip.transform.localScale = new Vector3(0.02f, 0.008f, 0.012f);

                var renderer = pip.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = CreateMaterial("Hud_Pip", manaEmptyColor, 0.2f);
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _wavePips[i] = renderer;
            }
        }

        private void UpdateWavePips(WaveController waves)
        {
            if (_wavePips == null) return;

            var current = waves.CurrentWaveIndex;
            for (var i = 0; i < _wavePips.Length; i++)
            {
                var done = waves.IsFinished || i < current;
                var active = i == current;
                var color = done ? manaColor : active ? new Color(1f, 0.8f, 0.35f) : manaEmptyColor;

                var renderer = _wavePips[i];
                renderer.GetPropertyBlock(_block);
                _block.SetColor(BaseColorId, color);
                renderer.SetPropertyBlock(_block);
            }
        }

        private static Material CreateMaterial(string name, Color color, float emission)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var material = new Material(shader) { name = name };
            material.SetColor(BaseColorId, color);
            material.SetFloat("_Smoothness", 0.25f);

            if (emission > 0f)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * emission);
            }

            return material;
        }

        private static Font _defaultFont;

        /// <summary>Built-in legacy font; TextMesh renders nothing when the font is null.</summary>
        private static Font DefaultFont()
        {
            if (_defaultFont != null) return _defaultFont;

            _defaultFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_defaultFont == null) _defaultFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
            return _defaultFont;
        }
    }
}
