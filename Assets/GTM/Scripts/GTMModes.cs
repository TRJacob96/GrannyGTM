using UnityEngine;

namespace GTM
{
    // The game modes and Granny's speed, chosen in the settings room, carried out in the house.
    //
    //   Classic   nothing changes: five days, then the game's own ending.
    //   Endless   the game's day counter is put back before the fifth night ends, so the game never reaches its ending.
    //   One life  the counter is put forward, so the first catch makes the game show its own game over.
    //   Speed     a factor on how fast Granny runs when she hunts you (her walk around the house is left alone).
    //
    // The game keeps the day in startNewDay.daysCounter and adds one the moment a catch is over (endDay.EndDay is
    // running for the eight seconds or so the catch takes, and sets enDayStart while it does). The counter is
    // changed at the start of that, long before the game looks at it.
    public class GTMModes
    {
        endDay ender;
        startNewDay days;
        EnemyAIGranny granny;
        float nextFind;
        float nextPoll;
        bool speedDone;
        bool wasEnding;

        // called every frame while the game is running; it only looks a few times a second
        public void Tick()
        {
            if (Time.unscaledTime < nextPoll)
            {
                return;
            }
            nextPoll = Time.unscaledTime + 0.25f;
            Find();
            Speed();
            Caught();
        }

        void Find()
        {
            if ((ender != null && days != null && granny != null) || Time.unscaledTime < nextFind)
            {
                return;
            }
            nextFind = Time.unscaledTime + 1.5f;
            if (ender == null)
            {
                ender = One<endDay>();
            }
            if (days == null)
            {
                days = One<startNewDay>();
            }
            if (granny == null)
            {
                granny = One<EnemyAIGranny>();
            }
        }

        static T One<T>() where T : Component
        {
            T[] all = Resources.FindObjectsOfTypeAll<T>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].gameObject.scene.IsValid() && all[i].gameObject.scene.isLoaded)
                {
                    return all[i];
                }
            }
            return null;
        }

        // Her own Start sets how fast she runs for the difficulty, and it runs when she is first switched on (after
        // the wake up at the start). Until then the number is still zero, so wait for it and scale it once.
        void Speed()
        {
            if (speedDone || granny == null)
            {
                return;
            }
            float k = GTMSettings.SpeedFactor;
            if (Mathf.Abs(k - 1f) < 0.01f)
            {
                speedDone = true;
                return;
            }
            if (granny.grannysVarSpeed < 0.01f)
            {
                return;
            }
            granny.grannysVarSpeed *= k;
            granny.grannysAnimSpeed *= k;
            speedDone = true;
        }

        void Caught()
        {
            if (ender == null || days == null)
            {
                return;
            }
            bool ending = ender.enDayStart;
            if (ending && !wasEnding)
            {
                int mode = GTMSettings.Mode;
                if (mode == GTMSettings.ModeEndless && days.daysCounter >= 5f)
                {
                    // the game adds one: this is day 2 again instead of the ending
                    days.daysCounter = 1f;
                }
                else if (mode == GTMSettings.ModeOneLife)
                {
                    // the game adds one and reaches day 6: its own game over
                    days.daysCounter = 5f;
                }
            }
            wasEnding = ending;
        }
    }
}
