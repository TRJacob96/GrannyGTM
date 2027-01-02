using System;
using UnityEngine;
using UnityEngine.UI;

namespace GTM
{
    // When Granny catches you she grabs you: the view is pulled round to her and held on her while she swings the
    // bat. Everything else (the sound of it, the blood, the fade to black and the next day) is the game's own.
    //
    // The view is held the way a headset can take it: the first half second it is turned to face her, after that
    // you may look around a little, but the world turns you back when you look away.
    public class GTMDeath
    {
        const float PullTime = 0.55f;
        const float HitTime = 0.65f;
        const float Reach = 2.7f;        // how far in front of her the view is held, in house units
        const float FreeLook = 35f;      // degrees you may look away from her
        const float MaxLock = 25f;       // the game's own catch takes about eight seconds; longer than this it is stuck

        EnemyAIGranny granny;
        Transform grannyHead;
        float nextFind;
        bool locked;
        bool abandoned;
        bool soundDone;
        bool animChecked;
        float start;
        Vector3 startHead;
        Vector3 refTracked;
        Vector3 anchor;
        float rootYaw;
        readonly RaycastHit[] cast = new RaycastHit[24];

        public bool Locked { get { return locked; } }

        public void Forget()
        {
            locked = false;
        }

        // the game was paused: that time does not count towards the catch being stuck
        public void Postpone(float seconds)
        {
            start += seconds;
        }

        void Find()
        {
            if (granny != null || Time.unscaledTime < nextFind)
            {
                return;
            }
            nextFind = Time.unscaledTime + 1.5f;
            EnemyAIGranny[] all = Resources.FindObjectsOfTypeAll<EnemyAIGranny>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].gameObject.scene.IsValid() && all[i].gameObject.scene.isLoaded)
                {
                    granny = all[i];
                    grannyHead = granny.transform.Find("GrannyHeadPos");
                    break;
                }
            }
        }

        // Call every frame while the player is in the house. Returns true while the view belongs to Granny; the
        // head is then placed here and the normal movement must not run.
        public bool Step(GTMGorilla g, Vector3 tracked, Quaternion trackedRot, bool here)
        {
            if (!here)
            {
                locked = false;
                return false;
            }
            Find();
            // falling and the spider also mark the player as caught; only Granny's own hands take the view
            bool caught = granny != null && granny.playerGetCaught && !granny.playerFallDeath;
            if (!caught)
            {
                locked = false;
                abandoned = false;
                return false;
            }
            if (abandoned)
            {
                return false;
            }
            if (!locked)
            {
                Begin(g, tracked);
            }
            else if (Time.unscaledTime - start > MaxLock)
            {
                // the game never put the player to bed: give the body back instead of holding it for good
                abandoned = true;
                locked = false;
                Debug.LogWarning("GTM: the catch did not finish in " + MaxLock + " seconds, the body was handed back");
                return false;
            }
            Drive(g, tracked, trackedRot);
            return true;
        }

        Vector3 Eye()
        {
            return grannyHead != null ? grannyHead.position : granny.transform.position + Vector3.up * 3.9f;
        }

        void Begin(GTMGorilla g, Vector3 tracked)
        {
            locked = true;
            soundDone = false;
            animChecked = false;
            start = Time.unscaledTime;
            startHead = g.HeadWorld;
            refTracked = tracked;
            rootYaw = g.Root.eulerAngles.y;
            g.SetFrozen(true);

            // a place in front of her, at the height the head is now
            Vector3 feet = granny.transform.position;
            Vector3 from = new Vector3(feet.x, startHead.y, feet.z);
            Vector3 forward = granny.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f)
            {
                forward = new Vector3(startHead.x - from.x, 0f, startHead.z - from.z);
            }
            forward = forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
            float reach = Reach;
            int n = Physics.SphereCastNonAlloc(from, 0.35f, forward, cast, Reach, ~0, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                RaycastHit h = cast[i];
                if (h.collider == null || h.collider.transform.IsChildOf(granny.transform) || h.collider.gameObject.layer == g.layer)
                {
                    continue;
                }
                if (h.distance > 0f && h.distance < nearest)
                {
                    nearest = h.distance;
                }
            }
            if (nearest < float.MaxValue)
            {
                reach = Mathf.Max(1.2f, nearest - 0.2f);
            }
            anchor = from + forward * reach;

            if (!granny.playerCaughtLastTime)
            {
                // on the days before the last one she only stands there in the game; here she always swings
                SwingBat();
            }
            GTMInput.Buzz(true, 0.6f, 0.15f);
            GTMInput.Buzz(false, 0.6f, 0.15f);
        }

        void SwingBat()
        {
            try
            {
                Animation a = granny.animationHolder.GetComponent<Animation>();
                if (a != null && a["Hit"] != null)
                {
                    a["Hit"].speed = 1f;
                    a.CrossFade("Hit", 0.08f);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("GTM: could not play the bat swing: " + e.Message);
            }
        }

        void Drive(GTMGorilla g, Vector3 tracked, Quaternion trackedRot)
        {
            float t = Time.unscaledTime - start;

            if (!animChecked && t > 0.25f && !granny.playerCaughtLastTime)
            {
                // the game may have put her back to idle on the frame she caught you
                animChecked = true;
                try
                {
                    Animation a = granny.animationHolder.GetComponent<Animation>();
                    if (a != null && a["Hit"] != null && !a.IsPlaying("Hit"))
                    {
                        a.CrossFade("Hit", 0.08f);
                    }
                }
                catch (Exception)
                {
                }
            }
            if (!soundDone && t > HitTime)
            {
                soundDone = true;
                if (!granny.playerCaughtLastTime)
                {
                    try
                    {
                        ((soundEffects)granny.playerSounds.GetComponent(typeof(soundEffects))).playerGetHit();
                    }
                    catch (Exception)
                    {
                    }
                }
                GTMInput.Buzz(true, 1f, 0.3f);
                GTMInput.Buzz(false, 1f, 0.3f);
            }

            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / PullTime));
            Vector3 baseWorld = Vector3.Lerp(startHead, anchor, k);

            Vector3 toHer = Eye() - baseWorld;
            toHer.y = 0f;
            float faceYaw = toHer.sqrMagnitude > 0.01f ? Mathf.Atan2(toHer.x, toHer.z) * Mathf.Rad2Deg : rootYaw;
            float lookYaw = rootYaw + GTMRig.Yaw(trackedRot);
            float off = Mathf.DeltaAngle(faceYaw, lookYaw);
            float allowed = t < PullTime ? 0f : FreeLook;
            float over = Mathf.Abs(off) - allowed;
            if (over > 0f)
            {
                float speed = t < PullTime ? 720f : 200f;
                rootYaw -= Mathf.Sign(off) * Mathf.Min(over, speed * Time.unscaledDeltaTime);
            }

            Quaternion yawRot = Quaternion.Euler(0f, rootYaw, 0f);
            Vector3 head = baseWorld + yawRot * ((tracked - refTracked) * g.worldScale);
            g.PlaceHead(head, rootYaw, tracked);
        }
    }

    // "DAY 2" over black, in front of the eyes. The game shows the day as a picture on its screen (it fades the
    // picture in and out by its colour); in a headset the picture is switched off and this shows instead, following
    // the same fade, so it comes at the moments the game means it: the start of a new day, after a death.
    public class GTMDayScreen : MonoBehaviour
    {
        const int Queue = 4002;
        static readonly int[] Numbers = { 1, 2, 3, 4, 5, 5, 6 };

        Renderer sheet;
        Material sheetMaterial;
        GTMLabel big;
        GTMLabel small;
        Image[] pictures = new Image[0];
        startNewDay game;
        bool watching;
        float shown;
        int day;
        float holdUntil;

        public static GTMDayScreen Create(Transform parent)
        {
            GameObject go = new GameObject("GTM Day Screen");
            go.transform.SetParent(parent, false);
            GTMDayScreen d = go.AddComponent<GTMDayScreen>();
            d.Build();
            return d;
        }

        void Build()
        {
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Sheet";
            Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(transform, false);
            quad.transform.localPosition = new Vector3(0f, 0f, 0.3f);
            quad.transform.localScale = new Vector3(3f, 3f, 1f);
            sheet = quad.GetComponent<Renderer>();
            sheet.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sheet.receiveShadows = false;
            sheetMaterial = GTMUI.Flat(Texture2D.whiteTexture, Color.black, Queue);
            sheet.sharedMaterial = sheetMaterial;
            sheet.enabled = false;

            // the letters are read from 0.9 m (in the scale of the player, see GTMRig.PlaceDay)
            big = GTMLabel.Create(transform, "DAY 1", new Vector3(0f, 0.04f, 0.9f), Quaternion.identity, 0.022f, Queue + 10, 0.9f);
            small = GTMLabel.Create(transform, "of 5", new Vector3(0f, -0.18f, 0.9f), Quaternion.identity, 0.0085f, Queue + 10, 0.9f);
            big.SetActive(false);
            small.SetActive(false);
        }

        // starts following the game's own pictures of the day, and switches them off
        public void Watch(startNewDay days)
        {
            if (days == null)
            {
                return;
            }
            game = days;
            pictures = new Image[] { days.day1, days.day2, days.day3, days.day4, days.day5, days.day5LastDay, days.day6 };
            for (int i = 0; i < pictures.Length; i++)
            {
                if (pictures[i] != null)
                {
                    pictures[i].enabled = false;
                }
            }
            watching = true;
        }

        public bool Watching { get { return watching; } }

        // the game's own day number (1 to 5, 6 after the last)
        public float DayNumber { get { return game != null ? game.daysCounter : 0f; } }

        void Apply(float a)
        {
            bool on = a > 0.003f;
            if (sheet.enabled != on)
            {
                sheet.enabled = on;
                big.SetActive(on);
                small.SetActive(on);
            }
            if (!on)
            {
                return;
            }
            sheetMaterial.color = new Color(0f, 0f, 0f, 0.9f * a);
            big.SetAlpha(a);
            small.SetAlpha(a);
        }

        void Update()
        {
            if (!watching)
            {
                return;
            }
            // which of the game's pictures is showing, and how much
            float best = 0f;
            int which = -1;
            for (int i = 0; i < pictures.Length; i++)
            {
                Image p = pictures[i];
                if (p == null || !p.gameObject.activeInHierarchy)
                {
                    // the game switches a day's text off when it is done; what is left of its fade is not a picture
                    continue;
                }
                float a = p.color.a;
                if (a > best)
                {
                    best = a;
                    which = i;
                }
            }
            if (which >= 0 && Numbers[which] != day)
            {
                day = Numbers[which];
                big.Text = "DAY " + day;
                small.Text = GTMSettings.DaySubline(day);
            }
            // the game runs faster than the clock while you wake up at the start: keep the day up long enough to read
            if (best > 0.6f && Time.timeScale > 1.5f && Time.unscaledTime > holdUntil)
            {
                holdUntil = Time.unscaledTime + 1.6f;
            }
            if (best < 0.04f)
            {
                best = 0f;
            }
            float target = Time.unscaledTime < holdUntil ? 1f : best;
            shown = Mathf.MoveTowards(shown, target, Time.unscaledDeltaTime * 4f);
            Apply(shown);
        }
    }

    // A bear trap that has closed on the player holds the player: the head stays inside a small circle until the
    // trap is taken off (grip held on it for two seconds, the game's own rule). Granny's own scripts decide when
    // a trap closes; if the trigger did not fire (the body is not the thing the game expects to walk in), it is
    // told here.
    public class GTMTraps
    {
        const float HoldRadius = 0.35f;  // metres

        BearTrap[] traps = new BearTrap[0];
        float nextScan;
        float nextCheck;
        BearTrap stuck;

        public Transform Stuck { get { return stuck != null ? stuck.transform : null; } }

        // where a hand has to point to take it off: the middle of the trap
        public bool StuckPoint(out Vector3 point)
        {
            point = Vector3.zero;
            if (stuck == null)
            {
                return false;
            }
            Collider c = stuck.GetComponent<Collider>();
            point = c != null ? c.bounds.center : stuck.transform.position;
            return true;
        }

        public void Forget(GTMGorilla g)
        {
            stuck = null;
            if (g != null)
            {
                g.SetHold(false, Vector3.zero, HoldRadius);
            }
        }

        void Scan()
        {
            BearTrap[] all = Resources.FindObjectsOfTypeAll<BearTrap>();
            int n = 0;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].gameObject.scene.IsValid() && all[i].gameObject.scene.isLoaded)
                {
                    n++;
                }
            }
            BearTrap[] found = new BearTrap[n];
            n = 0;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].gameObject.scene.IsValid() && all[i].gameObject.scene.isLoaded)
                {
                    found[n++] = all[i];
                }
            }
            traps = found;
        }

        public void Step(GTMGorilla g, Collider playerBody)
        {
            if (Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + 1f;
                Scan();
            }

            // which trap holds the player now, if any
            BearTrap now = null;
            for (int i = 0; i < traps.Length; i++)
            {
                BearTrap t = traps[i];
                if (t != null && t.playerStuck && t.gameObject.activeInHierarchy)
                {
                    now = t;
                    break;
                }
            }
            if (now != stuck)
            {
                stuck = now;
                if (stuck != null)
                {
                    GTMInput.Buzz(true, 1f, 0.4f);
                    GTMInput.Buzz(false, 1f, 0.4f);
                }
            }
            if (stuck != null)
            {
                Vector3 p;
                StuckPoint(out p);
                g.SetHold(true, p, HoldRadius);
                return;
            }
            g.SetHold(false, Vector3.zero, HoldRadius);

            // the trigger is checked for the game when the body is over a trap that has not closed
            if (Time.unscaledTime < nextCheck || playerBody == null)
            {
                return;
            }
            nextCheck = Time.unscaledTime + 0.1f;
            Vector3 head = g.HeadWorld;
            float floor = g.FloorWorldY;
            for (int i = 0; i < traps.Length; i++)
            {
                BearTrap t = traps[i];
                if (t == null || t.beartrapOn || !t.timerStart || !t.gameObject.activeInHierarchy)
                {
                    continue;
                }
                Collider c = t.GetComponent<Collider>();
                if (c == null)
                {
                    continue;
                }
                Bounds b = c.bounds;
                b.Expand(new Vector3(0.3f * g.worldScale, 0f, 0.3f * g.worldScale));
                bool over = b.Contains(new Vector3(head.x, b.center.y, head.z));
                bool low = floor < b.max.y + 0.5f * g.worldScale && floor > b.min.y - 0.8f * g.worldScale;
                if (over && low)
                {
                    t.OnTriggerEnter(playerBody);
                }
            }
        }
    }
}
