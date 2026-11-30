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

        public static DesktopInputScenario Launch()
        {
            var go = new GameObject("DesktopInputScenario");
            DontDestroyOnLoad(go);
            return go.AddComponent<DesktopInputScenario>();
        }

        private void Start() => StartCoroutine(Run());

        private IEnumerator Run()
        {
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            GameRuntime.VerificationMode = true;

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
            Check("board placed by click", surface.IsPlaced && runtime.Context != null);
            yield return null;

            var mana0 = runtime.Context.Economy.Mana;
            var units0 = runtime.transform.Find("Units").childCount;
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
            yield return MoveMouse(cellWorld, 4);
            Capture("drag");
            yield return Press(false);
            var units1 = runtime.transform.Find("Units").childCount;
            Check($"drop places one unit ({units0}->{units1})", units1 == units0 + 1);
            Check($"mana spent once ({mana0}->{runtime.Context.Economy.Mana})",
                runtime.Context.Economy.Mana == mana0 - archer.manaCost);

            // 3. Release outside the board cancels without spending.
            var mana1 = runtime.Context.Economy.Mana;
            yield return MoveMouse(shelfArcher.transform.position + runtime.BoardTransform.up * 0.03f, 2);
            yield return Press(true);
            yield return MoveMouseScreen(new Vector2(5f, 5f), 3);
            yield return Press(false);
            Check("release outside board cancels", !placer.IsHolding &&
                runtime.transform.Find("Units").childCount == units1 && runtime.Context.Economy.Mana == mana1);

            // 4. Esc cancels a carry.
            yield return MoveMouse(shelfArcher.transform.position + runtime.BoardTransform.up * 0.03f, 2);
            yield return Press(true);
            yield return Key(UnityEngine.InputSystem.Key.Escape);
            Check("Esc cancels carry", !placer.IsHolding);
            yield return Press(false);
            Check("no unit after Esc", runtime.transform.Find("Units").childCount == units1);

            // 5. Buttons: wave and pause.
            yield return ClickButton("Wave");
            Check("ВОЛНА starts the session", runtime.HasStarted);
            yield return ClickButton("Pause");
            Check("ПАУЗА pauses", runtime.IsPaused);
            // Buttons debounce repeated presses for 0.4 s.
            yield return new WaitForSecondsRealtime(0.5f);
            yield return ClickButton("Pause");
            Check("ПАУЗА resumes", !runtime.IsPaused);

            _log.AppendLine(Failures == 0 ? "RESULT PASS" : $"RESULT FAIL ({Failures})");
            Directory.CreateDirectory(ScenarioRunner.OutputFolder);
            File.WriteAllText(ScenarioRunner.OutputFolder + "/desktop_input.log", _log.ToString());
            Debug.Log("[DesktopInput]\n" + _log);
            GameRuntime.VerificationMode = false;
            Done = true;
        }

        private IEnumerator ClickButton(string name)
        {
            DiegeticButton target = null;
            foreach (var button in DiegeticButton.Active)
                if (button != null && button.name == name) target = button;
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
                InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = screen, buttons = _buttons });
                yield return null;
            }

            _position = screen;
        }

        private ushort _buttons;
        private Vector2 _position;

        private IEnumerator Press(bool down)
        {
            _buttons = (ushort)(down ? 1 : 0);
            InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = _position, buttons = _buttons });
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
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(key));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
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
