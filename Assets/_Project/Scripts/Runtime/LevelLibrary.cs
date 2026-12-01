using RuneDefense.Gameplay.Data;
using UnityEngine;

namespace RuneDefense.Runtime
{
    /// <summary>
    /// Level catalogue: campaign levels first, then the endless siege. The session picks the entry
    /// stored in <see cref="SaveService"/>.
    /// </summary>
    public sealed class LevelLibrary : MonoBehaviour
    {
        [SerializeField] private LevelConfig[] levels = new LevelConfig[0];

        public int Count => levels != null ? levels.Length : 0;

        /// <summary>Number of campaign (non-endless) levels.</summary>
        public int CampaignCount
        {
            get
            {
                var count = 0;
                for (var i = 0; i < Count; i++)
                    if (levels[i] != null && !levels[i].IsEndless) count++;
                return count;
            }
        }

        public LevelConfig Get(int index)
        {
            if (levels == null || levels.Length == 0) return null;
            return levels[Mathf.Clamp(index, 0, levels.Length - 1)];
        }

        public int ClampIndex(int index) => Count == 0 ? 0 : Mathf.Clamp(index, 0, Count - 1);

        /// <summary>Campaign levels open one by one; the endless siege opens after the campaign.</summary>
        public bool IsOpen(int index)
        {
            var level = index >= 0 && index < Count ? levels[index] : null;
            if (level == null) return false;
            return level.IsEndless ? SaveService.CampaignCompleted : index < SaveService.UnlockedLevels;
        }
    }
}
