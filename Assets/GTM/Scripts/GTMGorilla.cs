using System;
using UnityEngine;

namespace GTM
{
    // Gorilla Tag movement.
    //
    // This is the locomotion of the "GorillaLocomotion" package by Another-Axiom
    // (https://github.com/Another-Axiom/GorillaLocomotion, MIT License, Copyright (c) 2021 Another-Axiom;
    // the licence text is in GTM-README.md). The rules are the package's own and are kept as they are:
    //  - a hand that touches a surface sticks to it, and while it stays planted the body moves the opposite way
    //  - the speed the body had while pushing is kept when the hand lets go, so pushes launch you and you bounce
    //  - velocityLimit / jumpMultiplier / maxJumpSpeed / the velocity history / the unstick check are unchanged
    //
    // What is different, so the old Granny house works with it:
    //  - hand and head queries ignore trigger volumes (the house is full of them) and the player's own colliders
    //  - the body capsule follows the head sideways (so a wall can not be walked or leaned through) but stands on a
    //    floor that is fixed in the room, so crouching, bending and standing up move the head one to one
    //  - the hands are exactly where the real hands are; the whole rig is scaled up to the size of the house
    //    (GTMWorld.Scale), and the virtual floor is a little above the real one, so a small bend reaches it
    //  - a wall grips a little: pushing straight off it works like anywhere else, but a pull along it only moves the
    //    body by a small share (the hand slides the rest), so a wall can be pushed off and held for a moment and
    //    still cannot be climbed to get away from Granny. Ceilings never grip. A hand never goes through anything.
    //  - the hands can only pull the body so fast (moveLimit), so a player is a little slower than in the package
    //  - a "hold" (a bear trap) keeps the head inside a small circle and takes away the launch
    //  - guards against NaN, a zero time step and controllers that blink in and out of tracking
    //
    // Nothing here reads a thumbstick.
    public class GTMGorilla
    {
        // ---------------------------------------------------------------- package values
        public int velocityHistorySize = 8;
        public float maxArmLength = 1.6f;
        public float unStickDistance = 1f;
        public float velocityLimit = 0.4f;
        public float maxJumpSpeed = 6.5f;
        public float jumpMultiplier = 1.1f;
        public float minimumRaycastDistance = GTMWorld.HandRadius;
        public float defaultSlideFactor = 0.03f;
        public float defaultPrecision = 0.995f;
        public Vector3 rightHandOffset = new Vector3(0f, 0f, GTMWorld.HandReach);
        public Vector3 leftHandOffset = new Vector3(0f, 0f, GTMWorld.HandReach);
        public bool disableMovement;

        // ---------------------------------------------------------------- the body
        public float worldScale = GTMWorld.Scale;   // house units in a real metre
        public float floorLift = GTMSettings.FloorLift;      // how far the virtual floor is above the real one, metres
        public float headRadius = 0.16f;      // real metres, like everything the headset sees
        public float bodyRadius = 0.18f;
        public float floorLocal;              // the virtual floor, in the headset's space (metres): the capsule stands on it
        public float slipperyBelow = 0.55f;   // a surface whose normal points up less than this is a wall: little grip
        public float ceilingBelow = -0.3f;    // a surface facing down more than this is a ceiling: no grip at all
        public float wallGrip = 0.5f;         // share of a pull along a wall (sideways) that moves the body
        public float wallClimb = 0.1f;        // share of a pull that would lift the body up a wall
        public float wallFall = 0.6f;         // share of a pull that would lower the body down a wall
        public float moveLimit = 100f;        // fastest the hands can pull the body, real metres a second
        public int layer = 3;                 // an unused layer: Granny's eyes and rays do not look for it

        public bool wasLeftHandTouching;
        public bool wasRightHandTouching;

        // called when a hand lands on something (true = right hand): used for the buzz in the controller
        public Action<bool> onHandHit;

        // called when a fall ends, with how fast the body was going down (real metres a second)
        public Action<float> onLanded;

        // ---------------------------------------------------------------- objects
        Rigidbody body;
        Transform rootT, headT, bodyT, leftHandT, rightHandT, leftFollower, rightFollower;
        SphereCollider headCollider;
        CapsuleCollider bodyCollider;
        Transform proxy;

        // slippery surfaces: set by the last cast (ceilings, and everything while stunned, never grip; walls grip a little)
        bool lastCastSlippery;
        bool lastCastWall;
        float peakFall;
        float stunUntil;
        const float FallNotice = 3f;          // landings slower than this (real metres a second) are not reported
        Vector3 lastCastNormal = Vector3.up;

        // being held (caught in a trap)
        bool holding;
        Vector3 holdCenter;
        float holdRadius;

        Vector3 lastLeftHandPosition, lastRightHandPosition, lastHeadPosition, lastPosition;
        Vector3[] velocityHistory;
        int velocityIndex;
        Vector3 currentVelocity, denormalizedVelocityAverage;

        Vector3 prevLeftLocal, prevRightLocal, prevHeadLocal;
        bool haveLeft, haveRight, hadLeft, hadRight, hadHead;

        readonly RaycastHit[] hits = new RaycastHit[48];
        int mask = Physics.DefaultRaycastLayers;
        bool frozen = true;
        bool ready;

        const float MaxStep = 0.9f;           // the body never moves further than this in one frame

        // ---------------------------------------------------------------- access
        public bool Ready { get { return ready; } }
        public bool Frozen { get { return frozen; } }
        public Transform Root { get { return rootT; } }
        public Transform Head { get { return headT; } }
        public Vector3 HeadWorld { get { return headT.position; } }
        public Quaternion HeadRotation { get { return headT.rotation; } }
        // where the hands are drawn: where the real ones are, or stopped at the surface they are pushing on
        public Vector3 LeftHand { get { return frozen ? CurrentLeftHandPosition() : leftFollower.position; } }
        public Vector3 RightHand { get { return frozen ? CurrentRightHandPosition() : rightFollower.position; } }
        public Quaternion LeftHandRotation { get { return leftHandT.rotation; } }
        public Quaternion RightHandRotation { get { return rightHandT.rotation; } }
        public Vector3 Velocity { get { return body != null && !body.isKinematic ? body.velocity : Vector3.zero; } }
        public bool IsGrounded { get { return wasLeftHandTouching || wasRightHandTouching; } }
        public bool Holding { get { return holding; } }
        // knocked down: the hands grip nothing for a moment
        public bool Stunned { get { return Time.unscaledTime < stunUntil; } }
        // the floor under the head, in the world
        public float FloorWorldY { get { return rootT.position.y + floorLocal * worldScale; } }
        // how far the head is above that floor, in the world
        public float HeadHeightWorld { get { return headT.position.y - FloorWorldY; } }

        public bool IsHandTouching(bool forLeftHand)
        {
            return forLeftHand ? wasLeftHandTouching : wasRightHandTouching;
        }

        // ---------------------------------------------------------------- building

        public void Create(Transform parent)
        {
            GameObject go = new GameObject("GTM Gorilla");
            go.layer = layer;
            rootT = go.transform;
            rootT.SetParent(parent, false);
            rootT.localScale = Vector3.one * worldScale;

            // the same body as the package's "Gorilla Rig" prefab
            body = go.AddComponent<Rigidbody>();
            body.mass = 1f;
            body.drag = 0f;
            body.angularDrag = 0.05f;
            body.useGravity = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.constraints = RigidbodyConstraints.FreezeRotation;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.sleepThreshold = 0f;                // never falls asleep standing still
            body.maxDepenetrationVelocity = 4f * worldScale;      // if it ever starts inside something, ease out of it
            body.isKinematic = true;
            // the house is bigger than the world the physics engine thinks in: gravity is stronger by the same factor
            GTMExtraGravity extra = go.AddComponent<GTMExtraGravity>();
            extra.body = body;
            extra.extra = worldScale - 1f;

            headT = Child(rootT, "Head");
            headCollider = headT.gameObject.AddComponent<SphereCollider>();
            headCollider.radius = headRadius;

            bodyT = Child(rootT, "Body");
            bodyCollider = bodyT.gameObject.AddComponent<CapsuleCollider>();
            bodyCollider.direction = 1;
            bodyCollider.radius = bodyRadius;
            bodyCollider.height = BodyHeight();
            bodyCollider.center = Vector3.zero;

            leftHandT = Child(rootT, "Left Hand");
            rightHandT = Child(rootT, "Right Hand");
            leftFollower = Child(parent, "Left Hand Follower");
            rightFollower = Child(parent, "Right Hand Follower");

            velocityHistory = new Vector3[Mathf.Max(1, velocityHistorySize)];
        }

        Transform Child(Transform parent, string name)
        {
            GameObject go = new GameObject(name);
            go.layer = layer;
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        // Applies a body size (real metres).
        public void Configure(float head, float bodyRad, float jumpCap, float jumpMul, float topSpeed)
        {
            headRadius = head;
            bodyRadius = bodyRad;
            maxJumpSpeed = jumpCap;
            jumpMultiplier = jumpMul;
            moveLimit = topSpeed;
            if (headCollider != null)
            {
                headCollider.radius = headRadius;
                bodyCollider.radius = bodyRadius;
                bodyCollider.height = BodyHeight();
            }
        }

        // The body capsule reaches from the floor up to just under the head, so crouching lowers it (and lets you
        // go under things) and standing up raises it. Real metres.
        float BodyHeight()
        {
            float h = headT != null ? headT.localPosition.y - floorLocal - 0.22f : 0f;
            return Mathf.Clamp(h, bodyRadius * 2f + 0.02f, 1.7f);
        }

        // Hold the head inside a circle (a bear trap). The hands stay free, the launch is taken away.
        public void SetHold(bool on, Vector3 center, float radiusMetres)
        {
            holding = on;
            holdCenter = center;
            holdRadius = Mathf.Max(0.1f, radiusMetres);
        }

        // Knocked down (a hard landing): for a moment no hand grips anything, so there is nothing to push off.
        public void Stun(float seconds)
        {
            stunUntil = Mathf.Max(stunUntil, Time.unscaledTime + seconds);
        }

        public void Destroy()
        {
            if (rootT != null)
            {
                UnityEngine.Object.Destroy(rootT.gameObject);
            }
            if (leftFollower != null)
            {
                UnityEngine.Object.Destroy(leftFollower.gameObject);
            }
            if (rightFollower != null)
            {
                UnityEngine.Object.Destroy(rightFollower.gameObject);
            }
            ready = false;
        }

        // The player's own colliders (Granny's player object) must never be a surface and never push the body.
        public void Ignore(Transform other)
        {
            proxy = other;
            if (other == null || headCollider == null)
            {
                return;
            }
            Collider[] all = other.GetComponentsInChildren<Collider>(false);
            for (int i = 0; i < all.Length; i++)
            {
                Collider c = all[i];
                if (c == null || !c.enabled || !c.gameObject.activeInHierarchy)
                {
                    continue;
                }
                Physics.IgnoreCollision(headCollider, c, true);
                Physics.IgnoreCollision(bodyCollider, c, true);
            }
        }

        // ---------------------------------------------------------------- placing

        public void SetFrozen(bool freeze)
        {
            if (body == null || frozen == freeze)
            {
                return;
            }
            frozen = freeze;
            peakFall = 0f;
            if (freeze)
            {
                if (!body.isKinematic)
                {
                    body.velocity = Vector3.zero;
                }
                body.isKinematic = true;
            }
            else
            {
                body.isKinematic = false;
                body.velocity = Vector3.zero;
                ResetMotion();
            }
        }

        // Puts the rig where the head ends up at "headWorld", facing "yaw", given where the headset is in its own space.
        public void PlaceHead(Vector3 headWorld, float yaw, Vector3 trackedHead)
        {
            if (!Finite(headWorld) || !Finite(trackedHead))
            {
                return;
            }
            bool wasKinematic = body.isKinematic;
            body.isKinematic = true;
            rootT.rotation = Quaternion.Euler(0f, yaw, 0f);
            rootT.position = headWorld - rootT.rotation * (trackedHead * worldScale);
            headT.localPosition = trackedHead;
            // the virtual floor is a little above the real one, and never closer to the head than a crouch
            floorLocal = Mathf.Min(floorLift, trackedHead.y - GTMWorld.MinHead);
            holding = false;
            ready = true;
            body.isKinematic = wasKinematic;
            ResetMotion();
        }

        // moves the whole rig, for the times the game itself puts the player somewhere else
        public void Shift(Vector3 delta)
        {
            if (!ready || !Finite(delta))
            {
                return;
            }
            bool wasKinematic = body.isKinematic;
            body.isKinematic = true;
            rootT.position += delta;
            body.isKinematic = wasKinematic;
            ResetMotion();
        }

        // forget everything about the hands and the speed: nothing is touching and nothing is moving
        public void ResetMotion()
        {
            if (!ready)
            {
                return;
            }
            if (!body.isKinematic)
            {
                body.velocity = Vector3.zero;
            }
            for (int i = 0; i < velocityHistory.Length; i++)
            {
                velocityHistory[i] = Vector3.zero;
            }
            velocityIndex = 0;
            currentVelocity = Vector3.zero;
            denormalizedVelocityAverage = Vector3.zero;
            peakFall = 0f;
            lastPosition = rootT.position;
            SyncBody();
            lastHeadPosition = headT.position;
            lastLeftHandPosition = CurrentLeftHandPosition();
            lastRightHandPosition = CurrentRightHandPosition();
            wasLeftHandTouching = false;
            wasRightHandTouching = false;
            leftFollower.position = lastLeftHandPosition;
            rightFollower.position = lastRightHandPosition;
        }

        // Where the headset and the controllers are, in the headset's own space. A hand that is not tracked stays
        // where it was.
        public void SetTracking(Vector3 headPos, Quaternion headRot, bool leftOk, Vector3 leftPos, Quaternion leftRot, bool rightOk, Vector3 rightPos, Quaternion rightRot)
        {
            if (rootT == null || !Finite(headPos))
            {
                return;
            }
            bool headJumped = hadHead && (headPos - prevHeadLocal).sqrMagnitude > 2.25f;
            prevHeadLocal = headPos;
            hadHead = true;
            headT.localPosition = headPos;
            headT.localRotation = headRot;

            haveLeft = leftOk && Finite(leftPos);
            haveRight = rightOk && Finite(rightPos);
            bool resetLeft = false;
            bool resetRight = false;
            if (haveLeft)
            {
                Vector3 v = leftPos;
                resetLeft = !hadLeft || (v - prevLeftLocal).sqrMagnitude > 2.25f;
                prevLeftLocal = v;
                leftHandT.localPosition = v;
                leftHandT.localRotation = leftRot;
            }
            if (haveRight)
            {
                Vector3 v = rightPos;
                resetRight = !hadRight || (v - prevRightLocal).sqrMagnitude > 2.25f;
                prevRightLocal = v;
                rightHandT.localPosition = v;
                rightHandT.localRotation = rightRot;
            }
            hadLeft = haveLeft;
            hadRight = haveRight;
            if (!ready)
            {
                return;
            }
            SyncBody();
            if (headJumped)
            {
                ResetMotion();
                return;
            }
            if (resetLeft)
            {
                lastLeftHandPosition = CurrentLeftHandPosition();
                wasLeftHandTouching = false;
            }
            if (resetRight)
            {
                lastRightHandPosition = CurrentRightHandPosition();
                wasRightHandTouching = false;
            }
        }

        // only the head moved (called right before drawing, with the newest pose)
        public void SetHead(Vector3 headPos, Quaternion headRot)
        {
            if (rootT == null || !Finite(headPos))
            {
                return;
            }
            headT.localPosition = headPos;
            headT.localRotation = headRot;
        }

        void SyncBody()
        {
            Vector3 head = headT.position;
            float h = BodyHeight();
            if (Mathf.Abs(bodyCollider.height - h) > 0.004f)
            {
                bodyCollider.height = h;
            }
            float bottom = rootT.position.y + floorLocal * worldScale;
            bodyT.SetPositionAndRotation(new Vector3(head.x, bottom + h * worldScale * 0.5f, head.z), Quaternion.identity);
        }

        // ---------------------------------------------------------------- hands

        Vector3 CurrentLeftHandPosition()
        {
            return Reach(leftHandT, leftHandOffset);
        }

        Vector3 CurrentRightHandPosition()
        {
            return Reach(rightHandT, rightHandOffset);
        }

        Vector3 Reach(Transform hand, Vector3 offset)
        {
            Vector3 head = headT.position;
            Vector3 p = hand.position + hand.rotation * (offset * worldScale);
            Vector3 d = p - head;
            float m = d.magnitude;
            float longest = maxArmLength * worldScale;
            if (m < longest)
            {
                return p;
            }
            return head + d / m * longest;
        }

        // ---------------------------------------------------------------- one frame (the package's Update)

        public void Tick(float dt)
        {
            if (!ready || frozen || body.isKinematic || rootT == null)
            {
                return;
            }
            if (!(dt > 0.0001f))
            {
                return;                      // paused
            }
            if (dt > 0.1f)
            {
                ResetMotion();               // the frame hitched; do not trust the hand speeds
                return;
            }

            bool leftHandColliding = false;
            bool rightHandColliding = false;
            Vector3 finalPosition;
            Vector3 rigidBodyMovement = Vector3.zero;
            Vector3 firstIterationLeftHand = Vector3.zero;
            Vector3 firstIterationRightHand = Vector3.zero;
            Vector3 slipLeft = Vector3.zero;      // what a wall (or the speed limit) did not let the body follow along the
            Vector3 slipRight = Vector3.zero;     // surface: the planted hand slides by that much instead
            Vector3 normalLeft = Vector3.up;      // the surface each planted hand is pressing on
            Vector3 normalRight = Vector3.up;
            RaycastHit hitInfo;

            // everything the package measures in metres is measured in house units here
            float S = worldScale;
            float handR = minimumRaycastDistance * S;
            float headR = headRadius * S;

            SyncBody();
            WatchFall(S);

            //left hand

            Vector3 distanceTraveled = CurrentLeftHandPosition() - lastLeftHandPosition + Vector3.down * 2f * 9.8f * dt * dt * S;

            // a wall stops the hand but does not grip: the cast is made first, so the flag it sets is read right after
            if (IterativeCollisionSphereCast(lastLeftHandPosition, handR, distanceTraveled, defaultPrecision, out finalPosition, true) && !lastCastSlippery)
            {
                //this lets you stick to the position you touch, as long as you keep touching the surface this will be the zero point for that hand
                if (wasLeftHandTouching)
                {
                    firstIterationLeftHand = lastLeftHandPosition - CurrentLeftHandPosition();
                }
                else
                {
                    firstIterationLeftHand = finalPosition - CurrentLeftHandPosition();
                }
                normalLeft = lastCastNormal;
                if (lastCastWall)
                {
                    firstIterationLeftHand = WallPull(firstIterationLeftHand, lastCastNormal, out slipLeft);
                }
                body.velocity = Vector3.zero;

                leftHandColliding = true;
            }

            //right hand

            distanceTraveled = CurrentRightHandPosition() - lastRightHandPosition + Vector3.down * 2f * 9.8f * dt * dt * S;

            if (IterativeCollisionSphereCast(lastRightHandPosition, handR, distanceTraveled, defaultPrecision, out finalPosition, true) && !lastCastSlippery)
            {
                if (wasRightHandTouching)
                {
                    firstIterationRightHand = lastRightHandPosition - CurrentRightHandPosition();
                }
                else
                {
                    firstIterationRightHand = finalPosition - CurrentRightHandPosition();
                }
                normalRight = lastCastNormal;
                if (lastCastWall)
                {
                    firstIterationRightHand = WallPull(firstIterationRightHand, lastCastNormal, out slipRight);
                }

                body.velocity = Vector3.zero;

                rightHandColliding = true;
            }

            //average or add

            if ((leftHandColliding || wasLeftHandTouching) && (rightHandColliding || wasRightHandTouching))
            {
                //this lets you grab stuff with both hands at the same time
                rigidBodyMovement = (firstIterationLeftHand + firstIterationRightHand) / 2;
            }
            else
            {
                rigidBodyMovement = firstIterationLeftHand + firstIterationRightHand;
            }

            // The hands can only pull the body so fast. What the body could not follow along the surface is slid away
            // (the hand slides, so nothing springs back afterwards). What it could not follow straight into or out of
            // the surface is NOT slid: a hard slam puts the real hand well into the floor, and the hand that is drawn
            // has to stay on top of it while the body catches up over the next few frames. (Sliding that part too is
            // what once put the drawn hand, and the place it stays planted at, inside the floor.)
            float pullCap = moveLimit * S * dt;
            if (rigidBodyMovement.sqrMagnitude > pullCap * pullCap)
            {
                Vector3 capped = rigidBodyMovement.normalized * pullCap;
                Vector3 extra = rigidBodyMovement - capped;
                if (leftHandColliding)
                {
                    slipLeft += Along(extra, normalLeft);
                }
                if (rightHandColliding)
                {
                    slipRight += Along(extra, normalRight);
                }
                rigidBodyMovement = capped;
            }

            //check valid head movement

            if (IterativeCollisionSphereCast(lastHeadPosition, headR, headT.position + rigidBodyMovement - lastHeadPosition, defaultPrecision, out finalPosition, false))
            {
                rigidBodyMovement = finalPosition - lastHeadPosition;
                //last check to make sure the head won't phase through geometry
                Vector3 headTravel = headT.position - lastHeadPosition + rigidBodyMovement;
                if (RaycastGL(lastHeadPosition, headTravel, headTravel.magnitude + headR * defaultPrecision * 0.999f, out hitInfo))
                {
                    rigidBodyMovement = lastHeadPosition - headT.position;
                }
            }

            if (!Finite(rigidBodyMovement))
            {
                rigidBodyMovement = Vector3.zero;
            }
            else if (rigidBodyMovement.sqrMagnitude > MaxStep * S * MaxStep * S)
            {
                rigidBodyMovement = rigidBodyMovement.normalized * MaxStep * S;
            }
            if (holding)
            {
                // caught: the head can wriggle a little, but it cannot leave the trap, and there is no launch.
                // A head that is already outside the circle is drawn in, not thrown in.
                body.velocity = Vector3.zero;
                Vector3 off = headT.position + rigidBodyMovement - holdCenter;
                off.y = 0f;
                float far = off.magnitude;
                float limit = holdRadius * S;
                if (far > limit && far > 0.0001f)
                {
                    Vector3 outward = off / far;
                    float asked = Mathf.Max(0f, Vector3.Dot(rigidBodyMovement, outward));
                    float cut = Mathf.Min(far - limit, asked + 2.5f * S * dt);
                    rigidBodyMovement -= outward * cut;
                }
            }
            if (rigidBodyMovement != Vector3.zero)
            {
                rootT.position = rootT.position + rigidBodyMovement;
            }

            lastHeadPosition = headT.position;

            lastLeftHandPosition -= slipLeft;
            lastRightHandPosition -= slipRight;

            //do final left hand position

            distanceTraveled = CurrentLeftHandPosition() - lastLeftHandPosition;

            if (IterativeCollisionSphereCast(lastLeftHandPosition, handR, distanceTraveled, defaultPrecision, out finalPosition, !((leftHandColliding || wasLeftHandTouching) && (rightHandColliding || wasRightHandTouching))))
            {
                if (lastCastSlippery)
                {
                    lastLeftHandPosition = SlideAlongWall(lastLeftHandPosition, CurrentLeftHandPosition(), finalPosition, handR);
                }
                else
                {
                    lastLeftHandPosition = finalPosition;
                    leftHandColliding = true;
                }
            }
            else
            {
                lastLeftHandPosition = CurrentLeftHandPosition();
            }

            //do final right hand position

            distanceTraveled = CurrentRightHandPosition() - lastRightHandPosition;

            if (IterativeCollisionSphereCast(lastRightHandPosition, handR, distanceTraveled, defaultPrecision, out finalPosition, !((leftHandColliding || wasLeftHandTouching) && (rightHandColliding || wasRightHandTouching))))
            {
                if (lastCastSlippery)
                {
                    lastRightHandPosition = SlideAlongWall(lastRightHandPosition, CurrentRightHandPosition(), finalPosition, handR);
                }
                else
                {
                    lastRightHandPosition = finalPosition;
                    rightHandColliding = true;
                }
            }
            else
            {
                lastRightHandPosition = CurrentRightHandPosition();
            }

            StoreVelocities(dt);

            if ((rightHandColliding || leftHandColliding) && !disableMovement && !holding)
            {
                if (denormalizedVelocityAverage.magnitude > velocityLimit * S)
                {
                    if (denormalizedVelocityAverage.magnitude * jumpMultiplier > maxJumpSpeed * S)
                    {
                        body.velocity = denormalizedVelocityAverage.normalized * maxJumpSpeed * S;
                    }
                    else
                    {
                        body.velocity = jumpMultiplier * denormalizedVelocityAverage;
                    }
                }
            }

            //check to see if left hand is stuck and we should unstick it

            if (leftHandColliding && (CurrentLeftHandPosition() - lastLeftHandPosition).magnitude > unStickDistance * S && !SphereCastGL(headT.position, handR * defaultPrecision, CurrentLeftHandPosition() - headT.position, (CurrentLeftHandPosition() - headT.position).magnitude - handR, out hitInfo))
            {
                lastLeftHandPosition = CurrentLeftHandPosition();
                leftHandColliding = false;
            }

            //check to see if right hand is stuck and we should unstick it

            if (rightHandColliding && (CurrentRightHandPosition() - lastRightHandPosition).magnitude > unStickDistance * S && !SphereCastGL(headT.position, handR * defaultPrecision, CurrentRightHandPosition() - headT.position, (CurrentRightHandPosition() - headT.position).magnitude - handR, out hitInfo))
            {
                lastRightHandPosition = CurrentRightHandPosition();
                rightHandColliding = false;
            }

            if (!Finite(lastLeftHandPosition))
            {
                lastLeftHandPosition = CurrentLeftHandPosition();
            }
            if (!Finite(lastRightHandPosition))
            {
                lastRightHandPosition = CurrentRightHandPosition();
            }
            leftFollower.position = lastLeftHandPosition;
            rightFollower.position = lastRightHandPosition;

            if (leftHandColliding && !wasLeftHandTouching && onHandHit != null)
            {
                onHandHit(false);
            }
            if (rightHandColliding && !wasRightHandTouching && onHandHit != null)
            {
                onHandHit(true);
            }
            wasLeftHandTouching = leftHandColliding;
            wasRightHandTouching = rightHandColliding;
        }

        bool IterativeCollisionSphereCast(Vector3 startPosition, float sphereRadius, Vector3 movementVector, float precision, out Vector3 endPosition, bool singleHand)
        {
            RaycastHit hitInfo;
            Vector3 movementToProjectedAboveCollisionPlane;
            float slipPercentage;
            //first spherecast from the starting position to the final position
            if (CollisionsSphereCast(startPosition, sphereRadius * precision, movementVector, precision, out endPosition, out hitInfo))
            {
                // what kind of surface the hand met first: a steep one (a wall, a ceiling) is slippery
                lastCastNormal = hitInfo.normal;
                lastCastWall = hitInfo.normal.y < slipperyBelow;
                lastCastSlippery = hitInfo.normal.y < ceilingBelow || Stunned;

                //if we hit a surface, do a bit of a slide. this makes it so if you grab with two hands you don't stick 100%, and if you're pushing along a surface while braced with your head, your hand will slide a bit

                //take the surface normal that we hit, then along that plane, do a spherecast to a position a small distance away to account for moving perpendicular to that surface
                Vector3 firstPosition = endPosition;
                slipPercentage = !singleHand ? defaultSlideFactor : 0.001f;
                movementToProjectedAboveCollisionPlane = Vector3.ProjectOnPlane(startPosition + movementVector - firstPosition, hitInfo.normal) * slipPercentage;
                if (CollisionsSphereCast(endPosition, sphereRadius, movementToProjectedAboveCollisionPlane, precision * precision, out endPosition, out hitInfo))
                {
                    //if we hit trying to move perpendicularly, stop there and our end position is the final spot we hit
                    return true;
                }
                //if not, try to move closer towards the true point to account for the fact that the movement along the normal of the hit could have moved you away from the surface
                else if (CollisionsSphereCast(movementToProjectedAboveCollisionPlane + firstPosition, sphereRadius, startPosition + movementVector - (movementToProjectedAboveCollisionPlane + firstPosition), precision * precision * precision, out endPosition, out hitInfo))
                {
                    //if we hit, then return the spot we hit
                    return true;
                }
                else
                {
                    //this shouldn't really happen, since this means that the sliding motion got you around some corner or something and let you get to your final point. back off because something strange happened, so just don't do the slide
                    endPosition = firstPosition;
                    return true;
                }
            }
            //as kind of a sanity check, try a smaller spherecast. this accounts for times when the original spherecast was already touching a surface so it didn't trigger correctly
            else if (CollisionsSphereCast(startPosition, sphereRadius * precision * 0.66f, movementVector.normalized * (movementVector.magnitude + sphereRadius * precision * 0.34f), precision * 0.66f, out endPosition, out hitInfo))
            {
                lastCastNormal = hitInfo.normal;
                lastCastWall = hitInfo.normal.y < slipperyBelow;
                lastCastSlippery = hitInfo.normal.y < ceilingBelow || Stunned;
                endPosition = startPosition;
                return true;
            }
            else
            {
                lastCastSlippery = false;
                lastCastWall = false;
                endPosition = Vector3.zero;
                return false;
            }
        }

        bool CollisionsSphereCast(Vector3 startPosition, float sphereRadius, Vector3 movementVector, float precision, out Vector3 finalPosition, out RaycastHit hitInfo)
        {
            //kind of like a souped up spherecast. includes checks to make sure that the sphere we're using, if it touches a surface, is pushed away the correct distance (the original sphereradius distance). since you might
            //be pushing into sharp corners, this might not always be valid, so that's what the extra checks are for

            //initial spherecase
            RaycastHit innerHit;
            if (SphereCastGL(startPosition, sphereRadius * precision, movementVector, movementVector.magnitude + sphereRadius * (1 - precision), out hitInfo))
            {
                //if we hit, we're trying to move to a position a sphereradius distance from the normal
                finalPosition = hitInfo.point + hitInfo.normal * sphereRadius;

                //check a spherecase from the original position to the intended final position
                Vector3 toFinal = finalPosition - startPosition;
                if (SphereCastGL(startPosition, sphereRadius * precision * precision, toFinal, toFinal.magnitude + sphereRadius * (1 - precision * precision), out innerHit))
                {
                    finalPosition = startPosition + toFinal.normalized * Mathf.Max(0, hitInfo.distance - sphereRadius * (1f - precision * precision));
                    hitInfo = innerHit;
                }
                //bonus raycast check to make sure that something odd didn't happen with the spherecast. helps prevent clipping through geometry
                else if (RaycastGL(startPosition, toFinal, toFinal.magnitude + sphereRadius * precision * precision * 0.999f, out innerHit))
                {
                    finalPosition = startPosition;
                    hitInfo = innerHit;
                    return true;
                }
                return true;
            }
            //anti-clipping through geometry check
            else if (RaycastGL(startPosition, movementVector, movementVector.magnitude + sphereRadius * precision * 0.999f, out hitInfo))
            {
                finalPosition = startPosition;
                return true;
            }
            else
            {
                finalPosition = Vector3.zero;
                return false;
            }
        }

        // A hand planted on a wall. "pull" is how far the body would have to move to keep the hand where it is.
        // Straight off the wall (a push) is given in full. Along the wall only a share is given: a little of a
        // sideways pull, very little of a pull that lifts the body, more of one that lowers it. What is not given
        // is returned as "slip", and the hand slides along the wall by that much.
        Vector3 WallPull(Vector3 pull, Vector3 normal, out Vector3 slip)
        {
            Vector3 away = normal * Vector3.Dot(pull, normal);
            Vector3 along = pull - away;
            Vector3 up = Vector3.ProjectOnPlane(Vector3.up, normal);
            Vector3 given = away;
            if (up.sqrMagnitude > 0.0001f)
            {
                up.Normalize();
                float vertical = Vector3.Dot(along, up);
                Vector3 sideways = along - up * vertical;
                given += sideways * wallGrip + up * (vertical * (vertical > 0f ? wallClimb : wallFall));
            }
            else
            {
                given += along * wallGrip;
            }
            slip = pull - given;
            if (!Finite(slip))
            {
                slip = Vector3.zero;
            }
            return given;
        }

        // the part of v that runs along a surface with this normal
        static Vector3 Along(Vector3 v, Vector3 normal)
        {
            return v - normal * Vector3.Dot(v, normal);
        }

        // A fall ends when the body stops going down (the hands can stop it at once). The fastest it went down on
        // the way is how hard it lands.
        void WatchFall(float S)
        {
            float v = body.velocity.y / S;
            if (v < -0.5f)
            {
                peakFall = Mathf.Max(peakFall, -v);
            }
            else if (peakFall > 0f)
            {
                float speed = peakFall;
                peakFall = 0f;
                if (speed >= FallNotice && onLanded != null)
                {
                    onLanded(speed);
                }
            }
        }

        // A hand that pushes into a wall is stopped by it but slides along it: the place it wants to be, with
        // whatever of it is inside the wall taken out.
        Vector3 SlideAlongWall(Vector3 from, Vector3 want, Vector3 resting, float radius)
        {
            Vector3 n = lastCastNormal;
            float into = Vector3.Dot(want - resting, n);
            Vector3 slid = into < 0f ? want - n * into : want;
            Vector3 move = slid - from;
            RaycastHit h;
            Vector3 end;
            if (move.sqrMagnitude > 0.000001f && CollisionsSphereCast(from, radius, move, defaultPrecision, out end, out h))
            {
                return end;
            }
            return slid;
        }

        public void Turn(float degrees)
        {
            if (!ready)
            {
                return;
            }
            rootT.RotateAround(headT.position, Vector3.up, degrees);
            denormalizedVelocityAverage = Quaternion.Euler(0, degrees, 0) * denormalizedVelocityAverage;
            for (int i = 0; i < velocityHistory.Length; i++)
            {
                velocityHistory[i] = Quaternion.Euler(0, degrees, 0) * velocityHistory[i];
            }
        }

        void StoreVelocities(float dt)
        {
            velocityIndex = (velocityIndex + 1) % velocityHistory.Length;
            Vector3 oldestVelocity = velocityHistory[velocityIndex];
            currentVelocity = (rootT.position - lastPosition) / dt;
            if (!Finite(currentVelocity))
            {
                currentVelocity = Vector3.zero;
            }
            denormalizedVelocityAverage += (currentVelocity - oldestVelocity) / (float)velocityHistory.Length;
            if (!Finite(denormalizedVelocityAverage))
            {
                denormalizedVelocityAverage = Vector3.zero;
            }
            velocityHistory[velocityIndex] = currentVelocity;
            lastPosition = rootT.position;
        }

        // ---------------------------------------------------------------- queries
        // The package asks Physics for the first thing a cast meets. Here the cast is asked for everything and the
        // nearest thing that is not the player's own body is used, and triggers are never surfaces.

        bool SphereCastGL(Vector3 origin, float radius, Vector3 movement, float maxDistance, out RaycastHit best)
        {
            best = default(RaycastHit);
            float len = movement.magnitude;
            if (!(len > 0.000001f) || !(maxDistance > 0f) || !(radius > 0f))
            {
                return false;
            }
            int n = Physics.SphereCastNonAlloc(origin, radius, movement / len, hits, maxDistance, mask, QueryTriggerInteraction.Ignore);
            return Nearest(n, out best);
        }

        bool RaycastGL(Vector3 origin, Vector3 direction, float maxDistance, out RaycastHit best)
        {
            best = default(RaycastHit);
            float len = direction.magnitude;
            if (!(len > 0.000001f) || !(maxDistance > 0f))
            {
                return false;
            }
            int n = Physics.RaycastNonAlloc(origin, direction / len, hits, maxDistance, mask, QueryTriggerInteraction.Ignore);
            return Nearest(n, out best);
        }

        bool Nearest(int count, out RaycastHit best)
        {
            best = default(RaycastHit);
            float nearest = float.MaxValue;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                RaycastHit h = hits[i];
                if (h.collider == null || Mine(h.collider))
                {
                    continue;
                }
                // a cast that starts inside something reports it with no position; there is nothing to stand on there
                if (h.distance <= 0f && h.point == Vector3.zero)
                {
                    continue;
                }
                if (h.distance < nearest)
                {
                    nearest = h.distance;
                    best = h;
                    found = true;
                }
            }
            return found;
        }

        bool Mine(Collider c)
        {
            if (c.attachedRigidbody == body)
            {
                return true;
            }
            return proxy != null && c.transform.IsChildOf(proxy);
        }

        static bool Finite(Vector3 v)
        {
            return !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) ||
                     float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z));
        }
    }
}

namespace GTM
{
    // The house is bigger than the world the physics engine thinks in (GTMWorld.Scale units to the metre), so the
    // body falls the way a body of that size would: gravity is stronger by the same factor.
    public class GTMExtraGravity : MonoBehaviour
    {
        public Rigidbody body;
        public float extra;

        void FixedUpdate()
        {
            if (body != null && !body.isKinematic && extra > 0f)
            {
                body.AddForce(Physics.gravity * extra, ForceMode.Acceleration);
            }
        }
    }
}
