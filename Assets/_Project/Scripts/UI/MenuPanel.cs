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
        private static readonly Color DefeatColor = WorldUi.WarningInk;

        private Transform _root;
        private Transform _main, _levels, _talents, _pause, _result;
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
            _talents = Page("Talents");
            _pause = Page("Pause");
            _result = Page("Result");
            BuildMain();
            BuildLevels();
            BuildTalents();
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
            WorldUi.Button(_main, "Play", "ИГРАТЬ", new Vector3(0f, 0.004f, -0.048f), runtime.Play, 0.3f, 0.05f, WorldUi.Large);
            WorldUi.Button(_main, "Levels", "Уровни", new Vector3(Left, 0.004f, 0.004f), () => Show(_levels), 0.15f, 0.044f);
            WorldUi.Button(_main, "Talents", "Таланты", new Vector3(Right, 0.004f, 0.004f), () => Show(_talents), 0.15f, 0.044f);
            WorldUi.Button(_main, "Difficulty", "Сложность: " + DifficultyName(SaveService.Difficulty), new Vector3(Left, 0.004f, 0.053f),
                CycleDifficulty, 0.15f, 0.044f, WorldUi.Small);
            WorldUi.Button(_main, "Tutorial", "Обучение", new Vector3(Right, 0.004f, 0.053f), StartTutorial, 0.15f, 0.044f);
            WorldUi.Button(_main, "Replace", "Переставить доску", new Vector3(Left, 0.004f, 0.102f), ReplaceBoard, 0.15f, 0.044f, WorldUi.Small);
            WorldUi.Button(_main, "Quit", "Выход", new Vector3(Right, 0.004f, 0.102f), Application.Quit, 0.15f, 0.044f);
            var best = SaveService.BestHp(runtime.LevelIndex);
            var bestText = level.IsEndless
                ? SaveService.EndlessBestWave > 0 ? $"Рекорд: {SaveService.EndlessBestWave} волн" : "Рекорда пока нет"
                : best > 0 ? $"Рекорд: кристалл {best} / 100, звёзд {SaveService.StarsFor(best)} из 3" : "Рекорда пока нет";
            WorldUi.Label(_main, bestText,
                new Vector3(0f, 0.001f, 0.136f), WorldUi.Small, TextAnchor.MiddleCenter, WorldUi.MutedText);
        }

        private static string DifficultyName(int difficulty) => difficulty == 0 ? "лёгкая" : difficulty == 2 ? "героическая" : "обычная";

        /// <summary>Opens a page right after a scene reload (talent bought, difficulty changed).</summary>
        private static string s_pageAfterReload;

        private void CycleDifficulty()
        {
            SaveService.Difficulty = (SaveService.Difficulty + 1) % 3;
            s_pageAfterReload = "Main";
            runtime.GoToMenu();
        }

        private DiegeticButton[] _talentKeys;
        private TextMesh _starsText;

        // Rune talents: two columns of keys; bought ones stay lit, the rest cost stars from the campaign.
        private void BuildTalents()
        {
            WorldUi.Label(_talents, "Руны-таланты", new Vector3(0f, 0.001f, -0.12f), WorldUi.Large, TextAnchor.MiddleCenter, WorldUi.AccentText);
            _starsText = WorldUi.Label(_talents, "", new Vector3(0f, 0.001f, -0.097f), WorldUi.Small, TextAnchor.MiddleCenter, WorldUi.MutedText);
            var book = runtime.Talents;
            var count = book != null ? book.talents.Count : 0;
            _talentKeys = new DiegeticButton[count];
            for (var i = 0; i < count; i++)
            {
                var index = i;
                var column = i % 2 == 0 ? 0.1f : -0.1f;
                var row = -0.055f + (i / 2) * 0.056f;
                _talentKeys[i] = WorldUi.Button(_talents, "Talent" + i, "", new Vector3(column, 0.004f, row), () => BuyTalent(index), 0.19f, 0.05f,
                    WorldUi.Small);
            }

            WorldUi.Button(_talents, "TalentsBack", "Назад", new Vector3(0f, 0.004f, 0.118f), () => Show(_main), 0.15f, 0.04f);
            RefreshTalents();
        }

        private int FreeStars()
        {
            var book = runtime.Talents;
            var campaign = runtime.Library != null ? runtime.Library.CampaignCount : 3;
            var spent = 0;
            if (book != null)
                for (var i = 0; i < book.talents.Count; i++)
                    if (SaveService.HasTalent(i)) spent += book.talents[i].cost;
            return SaveService.TotalStars(campaign) - spent;
        }

        private void RefreshTalents()
        {
            var book = runtime.Talents;
            if (book == null || _talentKeys == null) return;
            var free = FreeStars();
            var campaign = runtime.Library != null ? runtime.Library.CampaignCount : 3;
            _starsText.text = $"Звёзды: {free} свободно из {SaveService.TotalStars(campaign)} (до 3 за заставу)";
            for (var i = 0; i < _talentKeys.Length; i++)
            {
                var talent = book.talents[i];
                var owned = SaveService.HasTalent(i);
                _talentKeys[i].SetText(talent.nameRu + (owned ? " — есть" : $" — {talent.cost} зв.") + "\n" + talent.descriptionRu);
                _talentKeys[i].Interactable = !owned && free >= talent.cost;
            }
        }

        private void BuyTalent(int index)
        {
            var book = runtime.Talents;
            if (book == null || SaveService.HasTalent(index) || FreeStars() < book.talents[index].cost) return;
            SaveService.Talents |= 1 << index;
            // Talents shape the session from its start: reload into the talents page.
            s_pageAfterReload = "Talents";
            runtime.GoToMenu();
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
                           (open ? best > 0 ? "\nЗвёзд: " + SaveService.StarsFor(best) + " из 3" : "\nРекорда нет" : "\nЗакрыто");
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
            ShowStars(victory ? SaveService.StarsFor(crystal != null ? crystal.Hp : 0) : 0);
        }

        private Renderer[] _stars;

        // Three gold gems under the result: earned stars glow, the rest stay dull stone.
        private void ShowStars(int earned)
        {
            if (_stars == null)
            {
                _stars = new Renderer[3];
                for (var i = 0; i < 3; i++)
                {
                    var go = new GameObject("Star");
                    go.transform.SetParent(_result, false);
                    go.transform.localPosition = new Vector3((1 - i) * 0.04f, 0.006f, 0.09f);
                    go.transform.localScale = new Vector3(0.022f, 0.016f, 0.022f);
                    go.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
                    go.AddComponent<MeshFilter>().sharedMesh = UiMesh.Gem();
                    _stars[i] = go.AddComponent<MeshRenderer>();
                }
            }

            for (var i = 0; i < 3; i++)
                _stars[i].sharedMaterial = i < earned ? WorldUi.Shared("StarOn", WorldUi.GoldColor, 1.2f, 0.7f)
                    : WorldUi.Shared("StarOff", new Color(0.35f, 0.3f, 0.25f), 0f, 0.2f);
        }

        private void HandleFlow(GameRuntime.Flow flow)
        {
            if (runtime.Context == null) return;
            Build();
            switch (flow)
            {
                case GameRuntime.Flow.Menu:
                    Show(s_pageAfterReload == "Talents" ? _talents : _main);
                    s_pageAfterReload = null;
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
            _talents.gameObject.SetActive(page == _talents);
            if (page == _talents) RefreshTalents();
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
