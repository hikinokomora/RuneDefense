using UnityEngine;

namespace RuneDefense.Runtime
{
    /// <summary>
    /// Keeps the flat screen preview camera alive only outside a headset build.
    /// On the Quest the XR rig owns the camera, so this object disables itself.
    /// </summary>
    public sealed class PreviewCameraGate : MonoBehaviour
    {
        [Tooltip("Keep the preview camera even on device (debug only).")]
        [SerializeField] private bool keepOnDevice;

        private void Awake()
        {
            if (keepOnDevice) return;

            var onDevice = Application.platform == RuntimePlatform.Android;
            if (onDevice) gameObject.SetActive(false);
        }
    }
}
