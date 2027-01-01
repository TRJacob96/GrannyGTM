using UnityEngine;

namespace GTM
{
    // How big the player is compared to Granny's house.
    //
    // The house is not built in metres. Granny is about 4.3 units tall, her eyes are at 3.97, and the player the
    // game was made for looks out from 3.4 units up: one real metre is about 2.2 units of house. A headset works in
    // real metres, so the whole rig (head, hands, body, speeds, gravity) is scaled by this number. Walking across a
    // room then feels like a room, and a player who stands up straight is a little smaller than Granny.
    public static class GTMWorld
    {
        // house units per real metre
        public const float Scale = 2.2f;

        // The virtual floor is this high above the real floor (metres). It is what makes the player "a little lower
        // to the ground": hands hanging from a standing body reach the ground after a small bend, and the hands are
        // always exactly where the real hands are.
        public const float FloorLift = 0.30f;

        // never let the head be closer to the virtual floor than this (metres), e.g. when sitting on the real floor
        public const float MinHead = 0.55f;
    }
}
