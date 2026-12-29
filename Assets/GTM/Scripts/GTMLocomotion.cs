using System.Collections.Generic;
using UnityEngine;

namespace GTM
{
    // Gorilla Tag style movement. Nothing here reads a thumbstick.
    // Touch a surface with a hand and push: the body goes the other way. Let go and you keep the
    // speed your hand had. Gravity pulls you down while neither hand is on something.
    //
    // The player is described by "anchor" (where the tracking space sits in the world) and
    // "rigRot" (how the tracking space is turned). Everything else comes from the controllers.
    public class GTMLocomotion
    {
        public float handRadius = 0.07f;
        public float bodyRadius = 0.25f;
        public float bodyDrop = 0.65f;      // body sphere hangs this far below the head
        public float gravity = 9.8f;
        public float launchScale = 1.1f;
        public float maxSpeed = 8f;
        public float airDrag = 0.2f;
        public float skin = 0.02f;
        public int mask = ~0;

        // the player's own colliders are never surfaces
        public Transform ignoreRoot;

        public Vector3 velocity;

        class HandState
        {
            public Vector3 lastTracked;
            public bool touching;
            public bool seen;
            public readonly Queue<Vector3> recent = new Queue<Vector3>();
        }

        readonly HandState left = new HandState();
        readonly HandState right = new HandState();
        readonly Collider[] overlaps = new Collider[16];
        readonly RaycastHit[] hits = new RaycastHit[16];
        static readonly Vector3[] probes = BuildProbes();
        bool warm;

        static Vector3[] BuildProbes()
        {
            List<Vector3> dirs = new List<Vector3>();
            for (int x = -1; x <= 1; x++)
            {
                for (int y = -1; y <= 1; y++)
                {
                    for (int z = -1; z <= 1; z++)
                    {
                        if (x != 0 || y != 0 || z != 0)
                        {
                            dirs.Add(new Vector3(x, y, z).normalized);
                        }
                    }
                }
            }
            return dirs.ToArray();
        }

        public float RestHeadHeight
        {
            get { return bodyDrop + bodyRadius + skin; }
        }

        public void Reset()
        {
            velocity = Vector3.zero;
            left.touching = false;
            right.touching = false;
            left.seen = false;
            right.seen = false;
            left.recent.Clear();
            right.recent.Clear();
            warm = false;
        }

        // one frame of movement; returns the new anchor position
        public Vector3 Step(Vector3 anchor, Quaternion rigRot, Vector3 headTracked,
                            bool haveLeft, Vector3 leftTracked, bool haveRight, Vector3 rightTracked, float dt)
        {
            dt = Mathf.Clamp(dt, 0.0005f, 0.05f);

            Vector3 push = Vector3.zero;
            bool grabbing = false;
            grabbing |= Touch(left, haveLeft, anchor, rigRot, leftTracked, dt, ref push);
            grabbing |= Touch(right, haveRight, anchor, rigRot, rightTracked, dt, ref push);

            if (grabbing)
            {
                velocity = Vector3.zero;
            }
            else
            {
                velocity += Vector3.down * gravity * dt;
                velocity *= 1f - Mathf.Min(1f, airDrag * dt);
                if (velocity.sqrMagnitude > maxSpeed * maxSpeed)
                {
                    velocity = velocity.normalized * maxSpeed;
                }
                push = velocity * dt;
            }

            if (push.sqrMagnitude > 0.64f)
            {
                push = push.normalized * 0.8f;
            }

            anchor = Slide(anchor, rigRot, headTracked, push);
            anchor += Depenetrate(anchor + rigRot * headTracked + Vector3.down * bodyDrop);
            warm = true;
            return anchor;
        }

        // returns true while this hand is resting on something
        bool Touch(HandState h, bool have, Vector3 anchor, Quaternion rigRot, Vector3 tracked, float dt, ref Vector3 push)
        {
            if (!have)
            {
                h.touching = false;
                h.seen = false;
                h.recent.Clear();
                return false;
            }

            bool hit = warm && h.seen && Touches(anchor + rigRot * tracked);
            if (hit)
            {
                if (h.touching)
                {
                    // the hand stays planted, so the body goes the other way
                    Vector3 delta = rigRot * (h.lastTracked - tracked);
                    push += delta;
                    h.recent.Enqueue(delta / dt);
                    while (h.recent.Count > 6)
                    {
                        h.recent.Dequeue();
                    }
                }
                h.touching = true;
            }
            else
            {
                if (h.touching && h.recent.Count > 0)
                {
                    Vector3 sum = Vector3.zero;
                    foreach (Vector3 v in h.recent)
                    {
                        sum += v;
                    }
                    Vector3 launch = sum / h.recent.Count * launchScale;
                    if (launch.sqrMagnitude > velocity.sqrMagnitude)
                    {
                        velocity = launch;
                    }
                }
                h.recent.Clear();
                h.touching = false;
            }
            h.lastTracked = tracked;
            h.seen = true;
            return hit;
        }

        // Where to draw a hand. When the controller is inside something the hand is shown resting on the
        // surface the arm runs into, so it is never hidden under the floor or behind a wall.
        public Vector3 ClampHand(Vector3 shoulder, Vector3 hand)
        {
            if (!Touches(hand))
            {
                return hand;
            }
            Vector3 d = hand - shoulder;
            float len = d.magnitude;
            if (len < 0.02f)
            {
                return hand;
            }
            Vector3 dir = d / len;
            int n = Physics.SphereCastNonAlloc(shoulder, handRadius, dir, hits, len, mask, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                RaycastHit h = hits[i];
                if (h.distance <= 0f || h.collider == null || Mine(h.collider))
                {
                    continue;
                }
                if (h.distance < nearest)
                {
                    nearest = h.distance;
                }
            }
            if (nearest == float.MaxValue)
            {
                return hand;
            }
            return shoulder + dir * Mathf.Max(0f, nearest - 0.005f);
        }

        bool Mine(Collider c)
        {
            return ignoreRoot != null && c.transform.IsChildOf(ignoreRoot);
        }

        bool Touches(Vector3 world)
        {
            int n = Physics.OverlapSphereNonAlloc(world, handRadius, overlaps, mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (!Mine(overlaps[i]))
                {
                    return true;
                }
            }
            return false;
        }

        // moves the anchor along "move" without letting the body sphere through anything
        Vector3 Slide(Vector3 anchor, Quaternion rigRot, Vector3 headTracked, Vector3 move)
        {
            for (int pass = 0; pass < 3 && move.sqrMagnitude > 0.0000001f; pass++)
            {
                Vector3 center = anchor + rigRot * headTracked + Vector3.down * bodyDrop;
                float dist = move.magnitude;
                Vector3 dir = move / dist;

                RaycastHit best;
                if (!CastBody(center, dir, dist + skin, out best))
                {
                    return anchor + move;
                }
                float travel = Mathf.Max(0f, best.distance - skin);
                anchor += dir * travel;
                Vector3 rest = dir * Mathf.Max(0f, dist - travel);
                move = Vector3.ProjectOnPlane(rest, best.normal);
                if (Vector3.Dot(velocity, best.normal) < 0f)
                {
                    velocity = Vector3.ProjectOnPlane(velocity, best.normal);
                }
            }
            return anchor;
        }

        bool CastBody(Vector3 center, Vector3 dir, float distance, out RaycastHit best)
        {
            best = default(RaycastHit);
            int n = Physics.SphereCastNonAlloc(center, bodyRadius, dir, hits, distance, mask, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            bool found = false;
            for (int i = 0; i < n; i++)
            {
                RaycastHit h = hits[i];
                if (h.distance <= 0f || h.collider == null || Mine(h.collider))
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

        // if the body sphere ends up inside a wall (leaning, a door swinging shut), nudge it back out
        Vector3 Depenetrate(Vector3 center)
        {
            int n = Physics.OverlapSphereNonAlloc(center, bodyRadius, overlaps, mask, QueryTriggerInteraction.Ignore);
            bool solid = false;
            for (int i = 0; i < n; i++)
            {
                if (!Mine(overlaps[i]))
                {
                    solid = true;
                    break;
                }
            }
            if (!solid)
            {
                return Vector3.zero;
            }

            Vector3 push = Vector3.zero;
            float deepest = 0f;
            for (int i = 0; i < probes.Length; i++)
            {
                int count = Physics.RaycastNonAlloc(center, probes[i], hits, bodyRadius, mask, QueryTriggerInteraction.Ignore);
                for (int k = 0; k < count; k++)
                {
                    if (hits[k].collider == null || Mine(hits[k].collider))
                    {
                        continue;
                    }
                    float depth = bodyRadius - hits[k].distance;
                    if (depth > 0f)
                    {
                        push -= probes[i] * depth;
                        deepest = Mathf.Max(deepest, depth);
                    }
                }
            }
            if (push.sqrMagnitude > deepest * deepest && deepest > 0f)
            {
                push = push.normalized * deepest;
            }
            return push;
        }
    }
}
