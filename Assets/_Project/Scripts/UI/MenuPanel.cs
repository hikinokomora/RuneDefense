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
        private Transform _main, _levels, _talents, _pause, _help, _result;
        private TextMesh _resultTitle, _resultReason, _resultStats, _resultExtra;
        private DiegeticButton _next, _reset;
        private float _resetArmedUntil;
        private bool _built;
        private SurfacePlacer _adjusting;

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
            if (_adjusting != null && _adjusting.IsPlaced)
            {
                _adjusting = null;
                HandleFlow(runtime.State);
            }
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
            _help = Page("Help");
            BuildHelp();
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
            WorldUi.Button(_main, "Play", SaveService.TutorialDone ? "ИГРАТЬ" : "ИГРАТЬ С ПОДСКАЗКАМИ", new Vector3(0f, 0.004f, -0.048f), runtime.Play, 0.3f, 0.05f, WorldUi.Large);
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

        private static readonly string[][] HelpPages =
        {
            new[] { "Цель и мана", "Не пустите врагов к кристаллу.", "Каждый прорыв отнимает здоровье.",
                "Поставьте бойца у дороги и жмите «Волна».", "Бойцы атакуют сами. Мана слева", "пополняется и тратится на покупки." },
            new[] { "Как взять бойца", "Сведите большой и указательный пальцы", "у фигурки на полке. Это щипок.",
                "Перенесите её, не разжимая пальцев.", "Зелёный цвет — отпускайте.", "Красный — выберите другую клетку." },
            new[] { "Удар пальцем", "Свободным указательным пальцем", "коснитесь врага и уберите руку.",
                "Щипок не нужен. Удар тратит ману.", "Мелких врагов можно убить сразу.", "Крупным удар наносит урон." },
            new[] { "Руны правой рукой", "Сделайте щипок высоко над полем.", "Нарисуйте знак и отпустите пальцы.",
                "Треугольник — лучник, круг — дух.", "Молния — тотем, квадрат — голем.", "Снова сделайте щипок над клеткой." },
            new[] { "Улучшения", "Перенесите копию на такого же бойца.", "Уровни сложатся до третьего.",
                "Можно сочетать и разных бойцов.", "Лучник и дух дают ледяного стрелка.", "Голем и тотем дают магмового голема." },
            new[] { "Заклинания", "Со второй заставы ищите сферы.", "Захватите сферу щипком и перенесите",
                "к врагам. Круг покажет зону действия.", "Разожмите пальцы для заклинания.", "Для повтора нужны время и мана." },
            new[] { "Другие способы управления", "Контроллером наведите луч на цель.", "Курок — взять, отпустить — поставить.",
                "Коснитесь врага концом контроллера.", "На ПК перетащите левой кнопкой мыши.", "Правая — удар, P — пауза, Esc — отмена." }
        };

        private readonly TextMesh[] _helpLines = new TextMesh[5];
        private TextMesh _helpTitle;
        private int _helpIndex;

        private void BuildHelp()
        {
            _helpTitle = WorldUi.Label(_help, "", new Vector3(0f, .002f, -.115f), WorldUi.Large,
                TextAnchor.MiddleCenter, WorldUi.AccentText);
            WorldUi.Divider(_help, new Vector3(0f, .001f, -.091f), .28f);
            for (var i = 0; i < _helpLines.Length; i++)
                _helpLines[i] = WorldUi.Label(_help, "", new Vector3(0f, .002f, -.066f + i * .031f), WorldUi.Medium);
            _helpTitle.transform.localScale = Vector3.one * 1.45f;
            foreach (var line in _helpLines) line.transform.localScale = Vector3.one * 1.6f;
            WorldUi.Button(_help, "HelpPrev", "Назад", new Vector3(.126f, .004f, .111f), () => ReadHelp(_helpIndex - 1), .11f, .04f);
            WorldUi.Button(_help, "HelpBack", "К паузе", new Vector3(0f, .004f, .111f), () => Show(_pause), .11f, .04f);
            WorldUi.Button(_help, "HelpNext", "Далее", new Vector3(-.126f, .004f, .111f), () => ReadHelp(_helpIndex + 1), .11f, .04f);
        }

        private void ReadHelp(int index)
        {
            _helpIndex = (index + HelpPages.Length) % HelpPages.Length;
            var page = HelpPages[_helpIndex];
            _helpTitle.text = $"{_helpIndex + 1} / {HelpPages.Length}    •    {page[0]}";
            for (var i = 0; i < _helpLines.Length; i++) _helpLines[i].text = page[i + 1];
            Show(_help);
        }

        private void BuildPause()
        {
            WorldUi.Label(_pause, "Пауза", new Vector3(0f, 0.001f, -0.11f), WorldUi.Title, TextAnchor.MiddleCenter, WorldUi.AccentText);
            WorldUi.Divider(_pause, new Vector3(0f, 0.0005f, -0.094f), 0.14f);
            WorldUi.Button(_pause, "Resume", "ПРОДОЛЖИТЬ", new Vector3(0f, 0.004f, -0.05f), runtime.TogglePause, 0.3f, 0.05f, WorldUi.Large);
            WorldUi.Button(_pause, "Restart", "Заново", new Vector3(Left, 0.004f, 0.015f), () => runtime.RestartLevel(runtime.LevelIndex), 0.15f, 0.045f);
            WorldUi.Button(_pause, "Menu", "В меню", new Vector3(Right, 0.004f, 0.015f), runtime.GoToMenu, 0.15f, 0.045f);
            WorldUi.Button(_pause, "Replace", "Сдвинуть поле", new Vector3(Left, .004f, .065f), ReplaceBoard, .15f, .043f, WorldUi.Small);
            WorldUi.Label(_pause, "Для выбора коснитесь кнопки или наведите луч и нажмите курок.",
                new Vector3(0f, .002f, .115f), WorldUi.Medium);
            WorldUi.Button(_pause, "Help", "Как играть", new Vector3(Right, .004f, .065f), () => ReadHelp(0), .15f, .043f);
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
            _help.gameObject.SetActive(page == _help);
            _result.gameObject.SetActive(page == _result);
        }

        private void StartTutorial()
        {
            SaveService.TutorialDone = false;
            runtime.Play();
        }

        private void ReplaceBoard()
        {
            var surface = FindAnyObjectByType<SurfacePlacer>();
            if (surface == null) return;
            surface.BeginAdjustment();
            if (!surface.Repositioning) return;
            _adjusting = surface;
            Show(null);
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
