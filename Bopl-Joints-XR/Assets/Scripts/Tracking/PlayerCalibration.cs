using UnityEngine;

namespace BoplJoints.Tracking
{
    /// <summary>
    /// The player's head heights (metres above the floor) measured standing and sitting on their real chair.
    /// Saved on the headset so calibration is only needed once per player.
    /// </summary>
    public static class PlayerCalibration
    {
        const string StandingKey = "bj.standingHeadHeight";
        const string SeatedKey = "bj.seatedHeadHeight";

        /// <summary>Minimum difference between standing and seated heights for a valid calibration.</summary>
        public const float MinimumRange = 0.2f;

        /// <summary>Extra height above the seated position that counts as "touching the chair".</summary>
        public const float TouchMargin = 0.03f;

        /// <summary>Seated head height as a share of standing head height, used when there is no calibration.</summary>
        public const float DefaultSeatedRatio = 0.75f;

        public static bool IsCalibrated => PlayerPrefs.HasKey(StandingKey) && PlayerPrefs.HasKey(SeatedKey);
        public static float StandingHeight => PlayerPrefs.GetFloat(StandingKey, 1.6f);
        public static float SeatedHeight => PlayerPrefs.GetFloat(SeatedKey, 1.2f);

        /// <summary>Head height that means the player has lowered enough to touch the chair.</summary>
        public static float TouchHeight => SeatedHeight + TouchMargin;

        public static bool IsValid(float standing, float seated) => standing - seated >= MinimumRange && seated > 0.3f;

        public static void Save(float standing, float seated)
        {
            PlayerPrefs.SetFloat(StandingKey, standing);
            PlayerPrefs.SetFloat(SeatedKey, seated);
            PlayerPrefs.Save();
        }

        public static void Clear()
        {
            PlayerPrefs.DeleteKey(StandingKey);
            PlayerPrefs.DeleteKey(SeatedKey);
            PlayerPrefs.Save();
        }
    }
}
