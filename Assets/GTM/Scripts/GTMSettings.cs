using UnityEngine;

namespace GTM
{
    // Options chosen on the start screen.
    public static class GTMSettings
    {
        // The house is always lit the same way; there is nothing to choose (see GTMLight for how bright).
        public static int Brightness
        {
            get { return 3; }
        }

        // ------------------------------------------------------------ height
        // How tall you feel. The virtual floor is this high above the real one (metres): the higher it is, the
        // less you have to bend to put your hands on the ground. The hands are always where the real hands are.
        public static readonly string[] HeightNames = { "Tall", "Medium", "Short", "Tiny" };
        public static readonly string[] HeightNotes =
        {
            "Bend down to reach the ground.",
            "A little less bending.",
            "Hands reach the ground easily.",
            "Hardly any bending at all."
        };
        static readonly float[] heightLift = { 0.30f, 0.42f, 0.52f, 0.62f };
        const string HeightKey = "GTM.Height";

        // index into HeightNames
        public static int Height
        {
            get { return Mathf.Clamp(PlayerPrefs.GetInt(HeightKey, 2), 0, HeightNames.Length - 1); }
            set { PlayerPrefs.SetInt(HeightKey, Mathf.Clamp(value, 0, HeightNames.Length - 1)); PlayerPrefs.Save(); }
        }

        // how high the virtual floor is above the real floor, in metres
        public static float FloorLift
        {
            get { return heightLift[Height]; }
        }

        // ------------------------------------------------------------ the terms
        // Bump this when the terms or the privacy text change and everyone is asked again.
        public const int TermsVersion = 1;
        const string TermsKey = "GTM.Terms";

        public static bool TermsAccepted
        {
            get { return PlayerPrefs.GetInt(TermsKey, 0) >= TermsVersion; }
        }

        public static void AcceptTerms()
        {
            PlayerPrefs.SetInt(TermsKey, TermsVersion);
            PlayerPrefs.Save();
        }

        public static readonly string[] DifficultyNames = { "Practice", "Easy", "Normal", "Hard", "Extreme" };
        public static readonly string[] DifficultyNotes =
        {
            "Granny is not in the house.",
            "A gentler Granny.",
            "The game as it was made.",
            "A harder Granny.",
            "Fog, a harder Granny and the extra lock."
        };

        // The number the original game keeps for each of those, in the same order (0 normal, 1 easy, 2 hard,
        // 3 extreme, 4 practice).
        static readonly int[] gameValue = { 4, 1, 0, 2, 3 };

        const int Extreme = 4;
        const string DifficultyKey = "GTM.Difficulty";
        const string LockKey = "GTM.ExtraLock";

        // index into DifficultyNames
        public static int Difficulty
        {
            get { return Mathf.Clamp(PlayerPrefs.GetInt(DifficultyKey, 2), 0, DifficultyNames.Length - 1); }
            set { PlayerPrefs.SetInt(DifficultyKey, Mathf.Clamp(value, 0, DifficultyNames.Length - 1)); PlayerPrefs.Save(); }
        }

        // Extreme always has the extra lock
        public static bool LockForced
        {
            get { return Difficulty == Extreme; }
        }

        public static bool ExtraLock
        {
            get { return LockForced || PlayerPrefs.GetInt(LockKey, 0) == 1; }
            set { PlayerPrefs.SetInt(LockKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        // Hands the choices to the game the way its own start menu would have: it reads these three saved numbers
        // when the house loads.
        public static void ApplyToGame()
        {
            int d = Difficulty;
            PlayerPrefs.SetInt("DiffData", gameValue[d]);
            PlayerPrefs.SetInt("fogOnExtreme", d == Extreme ? 1 : 0);
            PlayerPrefs.SetInt("twoLocksOnOff", ExtraLock ? 1 : 0);
            PlayerPrefs.Save();
        }

        // the body, in real metres (the rig scales it up to the house, see GTMWorld)
        public struct Body
        {
            public float head;        // head collider radius
            public float radius;      // body collider radius
            public float jumpCap;     // fastest launch, metres a second
            public float jumpMul;     // how much of the hand's speed a push turns into
        }

        public static Body CurrentBody
        {
            get { return new Body { head = 0.16f, radius = 0.18f, jumpCap = 6.5f, jumpMul = 1.05f }; }
        }
    }
}
