#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Text;
using RuneDefense.MR;
using RuneDefense.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace RuneDefense.Runtime
{
    /// <summary>
    /// Drives the desktop controls through queued Input System mouse/keyboard events, the same path
    /// real devices take into DesktopHandDriver: board placement click, drag from the shelf onto a
    /// cell, cancel outside the board, Esc cancel, button presses. Logs PASS/FAIL per step.
    /// </summary>
    public sealed class DesktopInputScenario : MonoBehaviour
    {
        public bool Done { get; private set; }
        public int Failures { get; private set; }

        private readonly StringBuilder _log = new StringBuilder(2048);
        private Camera _camera;
        private Mouse _mouse;
        private Keyboard _keyboard;

        public static DesktopInputScenario Launch()
        {
            var go = new GameObject("DesktopInputScenario");
            DontDestroyOnLoad(go);
            return go.AddComponent<DesktopInputScenario>();
        }

        private void Start()
        {
            if (File.Exists(ScenarioRunner.OutputFolder + "/desktop_input.log"))
                File.Delete(ScenarioRunner.OutputFolder + "/desktop_input.log");
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            _mouse = InputSystem.AddDevice<Mouse>("ScenarioMouse");
            _keyboard = InputSystem.AddDevice<Keyboard>("ScenarioKeyboard");
            DesktopHandDriver.MouseOverride = _mouse;
            DesktopHandDriver.KeyboardOverride = _keyboard;
            // Real unlock rules apply; nothing here can win a level, and the tutorial flag is not written.
            GameRuntime.VerificationMode = false;
            OnboardingHints.TestMode = true;

            SurfacePlacer.ForgetPose();
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            yield return null;
            yield return null;

            _camera = GameObject.Find("PreviewCamera").GetComponent<Camera>();
            var surface = FindAnyObjectByType<SurfacePlacer>();
            var runtime = FindAnyObjectByType<GameRuntime>();
            var placer = FindAnyObjectByType<HandPlacer>();

            // 1. Board placement by click on the virtual table.
            yield return MoveMouse(new Vector3(0f, 0.75f, 0.35f), 4);
            Check("ghost visible before click", surface.transform.Find("PlacementGhost").gameObject.activeSelf);
            yield return Click();
            if (!Require("board placed by click", surface.IsPlaced && runtime.Context != null)) yield break;
            yield return null;
            yield return null;
            Check("main menu after placement", runtime.State == GameRuntime.Flow.Menu);
            Capture("menu");
            EyeCapture.Capture(runtime.BoardTransform, ScenarioRunner.OutputFolder + "/eye_menu.png");

            yield return ClickButton("Levels");
            var unlocked = SaveService.UnlockedLevels;
            var lockedOk = true;
            foreach (var button in DiegeticButton.Active)
            {
                if (button == null || !button.name.StartsWith("Level") || button.name == "Levels") continue;
                var index = int.Parse(button.name.Substring(5));
                lockedOk &= button.Interactable == (index < unlocked);
            }
            Check($"level cards follow saved unlocks ({unlocked} open)", lockedOk);
            EyeCapture.Capture(runtime.BoardTransform, ScenarioRunner.OutputFolder + "/eye_levels.png");
            yield return new WaitForSecondsRealtime(0.5f);
            yield return ClickButton("Back");
            Check("Назад returns to the main page", FindButton("Play") != null);
            yield return new WaitForSecondsRealtime(0.5f);
            yield return ClickButton("Play");
            if (!Require("ИГРАТЬ opens the board", runtime.State == GameRuntime.Flow.Playing)) yield break;
            yield return null;
            var hints = FindAnyObjectByType<OnboardingHints>();
            Check("tutorial step 1 (take a figurine)", hints.CurrentStep == 1);
            EyeCapture.Capture(runtime.BoardTransform, ScenarioRunner.OutputFolder + "/eye_tutorial.png");

            var mana0 = runtime.Context.Economy.Mana;
            var units0 = runtime.UnitCount;
            var archer = runtime.Definitions[0];
            ShelfItem shelfArcher = null;
            foreach (var item in FindObjectsByType<ShelfItem>())
                if (item.Definition == archer) shelfArcher = item;

            var cell = runtime.Grid.PlaceableCells[0];
            var cellWorld = runtime.Grid.CellToWorld(cell);

            // 2. Drag from the shelf onto a free cell.
            yield return MoveMouse(shelfArcher.transform.position + runtime.BoardTransform.up * 0.03f, 2);
            yield return Press(true);
            Check("grab archer from shelf", placer.IsHolding && placer.Held == archer);
            Check("tutorial step 2 (place it)", hints.CurrentStep == 2);
            yield return MoveMouse(cellWorld, 4);
            Capture("drag");
            yield return Press(false);
            var units1 = runtime.UnitCount;
            Check($"drop places one unit ({units0}->{units1})", units1 == units0 + 1);
            Check($"mana spent once ({mana0}->{runtime.Context.Economy.Mana})",
                runtime.Context.Economy.Mana == mana0 - archer.manaCost);
            Check("tutorial step 3 (start the wave)", hints.CurrentStep == 3);

            // 3. Release outside the board cancels without spending.
            var mana1 = runtime.Context.Economy.Mana;
            yield return MoveMouse(shelfArcher.transform.position + runtime.BoardTransform.up * 0.03f, 2);
            yield return Press(true);
            yield return MoveMouseScreen(new Vector2(5f, 5f), 3);
            yield return Press(false);
            Check("release outside board cancels", !placer.IsHolding &&
                runtime.UnitCount == units1 && runtime.Context.Economy.Mana == mana1);

            // 4. Esc cancels a carry.
            yield return MoveMouse(shelfArcher.transform.position + runtime.BoardTransform.up * 0.03f, 2);
            yield return Press(true);
            yield return Key(UnityEngine.InputSystem.Key.Escape);
            Check("Esc cancels carry", !placer.IsHolding);
            yield return Press(false);
            Check("no unit after Esc", runtime.UnitCount == units1);

            // 5. Merge: a second archer from the shelf onto the first one.
            var placed = (Gameplay.Combat.Unit)GetOccupant(runtime, cell);
            var mana2 = runtime.Context.Economy.Mana;
            yield return Drag(shelfArcher.transform.position + runtime.BoardTransform.up * 0.03f, cellWorld);
            Check($"shelf drop on same unit merges (level {placed.Level})", placed.Level == 2 &&
                runtime.UnitCount == units1 && runtime.Context.Economy.Mana == mana2 - archer.manaCost);

            // 6. Lift the placed unit and move it to another free cell.
            var target = FindFreeCell(runtime, cell);
            var targetWorld = runtime.Grid.CellToWorld(target);
            yield return Drag(cellWorld + runtime.BoardTransform.up * 0.03f, targetWorld);
            Check("lifted unit moves to a free cell", placed.Cell == target && GetOccupant(runtime, cell) == null &&
                GetOccupant(runtime, target) == placed && !placed.IsCarried);

            // 7. Dropping on the road is refused and the unit returns home.
            var road = FindRoadCell(runtime);
            yield return Drag(targetWorld + runtime.BoardTransform.up * 0.03f, runtime.Grid.CellToWorld(road));
            Check("drop on road returns the unit", placed.Cell == target && GetOccupant(runtime, target) == placed && !placed.IsCarried);
            Capture("after_moves");
            EyeCapture.Capture(runtime.BoardTransform, ScenarioRunner.OutputFolder + "/eye_shelf.png", null, new Vector3(0f, -0.02f, 0.4f));
            EyeCapture.Capture(runtime.BoardTransform, ScenarioRunner.OutputFolder + "/eye_play.png");

            // 8. Buttons: wave and pause.
            yield return ClickButton("Wave");
            Check("ВОЛНА starts the session", runtime.HasStarted);
            Check("tutorial step 4 (rune)", hints.CurrentStep == 4);
            yield return Key(UnityEngine.InputSystem.Key.Digit1);
            Check("key 1 summons an archer into the hand", placer.IsHolding && placer.Held == archer);
            Check("tutorial step 5 (menu)", hints.CurrentStep == 5);
            yield return new WaitForSecondsRealtime(0.5f);
            yield return ClickButton("TutorialSkip");
            Check("tutorial finished by Дальше", hints.CurrentStep == 0);
            yield return Key(UnityEngine.InputSystem.Key.Escape);

            // Slap: right click on the first goblin that walks onto the board.
            var waitFrames = 0;
            while (runtime.Context.Registry.ActiveCount == 0 && waitFrames++ < 600) yield return null;
            var enemy = runtime.Context.Registry.ActiveCount > 0 ? runtime.Context.Registry.Active[0] : null;
            if (enemy != null)
            {
                var manaBefore = runtime.Context.Economy.Mana;
                yield return MoveMouse(enemy.transform.position + runtime.BoardTransform.up * 0.025f, 1);
                _rightButton = true;
                yield return Press(false);
                _rightButton = false;
                yield return Press(false);
                Check($"slap kills a goblin for {runtime.Slap.manaCost} mana", !enemy.IsAlive &&
                    runtime.Context.Economy.Mana <= manaBefore - runtime.Slap.manaCost + 4 + 2);
            }
            else Check("an enemy appeared for the slap test", false);
            yield return ClickButton("Pause");
            Check("ПАУЗА pauses", runtime.IsPaused);
            yield return null;
            Capture("pause");
            EyeCapture.Capture(runtime.BoardTransform, ScenarioRunner.OutputFolder + "/eye_pause.png");
            // Buttons debounce repeated presses for 0.4 s.
            yield return new WaitForSecondsRealtime(0.5f);
            yield return ClickButton("Resume");
            Check("ПРОДОЛЖИТЬ resumes", runtime.State == GameRuntime.Flow.Playing);

            Finish();
        }

        private bool Require(string step, bool ok)
        {
            Check(step, ok);
            if (!ok)
            {
                _log.AppendLine("ABORTED at: " + step);
                Finish();
            }

            return ok;
        }

        private void Finish()
        {
            _log.AppendLine(Failures == 0 ? "RESULT PASS" : $"RESULT FAIL ({Failures})");
            Directory.CreateDirectory(ScenarioRunner.OutputFolder);
            File.WriteAllText(ScenarioRunner.OutputFolder + "/desktop_input.log", _log.ToString());
            Debug.Log("[DesktopInput]\n" + _log);
            GameRuntime.VerificationMode = false;
            OnboardingHints.TestMode = false;
            DesktopHandDriver.MouseOverride = null;
            DesktopHandDriver.KeyboardOverride = null;
            if (_mouse != null) InputSystem.RemoveDevice(_mouse);
            if (_keyboard != null) InputSystem.RemoveDevice(_keyboard);
            Done = true;
        }

        private IEnumerator Drag(Vector3 from, Vector3 to)
        {
            yield return MoveMouse(from, 2);
            yield return Press(true);
            yield return MoveMouse(to, 4);
            yield return Press(false);
        }

        private static MonoBehaviour GetOccupant(GameRuntime runtime, Vector2Int cell)
        {
            return runtime.Grid.TryGetCell(cell, out var data) ? data.occupant : null;
        }

        private static Vector2Int FindFreeCell(GameRuntime runtime, Vector2Int except)
        {
            var cells = runtime.Grid.PlaceableCells;
            for (var i = cells.Count - 1; i >= 0; i--)
                if (cells[i] != except && runtime.Grid.CanPlace(cells[i])) return cells[i];
            return except;
        }

        private static Vector2Int FindRoadCell(GameRuntime runtime)
        {
            var size = runtime.Grid.Size;
            for (var x = 0; x < size; x++)
            for (var y = 0; y < size; y++)
                if (runtime.Grid.TryGetCell(new Vector2Int(x, y), out var data) &&
                    data.state == Gameplay.Core.CellState.Path && data.occupant == null &&
                    new Vector2Int(x, y) != runtime.Context.Level.CenterCell)
                    return new Vector2Int(x, y);
            return Vector2Int.zero;
        }

        private static DiegeticButton FindButton(string name)
        {
            foreach (var button in DiegeticButton.Active)
                if (button != null && button.name == name) return button;
            return null;
        }

        private IEnumerator ClickButton(string name)
        {
            var target = FindButton(name);
            if (target == null)
            {
                Check($"button {name} exists", false);
                yield break;
            }

            yield return MoveMouse(target.transform.position, 2);
            yield return Click();
        }

        private IEnumerator MoveMouse(Vector3 world, int frames)
        {
            var screen = _camera.WorldToScreenPoint(world);
            yield return MoveMouseScreen(new Vector2(screen.x, screen.y), frames);
        }

        private IEnumerator MoveMouseScreen(Vector2 screen, int frames)
        {
            for (var i = 0; i < frames; i++)
            {
                InputSystem.QueueStateEvent(_mouse, new MouseState { position = screen, buttons = _buttons });
                yield return null;
            }

            _position = screen;
        }

        private ushort _buttons;
        private Vector2 _position;

        private bool _rightButton;

        private IEnumerator Press(bool down)
        {
            _buttons = (ushort)((down ? 1 : 0) | (_rightButton ? 2 : 0));
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = _position, buttons = _buttons });
            yield return null;
            yield return null;
        }

        private IEnumerator Click()
        {
            yield return Press(true);
            yield return Press(false);
        }

        private IEnumerator Key(Key key)
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(key));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
        }

        private void Check(string step, bool ok)
        {
            if (!ok) Failures++;
            _log.AppendLine($"{(ok ? "PASS" : "FAIL")} {step}");
        }

        private void Capture(string name)
        {
            var rt = RenderTexture.GetTemporary(1280, 720, 24);
            _camera.targetTexture = rt;
            _camera.Render();
            RenderTexture.active = rt;
            var texture = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            texture.Apply();
            Directory.CreateDirectory(ScenarioRunner.OutputFolder);
            File.WriteAllBytes($"{ScenarioRunner.OutputFolder}/desktop_{name}.png", texture.EncodeToPNG());
            RenderTexture.active = null;
            _camera.targetTexture = null;
            RenderTexture.ReleaseTemporary(rt);
            Destroy(texture);
        }
    }
}
#endif
