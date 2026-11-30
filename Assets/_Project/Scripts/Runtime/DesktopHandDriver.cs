using RuneDefense.MR;
using RuneDefense.MR.Gestures;
using RuneDefense.Presentation;
using RuneDefense.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RuneDefense.Runtime
{
    public sealed class DesktopHandDriver : MonoBehaviour
    {
        [SerializeField] private Camera targetCamera;
        [SerializeField] private BoardView boardView;
        [SerializeField] private HandPlacer placer;
        [SerializeField] private RuneSummonGesture gesture;
        [SerializeField] private GameRuntime runtime;
        private bool _dragging;
        private void Awake() { if (Application.platform == RuntimePlatform.Android) enabled = false; }
        private void Update()
        {
            if (runtime == null || targetCamera == null || boardView == null) return;
            var keys = Keyboard.current;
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
            var mouse = Mouse.current;
            if (mouse == null) return;
            Ray ray = targetCamera.ScreenPointToRay(mouse.position.ReadValue());
            if (mouse.leftButton.wasPressedThisFrame && DiegeticButton.TryPressRay(ray)) return;
            var plane = new Plane(boardView.transform.up, boardView.transform.position + boardView.transform.up * 0.08f);
            bool hit = plane.Raycast(ray, out float distance);
            Vector3 point = hit ? ray.GetPoint(distance) : Vector3.zero;
            if (mouse.leftButton.wasPressedThisFrame && hit) { _dragging = true; placer.DesktopPinchDown(point); }
            if (_dragging && hit) placer.DesktopPinchMove(point);
            if (mouse.leftButton.wasReleasedThisFrame && _dragging)
            {
                _dragging = false;
                if (hit) placer.DesktopPinchUp(point); else placer.CancelHold();
            }
        }
    }
}
