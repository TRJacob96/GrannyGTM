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

        // How high the virtual floor is above the real floor is the HEIGHT choice on the start screen
        // (GTMSettings.FloorLift): the higher it is, the less the player has to bend to reach it.

        // never let the head be closer to the virtual floor than this (metres), e.g. when sitting on the real floor
        public const float MinHead = 0.55f;

        // The hand is a ball that touches the house. It sits this far ahead of the controller (metres, along the
        // way the controller points), which is where the middle of the visible hand is, and the ball is this big.
        // Before, the ball was near the wrist and the fingers went through the floor before anything was touched.
        public const float HandReach = 0.12f;
        public const float HandRadius = 0.075f;
    }
}
