using UnityEngine;

namespace MiniHelldivers
{
    public enum PlayerStance { Standing, Crouching, Prone }

    // Shared by the pause/options UI and gameplay. Persist each binding mode separately.
    public static class PlayerStanceSettings
    {
        public const string CrouchPreference = "MiniHelldivers.CrouchHold";
        public const string PronePreference = "MiniHelldivers.ProneHold";
        public static bool CrouchHold
        {
            get { return PlayerPrefs.GetInt(CrouchPreference, 0) != 0; }
            set { int mode = value ? 1 : 0; if (PlayerPrefs.GetInt(CrouchPreference, 0) == mode) return; PlayerPrefs.SetInt(CrouchPreference, mode); PlayerPrefs.Save(); }
        }
        public static bool ProneHold
        {
            get { return PlayerPrefs.GetInt(PronePreference, 0) != 0; }
            set { int mode = value ? 1 : 0; if (PlayerPrefs.GetInt(PronePreference, 0) == mode) return; PlayerPrefs.SetInt(PronePreference, mode); PlayerPrefs.Save(); }
        }
    }
}
