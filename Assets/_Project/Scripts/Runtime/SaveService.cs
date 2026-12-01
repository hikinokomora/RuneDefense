using UnityEngine;

namespace RuneDefense.Runtime
{
    /// <summary>
    /// Progress store on PlayerPrefs: unlocked levels, best crystal health per level, selected level,
    /// tutorial flag and the endless record. Old keys are migrated, never dropped silently.
    /// </summary>
    public static class SaveService
    {
        private const string VersionKey = "rd_save_version";
        private const string UnlockedKey = "rd_unlocked_levels";
        private const string LegacyBestHpKey = "rd_best_crystal_hp";
        private const string BestHpPrefix = "rd_best_hp_";
        private const string SelectedKey = "rd_selected_level";
        private const string TutorialKey = "rd_tutorial_done";
        private const string CampaignKey = "rd_campaign_done";
        private const string EndlessBestKey = "rd_endless_best_wave";
        private const int CurrentVersion = 2;

        private static bool s_migrated;

        /// <summary>How many campaign levels the player may pick (1-based).</summary>
        public static int UnlockedLevels
        {
            get { Migrate(); return Mathf.Max(1, PlayerPrefs.GetInt(UnlockedKey, 1)); }
            set => PlayerPrefs.SetInt(UnlockedKey, Mathf.Max(1, value));
        }

        public static int SelectedLevel
        {
            get { Migrate(); return Mathf.Max(0, PlayerPrefs.GetInt(SelectedKey, 0)); }
            set => PlayerPrefs.SetInt(SelectedKey, Mathf.Max(0, value));
        }

        public static bool TutorialDone
        {
            get => PlayerPrefs.GetInt(TutorialKey, 0) == 1;
            set { PlayerPrefs.SetInt(TutorialKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public static bool CampaignCompleted
        {
            get { Migrate(); return PlayerPrefs.GetInt(CampaignKey, 0) == 1; }
        }

        public static int EndlessBestWave
        {
            get => PlayerPrefs.GetInt(EndlessBestKey, 0);
        }

        private const string TalentsKey = "rd_talents";
        private const string DifficultyKey = "rd_difficulty";

        /// <summary>Stars for a crystal health left after a victory: 1 for any win, 2 from 40, 3 from 80.</summary>
        public static int StarsFor(int crystalHp) => crystalHp <= 0 ? 0 : crystalHp >= 80 ? 3 : crystalHp >= 40 ? 2 : 1;

        public static int Stars(int levelIndex) => StarsFor(BestHp(levelIndex));

        public static int TotalStars(int campaignCount)
        {
            var total = 0;
            for (var i = 0; i < campaignCount; i++) total += Stars(i);
            return total;
        }

        /// <summary>Bit mask of bought talents (index = TalentBook order).</summary>
        public static int Talents
        {
            get => PlayerPrefs.GetInt(TalentsKey, 0);
            set { PlayerPrefs.SetInt(TalentsKey, value); PlayerPrefs.Save(); }
        }

        public static bool HasTalent(int index) => (Talents & (1 << index)) != 0;

        /// <summary>0 easy, 1 normal, 2 heroic.</summary>
        public static int Difficulty
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(DifficultyKey, 1), 0, 2);
            set { PlayerPrefs.SetInt(DifficultyKey, Mathf.Clamp(value, 0, 2)); PlayerPrefs.Save(); }
        }

        /// <summary>Best crystal health left after a victory on the level; 0 when never won.</summary>
        public static int BestHp(int levelIndex)
        {
            Migrate();
            return PlayerPrefs.GetInt(BestHpPrefix + levelIndex, 0);
        }

        public static void RecordVictory(int levelIndex, int crystalHp, int levelCount)
        {
            Migrate();
            if (crystalHp > BestHp(levelIndex)) PlayerPrefs.SetInt(BestHpPrefix + levelIndex, crystalHp);
            if (levelIndex + 1 >= UnlockedLevels) UnlockedLevels = Mathf.Min(levelCount, levelIndex + 2);
            if (levelIndex == levelCount - 1) PlayerPrefs.SetInt(CampaignKey, 1);
            PlayerPrefs.Save();
        }

        /// <summary>Stores the endless wave record; returns true when it is a new best.</summary>
        public static bool RecordEndlessWave(int wave)
        {
            if (wave <= EndlessBestWave) return false;
            PlayerPrefs.SetInt(EndlessBestKey, wave);
            PlayerPrefs.Save();
            return true;
        }

        /// <summary>Wipes progress; only called from the confirmed menu action.</summary>
        public static void ResetProgress()
        {
            var count = 8;
            for (var i = 0; i < count; i++) PlayerPrefs.DeleteKey(BestHpPrefix + i);
            PlayerPrefs.DeleteKey(UnlockedKey);
            PlayerPrefs.DeleteKey(LegacyBestHpKey);
            PlayerPrefs.DeleteKey(SelectedKey);
            PlayerPrefs.DeleteKey(TutorialKey);
            PlayerPrefs.DeleteKey(CampaignKey);
            PlayerPrefs.DeleteKey(EndlessBestKey);
            PlayerPrefs.DeleteKey(TalentsKey);
            PlayerPrefs.SetInt(VersionKey, CurrentVersion);
            PlayerPrefs.Save();
        }

        /// <summary>
        /// v1 kept a single best crystal value for all levels. It can only be attributed exactly when
        /// just the first level was ever won (two levels unlocked); otherwise the legacy key is kept as is.
        /// </summary>
        private static void Migrate()
        {
            if (s_migrated) return;
            s_migrated = true;
            if (PlayerPrefs.GetInt(VersionKey, 1) >= CurrentVersion) return;

            if (PlayerPrefs.HasKey(LegacyBestHpKey) && PlayerPrefs.GetInt(UnlockedKey, 1) == 2 &&
                !PlayerPrefs.HasKey(BestHpPrefix + 0))
                PlayerPrefs.SetInt(BestHpPrefix + 0, PlayerPrefs.GetInt(LegacyBestHpKey, 0));

            PlayerPrefs.SetInt(VersionKey, CurrentVersion);
            PlayerPrefs.Save();
        }
    }
}
