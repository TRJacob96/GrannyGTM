using System.Collections.Generic;
using UnityEngine;

namespace GTM
{
    // Grip to grab, grip to use, grip to hide, grip to drive.
    //
    // Granny's own code decides what can be picked up, opened or shot by casting a ray from an object it was given
    // (the player camera). That object is swapped here for one that sits on the hand you last used, so whatever the
    // hand points at is what the game sees, and a pick up works exactly as it did. What you pick up is shown in that
    // hand: held in the closed fist, scaled so it is never lost inside it. Picked up with the grip, it stays for as
    // long as the grip is held, and is let go of when the grip is (it is dropped the way the drop button does it,
    // with the speed of the hand). Picked up with A instead, it stays until B. When it lands the game makes its own
    // noise and Granny comes to look.
    //
    // The grip does everything the keys did. What a squeeze means depends on what the game offers the hand at that
    // moment (see UpdateOffers): something to pick up, open or fix gets used; nothing at all next to a bed, a
    // wardrobe or the car hides you (and a squeeze inside lets you out again); a running car is driven.
    public class GTMInteract
    {
        public const float LaserRange = 6f;

        public Transform Aim { get { return aim; } }
        public bool AimRight { get { return aimRight; } }
        public bool Holding { get { return held; } }
        public bool HoldRight { get { return holdRight; } }
        public bool HasHit { get { return hasHit; } }
        public Vector3 HitPoint { get { return hitPoint; } }
        public float HitDistance { get { return hitDistance; } }
        public Ray AimRay { get { return new Ray(aim.position, aim.forward); } }

        Transform aim;
        Transform holder;
        Transform dropPoint;
        Transform playerRoot;

        bool aimRight = true;
        bool holdRight = true;
        bool held;
        Transform carried;            // the item model the game has switched on in the holder
        bool holdByGrip;              // it was picked up with the grip: letting go of the grip lets go of it
        int gripUpFrames;
        float heldSince;
        float nextDrop;
        readonly Dictionary<Transform, Fit> fits = new Dictionary<Transform, Fit>();

        // the box around an item model, in the holder's own space (house units)
        struct Fit
        {
            public Vector3 min;
            public Vector3 max;
        }

        // Items are shown at least this big and at most this big (longest side, house units): a key is a few
        // centimetres long and would vanish in a gorilla fist; a plank is longer than the arm.
        const float MinSide = 0.5f;
        const float MaxSide = 0.85f;
        // the fist holds an item this far along its longest side from its lower (or rear) end, so most of it shows
        const float GripAlong = 0.3f;
        bool hasHit;
        Vector3 hitPoint;
        float hitDistance = LaserRange;
        int dropWatch;
        float nextFind;
        bool assist;
        Vector3 assistPoint;

        // What the game is offering to do, so the grip knows what it is for (see UpdateOffers)
        readonly List<GameObject> rings = new List<GameObject>();       // on while the hand points at something usable
        readonly List<Behaviour> prompts = new List<Behaviour>();       // the fuel, well and plank buttons: on while usable
        readonly List<removeBeartrap> traps = new List<removeBeartrap>();
        readonly List<Behaviour> carStart = new List<Behaviour>();      // the start button: on while the car waits for the key
        readonly List<Behaviour> carDrive = new List<Behaviour>();      // forward or reverse: on while the engine runs

        readonly RaycastHit[] buffer = new RaycastHit[24];
        readonly Vector3[] trailR = new Vector3[8];
        readonly Vector3[] trailL = new Vector3[8];
        int trailIndex;
        Vector3 velocityR, velocityL;

        public void Create(Transform parent)
        {
            GameObject go = new GameObject("GTM Aim");
            go.transform.SetParent(parent, false);
            aim = go.transform;

        }

        // There is no laser and no dot on the hands: the hand is simply a hand. The ray below is invisible; it is
        // only what the game's own "look at it and press grip" scripts use.
        public void Hide()
        {
        }

        // While a trap holds you the ray is pointed at it for you, so taking it off needs only a grip
        public void SetAssist(bool on, Vector3 point)
        {
            assist = on;
            assistPoint = point;
        }

        public void Destroy()
        {
            if (aim != null) Object.Destroy(aim.gameObject);
            GTMInput.NothingToUse = true;
            GTMInput.CarCanDrive = false;
        }

        // All of Granny's "look at it and press a key" scripts are given the hand's aim object instead of the camera.
        public void Retarget(Transform player)
        {
            playerRoot = player;
            GameObject a = aim.gameObject;
            int count = 0;
            rings.Clear();
            prompts.Clear();
            traps.Clear();
            carStart.Clear();
            carDrive.Clear();
            foreach (PickUp c in Live<PickUp>()) { c.SeeRay = a; count++; AddRing(c.mittenRing); }
            foreach (ShootArrow c in Live<ShootArrow>()) { c.SeeRay = a; count++; }
            foreach (seeBearTrap c in Live<seeBearTrap>()) { c.SeeRay = a; count++; }
            foreach (shootGun c in Live<shootGun>()) { c.SeeRay1 = a; count++; }
            foreach (openDoors c in Live<openDoors>()) { c.doorRay = a; count++; AddRing(c.openDoorButton); }
            foreach (pickupFlashlight c in Live<pickupFlashlight>()) { c.doorRay = a; count++; AddRing(c.flashlightEtext); }
            foreach (playerVevar c in Live<playerVevar>()) { c.doorRay = a; count++; }
            foreach (fillingFuel c in Live<fillingFuel>()) { c.doorRay = a; count++; }
            foreach (placePlankaHole c in Live<placePlankaHole>()) { prompts.Add(c); }
            foreach (pressFueltankButton c in Live<pressFueltankButton>()) { prompts.Add(c); }
            foreach (vevaBrunnsVev c in Live<vevaBrunnsVev>()) { prompts.Add(c); }
            foreach (removeBeartrap c in Live<removeBeartrap>()) { traps.Add(c); }
            foreach (startTheCar c in Live<startTheCar>()) { carStart.Add(c); }
            foreach (forwardCar c in Live<forwardCar>()) { carDrive.Add(c); }
            foreach (reverseCar c in Live<reverseCar>()) { carDrive.Add(c); }
            foreach (handObjectMoves m in Live<handObjectMoves>())
            {
                // the game glued the held items to the camera; the hand carries them now
                m.enabled = false;
                holder = m.transform;
                dropPoint = holder.Find("DropPoint");
            }
            Debug.Log("GTM: pointed " + count + " use/pick up/shoot scripts at the hand" + (holder != null ? ", items are carried by the hand" : ", no item holder found")
                + "; the grip watches " + rings.Count + " rings, " + (prompts.Count + traps.Count) + " prompts, " + (carStart.Count + carDrive.Count) + " car buttons");
        }

        void AddRing(GameObject ring)
        {
            if (ring != null && !rings.Contains(ring))
            {
                rings.Add(ring);
            }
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
            UpdateOffers();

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
            if (assist)
            {
                Vector3 toward = assistPoint - aim.position;
                if (toward.sqrMagnitude > 0.0001f)
                {
                    aim.rotation = Quaternion.LookRotation(toward.normalized, Vector3.up);
                }
            }

            FindHit();
            CarryItem(haveLeft, leftPos, leftRot, haveRight, rightPos, rightRot);
        }

        // ---------------------------------------------------------------- what the grip is for

        // Once a frame: does the game offer the hand anything to use? The game shows a ring when the hand points at
        // something it can pick up, open or use, and its fuel, well, plank and trap prompts and the car's start and
        // drive buttons are only switched on while they can be used. When nothing of that shows, a squeeze has
        // nothing to use and hides you instead (next to a bed, a wardrobe, the car), or lets you out again.
        void UpdateOffers()
        {
            // the game switches the player off while it has the view (hiding, being caught): then the squeeze is for
            // getting out again, whatever the hand happens to point at under the bed
            bool gameHasView = playerRoot != null && !playerRoot.gameObject.activeInHierarchy;
            bool start = AnyOn(carStart);
            bool drive = AnyOn(carDrive);
            bool thing = false;
            if (!gameHasView)
            {
                thing = AnyRing() || AnyOn(prompts) || AnyTrap();
            }
            GTMInput.NothingToUse = !(start || drive || thing);
            // forward and reverse are only a squeeze away once the engine runs; the frame that starts it is not one
            GTMInput.CarCanDrive = drive && !start;
        }

        bool AnyRing()
        {
            for (int i = 0; i < rings.Count; i++)
            {
                if (rings[i] != null && rings[i].activeInHierarchy)
                {
                    return true;
                }
            }
            return false;
        }

        static bool AnyOn(List<Behaviour> list)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && list[i].isActiveAndEnabled)
                {
                    return true;
                }
            }
            return false;
        }

        bool AnyTrap()
        {
            for (int i = 0; i < traps.Count; i++)
            {
                if (traps[i] != null && traps[i].isActiveAndEnabled && traps[i].seeTrap)
                {
                    return true;
                }
            }
            return false;
        }

        float lastTrack;

        void TrackSpeed(Vector3 left, Vector3 right)
        {
            if (Time.deltaTime <= 0.0001f)
            {
                return;          // the game stands still (a menu is up): as far as the game knows nothing moved
            }
            if (Time.unscaledTime - lastTrack > 0.25f)
            {
                // a gap (a menu was up): where the hands were before it says nothing about how fast they move now
                for (int i = 0; i < trailR.Length; i++)
                {
                    trailR[i] = Vector3.zero;
                    trailL[i] = Vector3.zero;
                }
            }
            lastTrack = Time.unscaledTime;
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
            Transform item = null;
            for (int i = 0; i < holder.childCount; i++)
            {
                Transform c = holder.GetChild(i);
                if (c != dropPoint && c.gameObject.activeSelf)
                {
                    item = c;
                    break;
                }
            }
            bool now = item != null;
            if (now && (!held || item != carried))
            {
                // picked up, or swapped for another one
                if (!held)
                {
                    holdRight = aimRight;
                }
                carried = item;
                fits.Remove(item);
                holdByGrip = GTMInput.Held(holdRight ? Btn.RGrip : Btn.LGrip);
                gripUpFrames = 0;
                heldSince = Time.unscaledTime;
                GTMInput.Buzz(holdRight, 0.55f, 0.09f);
            }
            else if (!now && held)
            {
                GTMInput.Buzz(holdRight, 0.3f, 0.05f);
                dropWatch = 3;
                carried = null;
                holdByGrip = false;
                holder.localScale = Vector3.one;
            }
            held = now;

            if (held && holdByGrip)
            {
                LetGoWithTheGrip();
            }

            if (dropWatch > 0)
            {
                dropWatch--;
                if (dropWatch == 0)
                {
                    ThrowDropped();
                }
            }
        }

        // the grip that picked the item up was let go: drop it, the same way the drop button does
        void LetGoWithTheGrip()
        {
            if (GTMInput.Suppressed)
            {
                // a menu is open, and the controllers are busy pointing at it: the item stays until B
                holdByGrip = false;
                return;
            }
            if (GTMInput.Held(holdRight ? Btn.RGrip : Btn.LGrip))
            {
                gripUpFrames = 0;
                return;
            }
            gripUpFrames++;
            if (gripUpFrames >= 3 && Time.unscaledTime - heldSince > 0.15f && Time.unscaledTime >= nextDrop)
            {
                nextDrop = Time.unscaledTime + 0.5f;
                GTMInput.RequestDrop();
            }
        }

        // an object let go of in the hand leaves with the speed the hand had, so it can be thrown to make noise elsewhere
        void ThrowDropped()
        {
            if (dropPoint == null)
            {
                return;
            }
            // speeds are in house units a second; the house is GTMWorld.Scale units to the metre
            float S = GTMWorld.Scale;
            Vector3 v = (holdRight ? velocityR : velocityL) * 0.55f;
            if (v.sqrMagnitude < 0.04f * S)
            {
                return;
            }
            if (v.sqrMagnitude > 64f * S * S)
            {
                v = v.normalized * 8f * S;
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

            // the middle of the closed hand, and the point on the item that goes there
            Vector3 fist = p + q * (GTMAvatar.FistOffset(holdRight) * GTMWorld.Scale);
            Vector3 lo, hi;
            FitOf(carried, out lo, out hi);
            Vector3 extent = hi - lo;
            int axis = extent.x >= extent.y && extent.x >= extent.z ? 0 : (extent.y >= extent.z ? 1 : 2);
            float longest = extent[axis];
            float scale = longest > 0.0001f ? Mathf.Clamp(longest, MinSide, MaxSide) / longest : 1f;
            Vector3 grip = (lo + hi) * 0.5f;
            grip[axis] = lo[axis] + GripAlong * longest;

            // the whole holder is scaled (not the item), so nothing the game does to the item can undo it
            holder.localScale = Vector3.one * scale;
            holder.rotation = q;
            holder.position = fist - q * (grip * scale);
        }

        void FitOf(Transform item, out Vector3 lo, out Vector3 hi)
        {
            Fit fit;
            if (!fits.TryGetValue(item, out fit))
            {
                fit = Measure(item);
                fits[item] = fit;
            }
            lo = fit.min;
            hi = fit.max;
        }

        // the box around everything that is drawn of an item, in the holder's space (so it does not matter how the
        // holder is turned, moved or scaled)
        Fit Measure(Transform item)
        {
            Vector3 lo = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 hi = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            bool any = false;
            MeshFilter[] filters = item.GetComponentsInChildren<MeshFilter>(false);
            for (int i = 0; i < filters.Length; i++)
            {
                Renderer r = filters[i].GetComponent<Renderer>();
                if (r != null && !r.enabled)
                {
                    continue;
                }
                any |= Grow(filters[i].sharedMesh, filters[i].transform, ref lo, ref hi);
            }
            SkinnedMeshRenderer[] skins = item.GetComponentsInChildren<SkinnedMeshRenderer>(false);
            for (int i = 0; i < skins.Length; i++)
            {
                any |= Grow(skins[i].sharedMesh, skins[i].transform, ref lo, ref hi);
            }
            Fit fit = new Fit();
            if (!any)
            {
                // nothing to measure: a small box around where the game put the item
                Vector3 c = item.localPosition;
                lo = c - new Vector3(0.15f, 0.15f, 0.15f);
                hi = c + new Vector3(0.15f, 0.15f, 0.15f);
            }
            fit.min = lo;
            fit.max = hi;
            return fit;
        }

        bool Grow(Mesh mesh, Transform at, ref Vector3 lo, ref Vector3 hi)
        {
            if (mesh == null)
            {
                return false;
            }
            Bounds b = mesh.bounds;
            Vector3 c = b.center;
            Vector3 e = b.extents;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
                Vector3 local = holder.InverseTransformPoint(at.TransformPoint(corner));
                lo = Vector3.Min(lo, local);
                hi = Vector3.Max(hi, local);
            }
            return true;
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
    }
}
