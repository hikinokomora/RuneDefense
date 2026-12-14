using RuneDefense.Runtime;
using RuneDefense.UI;
using UnityEngine;

namespace RuneDefense.MR
{
    /// <summary>
    /// Touch controller fallback with the same rules as hands: a ray from the controller, trigger acts as
    /// a pinch (place the board, press keys, carry figurines and units), A confirms / starts the wave /
    /// plays from the menu, B cancels a carry or toggles pause. Inactive while hands are tracked.
    /// </summary>
    public sealed class ControllerDriver : MonoBehaviour
    {
        [SerializeField] private OVRCameraRig rig;
        [SerializeField] private SurfacePlacer surface;
        [SerializeField] private GameRuntime runtime;
        [SerializeField] private HandPlacer placer;
        [SerializeField] private float maxRayMeters = 2f;

        private LineRenderer _line;
        private bool _carrying;
        private float _hapticUntil;
        private OVRInput.Controller _hapticController;

        private void Start()
        {
            if (Application.platform != RuntimePlatform.Android)
            {
                enabled = false;
                return;
            }

            _line = gameObject.AddComponent<LineRenderer>();
            _line.sharedMaterial = MaterialLibrary.Create("ControllerRay", new Color(0.3f, 0.8f, 0.9f), 0.8f);
            _line.startWidth = 0.003f;
            _line.endWidth = 0.0015f;
            _line.positionCount = 0;
            _line.useWorldSpace = true;
            _line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            DiegeticButton.AnyPressed += HandleButtonPressed;
        }

        private void OnDestroy() => DiegeticButton.AnyPressed -= HandleButtonPressed;

        private void Update()
        {
            if (rig == null || runtime == null) return;
            TickHaptics();

            var active = OVRInput.GetActiveController();
            var controller = (active & OVRInput.Controller.RTouch) != 0 ? OVRInput.Controller.RTouch
                : (active & OVRInput.Controller.LTouch) != 0 ? OVRInput.Controller.LTouch
                : OVRInput.Controller.None;
            if (controller == OVRInput.Controller.None)
            {
                Hide();
                return;
            }

            var trackingSpace = rig.trackingSpace;
            var origin = trackingSpace.TransformPoint(OVRInput.GetLocalControllerPosition(controller));
            var direction = trackingSpace.rotation * OVRInput.GetLocalControllerRotation(controller) * Vector3.forward;
            var ray = new Ray(origin, direction);
            var triggerDown = OVRInput.GetDown(OVRInput.Button.PrimaryIndexTrigger, controller);
            var triggerUp = OVRInput.GetUp(OVRInput.Button.PrimaryIndexTrigger, controller);
            var aDown = OVRInput.GetDown(OVRInput.Button.One, controller);
            var bDown = OVRInput.GetDown(OVRInput.Button.Two, controller);
            _hapticController = controller;

            if (surface != null && surface.RequiresPlacement && !surface.IsPlaced)
            {
                if (surface.Adjusting)
                {
                    var key = DiegeticButton.Raycast(ray);
                    if (key != null && surface.CanTouch(key.transform))
                    {
                        key.Hover();
                        if (triggerDown) { key.Press(); return; }
                    }
                }
                surface.AimWithRay(ray);
                DrawRay(ray, maxRayMeters);
                if (bDown) surface.CancelAdjustment();
                else if (triggerDown || aDown) surface.Confirm();
                return;
            }

            var end = maxRayMeters;
            var hovered = DiegeticButton.Raycast(ray);
            if (hovered != null)
            {
                hovered.Hover();
                end = Vector3.Distance(origin, hovered.transform.position);
            }

            var boardPlane = new Plane(runtime.BoardTransform.up,
                runtime.BoardTransform.TransformPoint(HandPlacer.SurfaceLocalPoint));
            var hitBoard = boardPlane.Raycast(ray, out var boardDistance) && boardDistance < maxRayMeters;
            var point = hitBoard ? ray.GetPoint(boardDistance) : ray.GetPoint(maxRayMeters);
            if (hovered == null && hitBoard) end = boardDistance;
            DrawRay(ray, end);

            if (triggerDown && hovered != null && !_carrying)
            {
                hovered.Press();
                return;
            }

            switch (runtime.State)
            {
                case GameRuntime.Flow.Menu:
                    if (aDown) runtime.Play();
                    return;
                case GameRuntime.Flow.Paused:
                    if (bDown) runtime.TogglePause();
                    return;
                case GameRuntime.Flow.Playing:
                    break;
                default:
                    return;
            }

            if (aDown) runtime.BeginWaves();

            // The controller tip slaps enemies like a fingertip; a buzz confirms the hit.
            if (!_carrying && runtime.Dragon != null && runtime.Dragon.TrySlap(origin + direction * 0.04f)) Buzz(1f, 0.15f);
            var tipEnemy = runtime.FindEnemyNear(origin + direction * 0.04f);
            if (tipEnemy != null && !_carrying && runtime.TrySlap(tipEnemy)) Buzz(0.9f, 0.12f);

            if (bDown)
            {
                if (placer.IsHolding || placer.IsHoldingSpell) placer.CancelHold();
                else runtime.TogglePause();
                _carrying = false;
                return;
            }

            var busy = placer.IsHolding || placer.IsHoldingSpell;
            if (triggerDown && !busy && placer.PointerGrab(ray)) _carrying = true;
            if (_carrying && !placer.IsHolding && !placer.IsHoldingSpell) _carrying = false;
            if (_carrying && hitBoard) placer.PointerMove(point);
            if (_carrying && triggerUp)
            {
                _carrying = false;
                if (hitBoard) placer.PointerUp(point);
                else placer.CancelHold();
            }
        }

        private void Hide()
        {
            if (_line != null) _line.positionCount = 0;
            if (_carrying && placer != null) placer.CancelHold();
            _carrying = false;
            _hapticController = OVRInput.Controller.None;
        }

        private void DrawRay(Ray ray, float length)
        {
            _line.positionCount = 2;
            _line.SetPosition(0, ray.origin);
            _line.SetPosition(1, ray.GetPoint(length));
        }

        private void HandleButtonPressed(DiegeticButton button) => Buzz(0.6f, 0.06f);

        private void Buzz(float amplitude, float seconds)
        {
            if (_hapticController == OVRInput.Controller.None) return;
            OVRInput.SetControllerVibration(0.5f, amplitude, _hapticController);
            _hapticUntil = Time.unscaledTime + seconds;
        }

        private void TickHaptics()
        {
            if (_hapticUntil <= 0f || Time.unscaledTime < _hapticUntil) return;
            _hapticUntil = 0f;
            OVRInput.SetControllerVibration(0f, 0f, _hapticController);
        }
    }
}
