using UnityEngine;

namespace RuneDefense.MR
{
    [CreateAssetMenu(menuName = "Rune Defense/MR Interaction")]
    public sealed class InteractionSettings : ScriptableObject
    {
        [Header("Placement")]
        [Min(.01f)] public float sampleInterval = .075f;
        [Min(.01f)] public float surfaceMemory = .75f;
        [Min(.01f)] public float maxDistance = 1.65f;
        [Range(0f, 1f)] public float minNormalY = .88f;
        public float heightJump = .12f;
        public float heightDelay = .32f;
        public float probeSpread = .035f;
        public float minDrop = .12f;
        public float touchDelay = .22f;
        public float minScale = .55f;
        public float maxScale = 1.45f;
        public float minHandSpan = .095f;
        public float snapHeight = .035f;
        public float smoothing = 18f;
        public float panelReach = .40f;
        public float panelDrop = .12f;
        [Header("Hands")]
        public float trackingGrace = .42f;
        public float magneticReach = .018f;
        public float pinchSmoothing = 36f;
        public float hoverRadius = .012f;
        public float pullSeconds = .095f;

        private static InteractionSettings _current;
        internal static InteractionSettings Current
        {
            get
            {
                if (_current == null) _current = Resources.Load<InteractionSettings>("RuneInteraction");
                if (_current == null) _current = CreateInstance<InteractionSettings>();
                return _current;
            }
        }
    }
}
