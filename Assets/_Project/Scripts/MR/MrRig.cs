using UnityEngine;

namespace RuneDefense.MR
{
    /// <summary>
    /// Minimal runtime setup for a passthrough MR session on Quest.
    /// Lives on the bootstrap scene root together with OVRCameraRig.
    /// </summary>
    public sealed class MrRig : MonoBehaviour
    {
        [SerializeField] private OVRCameraRig cameraRig;
        [SerializeField] private OVRPassthroughLayer passthroughLayer;
        [SerializeField, Min(.01f)] private float handNearClipMeters = .03f;

        [Tooltip("Enable the color pass-through underlay.")]
        [SerializeField] private bool enablePassthrough = true;

        [Tooltip("Ask for the scene permission (required for environment raycasts and room anchors).")]
        [SerializeField] private bool requestScenePermission = true;

        [Range(0f, 1f)]
        [SerializeField] private float passthroughOpacity = 1f;

        public OVRCameraRig CameraRig => cameraRig != null ? cameraRig : cameraRig = FindCameraRig();
        public Transform CenterEye => CameraRig != null ? CameraRig.centerEyeAnchor : null;

        private void Awake()
        {
            if (cameraRig == null) cameraRig = FindCameraRig();
            if (cameraRig == null)
            {
                Debug.LogError("[MrRig] OVRCameraRig not found in the scene.");
                return;
            }

            // Both the centre camera and the optional per-eye cameras render close hand gestures.
            foreach (var eye in cameraRig.GetComponentsInChildren<Camera>(true))
                eye.nearClipPlane = Mathf.Min(eye.nearClipPlane, handNearClipMeters);

            if (requestScenePermission && !OVRPermissionsRequester.IsPermissionGranted(
                    OVRPermissionsRequester.Permission.Scene))
            {
                OVRPermissionsRequester.Request(new[] { OVRPermissionsRequester.Permission.Scene });
            }

            if (!enablePassthrough) return;

            if (passthroughLayer == null)
                passthroughLayer = cameraRig.GetComponent<OVRPassthroughLayer>();

            if (passthroughLayer == null)
            {
                passthroughLayer = cameraRig.gameObject.AddComponent<OVRPassthroughLayer>();
            }

            passthroughLayer.hidden = false;
            passthroughLayer.textureOpacity = passthroughOpacity;
            var manager = OVRManager.instance != null ? OVRManager.instance : cameraRig.GetComponent<OVRManager>();
            if (manager != null) manager.isInsightPassthroughEnabled = true;
        }

        private OVRCameraRig FindCameraRig()
        {
            var rig = FindAnyObjectByType<OVRCameraRig>(FindObjectsInactive.Include);
            return rig;
        }
    }
}
