using UnityEngine;
using UnityStandardAssets.Characters.FirstPerson;

namespace GTM
{
    // Falling hurts.
    //
    // GTMGorilla measures how a fall ends: the speed the body was going down when it stopped, in real metres a
    // second (a drop of h metres ends at about sqrt(2 * 9.81 * h)). Then:
    //   - about 2 metres or more (6 m/s) stings: the screen flashes red, both controllers buzz, the game's own hit
    //     sound plays and for a moment the body is knocked down, so no hand grips anything
    //   - about 5 metres or more (9.6 m/s) kills: it starts the game's own fall death, the same one its holes in the
    //     floor use, and the game takes the player to the next day
    // The game also marks two drops as deadly by itself (the hole in the attic floor and the pit in the yard start
    // a fall timer in its player controller); a real fall that starts in one of those kills, as it always did.
    //
    // One storey of the house is 2.6 to 3.2 metres, so going over the rail on the second floor stings, and a fall
    // from the top floor (the attic) down to the ground floor or the cellar kills.
    public class GTMFall
    {
        public const float StingSpeed = 6.0f;
        public const float KillSpeed = 9.6f;
        public const float DeadlyDropSpeed = 4.0f;

        public enum Result { None, Sting, Kill }

        float flagSince = -1f;
        float nextSting;

        // the game's deadly-drop flag only counts for a few seconds after a fall began
        public void Watch(FirstPersonController_Egen controller)
        {
            if (controller == null)
            {
                return;
            }
            if (!controller.fallTimerStarted)
            {
                flagSince = -1f;
                return;
            }
            if (flagSince < 0f)
            {
                flagSince = Time.unscaledTime;
            }
            else if (Time.unscaledTime - flagSince > 8f)
            {
                controller.fallTimerStarted = false;
                flagSince = -1f;
            }
        }

        public Result Landed(float speed, FirstPersonController_Egen controller, GTMGorilla gorilla, GTMFade fade)
        {
            bool deadlyDrop = controller != null && controller.fallTimerStarted && speed >= DeadlyDropSpeed;
            if ((speed >= KillSpeed || deadlyDrop) && Kill(controller))
            {
                flagSince = -1f;
                GTMInput.Buzz(true, 1f, 0.5f);
                GTMInput.Buzz(false, 1f, 0.5f);
                if (fade != null)
                {
                    fade.Flash(new Color(0.7f, 0f, 0f), 0.7f, 1.6f);
                }
                Debug.Log("GTM: a fall at " + speed.ToString("0.0") + " m/s killed the player" + (deadlyDrop ? " (a drop the game marks as deadly)" : ""));
                return Result.Kill;
            }
            if (speed >= StingSpeed && Time.unscaledTime >= nextSting)
            {
                nextSting = Time.unscaledTime + 1.5f;
                float hurt = Mathf.Clamp01((speed - StingSpeed) / (KillSpeed - StingSpeed));
                GTMInput.Buzz(true, 0.7f + 0.3f * hurt, 0.25f);
                GTMInput.Buzz(false, 0.7f + 0.3f * hurt, 0.25f);
                if (fade != null)
                {
                    fade.Flash(new Color(0.75f, 0.02f, 0.02f), 0.45f + 0.3f * hurt, 1.2f);
                }
                if (gorilla != null)
                {
                    gorilla.Stun(1f + 0.8f * hurt);
                }
                Sound(controller, false);
                Debug.Log("GTM: a fall at " + speed.ToString("0.0") + " m/s stung the player");
                return Result.Sting;
            }
            return Result.None;
        }

        static void Sound(FirstPersonController_Egen controller, bool land)
        {
            if (controller == null || controller.soundHolder == null)
            {
                return;
            }
            soundEffects fx = controller.soundHolder.GetComponent<soundEffects>();
            if (fx == null)
            {
                return;
            }
            if (land)
            {
                fx.playerLandSound();
            }
            else
            {
                fx.playerGetHit();
            }
        }

        // the game's own fall death (what its player controller does when a fall timer runs out)
        static bool Kill(FirstPersonController_Egen controller)
        {
            if (controller == null || controller.granny == null || controller.Player == null)
            {
                return false;
            }
            EnemyAIGranny granny = controller.granny.GetComponent<EnemyAIGranny>();
            playerCaught caught = controller.Player.GetComponent<playerCaught>();
            if (granny == null || caught == null)
            {
                return false;
            }
            controller.fallTimerStarted = false;
            controller.timeInAir = 0f;
            Sound(controller, true);
            granny.playerGetCaught = true;
            granny.playerFallDeath = true;
            caught.StartCoroutine(caught.fallingDead());
            return true;
        }
    }
}
