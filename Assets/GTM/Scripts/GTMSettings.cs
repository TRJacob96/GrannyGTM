using UnityEngine;

namespace GTM
{
    // Options chosen on the start screen.
    public static class GTMSettings
    {
        // The house is lit the same way for everyone (see GTMLight for how bright). The only way to change it is a
        // secret code typed on the computer in the settings room: "lights out".
        public const string NightKey = "GTM.Night";

        public static bool Night
        {
            get { return PlayerPrefs.GetInt(NightKey, 0) == 1; }
            set { PlayerPrefs.SetInt(NightKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public static int Brightness
        {
            get { return Night ? 1 : 3; }
        }

        // ------------------------------------------------------------ the player's name (shown to friends in a room)
        const string NameKey = "GTM.Name";

        // Capitals, digits, _ and -, up to GTMPoseCodec.MaxName characters. Made up the first time (PLAYER and a number).
        public static string PlayerName
        {
            get
            {
                string n = GTMPoseCodec.Clean(PlayerPrefs.GetString(NameKey, ""));
                if (n.Length == 0)
                {
                    n = "PLAYER" + Random.Range(100, 1000);
                    PlayerPrefs.SetString(NameKey, n);
                    PlayerPrefs.Save();
                }
                return n;
            }
            set
            {
                string n = GTMPoseCodec.Clean(value);
                if (n.Length > 0)
                {
                    PlayerPrefs.SetString(NameKey, n);
                    PlayerPrefs.Save();
                }
            }
        }

        // ------------------------------------------------------------ game mode (the settings room)
        public const int ModeClassic = 0;
        public const int ModeEndless = 1;
        public const int ModeOneLife = 2;

        public static readonly string[] ModeNames = { "Classic", "Endless", "One life" };
        public static readonly string[] ModeNotes =
        {
            "Five days, like the real game.",
            "The days never run out.\nAfter day 5 it goes back to day 2.",
            "Get caught once and it is over."
        };
        const string ModeKey = "GTM.Mode";

        public static int Mode
        {
            get { return Mathf.Clamp(PlayerPrefs.GetInt(ModeKey, 0), 0, ModeNames.Length - 1); }
            set { PlayerPrefs.SetInt(ModeKey, Mathf.Clamp(value, 0, ModeNames.Length - 1)); PlayerPrefs.Save(); }
        }

        // the sentence on the story page about how long you have (the real game says five days)
        public static string DaysLine
        {
            get
            {
                switch (Mode)
                {
                    case ModeEndless:
                        return "There is no last day.";
                    case ModeOneLife:
                        return "You only get one day.";
                    default:
                        return "You have 5 days.";
                }
            }
        }

        // the small line under the big day number when a day starts
        public static string DaySubline(int day)
        {
            switch (Mode)
            {
                case ModeEndless:
                    return "endless";
                case ModeOneLife:
                    return "one life";
                default:
                    return day == 5 ? "the last day" : day > 5 ? "the extra day" : "of 5";
            }
        }

        // ------------------------------------------------------------ how fast Granny runs (the settings room)
        public static readonly string[] SpeedNames = { "Slower", "Normal", "Faster", "Crazy" };
        public static readonly string[] SpeedNotes =
        {
            "She hurries a little less.",
            "As fast as the game made her.",
            "She really hurries.",
            "Run for your life."
        };
        static readonly float[] speedFactor = { 0.8f, 1f, 1.3f, 1.7f };
        const string SpeedKey = "GTM.GrannySpeed";

        public static int GrannySpeed
        {
            get { return Mathf.Clamp(PlayerPrefs.GetInt(SpeedKey, 1), 0, SpeedNames.Length - 1); }
            set { PlayerPrefs.SetInt(SpeedKey, Mathf.Clamp(value, 0, SpeedNames.Length - 1)); PlayerPrefs.Save(); }
        }

        // what her chasing speed is multiplied by
        public static float SpeedFactor
        {
            get { return speedFactor[GrannySpeed]; }
        }

        // back to how a new install starts (the RESET code on the computer); the terms stay agreed
        public static void ResetChoices()
        {
            PlayerPrefs.SetInt(DifficultyKey, 2);
            PlayerPrefs.SetInt(LockKey, 0);
            PlayerPrefs.SetInt(HeightKey, 2);
            PlayerPrefs.SetInt(ModeKey, 0);
            PlayerPrefs.SetInt(SpeedKey, 1);
            PlayerPrefs.SetInt(NightKey, 0);
            PlayerPrefs.Save();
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
        public const int TermsVersion = 2;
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
            public float topSpeed;    // fastest the hands can pull the body along, metres a second
        }

        // A player is a little slower than the Gorilla Tag package makes them (it launches at up to 6.5 m/s, and
        // the hands pull as fast as the arms swing), so that Granny can catch someone who just runs. The game's
        // Granny runs at 1.4 to 3.2 metres a second (her speeds are 3 to 7 house units, which are 2.2 to the metre).
        // These three numbers are all that sets how fast a player can go.
        public static Body CurrentBody
        {
            get { return new Body { head = 0.16f, radius = 0.18f, jumpCap = 3.8f, jumpMul = 0.85f, topSpeed = 4.2f }; }
        }
    }
}
