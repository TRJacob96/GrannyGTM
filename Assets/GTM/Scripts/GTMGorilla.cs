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
    //  - the virtual hands can be further from the head than the real ones (arm scale), so a body that is
    //    nearly Granny's size can still reach the floor
    //  - guards against NaN, a zero time step and controllers that blink in and out of tracking
    //
    // Nothing here reads a thumbstick.
    public class GTMGorilla
    {
        // ---------------------------------------------------------------- package values
        public int velocityHistorySize = 8;
        public float maxArmLength = 1.5f;
        public float unStickDistance = 1f;
        public float velocityLimit = 0.4f;
        public float maxJumpSpeed = 6.5f;
        public float jumpMultiplier = 1.1f;
        public float minimumRaycastDistance = 0.05f;
        public float defaultSlideFactor = 0.03f;
        public float defaultPrecision = 0.995f;
        public Vector3 rightHandOffset = new Vector3(0f, 0f, 0.03f);
        public Vector3 leftHandOffset = new Vector3(0f, 0f, 0.03f);
        public bool disableMovement;

        // ---------------------------------------------------------------- the body
        public float restHeight = 1.3f;       // the head sits this far above the ground when the body stands on the floor
        public float headRadius = 0.17f;
        public float bodyRadius = 0.2f;
        public float armScale = 1.7f;         // how much further than the real hand the virtual hand reaches
        public float floorLocal;              // the virtual floor, in the rig's own space: the capsule stands on it
        public int layer = 3;                 // an unused layer: Granny's eyes and rays do not look for it

        public bool wasLeftHandTouching;
        public bool wasRightHandTouching;

        // called when a hand lands on something (true = right hand): used for the buzz in the controller
        public Action<bool> onHandHit;

        // ---------------------------------------------------------------- objects
        Rigidbody body;
        Transform rootT, headT, bodyT, leftHandT, rightHandT, leftFollower, rightFollower;
        SphereCollider headCollider;
        CapsuleCollider bodyCollider;
        Transform proxy;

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
        public Vector3 LeftHand { get { return leftFollower.position; } }
        public Vector3 RightHand { get { return rightFollower.position; } }
        public Quaternion LeftHandRotation { get { return leftHandT.rotation; } }
        public Quaternion RightHandRotation { get { return rightHandT.rotation; } }
        public Vector3 Velocity { get { return body != null && !body.isKinematic ? body.velocity : Vector3.zero; } }
        public bool IsGrounded { get { return wasLeftHandTouching || wasRightHandTouching; } }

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
            body.maxDepenetrationVelocity = 4f;      // if it ever starts inside something, ease out of it
            body.isKinematic = true;

            headT = Child(rootT, "Head");
            headCollider = headT.gameObject.AddComponent<SphereCollider>();
            headCollider.radius = headRadius;

            bodyT = Child(rootT, "Body");
            bodyCollider = bodyT.gameObject.AddComponent<CapsuleCollider>();
            bodyCollider.direction = 1;
            bodyCollider.radius = bodyRadius;
            bodyCollider.height = CapsuleHeight();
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

        // Applies a body size. The body capsule reaches from the head down to the ground when standing.
        public void Configure(float rest, float head, float bodyRad, float arms, float jumpCap, float jumpMul)
        {
            restHeight = rest;
            headRadius = head;
            bodyRadius = bodyRad;
            armScale = arms;
            maxJumpSpeed = jumpCap;
            jumpMultiplier = jumpMul;
            maxArmLength = Mathf.Max(1.5f, rest * 1.2f + 0.1f);
            if (headCollider != null)
            {
                headCollider.radius = headRadius;
                bodyCollider.radius = bodyRadius;
                bodyCollider.height = CapsuleHeight();
            }
        }

        // from the floor up to just under the head
        float CapsuleHeight()
        {
            return Mathf.Max(restHeight - 0.25f, bodyRadius * 2f + 0.05f);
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
            rootT.position = headWorld - rootT.rotation * trackedHead;
            headT.localPosition = trackedHead;
            // the head is "restHeight" above the floor right now, so that is where the floor is in the rig's space
            floorLocal = trackedHead.y - restHeight;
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
                Vector3 v = headPos + (leftPos - headPos) * armScale;
                resetLeft = !hadLeft || (v - prevLeftLocal).sqrMagnitude > 2.25f;
                prevLeftLocal = v;
                leftHandT.localPosition = v;
                leftHandT.localRotation = leftRot;
            }
            if (haveRight)
            {
                Vector3 v = headPos + (rightPos - headPos) * armScale;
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
            float bottom = rootT.position.y + floorLocal;
            bodyT.SetPositionAndRotation(new Vector3(head.x, bottom + bodyCollider.height * 0.5f, head.z), Quaternion.identity);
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
            Vector3 p = hand.position + hand.rotation * offset;
            Vector3 d = p - head;
            float m = d.magnitude;
            if (m < maxArmLength)
            {
                return p;
            }
            return head + d / m * maxArmLength;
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
            RaycastHit hitInfo;

            SyncBody();

            //left hand

            Vector3 distanceTraveled = CurrentLeftHandPosition() - lastLeftHandPosition + Vector3.down * 2f * 9.8f * dt * dt;

            if (IterativeCollisionSphereCast(lastLeftHandPosition, minimumRaycastDistance, distanceTraveled, defaultPrecision, out finalPosition, true))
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
                body.velocity = Vector3.zero;

                leftHandColliding = true;
            }

            //right hand

            distanceTraveled = CurrentRightHandPosition() - lastRightHandPosition + Vector3.down * 2f * 9.8f * dt * dt;

            if (IterativeCollisionSphereCast(lastRightHandPosition, minimumRaycastDistance, distanceTraveled, defaultPrecision, out finalPosition, true))
            {
                if (wasRightHandTouching)
                {
                    firstIterationRightHand = lastRightHandPosition - CurrentRightHandPosition();
                }
                else
                {
                    firstIterationRightHand = finalPosition - CurrentRightHandPosition();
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

            //check valid head movement

            if (IterativeCollisionSphereCast(lastHeadPosition, headCollider.radius, headT.position + rigidBodyMovement - lastHeadPosition, defaultPrecision, out finalPosition, false))
            {
                rigidBodyMovement = finalPosition - lastHeadPosition;
                //last check to make sure the head won't phase through geometry
                Vector3 headTravel = headT.position - lastHeadPosition + rigidBodyMovement;
                if (RaycastGL(lastHeadPosition, headTravel, headTravel.magnitude + headCollider.radius * defaultPrecision * 0.999f, out hitInfo))
                {
                    rigidBodyMovement = lastHeadPosition - headT.position;
                }
            }

            if (!Finite(rigidBodyMovement))
            {
                rigidBodyMovement = Vector3.zero;
            }
            else if (rigidBodyMovement.sqrMagnitude > MaxStep * MaxStep)
            {
                rigidBodyMovement = rigidBodyMovement.normalized * MaxStep;
            }
            if (rigidBodyMovement != Vector3.zero)
            {
                rootT.position = rootT.position + rigidBodyMovement;
            }

            lastHeadPosition = headT.position;

            //do final left hand position

            distanceTraveled = CurrentLeftHandPosition() - lastLeftHandPosition;

            if (IterativeCollisionSphereCast(lastLeftHandPosition, minimumRaycastDistance, distanceTraveled, defaultPrecision, out finalPosition, !((leftHandColliding || wasLeftHandTouching) && (rightHandColliding || wasRightHandTouching))))
            {
                lastLeftHandPosition = finalPosition;
                leftHandColliding = true;
            }
            else
            {
                lastLeftHandPosition = CurrentLeftHandPosition();
            }

            //do final right hand position

            distanceTraveled = CurrentRightHandPosition() - lastRightHandPosition;

            if (IterativeCollisionSphereCast(lastRightHandPosition, minimumRaycastDistance, distanceTraveled, defaultPrecision, out finalPosition, !((leftHandColliding || wasLeftHandTouching) && (rightHandColliding || wasRightHandTouching))))
            {
                lastRightHandPosition = finalPosition;
                rightHandColliding = true;
            }
            else
            {
                lastRightHandPosition = CurrentRightHandPosition();
            }

            StoreVelocities(dt);

            if ((rightHandColliding || leftHandColliding) && !disableMovement)
            {
                if (denormalizedVelocityAverage.magnitude > velocityLimit)
                {
                    if (denormalizedVelocityAverage.magnitude * jumpMultiplier > maxJumpSpeed)
                    {
                        body.velocity = denormalizedVelocityAverage.normalized * maxJumpSpeed;
                    }
                    else
                    {
                        body.velocity = jumpMultiplier * denormalizedVelocityAverage;
                    }
                }
            }

            //check to see if left hand is stuck and we should unstick it

            if (leftHandColliding && (CurrentLeftHandPosition() - lastLeftHandPosition).magnitude > unStickDistance && !SphereCastGL(headT.position, minimumRaycastDistance * defaultPrecision, CurrentLeftHandPosition() - headT.position, (CurrentLeftHandPosition() - headT.position).magnitude - minimumRaycastDistance, out hitInfo))
            {
                lastLeftHandPosition = CurrentLeftHandPosition();
                leftHandColliding = false;
            }

            //check to see if right hand is stuck and we should unstick it

            if (rightHandColliding && (CurrentRightHandPosition() - lastRightHandPosition).magnitude > unStickDistance && !SphereCastGL(headT.position, minimumRaycastDistance * defaultPrecision, CurrentRightHandPosition() - headT.position, (CurrentRightHandPosition() - headT.position).magnitude - minimumRaycastDistance, out hitInfo))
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
                endPosition = startPosition;
                return true;
            }
            else
            {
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
