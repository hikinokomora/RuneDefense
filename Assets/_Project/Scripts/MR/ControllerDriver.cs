using RuneDefense.Runtime;
using RuneDefense.UI;
using UnityEngine;
using UnityEngine.XR;

namespace RuneDefense.MR
{
    public sealed class ControllerDriver : MonoBehaviour
    {
        [SerializeField] private OVRCameraRig rig;
        [SerializeField] private SurfacePlacer surface;
        [SerializeField] private GameRuntime runtime;
        private HandPlacer _placer;
        private bool _trigger, _primary, _secondary, _stickHeld;
        private int _selected;
        private LineRenderer _line;
        private void Start()
        {
            _placer = GetComponentInChildren<HandPlacer>();
            _line = gameObject.AddComponent<LineRenderer>();
            _line.sharedMaterial = MaterialLibrary.Create("ControllerRay", new Color(.3f,.8f,.9f));
            _line.startWidth = .002f; _line.endWidth = .001f; _line.positionCount = 0;
            _line.useWorldSpace = true;
            _line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        private void Update()
        {
            if (Application.platform != RuntimePlatform.Android || rig == null) return;
            var device = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            bool tracked = device.isValid && (device.characteristics & InputDeviceCharacteristics.Controller) != 0;
            tracked &= device.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 position);
            tracked &= device.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion rotation);
            if (!tracked) { _line.positionCount = 0; if (_trigger) _placer.CancelHold(); _trigger = false; return; }
            var ray = new Ray(rig.trackingSpace.TransformPoint(position), rig.trackingSpace.rotation * rotation * Vector3.forward);
            device.TryGetFeatureValue(CommonUsages.triggerButton, out bool trigger);
            device.TryGetFeatureValue(CommonUsages.primaryButton, out bool primary);
            device.TryGetFeatureValue(CommonUsages.secondaryButton, out bool secondary);
            device.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 stick);
            bool down = trigger && !_trigger, up = !trigger && _trigger;
            if (Mathf.Abs(stick.x) > .6f && !_stickHeld) _selected = (_selected + (stick.x > 0 ? 1 : 3)) % 4;
            _stickHeld = Mathf.Abs(stick.x) > .6f;
            if (primary && !_primary) runtime.BeginWaves();
            if (secondary && !_secondary) runtime.TogglePause();
            _trigger = trigger; _primary = primary; _secondary = secondary;
            var plane = new Plane(Vector3.up, runtime.BoardTransform.position);
            bool hit = plane.Raycast(ray, out float distance);
            var point = hit ? ray.GetPoint(distance) : ray.GetPoint(1f);
            _line.positionCount = 2; _line.SetPosition(0, ray.origin); _line.SetPosition(1, point);
            if (!surface.IsPlaced) { surface.AimWithRay(ray); if (down) surface.Confirm(); return; }
            if (down && DiegeticButton.TryPressRay(ray)) return;
            if (down && runtime.CanInteract) _placer.BeginHold(runtime.Definitions[_selected]);
            if (trigger && hit) _placer.DesktopPinchMove(point + Vector3.up * .03f);
            if (up) { if (hit) _placer.DesktopPinchUp(point + Vector3.up * .03f); else _placer.CancelHold(); }
        }
    }
}
