using System.Collections.Generic;
using RuneDefense.MR;
using RuneDefense.Presentation;
using RuneDefense.Runtime;
using UnityEngine;

namespace RuneDefense.UI
{
    /// <summary>
    /// Five-step first-run tutorial, one hint at a time: take a figurine, place it, start the wave,
    /// try a rune, find the pause menu. Driven by game events, skippable, stored in SaveService and
    /// repeatable from the menu. Highlights instead of ghost hands (cheap to render).
    /// </summary>
    public sealed class OnboardingHints : MonoBehaviour
    {
        private enum Step
        {
            Off,
            Grab,
            Place,
            Wave,
            Rune,
            Menu
        }

        [SerializeField] private GameRuntime runtime;
        [SerializeField] private HandPlacer placer;
        [SerializeField] private BoardView boardView;
        [SerializeField] private DiegeticHud hud;
        [SerializeField] private float pulseSpeed = 3f;
        [SerializeField] private Color pulseColor = new Color(1f, 0.85f, 0.35f);

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private Step _step = Step.Off;
        private float _stepStarted;
        private Transform _plaque;
        private TextMesh _title, _text;
        private DiegeticButton _skip;
        private Renderer[] _shelfRenderers;
        private MaterialPropertyBlock _block;
        private bool _hooked;
        private bool _finished;

        public bool IsActive => _step != Step.Off;
        public int CurrentStep => (int)_step;

        /// <summary>Scripted test: run the tutorial regardless of the saved flag and never write it.</summary>
        public static bool TestMode { get; set; }

        private void Update()
        {
            if (runtime == null || runtime.Context == null) return;
            if (!_hooked) Hook();

            if (_step == Step.Off)
            {
                var wanted = TestMode || (!SaveService.TutorialDone && !GameRuntime.VerificationMode);
                if (runtime.State == GameRuntime.Flow.Playing && wanted && !_finished) Begin();
                return;
            }

            if (runtime.State == GameRuntime.Flow.Result) Finish();
            if (_step == Step.Off) return;
            _plaque.gameObject.SetActive(runtime.State == GameRuntime.Flow.Playing);

            if (runtime.HasStarted && (_step == Step.Grab || _step == Step.Place || _step == Step.Wave)) Go(Step.Rune);
            if (_step == Step.Rune && Time.unscaledTime - _stepStarted > 25f) Go(Step.Menu);
            if (_step == Step.Menu && Time.unscaledTime - _stepStarted > 7f) Finish();
            if (_step == Step.Grab) PulseShelf();
        }

        private void Hook()
        {
            _hooked = true;
            _block = new MaterialPropertyBlock();
            placer.GrabStarted += _ => { if (_step == Step.Grab) Go(Step.Place); };
            placer.HoldCancelled += () => { if (_step == Step.Place) Go(Step.Grab); };
            runtime.UnitPlaced += _ => { if (_step == Step.Grab || _step == Step.Place) Go(Step.Wave); };
            runtime.UnitMerged += _ => { if (_step == Step.Grab || _step == Step.Place) Go(Step.Wave); };
            placer.RuneSummoned += _ => { if (_step == Step.Rune) Go(Step.Menu); };

            var list = new List<Renderer>(32);
            foreach (var item in placer.ShelfItems)
                if (item != null) list.AddRange(item.GetComponentsInChildren<Renderer>(true));
            _shelfRenderers = list.ToArray();

            // Above the info plaque, tilted to the player; the main line uses the large size.
            // Above the info plaque (its top edge is ~0.19 m), tilted to the player.
            _plaque = WorldUi.Plaque(transform, "TutorialPlaque", new Vector3(0f, 0.25f, -0.36f), new Vector2(0.56f, 0.1f), 76f,
                new Color(1f, 0.62f, 0.18f));
            _title = WorldUi.Label(_plaque, "", new Vector3(0f, 0.001f, -0.024f), WorldUi.Medium, TextAnchor.MiddleCenter, WorldUi.AccentText);
            WorldUi.Divider(_plaque, new Vector3(0f, 0.0005f, -0.012f), 0.14f);
            _text = WorldUi.Label(_plaque, "", new Vector3(0f, 0.001f, 0.014f), WorldUi.Large);
            _plaque.gameObject.SetActive(false);
            _skip = WorldUi.Button(transform, "TutorialSkip", "Пропустить", new Vector3(DiegeticHud.RightX, 0.006f, 0.225f), Skip, 0.12f, 0.055f, WorldUi.Medium);
            _skip.gameObject.SetActive(false);
        }

        private void Begin()
        {
            _skip.gameObject.SetActive(true);
            Go(Step.Grab);
        }

        private void Go(Step step)
        {
            if (_step == Step.Grab) ClearShelf();
            _step = step;
            _stepStarted = Time.unscaledTime;
            if (hud != null && hud.WaveKey != null) hud.WaveKey.SetPulse(step == Step.Wave);
            if (hud != null && hud.PauseKey != null) hud.PauseKey.SetPulse(step == Step.Menu);
            boardView.SetGuide(step == Step.Place ? FreePlaceableCells() : null);
            _skip.SetText(step == Step.Rune || step == Step.Menu ? "Дальше" : "Пропустить");

            var desktop = Application.platform != RuntimePlatform.Android;
            _title.text = "Обучение · шаг " + (int)step + " из 5";
            switch (step)
            {
                case Step.Grab:
                    _text.text = desktop ? "Нажмите на фигурку на полке и тяните" : "Сожмите пальцы у фигурки на полке";
                    break;
                case Step.Place:
                    _text.text = desktop ? "Отпустите над подсвеченной клеткой у дороги" : "Перенесите на светлую клетку и разожмите";
                    break;
                case Step.Wave:
                    _text.text = "Нажмите клавишу ВОЛНА справа — враги пойдут";
                    break;
                case Step.Rune:
                    _text.text = desktop ? "Руна: клавиши 1–4 призывают защитника в руку"
                        : "Сожмите пальцы над доской и нарисуйте треугольник";
                    break;
                case Step.Menu:
                    _text.text = "ПАУЗА — меню, рестарт и выход. Удачи!";
                    break;
            }

            _plaque.gameObject.SetActive(true);
        }

        private void Skip()
        {
            if (_step == Step.Rune) Go(Step.Menu);
            else Finish();
        }

        private void Finish()
        {
            if (_step == Step.Grab) ClearShelf();
            _step = Step.Off;
            _finished = true;
            if (!TestMode) SaveService.TutorialDone = true;
            boardView.SetGuide(null);
            if (hud != null && hud.WaveKey != null) hud.WaveKey.SetPulse(false);
            if (hud != null && hud.PauseKey != null) hud.PauseKey.SetPulse(false);
            _plaque.gameObject.SetActive(false);
            _skip.gameObject.SetActive(false);
        }

        private List<Vector2Int> FreePlaceableCells()
        {
            var result = new List<Vector2Int>(24);
            var cells = runtime.Grid.PlaceableCells;
            for (var i = 0; i < cells.Count; i++)
                if (runtime.Grid.CanPlace(cells[i])) result.Add(cells[i]);
            return result;
        }

        private void PulseShelf()
        {
            var intensity = 0.25f + 0.35f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * pulseSpeed));
            for (var i = 0; i < _shelfRenderers.Length; i++)
            {
                var renderer = _shelfRenderers[i];
                if (renderer == null) continue;
                // The palette material has no emission; tinting the base colour multiplies the texture.
                renderer.GetPropertyBlock(_block);
                _block.SetColor(BaseColorId, Color.Lerp(Color.white, pulseColor, intensity * 1.4f));
                renderer.SetPropertyBlock(_block);
            }
        }

        private void ClearShelf()
        {
            for (var i = 0; i < _shelfRenderers.Length; i++)
                if (_shelfRenderers[i] != null) _shelfRenderers[i].SetPropertyBlock(null);
        }
    }
}
