using UnityEngine;

namespace RuneDefense.Runtime
{
    /// <summary>
    /// Destroy wrapper that also works in edit mode (headless playtests and scene generation run
    /// without play mode, where UnityEngine.Object.Destroy logs a warning and does nothing).
    /// </summary>
    public static class ObjectUtility
    {
        public static void Destroy(Object target)
        {
            if (target == null) return;

            if (Application.isPlaying) Object.Destroy(target);
            else Object.DestroyImmediate(target);
        }
    }
}
