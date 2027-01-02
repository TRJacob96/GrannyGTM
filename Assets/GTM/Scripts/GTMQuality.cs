using System;
using UnityEngine;
using UnityEngine.XR;

namespace GTM
{
    // How sharp the picture is, against how hard the headset has to work. One choice, made in the settings tab of the
    // hand panel, saved, and applied when the game starts and when it is changed.
    //
    // What a level changes:
    //  - the size of the picture drawn for each eye (1.0 is what the headset suggests; more is crisper and costs more)
    //  - anisotropic filtering: floors, walls and ceilings seen at a slant keep their detail instead of going blurry
    //  - how much of the texture detail is thrown away (only on the lowest level)
    //  - how coarse the edges of the view are drawn (fixed foveated rendering) while playing
    // The textures themselves are imported at up to 2048 pixels and compressed (see GTM-README.md).
    public static class GTMQuality
    {
        public static readonly string[] Names = { "Fast", "Balanced", "Sharp", "Sharpest" };
        public static readonly string[] Notes =
        {
            "Softer picture, smoothest frames.",
            "Good picture, very smooth.",
            "Clear textures and edges (default).",
            "The crispest picture, heaviest on the headset."
        };

        static readonly float[] eyeScale = { 0.9f, 1.0f, 1.2f, 1.4f };
        static readonly int[] aniso = { 1, 2, 4, 8 };
        static readonly int[] foveation = { 3, 2, 1, 0 };
        static readonly int[] textureLimit = { 1, 0, 0, 0 };
        const string Key = "GTM.Quality";
        const int Default = 2;

        // the lowest level of texture detail the game has had to fall back to when the system ran short of memory
        static int memoryFloor;

        public static int Level
        {
            get { return Mathf.Clamp(PlayerPrefs.GetInt(Key, Default), 0, Names.Length - 1); }
            set
            {
                PlayerPrefs.SetInt(Key, Mathf.Clamp(value, 0, Names.Length - 1));
                PlayerPrefs.Save();
                Apply();
            }
        }

        // the edge blur used while playing (the menus always use a light one: they are full of small text)
        public static int FoveationLevel
        {
            get { return foveation[Level]; }
        }

        // the system said memory is short: never go back to full detail textures until the app is restarted
        public static void MemoryShort()
        {
            memoryFloor = Mathf.Max(memoryFloor, 1);
            try
            {
                QualitySettings.masterTextureLimit = Mathf.Max(QualitySettings.masterTextureLimit, memoryFloor);
            }
            catch (Exception e)
            {
                Debug.LogWarning("GTM: could not lower the texture detail: " + e.Message);
            }
        }

        public static void Apply()
        {
            int level = Level;
            try
            {
                QualitySettings.masterTextureLimit = Mathf.Max(textureLimit[level], memoryFloor);
                QualitySettings.anisotropicFiltering = aniso[level] > 1 ? AnisotropicFiltering.ForceEnable : AnisotropicFiltering.Enable;
                Texture.SetGlobalAnisotropicFilteringLimits(aniso[level], Mathf.Max(aniso[level], 2));
            }
            catch (Exception e)
            {
                Debug.LogWarning("GTM: could not set the texture filtering: " + e.Message);
            }
            try
            {
                XRSettings.eyeTextureResolutionScale = eyeScale[level];
            }
            catch (Exception e)
            {
                Debug.LogWarning("GTM: could not set the picture size: " + e.Message);
            }
            if (GTMCharacterStage.IsOpen)
            {
                GTMPerformance.Foveation(1);
            }
            else
            {
                GTMPerformance.Foveation(foveation[level]);
            }
        }
    }
}
