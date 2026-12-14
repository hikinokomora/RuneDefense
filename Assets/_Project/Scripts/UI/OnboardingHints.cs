using System.Collections.Generic;
using RuneDefense.Gameplay.Combat;
using RuneDefense.MR;
using RuneDefense.Presentation;
using RuneDefense.Runtime;
using UnityEngine;

namespace RuneDefense.UI
{
    /// <summary>First match coaching. Gameplay events advance the lesson, never a reading timer.</summary>
    public sealed class OnboardingHints : MonoBehaviour
    {
        private enum Step { Off, Grab, Place, Wave, Slap, Rune, RunePlace, Merge, Spell, Menu }
        private enum InputMode { Hands, Touch, Desktop }

        [SerializeField] private GameRuntime runtime;
        [SerializeField] private HandPlacer placer;
        [SerializeField] private BoardView boardView;
        [SerializeField] private DiegeticHud hud;
        [SerializeField] private float pulseSpeed = 3f;
        [SerializeField] private Color pulseColor = new Color(1f, .85f, .35f);

        private readonly List<Vector2Int> _free = new List<Vector2Int>(49);
        private Step _step;
        private InputMode _mode;
        private Transform _plaque, _marker;
        private TextMesh _title, _action, _detail, _footer;
        private DiegeticButton _skip;
        private GhostHand _ghost;
        private SpellCaster _caster;
        private ShelfItem _pick;
        private Enemy _enemy;
        private bool _hooked, _finished, _visible, _retry, _spellHeld;
        private bool _needsMana;
        private Vector3 _target;
        private bool _mark;
        private string _hitCost;
        private int _price;
        private int _lastMana = -1;
        private string _lastHint;
        private bool Hands => _mode == InputMode.Hands;
        private bool Desktop => _mode == InputMode.Desktop;
        private bool Holding => placer.IsHolding || (placer.Left != null && placer.Left.IsHolding);
        private bool HoldingSpell => placer.IsHoldingSpell || (placer.Left != null && placer.Left.IsHoldingSpell);
        public bool IsActive => _step != Step.Off;
        public int CurrentStep => (int)_step;
        public bool GhostVisible => _ghost != null && _ghost.IsShowing;
        public static bool TestMode { get; set; }

        private static InputMode CurrentInput()
        {
            if (Application.platform != RuntimePlatform.Android) return InputMode.Desktop;
            return (OVRInput.GetActiveController() & OVRInput.Controller.Touch) != 0 ? InputMode.Touch : InputMode.Hands;
        }

        private void Update()
        {
            if (runtime == null || runtime.Context == null || _finished) return;
            if (!_hooked) Hook();
            if (!IsActive)
            {
                if (!runtime.CanInteract) return;
                if (TestMode || (!GameRuntime.VerificationMode && !SaveService.TutorialDone))
                    Go(runtime.HasStarted ? Step.Slap : runtime.UnitCount > 0 ? Step.Wave : Holding ? Step.Place : Step.Grab);
                else if (!GameRuntime.VerificationMode) _finished = true;
                return;
            }
            if (runtime.IsGameOver) { Finish(runtime.HasStarted); return; }
            if (!runtime.CanInteract)
            {
                if (_visible) SetVisible(false);
                return;
            }
            if (!_visible || _mode != CurrentInput()) Go(_step);
            if (runtime.HasStarted && (_step == Step.Grab || _step == Step.Place || _step == Step.Wave)) Go(Step.Slap);
            if (_step == Step.Grab && Holding) Go(Step.Place);
            if (_step == Step.Place && !Holding)
            {
                _retry = runtime.UnitCount == 0;
                Go(_retry ? Step.Grab : Step.Wave);
            }
            if (_step == Step.RunePlace && !Holding)
            {
                _retry = true;
                Go(Step.Rune);
            }
            if (_step == Step.Spell && _spellHeld != HoldingSpell) Go(Step.Spell);
            if (_step == Step.Slap) TrackEnemy();
            if (_step == Step.Merge && _mark && Holding) { _ghost.Hide(); _mark = false; }
            if (_step == Step.Merge && !Holding && _pick != null && !_mark) Go(Step.Merge);
            if (_mark)
            {
                var size = runtime.BoardTransform.lossyScale.x;
                var bob = Mathf.Sin(Time.unscaledTime * pulseSpeed);
                _marker.position = _target + Vector3.up * ((.006f + bob * .002f) * size);
                _marker.localScale = Vector3.one * (.071f + bob * .006f);
            }
            if (_marker.gameObject.activeSelf != _mark) _marker.gameObject.SetActive(_mark);
            if (runtime.Context.Economy.Mana != _lastMana) RefreshMana();
        }

        private void Hook()
        {
            _hooked = true;
            _caster = runtime.GetComponent<SpellCaster>();
            placer.GrabStarted += OnGrab;
            placer.RuneSummoned += OnRune;
            runtime.UnitPlaced += OnPlaced;
            runtime.UnitMerged += OnMerged;
            runtime.UnitFused += OnPlaced;
            runtime.Slapped += OnSlapped;
            if (_caster != null) _caster.Cast += OnCast;
            var hand = new GameObject("GhostHand");
            hand.transform.SetParent(transform, false);
            _ghost = hand.AddComponent<GhostHand>();
            _plaque = WorldUi.Plaque(transform, "TutorialPlaque", new Vector3(0f, .274f, -.36f),
                new Vector2(.63f, .166f), 76f, pulseColor);
            _title = WorldUi.Label(_plaque, "", new Vector3(0f, .002f, -.058f), WorldUi.Medium,
                TextAnchor.MiddleCenter, WorldUi.AccentText);
            WorldUi.Divider(_plaque, new Vector3(0f, .001f, -.039f), .38f);
            _action = WorldUi.Label(_plaque, "", new Vector3(0f, .002f, -.015f), WorldUi.Large);
            _detail = WorldUi.Label(_plaque, "", new Vector3(0f, .002f, .017f), WorldUi.Medium);
            _footer = WorldUi.Label(_plaque, "", new Vector3(0f, .002f, .052f), WorldUi.Medium,
                TextAnchor.MiddleCenter, WorldUi.ManaInk);
            _title.transform.localScale = Vector3.one * 1.55f;
            _action.transform.localScale = Vector3.one * 1.75f;
            _detail.transform.localScale = _footer.transform.localScale = Vector3.one * 1.7f;
            _skip = WorldUi.Button(transform, "TutorialSkip", "Пропустить", new Vector3(DiegeticHud.RightX, .006f, .213f),
                Advance, .126f, .052f, WorldUi.Medium);
            _marker = new GameObject("TutorialTarget").transform;
            _marker.SetParent(transform, false);
            _marker.gameObject.AddComponent<MeshFilter>().sharedMesh = UiMesh.Circle(.105f);
            var ring = _marker.gameObject.AddComponent<MeshRenderer>();
            ring.sharedMaterial = WorldUi.Shared("TutorialTarget", pulseColor, 1.1f);
            ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ring.receiveShadows = false;
            _hitCost = $"Удар стоит {runtime.Slap.manaCost} маны  •  Повтор через {runtime.Slap.cooldownSeconds:0.#} с";
            SetVisible(false);
        }

        private void OnDestroy()
        {
            if (!_hooked) return;
            if (placer != null)
            {
                placer.GrabStarted -= OnGrab;
                placer.RuneSummoned -= OnRune;
            }
            if (runtime != null)
            {
                runtime.UnitPlaced -= OnPlaced;
                runtime.UnitMerged -= OnMerged;
                runtime.UnitFused -= OnPlaced;
                runtime.Slapped -= OnSlapped;
            }
            if (_caster != null) _caster.Cast -= OnCast;
        }

        private void OnGrab(Gameplay.Data.UnitDefinition unit)
        {
            if (_step == Step.Grab) { _retry = false; Go(Step.Place); }
        }

        private void OnPlaced(Unit unit)
        {
            if (_step == Step.Grab || _step == Step.Place) Go(Step.Wave);
            else if (_step == Step.RunePlace) Go(Step.Merge);
        }

        private void OnMerged(Unit unit)
        {
            if (_step == Step.Merge || _step == Step.RunePlace) Go(Step.Spell);
            else OnPlaced(unit);
        }

        private void OnRune(string rune)
        {
            if (_step == Step.Rune) { _retry = false; Go(Step.RunePlace); }
        }

        private void OnSlapped(Vector3 point, bool killed)
        {
            if (_step != Step.Slap) return;
            runtime.Notify(killed ? "Попадание! Враг повержен" : "Попадание! Враг ранен");
            Go(Step.Rune);
        }

        private void OnCast(Gameplay.Data.SpellDefinition spell, Vector3 point)
        {
            if (_step == Step.Spell) Go(Step.Menu);
        }

        private void SetVisible(bool visible)
        {
            _visible = visible;
            _plaque.gameObject.SetActive(visible);
            _skip.gameObject.SetActive(visible);
            _marker.gameObject.SetActive(visible && _mark);
            _ghost.SetVisible(visible);
            if (hud.WaveKey != null) hud.WaveKey.SetPulse(visible && _step == Step.Wave);
            if (hud.PauseKey != null) hud.PauseKey.SetPulse(visible && _step == Step.Menu);
        }

        private void Advance()
        {
            switch (_step)
            {
                case Step.Slap: Go(Step.Rune); break;
                case Step.Rune:
                case Step.RunePlace: Go(Step.Merge); break;
                case Step.Merge: Go(Step.Spell); break;
                case Step.Spell: Go(Step.Menu); break;
                default: Finish(true); break;
            }
        }

        public void Dismiss() => Finish(true);

        private void Finish(bool completed)
        {
            if (!_hooked) return;
            runtime.RequireOpeningUnit = false;
            _step = Step.Off;
            _finished = true;
            if (completed && !TestMode) SaveService.TutorialDone = true;
            _ghost.Hide();
            boardView.SetGuide(null);
            SetVisible(false);
        }

        private void Guide(string title, string action, string detail, string footer)
        {
            _title.text = title;
            _action.text = action;
            _detail.text = detail;
            _lastHint = footer;
            _footer.text = footer;
        }

        private void Go(Step step)
        {
            _mode = CurrentInput();
            if (step == Step.Rune && _mode == InputMode.Touch) step = Step.Merge;
            _step = step;
            runtime.RequireOpeningUnit = step == Step.Grab || step == Step.Place;
            _pick = null;
            _enemy = null;
            _mark = false;
            _lastMana = -1;
            _needsMana = false;
            _price = 0;
            _ghost.Hide();
            _skip.SetText(step == Step.Menu ? "Готово" : runtime.HasStarted ? "Дальше" : "Пропустить");
            _skip.SetPulse(step == Step.Menu);
            _free.Clear();
            if (step == Step.Place || step == Step.RunePlace)
            {
                foreach (var cell in runtime.Grid.PlaceableCells)
                    if (runtime.Grid.CanPlace(cell)) _free.Add(cell);
            }
            boardView.SetGuide(_free.Count > 0 ? _free : null);
            switch (step)
            {
                case Step.Grab:
                    ShowGrab();
                    break;
                case Step.Place:
                    Guide("2 / 3    •    ПЕРВЫЙ ЗАЩИТНИК",
                        Hands ? "Не разжимая пальцев, перенесите фигурку" : "Перетащите фигурку к дороге",
                        Hands ? "Над зелёной клеткой разожмите пальцы." : Desktop ? "Отпустите левую кнопку над зелёной клеткой." : "Отпустите курок над зелёной клеткой.",
                        "Круг показывает дальность атаки. На дороге ставить нельзя.");
                    break;
                case Step.Wave:
                    Guide("3 / 3    •    ЗАЩИТНИК НА МЕСТЕ",
                        Hands ? "Коснитесь «ВОЛНА» указательным пальцем" : Desktop ? "Нажмите «ВОЛНА» справа" : "Наведите луч на «ВОЛНА» и нажмите курок",
                        "Враги идут по стрелкам. Защитники атакуют сами.",
                        "Мана слева пополняется в бою. На неё покупают фигурки.");
                    if (Hands && hud.WaveKey != null) _ghost.ShowTouch(hud.WaveKey.transform, Vector3.zero);
                    break;
                case Step.Slap:
                    _price = runtime.Slap.manaCost;
                    Guide("БОЙ    •    УДАР ПО ВРАГУ",
                        Hands ? "Коснитесь врага кончиком указательного пальца" :
                        Desktop ? "Нажмите на врага правой кнопкой мыши" : "Коснитесь врага кончиком контроллера",
                        Hands ? "Цельтесь в туловище без щипка. Сразу уберите палец." : "Мелкий враг погибнет, крупный получит урон.",
                        _hitCost);
                    break;
                case Step.Rune:
                    foreach (var item in placer.ShelfItems)
                        if (item != null && item.RuneName == "archer") _price = item.Definition.manaCost;
                    Guide("МАГИЯ    •    ВЫЗОВ ЛУЧНИКА",
                        Desktop ? "Нажмите 1, чтобы призвать лучника" : "Правой рукой нарисуйте треугольник в воздухе",
                        Desktop ? "Призванная фигурка следует за мышью." : "Начните щипок на 20 см выше поля. Замкните контур и отпустите.",
                        _retry ? "Попробуйте ещё раз или нажмите «Дальше» справа." : "Можно пропустить любой приём кнопкой «Дальше» справа.");
                    if (Hands) _ghost.ShowRune(runtime.BoardTransform.position + Vector3.up * .32f + runtime.BoardTransform.forward * .12f);
                    break;
                case Step.RunePlace:
                    if (placer.Held != null) _price = placer.Held.manaCost;
                    Guide("МАГИЯ    •    РУНА РАСПОЗНАНА",
                        Desktop ? "Щёлкните по зелёной клетке" : "Наведите руку на свободную клетку",
                        Hands ? "Ещё раз сожмите и разожмите пальцы, чтобы поставить бойца." : "Установка стоит столько же, сколько на полке.",
                        "Руна заменяет захват с полки. Цена остаётся прежней.");
                    break;
                case Step.Merge:
                    ShowMerge();
                    break;
                case Step.Spell:
                    ShowSpell();
                    break;
                case Step.Menu:
                    Guide("ОБУЧЕНИЕ    •    САМОСТОЯТЕЛЬНАЯ ИГРА",
                        runtime.Context.Waves.IsEndless ? "Продержитесь как можно дольше" : "Защитите кристалл до конца последней волны",
                        "В паузе есть справка. Там же можно переставить поле.",
                        "Нажмите «Готово» справа, чтобы убрать подсказки.");
                    break;
            }
            SetVisible(true);
            RefreshMana();
        }

        private void ShowGrab()
        {
            foreach (var item in placer.ShelfItems)
            {
                if (item == null || item.Definition == null || !runtime.IsUnitUnlocked(item.Definition)) continue;
                if (_pick == null || item.Definition.manaCost < _pick.Definition.manaCost) _pick = item;
                if (item.RuneName == "archer" && runtime.CanAfford(item.Definition)) { _pick = item; break; }
            }
            if (_pick == null) { Finish(false); return; }
            _price = _pick.Definition.manaCost;
            Guide("1 / 3    •    ЗАЩИТИТЕ КРИСТАЛЛ",
                Hands ? "Сомкните большой и указательный пальцы" : Desktop ? "Зажмите левую кнопку на фигурке" : "Наведите луч на фигурку и зажмите курок",
                _retry ? "Фигурка вернулась. Возьмите её снова за основание." :
                Hands ? "Сделайте этот щипок на фигурке в золотом кольце." : "Возьмите фигурку в золотом кольце.",
                $"Враги идут к центру. {_pick.Definition.displayNameRu} стоит {_price} маны.");
            _target = _pick.transform.position;
            _mark = true;
            var best = float.MaxValue;
            var drop = _target;
            foreach (var cell in runtime.Grid.PlaceableCells)
            {
                if (!runtime.Grid.CanPlace(cell)) continue;
                var point = runtime.Grid.CellToWorld(cell);
                var distance = (point - _target).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                drop = point;
            }
            if (Hands) DemonstrateDrag(_target, drop);
        }

        private void DemonstrateDrag(Vector3 start, Vector3 end)
        {
            var height = Vector3.up * (.04f * runtime.BoardTransform.lossyScale.x);
            _ghost.ShowGrab(start + height, end + height);
        }

        private void ShowMerge()
        {
            foreach (var unit in runtime.Units)
            {
                if (!unit.IsActive || unit.IsCarried || unit.Level >= UnitStats.MaxLevel) continue;
                foreach (var item in placer.ShelfItems)
                {
                    if (item == null || item.Definition != unit.Definition) continue;
                    if (_pick != null && item.Definition.manaCost >= _price) continue;
                    _pick = item;
                    _price = item.Definition.manaCost;
                    _target = unit.transform.position;
                    _mark = true;
                }
            }
            Guide("УЛУЧШЕНИЕ    •    СЛОЖИТЕ УРОВНИ",
                "Поставьте копию на такого же защитника",
                _pick == null ? "Два бойца первого уровня дадут одного второго." :
                $"С полки в кольцо на поле • {_pick.Definition.displayNameRu} • {_price} маны.",
                "Предел — третий уровень. Можно нажать «Дальше».");
            if (_mark && Hands && !Holding) DemonstrateDrag(_pick.transform.position, _target);
        }

        private void ShowSpell()
        {
            _spellHeld = HoldingSpell;
            var spell = placer.HeldSpell ?? placer.Left?.HeldSpell;
            if (!_spellHeld && _caster != null && placer.SpellOrbs != null)
            {
                foreach (var orb in placer.SpellOrbs)
                {
                    if (orb == null || orb.Spell == null || !_caster.IsOpen(orb.Spell)) continue;
                    spell = orb.Spell;
                    _mark = true;
                    _target = orb.GrabPoint;
                    if (Hands) _ghost.ShowTouch(orb.transform, _target - orb.transform.position);
                    break;
                }
            }
            if (spell == null || _caster == null)
            {
                Guide("ЗАКЛИНАНИЯ    •    СФЕРЫ",
                    "Магические сферы откроются на второй заставе",
                    "Захватите сферу и отпустите её над группой врагов.",
                    "Сейчас нажмите «Дальше» справа.");
                return;
            }
            _price = _caster.Cost(spell);
            Guide($"ЗАКЛИНАНИЯ    •    {spell.displayNameRu}    •    {_price} маны",
                _spellHeld ? "Отпустите сферу над группой врагов" :
                Hands ? "Возьмите отмеченную сферу щипком" : Desktop ? "Зажмите левую кнопку на сфере" : "Наведите луч на сферу и зажмите курок",
                "Круг показывает область действия заклинания.",
                $"Повтор через {spell.cooldownSeconds:0.#} с. Можно нажать «Дальше».");
        }

        private void TrackEnemy()
        {
            if (_mark && _enemy != null && _enemy.IsAlive && !Holding && !HoldingSpell)
            {
                _target = _enemy.transform.position;
                return;
            }
            if (_mark) _ghost.Hide();
            _mark = false;
            _enemy = null;
            if (Holding || HoldingSpell) return;
            var nearest = float.MaxValue;
            var front = runtime.BoardTransform.TransformPoint(Vector3.forward * .4f);
            foreach (var enemy in runtime.Context.Registry.Active)
            {
                if (!enemy.IsAlive) continue;
                var distance = (enemy.transform.position - front).sqrMagnitude;
                if (distance >= nearest) continue;
                nearest = distance;
                _enemy = enemy;
            }
            if (_enemy == null)
            {
                if (_lastHint == _hitCost)
                {
                    _lastHint = "Ждите врага в кольце или нажмите «Дальше» справа.";
                    if (!_needsMana) _footer.text = _lastHint;
                }
                return;
            }
            _lastHint = _hitCost;
            if (!_needsMana) _footer.text = _hitCost;
            _target = _enemy.transform.position;
            _mark = true;
            if (Hands) _ghost.ShowTouch(_enemy.transform, Vector3.up * (.02f * runtime.BoardTransform.lossyScale.x));
        }

        private void RefreshMana()
        {
            _lastMana = runtime.Context.Economy.Mana;
            var shortfall = _lastMana < _price;
            if (shortfall == _needsMana) return;
            _needsMana = shortfall;
            _footer.text = !shortfall ? _lastHint : runtime.HasStarted
                ? $"Нужно {_price} маны. Подождите или нажмите «Дальше»."
                : "Не хватает маны. Выберите более дешёвую фигурку.";
        }
    }
}
