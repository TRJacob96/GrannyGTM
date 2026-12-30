using UnityEngine;

namespace GTM
{
    // Options chosen on the start screen.
    public static class GTMSettings
    {
        public static readonly string[] BrightnessNames = { "Dark", "Bright", "Brighter", "Full" };
        public static readonly string[] SizeNames = { "Small", "Medium", "Large" };

        // who hunts you in the house: Granny, Grandpa with his shotgun, or both
        public const int OnlyGranny = 0;
        public const int OnlyGrandpa = 1;
        public const int BothChase = 2;
        public static readonly string[] ChaserNames = { "Granny", "Grandpa", "Both" };

        // new keys: the brightness scale changed, and everybody should start on the brightest setting
        const string BrightnessKey = "GTM.Light";
        const string SizeKey = "GTM.Body";
        const string ChaserKey = "GTM.Chasers";

        public static int Brightness
        {
            get { return Mathf.Clamp(PlayerPrefs.GetInt(BrightnessKey, BrightnessNames.Length - 1), 0, BrightnessNames.Length - 1); }
            set { PlayerPrefs.SetInt(BrightnessKey, value); PlayerPrefs.Save(); }
        }

        public static int Size
        {
            get { return Mathf.Clamp(PlayerPrefs.GetInt(SizeKey, SizeNames.Length - 1), 0, SizeNames.Length - 1); }
            set { PlayerPrefs.SetInt(SizeKey, value); PlayerPrefs.Save(); }
        }

        public static int Chasers
        {
            get { return Mathf.Clamp(PlayerPrefs.GetInt(ChaserKey, BothChase), 0, ChaserNames.Length - 1); }
            set { PlayerPrefs.SetInt(ChaserKey, value); PlayerPrefs.Save(); }
        }

        public struct Body
        {
            public float rest;        // head height above the ground when standing up straight
            public float head;        // head collider radius
            public float radius;      // body collider radius
            public float jumpCap;     // fastest launch
            public float jumpMul;     // how much of the hand's speed a push turns into
        }

        // Granny is about 1.75 m tall. "Large" is a little smaller than her; the others are for smaller players.
        static readonly Body[] bodies =
        {
            new Body { rest = 1.00f, head = 0.15f, radius = 0.17f, jumpCap = 6.5f, jumpMul = 1.1f },
            new Body { rest = 1.20f, head = 0.16f, radius = 0.19f, jumpCap = 6.8f, jumpMul = 1.0f },
            new Body { rest = 1.40f, head = 0.17f, radius = 0.20f, jumpCap = 7.0f, jumpMul = 0.95f },
        };

        public static Body CurrentBody
        {
            get { return bodies[Size]; }
        }
    }
}
