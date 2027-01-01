using UnityEngine;

namespace GTM
{
    // Options chosen on the start screen.
    public static class GTMSettings
    {
        // The house is always as bright as it goes; there is nothing to choose.
        public static int Brightness
        {
            get { return 3; }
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
