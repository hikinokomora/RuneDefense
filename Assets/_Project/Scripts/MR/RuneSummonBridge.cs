using RuneDefense.MR.Gestures;
using UnityEngine;

namespace RuneDefense.MR
{
    /// <summary>
    /// Wires the rune recognizer to the hand placer without scene-level UnityEvents.
    /// </summary>
    public sealed class RuneSummonBridge : MonoBehaviour
    {
        [SerializeField] private RuneSummonGesture gesture;
        [SerializeField] private HandPlacer placer;

        private void OnEnable()
        {
            if (gesture == null) gesture = FindAnyObjectByType<RuneSummonGesture>();
            if (placer == null) placer = FindAnyObjectByType<HandPlacer>();
            if (gesture != null) gesture.RuneRecognized += HandleRune;
        }

        private void OnDisable()
        {
            if (gesture != null) gesture.RuneRecognized -= HandleRune;
        }

        private void HandleRune(string runeName, float score)
        {
            if (placer == null) return;
            placer.SummonByRune(runeName);
        }
    }
}
