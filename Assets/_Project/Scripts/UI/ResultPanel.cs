using System;
using RuneDefense.Presentation;
using RuneDefense.Runtime;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RuneDefense.UI
{
    /// <summary>
    /// End-of-session panel: a glowing plate above the board plus two physical buttons
    /// (continue / retry). Keyboard shortcuts (N, R) keep it testable without a headset.
    /// </summary>
    public sealed class ResultPanel : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private GameRuntime runtime;
        [SerializeField] private BoardView boardView;

        [Header("Hands (for buttons)")]
        [SerializeField] private OVRHand[] hands = new OVRHand[2];
        [SerializeField] private OVRSkeleton[] skeletons = new OVRSkeleton[2];

        [SerializeField] private Color victoryColor = new Color(0.35f, 1f, 0.55f);
        [SerializeField] private Color defeatColor = new Color(1f, 0.32f, 0.32f);

        private Transform _panel;
        private DiegeticButton _continueButton;
        private DiegeticButton _retryButton;
        private bool _shown;
        private bool _victory;

        private void Start()
        {
            if (runtime == null) runtime = FindAnyObjectByType<GameRuntime>();
            if (boardView == null) boardView = FindAnyObjectByType<BoardView>();
            if (runtime != null) runtime.Finished += OnFinished;
        }

        private void OnDestroy()
        {
            if (runtime != null) runtime.Finished -= OnFinished;
        }

        private void Update()
        {
            FeedButtons();

            if (!_shown) return;

            // Keyboard fallback for editor / headset-less testing.
            if (Input.GetKeyDown(KeyCode.R)) Retry();
            if (Input.GetKeyDown(KeyCode.N) && _victory) Continue();
        }

        private void OnFinished(bool victory)
        {
            if (_shown) return;
            _shown = true;
            _victory = victory;
            Build(victory);
        }

        /// <summary>Shows the panel immediately; also used by headless playtests (Start is skipped there).</summary>
        public void ShowResult(bool victory)
        {
            OnFinished(victory);
        }

        private void Build(bool victory)
        {
            var size = boardView != null ? boardView.BoardSizeMeters : 0.56f;
            var color = victory ? victoryColor : defeatColor;

            _panel = new GameObject("ResultPanel").transform;
            _panel.SetParent(transform, false);
            _panel.localPosition = new Vector3(0f, 0.16f, 0.02f);

            // Backdrop plate.
            var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plate.name = "Backdrop";
            ObjectUtility.Destroy(plate.GetComponent<Collider>());
            plate.transform.SetParent(_panel, false);
            plate.transform.localScale = new Vector3(size * 0.9f, 0.006f, 0.12f);
            var plateRenderer = plate.GetComponent<MeshRenderer>();
            plateRenderer.sharedMaterial = CreateMaterial("Result_Plate", new Color(0.1f, 0.1f, 0.12f), 0f);
            plateRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Status bar: colour encodes the outcome (green victory, red defeat).
            var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bar.name = "StatusBar";
            ObjectUtility.Destroy(bar.GetComponent<Collider>());
            bar.transform.SetParent(_panel, false);
            bar.transform.localPosition = new Vector3(0f, 0.004f, -0.02f);
            bar.transform.localScale = new Vector3(size * 0.86f, 0.004f, 0.03f);
            var barRenderer = bar.GetComponent<MeshRenderer>();
            barRenderer.sharedMaterial = CreateMaterial("Result_Bar", color, 1.4f);
            barRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            _retryButton = CreateButton("Retry", new Vector3(-0.09f, 0.012f, 0.04f),
                new Color(1f, 0.62f, 0.25f), Retry);

            if (victory) _continueButton = CreateButton("Continue", new Vector3(0.09f, 0.012f, 0.04f),
                victoryColor, Continue);
        }

        private DiegeticButton CreateButton(string name, Vector3 localPosition, Color color, Action onPressed)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_panel, false);
            go.transform.localPosition = localPosition;

            var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ObjectUtility.Destroy(plate.GetComponent<Collider>());
            plate.transform.SetParent(go.transform, false);
            plate.transform.localScale = new Vector3(0.07f, 0.01f, 0.04f);

            var renderer = plate.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = CreateMaterial("Result_Button", color, 0.8f);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var button = go.AddComponent<DiegeticButton>();
            button.SetHighlight(new[] { renderer });
            button.Pressed += onPressed;
            return button;
        }

        private void FeedButtons()
        {
            if (!_shown || hands == null) return;

            for (var i = 0; i < hands.Length; i++)
            {
                var tip = GetTip(i);
                if (tip == null) continue;
                var position = tip.position;
                _retryButton?.CheckFingertip(position);
                _continueButton?.CheckFingertip(position);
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

        private void Retry()
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private void Continue()
        {
            SaveService.SelectedLevel = SaveService.SelectedLevel + 1;
            SaveService.SelectedLevel = Mathf.Max(0, SaveService.SelectedLevel);
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private static Material CreateMaterial(string name, Color color, float emission)
        {
            return MaterialLibrary.Create(name, color, emission, 0.2f);
        }
    }
}
