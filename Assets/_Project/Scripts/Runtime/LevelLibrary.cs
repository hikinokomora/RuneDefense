using RuneDefense.Gameplay.Data;
using UnityEngine;

namespace RuneDefense.Runtime
{
    /// <summary>Level catalogue; the session picks the entry stored in <see cref="SaveService"/>.</summary>
    public sealed class LevelLibrary : MonoBehaviour
    {
        [SerializeField] private LevelConfig[] levels = new LevelConfig[0];

        public int Count => levels != null ? levels.Length : 0;

        public LevelConfig Get(int index)
        {
            if (levels == null || levels.Length == 0) return null;
            return levels[Mathf.Clamp(index, 0, levels.Length - 1)];
        }

        public int ClampIndex(int index) => Count == 0 ? 0 : Mathf.Clamp(index, 0, Count - 1);
    }
}
