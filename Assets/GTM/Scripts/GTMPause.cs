using UnityEngine;

namespace GTM
{
    // Freezes the house while the pause screen is up: time stops, so Granny, the doors, the clock and every sound
    // in the game stop with it, and everything carries on from the same moment when the game is resumed.
    //
    // The rig speeds time up at a few moments (the wake up at the start, the night after a catch). While the game
    // is paused that wish is only remembered, so the pause is never undone by accident.
    public static class GTMPause
    {
        static bool paused;
        static float scale = 1f;
        static float began;
        static float total;

        public static bool Paused
        {
            get { return paused; }
        }

        // all the real seconds spent paused so far; the rig uses it to keep its own timeouts from running out while
        // the game is standing still
        public static float Total
        {
            get { return total + (paused ? Time.unscaledTime - began : 0f); }
        }

        public static void Begin()
        {
            if (paused)
            {
                return;
            }
            paused = true;
            began = Time.unscaledTime;
            scale = Time.timeScale > 0.01f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            AudioListener.pause = true;
        }

        // back to how fast time was running
        public static void End()
        {
            if (!paused)
            {
                return;
            }
            paused = false;
            total += Time.unscaledTime - began;
            Time.timeScale = scale;
            AudioListener.pause = false;
        }

        // nothing stays frozen (the start screen, or the game is being left)
        public static void Clear()
        {
            if (paused)
            {
                total += Time.unscaledTime - began;
            }
            paused = false;
            scale = 1f;
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }

        // some of the game's own scripts set the time back to normal (a night starting, an options button); while the
        // pause screen is up that must not un-freeze anything
        public static void Hold()
        {
            if (!paused)
            {
                return;
            }
            if (Time.timeScale != 0f)
            {
                Time.timeScale = 0f;
            }
            if (!AudioListener.pause)
            {
                AudioListener.pause = true;
            }
        }

        // how fast time should run; while paused it is only kept for later
        public static void SetScale(float value)
        {
            if (paused)
            {
                scale = value;
            }
            else
            {
                Time.timeScale = value;
            }
        }
    }
}
