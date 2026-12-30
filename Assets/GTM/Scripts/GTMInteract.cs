using System.Collections.Generic;
using UnityEngine;

namespace GTM
{
    // Grip to grab, grip to use.
    //
    // Granny's own code decides what can be picked up, opened or shot by casting a ray from an object it was given
    // (the player camera). That object is swapped here for one that sits on the hand you last used, so whatever the
    // hand points at is what the game sees, and a pick up works exactly as it did. What you pick up is shown in that
    // hand until you drop it; when it lands the game makes its own noise and Granny comes to look.
    public class GTMInteract
    {
        public const float LaserRange = 6f;

        public Transform Aim { get { return aim; } }
        public bool AimRight { get { return aimRight; } }
        public bool Holding { get { return held; } }
        public bool HasHit { get { return hasHit; } }
        public Vector3 HitPoint { get { return hitPoint; } }
        public float HitDistance { get { return hitDistance; } }
        public Ray AimRay { get { return new Ray(aim.position, aim.forward); } }

        Transform aim;
        LineRenderer laser;
        Transform dot;
        Renderer dotView;
        Transform holder;
        Transform dropPoint;
        Transform playerRoot;

        bool aimRight = true;
        bool holdRight = true;
        bool held;
        bool hasHit;
        Vector3 hitPoint;
        float hitDistance = LaserRange;
        int dropWatch;
        float nextFind;

        readonly RaycastHit[] buffer = new RaycastHit[24];
        readonly Vector3[] trailR = new Vector3[8];
        readonly Vector3[] trailL = new Vector3[8];
        int trailIndex;
        Vector3 velocityR, velocityL;

        // the point on the hand where an item is held, in the item's own space (the game's first person offsets)
        static readonly Vector3 DefaultItemAnchor = new Vector3(0.12f, -0.15f, 0.24f);
        static readonly Vector3 PalmOffset = new Vector3(0f, -0.02f, 0.08f);

        public void Create(Transform parent)
        {
            GameObject go = new GameObject("GTM Aim");
            go.transform.SetParent(parent, false);
            aim = go.transform;

            GameObject line = new GameObject("GTM Laser");
            line.transform.SetParent(parent, false);
            laser = line.AddComponent<LineRenderer>();
            laser.positionCount = 2;
            laser.startWidth = 0.004f;
            laser.endWidth = 0.002f;
            laser.useWorldSpace = true;
            laser.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            laser.receiveShadows = false;
            laser.sharedMaterial = GTMUI.Flat(null, new Color(0.75f, 0.92f, 1f, 0.45f), 3000);
            laser.enabled = false;

            GameObject d = GameObject.CreatePrimitive(PrimitiveType.Quad);
            d.name = "GTM Dot";
            Object.Destroy(d.GetComponent<Collider>());
            d.transform.SetParent(parent, false);
            dot = d.transform;
            dotView = d.GetComponent<Renderer>();
            dotView.sharedMaterial = GTMUI.Flat(GTMUI.Circle(32, Color.white, Color.white, 0), new Color(0.85f, 0.95f, 1f, 0.9f), 3001);
            dotView.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            dotView.enabled = false;
        }

        // Where the carried item is and how fast the hand carrying it is moving (metres per second), for hitting
        // things out of the air with it. False while nothing is carried.
        public bool ItemInHand(out Vector3 position, out float speed, out bool rightHand)
        {
            position = Vector3.zero;
            speed = 0f;
            rightHand = holdRight;
            if (!held || holder == null)
            {
                return false;
            }
            for (int i = 0; i < holder.childCount; i++)
            {
                Transform c = holder.GetChild(i);
                if (c != dropPoint && c.gameObject.activeSelf)
                {
                    position = c.position;
                    speed = (holdRight ? velocityR : velocityL).magnitude;
                    return true;
                }
            }
            return false;
        }

        // no laser (while the game has the screen to itself, or the start screen is up)
        public void Hide()
        {
            if (laser != null)
            {
                laser.enabled = false;
            }
            if (dotView != null)
            {
                dotView.enabled = false;
            }
        }

        public void Destroy()
        {
            if (aim != null) Object.Destroy(aim.gameObject);
            if (laser != null) Object.Destroy(laser.gameObject);
            if (dot != null) Object.Destroy(dot.gameObject);
        }

        // All of Granny's "look at it and press a key" scripts are given the hand's aim object instead of the camera.
        public void Retarget(Transform player)
        {
            playerRoot = player;
            GameObject a = aim.gameObject;
            int count = 0;
            foreach (PickUp c in Live<PickUp>()) { c.SeeRay = a; count++; }
            foreach (ShootArrow c in Live<ShootArrow>()) { c.SeeRay = a; count++; }
            foreach (seeBearTrap c in Live<seeBearTrap>()) { c.SeeRay = a; count++; }
            foreach (shootGun c in Live<shootGun>()) { c.SeeRay1 = a; count++; }
            foreach (openDoors c in Live<openDoors>()) { c.doorRay = a; count++; }
            foreach (pickupFlashlight c in Live<pickupFlashlight>()) { c.doorRay = a; count++; }
            foreach (playerVevar c in Live<playerVevar>()) { c.doorRay = a; count++; }
            foreach (fillingFuel c in Live<fillingFuel>()) { c.doorRay = a; count++; }
            foreach (handObjectMoves m in Live<handObjectMoves>())
            {
                // the game glued the held items to the camera; the hand carries them now
                m.enabled = false;
                holder = m.transform;
                dropPoint = holder.Find("DropPoint");
            }
            Debug.Log("GTM: pointed " + count + " use/pick up/shoot scripts at the hand" + (holder != null ? ", items are carried by the hand" : ", no item holder found"));
        }

        static List<T> Live<T>() where T : Component
        {
            List<T> list = new List<T>();
            T[] all = Resources.FindObjectsOfTypeAll<T>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].gameObject.scene.IsValid() && all[i].gameObject.scene.isLoaded)
                {
                    list.Add(all[i]);
                }
            }
            return list;
        }

        // ---------------------------------------------------------------- every frame

        // poses are in the world; "visible" is false while the game has the camera (hiding, cutscenes)
        public void Tick(bool haveLeft, Vector3 leftPos, Quaternion leftRot, bool haveRight, Vector3 rightPos, Quaternion rightRot, Transform head, bool visible)
        {
            TrackSpeed(leftPos, rightPos);
            UpdateHolding();

            // the hand that last pressed a button points; while something is carried it is the hand that carries it
            if (held)
            {
                aimRight = holdRight;
            }
            else
            {
                if (GTMInput.Pressed(Btn.LGrip) || GTMInput.Pressed(Btn.LTrigger) || GTMInput.Pressed(Btn.X))
                {
                    aimRight = false;
                }
                if (GTMInput.Pressed(Btn.RGrip) || GTMInput.Pressed(Btn.RTrigger) || GTMInput.Pressed(Btn.A))
                {
                    aimRight = true;
                }
            }
            if (aimRight && !haveRight && haveLeft)
            {
                aimRight = false;
            }
            else if (!aimRight && !haveLeft && haveRight)
            {
                aimRight = true;
            }

            bool have = aimRight ? haveRight : haveLeft;
            Vector3 pos = aimRight ? rightPos : leftPos;
            Quaternion rot = aimRight ? rightRot : leftRot;
            if (have)
            {
                aim.SetPositionAndRotation(pos, rot);
            }
            else
            {
                aim.SetPositionAndRotation(head.position, head.rotation);
            }

            FindHit();
            ShowLaser(visible && have, head);
            CarryItem(haveLeft, leftPos, leftRot, haveRight, rightPos, rightRot);
        }

        void TrackSpeed(Vector3 left, Vector3 right)
        {
            trailIndex = (trailIndex + 1) % trailR.Length;
            Vector3 oldR = trailR[trailIndex];
            Vector3 oldL = trailL[trailIndex];
            float span = Mathf.Max(0.02f, Time.deltaTime * trailR.Length);
            velocityR = oldR == Vector3.zero ? Vector3.zero : (right - oldR) / span;
            velocityL = oldL == Vector3.zero ? Vector3.zero : (left - oldL) / span;
            trailR[trailIndex] = right;
            trailL[trailIndex] = left;
        }

        // something is held when one of the game's hand models (not the drop point) is switched on
        void UpdateHolding()
        {
            if (holder == null)
            {
                if (Time.unscaledTime > nextFind)
                {
                    nextFind = Time.unscaledTime + 2f;
                    foreach (handObjectMoves m in Live<handObjectMoves>())
                    {
                        m.enabled = false;
                        holder = m.transform;
                        dropPoint = holder.Find("DropPoint");
                    }
                }
                held = false;
                return;
            }
            bool now = false;
            for (int i = 0; i < holder.childCount; i++)
            {
                Transform c = holder.GetChild(i);
                if (c != dropPoint && c.gameObject.activeSelf)
                {
                    now = true;
                    break;
                }
            }
            if (now && !held)
            {
                holdRight = aimRight;
                GTMInput.Buzz(holdRight, 0.55f, 0.09f);
            }
            else if (!now && held)
            {
                GTMInput.Buzz(holdRight, 0.3f, 0.05f);
                dropWatch = 3;
            }
            held = now;

            if (dropWatch > 0)
            {
                dropWatch--;
                if (dropWatch == 0)
                {
                    ThrowDropped();
                }
            }
        }

        // an object let go of in the hand leaves with the speed the hand had, so it can be thrown to make noise elsewhere
        void ThrowDropped()
        {
            if (dropPoint == null)
            {
                return;
            }
            Vector3 v = (holdRight ? velocityR : velocityL) * 0.55f;
            if (v.sqrMagnitude < 0.04f)
            {
                return;
            }
            if (v.sqrMagnitude > 64f)
            {
                v = v.normalized * 8f;
            }
            Vector3 at = dropPoint.position;
            HandObjectFalls[] all = Resources.FindObjectsOfTypeAll<HandObjectFalls>();
            for (int i = 0; i < all.Length; i++)
            {
                HandObjectFalls f = all[i];
                if (f == null || !f.gameObject.scene.IsValid() || !f.gameObject.activeInHierarchy)
                {
                    continue;
                }
                if ((f.transform.position - at).sqrMagnitude > 0.5f)
                {
                    continue;
                }
                Rigidbody rb = f.GetComponent<Rigidbody>();
                if (rb != null && !rb.isKinematic)
                {
                    rb.velocity = v;
                }
            }
        }

        void CarryItem(bool haveLeft, Vector3 leftPos, Quaternion leftRot, bool haveRight, Vector3 rightPos, Quaternion rightRot)
        {
            if (holder == null || !held)
            {
                return;
            }
            bool have = holdRight ? haveRight : haveLeft;
            if (!have)
            {
                return;
            }
            Vector3 p = holdRight ? rightPos : leftPos;
            Quaternion q = holdRight ? rightRot : leftRot;

            // the model sits where the hand is: back the holder off by where the item is inside it
            Vector3 anchor = DefaultItemAnchor;
            for (int i = 0; i < holder.childCount; i++)
            {
                Transform c = holder.GetChild(i);
                if (c != dropPoint && c.gameObject.activeSelf)
                {
                    anchor = c.localPosition;
                    break;
                }
            }
            holder.rotation = q;
            holder.position = p + q * PalmOffset - q * anchor;
        }

        // ---------------------------------------------------------------- the pointer

        void FindHit()
        {
            hasHit = false;
            hitDistance = LaserRange;
            Ray ray = new Ray(aim.position, aim.forward);
            int n = Physics.RaycastNonAlloc(ray, buffer, LaserRange, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                RaycastHit h = buffer[i];
                if (h.collider == null || h.distance <= 0.02f || h.collider.gameObject.layer == 3)
                {
                    continue;
                }
                if (playerRoot != null && h.collider.transform.IsChildOf(playerRoot))
                {
                    continue;
                }
                if (h.distance < best)
                {
                    best = h.distance;
                    hasHit = true;
                    hitPoint = h.point;
                }
            }
            if (hasHit)
            {
                hitDistance = best;
            }
            else
            {
                hitPoint = ray.origin + ray.direction * LaserRange;
            }
        }

        void ShowLaser(bool show, Transform head)
        {
            laser.enabled = show;
            dotView.enabled = show && hasHit;
            if (!show)
            {
                return;
            }
            Vector3 origin = aim.position + aim.forward * 0.04f;
            laser.SetPosition(0, origin);
            laser.SetPosition(1, hitPoint);
            if (hasHit)
            {
                Vector3 toHead = head.position - hitPoint;
                if (toHead.sqrMagnitude > 0.0001f)
                {
                    dot.rotation = Quaternion.LookRotation(-toHead.normalized, Vector3.up);
                }
                dot.position = hitPoint + toHead.normalized * 0.01f;
                float size = Mathf.Clamp(hitDistance * 0.012f, 0.02f, 0.08f);
                dot.localScale = new Vector3(size, size, 1f);
            }
        }
    }
}
