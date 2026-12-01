using RuneDefense.MR;
using RuneDefense.Runtime;
using UnityEngine;

namespace RuneDefense.UI
{
    /// <summary>
    /// Tilted lectern above the near half of the board, within arm reach. Shows the main menu,
    /// level cards, the pause page and the result page depending on the game flow.
    /// </summary>
    public sealed class MenuPanel : MonoBehaviour
    {
        [SerializeField] private GameRuntime runtime;

        // Player's left/right in panel space (the player faces local -Z).
        private const float Left = 0.08f;
        private const float Right = -0.08f;
        private static readonly Color VictoryColor = new Color(0.55f, 0.95f, 0.6f);
        private static readonly Color DefeatColor = new Color(1f, 0.5f, 0.42f);

        private Transform _root;
        private Transform _main, _levels, _pause, _result;
        private TextMesh _resultTitle, _resultReason, _resultStats, _resultExtra;
        private DiegeticButton _next, _reset;
        private float _resetArmedUntil;
        private bool _built;

        private void Start()
        {
            if (runtime == null) return;
            runtime.FlowChanged += HandleFlow;
            runtime.Finished += HandleFinished;
            if (runtime.Context != null) HandleFlow(runtime.State);
        }

        private void OnDestroy()
        {
            if (runtime == null) return;
            runtime.FlowChanged -= HandleFlow;
            runtime.Finished -= HandleFinished;
        }

        private void Update()
        {
            if (_reset != null && _resetArmedUntil > 0f && Time.unscaledTime > _resetArmedUntil)
            {
                _resetArmedUntil = 0f;
                _reset.SetText("Сбросить прогресс");
            }
        }

        private void Build()
        {
            if (_built) return;
            _built = true;
            _root = WorldUi.Plaque(transform, "Lectern", new Vector3(0f, 0.15f, 0.08f), new Vector2(0.42f, 0.3f), 62f);
            _main = Page("Main");
            _levels = Page("Levels");
            _pause = Page("Pause");
            _result = Page("Result");
            BuildMain();
            BuildLevels();
            BuildPause();
            BuildResult();
        }

        private Transform Page(string name)
        {
            var page = new GameObject(name).transform;
            page.SetParent(_root, false);
            page.gameObject.SetActive(false);
            return page;
        }

        private void BuildMain()
        {
            var level = runtime.Context.Level;
            WorldUi.Label(_main, "RUNE DEFENSE", new Vector3(0f, 0.001f, -0.115f), WorldUi.Title, TextAnchor.MiddleCenter, WorldUi.AccentText);
            WorldUi.Divider(_main, new Vector3(0f, 0.0005f, -0.099f), 0.2f);
            WorldUi.Label(_main, $"Застава {runtime.LevelIndex + 1}: {level.displayNameRu}", new Vector3(0f, 0.001f, -0.085f),
                WorldUi.Medium, TextAnchor.MiddleCenter, WorldUi.MutedText);
            WorldUi.Button(_main, "Play", "ИГРАТЬ", new Vector3(0f, 0.004f, -0.04f), runtime.Play, 0.3f, 0.05f, WorldUi.Large);
            WorldUi.Button(_main, "Levels", "Уровни", new Vector3(Left, 0.004f, 0.015f), () => Show(_levels), 0.15f, 0.045f);
            WorldUi.Button(_main, "Tutorial", "Обучение", new Vector3(Right, 0.004f, 0.015f), StartTutorial, 0.15f, 0.045f);
            WorldUi.Button(_main, "Replace", "Переставить доску", new Vector3(Left, 0.004f, 0.068f), ReplaceBoard, 0.15f, 0.045f, WorldUi.Small);
            WorldUi.Button(_main, "Quit", "Выход", new Vector3(Right, 0.004f, 0.068f), Application.Quit, 0.15f, 0.045f);
            var best = SaveService.BestHp(runtime.LevelIndex);
            var bestText = level.IsEndless
                ? SaveService.EndlessBestWave > 0 ? $"Рекорд: {SaveService.EndlessBestWave} волн" : "Рекорда пока нет"
                : best > 0 ? $"Рекорд: кристалл {best} / 100" : "Рекорда пока нет";
            WorldUi.Label(_main, bestText,
                new Vector3(0f, 0.001f, 0.115f), WorldUi.Small, TextAnchor.MiddleCenter, WorldUi.MutedText);
        }

        private void BuildLevels()
        {
            WorldUi.Label(_levels, "Выбор заставы", new Vector3(0f, 0.001f, -0.115f), WorldUi.Large, TextAnchor.MiddleCenter, WorldUi.AccentText);
            WorldUi.Divider(_levels, new Vector3(0f, 0.0005f, -0.101f), 0.16f);
            var library = runtime.Library;
            var count = library != null ? library.Count : 0;
            var width = count > 3 ? 0.092f : 0.12f;
            var spacing = width + 0.008f;
            for (var i = 0; i < count; i++)
            {
                var index = i;
                var level = library.Get(i);
                var open = library.IsOpen(i) || GameRuntime.VerificationMode;
                string text;
                if (level.IsEndless)
                {
                    var record = SaveService.EndlessBestWave;
                    text = "Бесконечная\nосада\nПорталов: " + level.portalCells.Length +
                           (open ? record > 0 ? "\nРекорд: " + record : "\nРекорда нет" : "\nПосле\nкампании");
                }
                else
                {
                    var best = SaveService.BestHp(i);
                    text = level.displayNameRu.Replace(' ', '\n') + "\nПорталов: " + level.portalCells.Length +
                           (open ? best > 0 ? "\nРекорд: " + best : "\nРекорда нет" : "\nЗакрыто");
                }

                // First level on the player's left (local +X).
                var card = WorldUi.Button(_levels, "Level" + i, text, new Vector3(-(i - (count - 1) * 0.5f) * spacing, 0.004f, -0.02f),
                    () => runtime.RestartLevel(index), width, 0.12f, WorldUi.Small);
                card.Interactable = open;
            }

            WorldUi.Button(_levels, "Back", "Назад", new Vector3(Left + 0.02f, 0.004f, 0.1f), () => Show(_main), 0.15f, 0.045f);
            _reset = WorldUi.Button(_levels, "Reset", "Сбросить прогресс", new Vector3(Right - 0.02f, 0.004f, 0.1f), ResetProgress, 0.15f, 0.045f,
                WorldUi.Small);
        }

        private void BuildPause()
        {
            WorldUi.Label(_pause, "Пауза", new Vector3(0f, 0.001f, -0.11f), WorldUi.Title, TextAnchor.MiddleCenter, WorldUi.AccentText);
            WorldUi.Divider(_pause, new Vector3(0f, 0.0005f, -0.094f), 0.14f);
            WorldUi.Button(_pause, "Resume", "ПРОДОЛЖИТЬ", new Vector3(0f, 0.004f, -0.05f), runtime.TogglePause, 0.3f, 0.05f, WorldUi.Large);
            WorldUi.Button(_pause, "Restart", "Заново", new Vector3(Left, 0.004f, 0.015f), () => runtime.RestartLevel(runtime.LevelIndex), 0.15f, 0.045f);
            WorldUi.Button(_pause, "Menu", "В меню", new Vector3(Right, 0.004f, 0.015f), runtime.GoToMenu, 0.15f, 0.045f);
            WorldUi.Label(_pause, "Волны и мана остановлены", new Vector3(0f, 0.001f, 0.08f), WorldUi.Small, TextAnchor.MiddleCenter, WorldUi.MutedText);
        }

        private void BuildResult()
        {
            _resultTitle = WorldUi.Label(_result, "", new Vector3(0f, 0.001f, -0.115f), WorldUi.Title);
            WorldUi.Divider(_result, new Vector3(0f, 0.0005f, -0.099f), 0.2f);
            _resultReason = WorldUi.Label(_result, "", new Vector3(0f, 0.001f, -0.083f), WorldUi.Medium);
            _resultStats = WorldUi.Label(_result, "", new Vector3(0f, 0.001f, -0.055f), WorldUi.Medium, TextAnchor.MiddleCenter, WorldUi.MutedText);
            _resultExtra = WorldUi.Label(_result, "", new Vector3(0f, 0.001f, -0.028f), WorldUi.Small, TextAnchor.MiddleCenter, WorldUi.AccentText);
            WorldUi.Button(_result, "Retry", "Заново", new Vector3(0.13f, 0.004f, 0.03f), () => runtime.RestartLevel(runtime.LevelIndex), 0.12f, 0.05f);
            _next = WorldUi.Button(_result, "Next", "Дальше", new Vector3(0f, 0.004f, 0.03f), () => runtime.RestartLevel(runtime.LevelIndex + 1), 0.12f, 0.05f);
            WorldUi.Button(_result, "Menu", "В меню", new Vector3(-0.13f, 0.004f, 0.03f), runtime.GoToMenu, 0.12f, 0.05f);
        }

        private void HandleFinished(bool victory)
        {
            Build();
            var context = runtime.Context;
            var crystal = context.Crystal;
            _resultTitle.text = victory ? "ПОБЕДА" : "ПОРАЖЕНИЕ";
            _resultTitle.color = victory ? VictoryColor : DefeatColor;
            _resultReason.text = runtime.ResultReason;
            _resultStats.text = $"Кристалл: {(crystal != null ? crystal.Hp : 0)} / {(crystal != null ? crystal.MaxHp : 0)}   " +
                                $"Волна: {context.Waves.CurrentWaveIndex + 1} из {context.Waves.WaveCount}";

            if (context.Waves.IsEndless)
            {
                _resultTitle.text = "ОСАДА ОКОНЧЕНА";
                _resultStats.text = $"Отбито волн: {context.Waves.CompletedWaves}";
                _resultExtra.text = runtime.NewRecord ? "Новый рекорд!" : $"Рекорд: {SaveService.EndlessBestWave} волн";
                _next.gameObject.SetActive(false);
                return;
            }

            var campaign = runtime.Library != null ? runtime.Library.CampaignCount : 1;
            var hasNext = victory && runtime.LevelIndex + 1 < campaign;
            _next.gameObject.SetActive(hasNext);
            _resultExtra.text = !victory ? "Совет: ставьте защитников у поворотов дороги"
                : hasNext ? "Открыта следующая застава"
                : "Кампания пройдена! Открыта Бесконечная осада";
        }

        private void HandleFlow(GameRuntime.Flow flow)
        {
            if (runtime.Context == null) return;
            Build();
            switch (flow)
            {
                case GameRuntime.Flow.Menu:
                    Show(_main);
                    break;
                case GameRuntime.Flow.Paused:
                    Show(_pause);
                    break;
                case GameRuntime.Flow.Result:
                    Show(_result);
                    break;
                default:
                    Show(null);
                    break;
            }
        }

        private void Show(Transform page)
        {
            _root.gameObject.SetActive(page != null);
            _main.gameObject.SetActive(page == _main);
            _levels.gameObject.SetActive(page == _levels);
            _pause.gameObject.SetActive(page == _pause);
            _result.gameObject.SetActive(page == _result);
        }

        private void StartTutorial()
        {
            SaveService.TutorialDone = false;
            runtime.Play();
        }

        private void ReplaceBoard()
        {
            SurfacePlacer.ForgetPose();
            runtime.GoToMenu();
        }

        private void ResetProgress()
        {
            if (_resetArmedUntil <= 0f)
            {
                _resetArmedUntil = Time.unscaledTime + 3f;
                _reset.SetText("Точно? Нажмите ещё раз");
                return;
            }

            _resetArmedUntil = 0f;
            SaveService.ResetProgress();
            runtime.GoToMenu();
        }
    }
}
