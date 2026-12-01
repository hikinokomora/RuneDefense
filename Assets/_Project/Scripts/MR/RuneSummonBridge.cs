using RuneDefense.MR.Gestures;
using RuneDefense.Runtime;
using UnityEngine;

namespace RuneDefense.MR
{
    /// <summary>
    /// Turns recognized runes into a figurine in the drawing hand and gives audible and written
    /// feedback for success and failure.
    /// </summary>
    public sealed class RuneSummonBridge : MonoBehaviour
    {
        // Index of the drawing hand in HandPlacer.hands (0 left, 1 right).
        private const int DrawingHand = 1;

        [SerializeField] private RuneSummonGesture gesture;
        [SerializeField] private HandPlacer placer;
        [SerializeField] private GameRuntime runtime;

        private void OnEnable()
        {
            if (gesture == null) return;
            gesture.RuneRecognized += HandleRune;
            gesture.RuneRejected += HandleRejected;
        }

        private void OnDisable()
        {
            if (gesture == null) return;
            gesture.RuneRecognized -= HandleRune;
            gesture.RuneRejected -= HandleRejected;
        }

        private void HandleRune(string runeName, float score)
        {
            if (placer == null) return;
            if (!placer.SummonByRune(runeName, DrawingHand)) return;
            Play(AudioDirector.Sfx.Summon);
        }

        private void HandleRejected(float score)
        {
            if (runtime != null) runtime.Notify("Руна не распознана — рисуйте крупнее, одним движением");
            Play(AudioDirector.Sfx.RuneFail);
        }

        private void Play(AudioDirector.Sfx sfx)
        {
            var audio = runtime != null ? runtime.GetComponent<AudioDirector>() : null;
            if (audio != null) audio.Play(sfx);
        }
    }
}
