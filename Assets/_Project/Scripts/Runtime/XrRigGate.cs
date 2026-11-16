using UnityEngine;

namespace RuneDefense.Runtime
{
    /// <summary>
    /// Disables the XR rig when running in the desktop editor, where no headset is attached,
    /// so the scene can be played with mouse and keyboard.
    /// </summary>
    public sealed class XrRigGate : MonoBehaviour
    {
        [Tooltip("Force the XR rig on even in the desktop editor (Quest Link debugging).")]
        [SerializeField] private bool forceOnDesktop;

        private void Awake()
        {
            if (forceOnDesktop) return;

            var onDevice = Application.platform == RuntimePlatform.Android;
            if (!onDevice) gameObject.SetActive(false);
        }
    }
}
