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
            var mouse = Mouse.current;
            var keys = Keyboard.current;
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
            if (mouse.leftButton.wasPressedThisFrame && DiegeticButton.TryPressRay(ray)) return;
            // Same plane HandPlacer projects the fingertip onto, so the drop cell is under the cursor.
            var plane = new Plane(boardView.transform.up, boardView.transform.TransformPoint(HandPlacer.SurfaceLocalPoint));
            bool hit = plane.Raycast(ray, out float distance);
            Vector3 point = hit ? ray.GetPoint(distance) : Vector3.zero;
            if (mouse.leftButton.wasPressedThisFrame && placer.DesktopGrab(ray)) _dragging = true;
            if (_dragging && hit) placer.DesktopPinchMove(point);
            if (mouse.leftButton.wasReleasedThisFrame && _dragging)
            {
                _dragging = false;
                if (hit) placer.DesktopPinchUp(point); else placer.CancelHold();
            }
        }
    }
}
