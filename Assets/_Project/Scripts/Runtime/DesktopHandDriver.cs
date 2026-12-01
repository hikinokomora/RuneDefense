using RuneDefense.MR;
using RuneDefense.MR.Gestures;
using RuneDefense.Presentation;
using RuneDefense.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RuneDefense.Runtime
{
    /// <summary>
    /// Mouse and keyboard stand-in for hands in the desktop editor: aims and confirms the board,
    /// presses buttons, carries figurines (press, drag, release) and fakes runes with keys 1-4.
    /// Disabled on the headset.
    /// </summary>
    public sealed class DesktopHandDriver : MonoBehaviour
    {
        [SerializeField] private Camera targetCamera;
        [SerializeField] private BoardView boardView;
        [SerializeField] private HandPlacer placer;
        [SerializeField] private RuneSummonGesture gesture;
        [SerializeField] private GameRuntime runtime;
        [SerializeField] private SurfacePlacer surface;
        private bool _dragging;

        /// <summary>Scripted tests feed their own virtual devices so a person using the PC cannot interfere.</summary>
        public static Mouse MouseOverride { get; set; }
        public static Keyboard KeyboardOverride { get; set; }

        private void Awake()
        {
            if (Application.platform == RuntimePlatform.Android)
            {
                enabled = false;
                return;
            }

            // Keeps play mode running while the editor window is not focused.
            Application.runInBackground = true;
        }

        private void Update()
        {
            if (runtime == null || targetCamera == null || boardView == null) return;
            var mouse = MouseOverride ?? Mouse.current;
            var keys = KeyboardOverride ?? Keyboard.current;
            var ray = mouse != null ? targetCamera.ScreenPointToRay(mouse.position.ReadValue()) : default;

            if (surface != null && surface.RequiresPlacement && !surface.IsPlaced)
            {
                if (mouse != null) surface.AimWithRay(ray);
                if ((mouse != null && mouse.leftButton.wasPressedThisFrame) ||
                    (keys != null && keys.enterKey.wasPressedThisFrame))
                    surface.Confirm();
                return;
            }

            if (keys != null)
            {
                if (keys.digit1Key.wasPressedThisFrame) placer.SummonByRune(RuneTemplates.Archer);
                if (keys.digit2Key.wasPressedThisFrame) placer.SummonByRune(RuneTemplates.Frost);
                if (keys.digit3Key.wasPressedThisFrame) placer.SummonByRune(RuneTemplates.Fire);
                if (keys.digit4Key.wasPressedThisFrame) placer.SummonByRune(RuneTemplates.Golem);
                if (keys.escapeKey.wasPressedThisFrame) { placer.CancelHold(); _dragging = false; }
                if (keys.spaceKey.wasPressedThisFrame) runtime.BeginWaves();
                if (keys.pKey.wasPressedThisFrame) runtime.TogglePause();
                if (keys.rKey.wasPressedThisFrame) runtime.RestartLevel(runtime.LevelIndex);
            }

            if (mouse == null) return;
            var hovered = DiegeticButton.Raycast(ray);
            if (hovered != null) hovered.Hover();
            if (mouse.leftButton.wasPressedThisFrame && hovered != null) { hovered.Press(); return; }
            // Same plane HandPlacer projects the fingertip onto, so the drop cell is under the cursor.
            var plane = new Plane(boardView.transform.up, boardView.transform.TransformPoint(HandPlacer.SurfaceLocalPoint));
            bool hit = plane.Raycast(ray, out float distance);
            Vector3 point = hit ? ray.GetPoint(distance) : Vector3.zero;
            if (mouse.leftButton.wasPressedThisFrame && placer.PointerGrab(ray)) _dragging = true;
            if (_dragging && !placer.IsHolding) _dragging = false;
            if (_dragging && hit) placer.PointerMove(point);
            if (mouse.leftButton.wasReleasedThisFrame && _dragging)
            {
                _dragging = false;
                if (hit) placer.PointerUp(point); else placer.CancelHold();
            }

            // Keys 1-4 put a figurine "in hand"; it follows the cursor until the next click.
            if (!_dragging && placer.IsHolding && placer.Owner < 0)
            {
                if (hit) placer.PointerMove(point);
                if (mouse.leftButton.wasPressedThisFrame) { if (hit) placer.PointerUp(point); else placer.CancelHold(); }
            }
        }
    }
}
