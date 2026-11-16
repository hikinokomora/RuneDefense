using UnityEngine;

namespace RuneDefense.Runtime
{
    /// <summary>
    /// Tiny progress store: which levels are unlocked, best crystal health, selected level.
    /// PlayerPrefs is enough for a coursework build; swap the backend here if that changes.
    /// </summary>
    public static class SaveService
    {
        private const string UnlockedKey = "rd_unlocked_levels";
        private const string BestHpKey = "rd_best_crystal_hp";
        private const string SelectedKey = "rd_selected_level";

        /// <summary>How many levels the player may pick (1-based).</summary>
        public static int UnlockedLevels
        {
            get => Mathf.Max(1, PlayerPrefs.GetInt(UnlockedKey, 1));
            set => PlayerPrefs.SetInt(UnlockedKey, Mathf.Max(1, value));
        }

        public static int BestCrystalHp
        {
            get => PlayerPrefs.GetInt(BestHpKey, 0);
            set => PlayerPrefs.SetInt(BestHpKey, Mathf.Max(0, value));
        }

        public static int SelectedLevel
        {
            get => Mathf.Max(0, PlayerPrefs.GetInt(SelectedKey, 0));
            set => PlayerPrefs.SetInt(SelectedKey, Mathf.Max(0, value));
        }

        public static void RecordVictory(int levelIndex, int crystalHp, int levelCount)
        {
            if (crystalHp > BestCrystalHp) BestCrystalHp = crystalHp;
            if (levelIndex + 1 >= UnlockedLevels) UnlockedLevels = Mathf.Min(levelCount, levelIndex + 2);
            PlayerPrefs.Save();
        }

        public static void Clear()
        {
            PlayerPrefs.DeleteKey(UnlockedKey);
            PlayerPrefs.DeleteKey(BestHpKey);
            PlayerPrefs.DeleteKey(SelectedKey);
            PlayerPrefs.Save();
        }
    }
}
