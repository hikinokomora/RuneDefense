using RuneDefense.Presentation;
using RuneDefense.Runtime;
using UnityEngine;

namespace RuneDefense.UI
{
    public sealed class ResultPanel : MonoBehaviour
    {
        [SerializeField] private GameRuntime runtime;
        [SerializeField] private BoardView boardView;
        [SerializeField] private OVRHand[] hands = new OVRHand[2];
        [SerializeField] private OVRSkeleton[] skeletons = new OVRSkeleton[2];
        private bool _shown;
        private void Start() { runtime.Finished += ShowResult; }
        private void OnDestroy() { if (runtime != null) runtime.Finished -= ShowResult; }
        public void ShowResult(bool victory)
        {
            if (_shown) return;
            _shown = true;
            var panel = new GameObject("Result").transform;
            panel.SetParent(transform, false); panel.localPosition = new Vector3(0f, 0.15f, 0f);
            WorldUi.Label(panel, victory ? "ПОБЕДА" : "ПОРАЖЕНИЕ", new Vector3(0f, 0f, -0.055f), 0.018f);
            WorldUi.Label(panel, $"Кристалл: {runtime.Context.Crystal.Hp}/100", Vector3.zero, 0.01f);
            WorldUi.Button(panel, "Retry", "ЗАНОВО", new Vector3(-0.065f, 0f, 0.06f), () => runtime.RestartLevel(runtime.LevelIndex));
            bool next = victory && runtime.LevelIndex + 1 < runtime.Library.Count;
            WorldUi.Button(panel, "Continue", next ? "ДАЛЬШЕ" : "В НАЧАЛО", new Vector3(0.065f, 0f, 0.06f),
                () => runtime.RestartLevel(next ? runtime.LevelIndex + 1 : 0));
            if (victory && !next) WorldUi.Label(panel, "Все заставы защищены!", new Vector3(0f, 0f, -0.09f), 0.009f);
        }
    }
}
