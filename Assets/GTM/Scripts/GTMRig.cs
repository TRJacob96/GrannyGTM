using System;
using System.Collections.Generic;
using UnityEngine;
using UnityStandardAssets.Characters.FirstPerson;

namespace GTM
{
    // Takes over Granny's player in VR.
    //
    // Granny's own first person controller (sticks, mouse look, head bob) is switched off. The headset drives the
    // camera, the hands are two spheres that can touch the house, and GTMGorilla (the Gorilla Tag locomotion) moves
    // you when a hand pushes on something. Granny's player object stays as a thin body under the head, so her
    // triggers, doors and hiding spots keep working; her pick up / use / shoot scripts point where the hand points.
    // The player is scaled up to the size of the house (GTMWorld). When Granny catches you the view is taken over
    // (GTMDeath), a bear trap holds you (GTMTraps), and the day is shown on its own screen (GTMDayScreen).
    [DefaultExecutionOrder(-200)]
    public class GTMRig : MonoBehaviour
    {
        // the wake up at the start of the game is a long animated shot; in a headset it is skipped past quickly
        const float IntroSpeed = 6f;
        const float IntroTimeout = 45f;

        // After Granny catches you the game puts you to bed for a new day and makes you lie there for more than ten
        // seconds. In a headset that feels like being stuck, so that stretch is run faster too.
        const float WakeSpeed = 3f;
        const float WakeTimeout = 40f;
        // the game puts you back within this many house units of where you first stood: that is "back in bed"
        const float NearSpawn = 4f;

        FirstPersonController_Egen controller;
        Transform root;
        Camera cam;
        Transform pivot;
        Transform branch;          // the part of the player object that carries the camera
        CharacterController capsule;
        GTMAvatar avatar;
        GTMToast toast;
        GTMFade fade;
        GTMGorilla gorilla;
        GTMInteract interact;
        GTMHud hud;
        GTMHandPanel panel;               // the menu in the left hand
        GTMRemotePlayers friends;         // the other players of the room
        readonly GTMPoseData mine = new GTMPoseData();
        readonly GTMDeath death = new GTMDeath();
        readonly GTMTraps traps = new GTMTraps();
        readonly GTMModes modes = new GTMModes();
        readonly GTMFall fall = new GTMFall();
        bool fallDead;               // a fall killed the player: the game is taking them to the next day
        float fallDeadSince;
        const float FallDeathTimeout = 20f;
        GTMDayScreen dayScreen;
        float nextDays;
        bool deathFrozen;
        Transform leftTarget;
        Transform rightTarget;
        readonly GTMCameras others = new GTMCameras();

        Vector3 lastHeadPos = new Vector3(0f, 1.6f, 0f);
        Quaternion lastHeadRot = Quaternion.identity;
        Vector3 lastRootPos;
        Vector3 safeHead;
        bool haveSafe;
        float nextSafe;
        float nextIgnore;

        // the pause screen: the time spent on it is taken off every timeout, and the hands start over when it closes
        bool stageWasOpen;
        bool settle;
        float seenPause;

        bool started;
        bool attached;
        bool active;
        bool introduced;
        bool intro;
        bool waking;
        bool changedTime;
        float introStart;
        float wakeStart;

        // where the player first stood, so the bed can put them back exactly there
        bool haveSpawn;
        Vector3 spawnRoot;
        Vector3 spawnHead;
        float spawnFacing;
        float nextSearch;
        readonly HashSet<string> reported = new HashSet<string>();

        static GTMRig instance;

        public static GTMRig Create()
        {
            GameObject go = new GameObject("GTM Rig");
            instance = go.AddComponent<GTMRig>();
            return instance;
        }

        // one line about the run, for the pause screen
        public static string RunLine()
        {
            GTMRig r = instance;
            if (r == null || r.dayScreen == null || r.dayScreen.DayNumber < 1f)
            {
                return "";
            }
            int day = Mathf.Min(6, Mathf.RoundToInt(r.dayScreen.DayNumber));
            switch (GTMSettings.Mode)
            {
                case GTMSettings.ModeEndless:
                    return "Day " + day + "  -  no last day";
                case GTMSettings.ModeOneLife:
                    return "One life  -  do not get caught";
                default:
                    return day > 5 ? "The extra day" : "Day " + day + " of 5";
            }
        }

        // The left menu button: the panel in the hand opens, or closes. False when the game is in a state the panel
        // cannot be carried in (the wake up, being caught, a cutscene) or the panel could not be built: the caller
        // then uses the old pause screen.
        public static bool ToggleHandPanel()
        {
            GTMRig r = instance;
            return r != null && r.TogglePanel();
        }

        bool TogglePanel()
        {
            if (panel == null)
            {
                return false;
            }
            if (panel.IsOpen)
            {
                panel.Close();
                return true;
            }
            if (!CanCarryPanel())
            {
                return false;
            }
            panel.avatar = avatar;
            return panel.Open();
        }

        // the panel floats over the left hand: that needs the body to be there and nothing to have taken the view
        bool CanCarryPanel()
        {
            return started && attached && active && !intro && !waking && !deathFrozen && !death.Locked && !fallDead
                && !GTMCharacterStage.IsOpen && hud != null && gorilla != null && leftTarget != null;
        }

        // the panel stops the game (alone in the house) or just stops the body
        void OnPanelFreeze(bool freeze)
        {
            if (gorilla == null)
            {
                return;
            }
            if (freeze)
            {
                gorilla.SetFrozen(true);
            }
            else if (!deathFrozen && !death.Locked && !fallDead)
            {
                gorilla.SetFrozen(false);
            }
        }

        // a room code typed on the computer in the settings room is joined once the house is there
        void JoinSavedRoom()
        {
            try
            {
                string error;
                if (GTMNet.Pending.Length > 0 && !GTMNet.InRoom && !GTMNet.JoinPending(out error))
                {
                    Debug.LogWarning("GTM: could not join the saved room: " + error);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("GTM: could not join the saved room: " + e.Message);
            }
        }

        // tells the room where the head and hands are (the room throttles it to a few times a second)
        void PublishPose()
        {
            if (!GTMNet.DueToSend)
            {
                return;
            }
            GTMPoseData d = mine;
            d.name = GTMSettings.PlayerName;
            d.colour = GTMCharacters.SelectedColor;
            Fill(d.head, gorilla.HeadWorld, gorilla.HeadRotation);
            Fill(d.left, gorilla.LeftHand, gorilla.LeftHandRotation);
            Fill(d.right, gorilla.RightHand, gorilla.RightHandRotation);
            GTMInput.Fingers l = GTMInput.FingersOf(false);
            GTMInput.Fingers r = GTMInput.FingersOf(true);
            d.left[7] = l.swing;
            d.left[8] = l.fold;
            d.left[9] = l.index;
            d.left[10] = l.other;
            d.right[7] = r.swing;
            d.right[8] = r.fold;
            d.right[9] = r.index;
            d.right[10] = r.other;
            GTMNet.Publish(d);
        }

        static void Fill(float[] to, Vector3 p, Quaternion q)
        {
            to[0] = p.x;
            to[1] = p.y;
            to[2] = p.z;
            to[3] = q.x;
            to[4] = q.y;
            to[5] = q.z;
            to[6] = q.w;
        }

        void OnEnable()
        {
            Application.onBeforeRender += BeforeRender;
        }

        void OnDisable()
        {
            Application.onBeforeRender -= BeforeRender;
        }

        void OnDestroy()
        {
            if (changedTime)
            {
                GTMPause.SetScale(1f);
            }
            if (instance == this)
            {
                instance = null;
            }
            if (panel != null)
            {
                panel.Dispose();
                panel = null;
            }
            others.SetBlackout(false);
            others.Restore();
        }

        // a problem in one frame must never take the whole game down: log it once and carry on. The first few are
        // also shown in the headset, so whoever is testing can say what it was without a computer.
        void Report(Exception e)
        {
            string key = e.GetType().Name + ":" + e.Message;
            if (reported.Add(key) && reported.Count < 12)
            {
                Debug.LogError("GTM: " + e);
                if (toast != null && reported.Count <= 3)
                {
                    try
                    {
                        string what = e.Message ?? "";
                        int line = what.IndexOf('\n');
                        if (line >= 0)
                        {
                            what = what.Substring(0, line);
                        }
                        if (what.Length > 70)
                        {
                            what = what.Substring(0, 70);
                        }
                        toast.Show("GTM had a problem and carried on:\n" + e.GetType().Name + "  " + what, 10f);
                    }
                    catch (Exception)
                    {
                    }
                }
            }
        }

        // ------------------------------------------------------------ per frame

        void Update()
        {
            try
            {
                Step();
            }
            catch (Exception e)
            {
                Report(e);
            }
        }

        void Step()
        {
            others.Restore();
            if (!GTMInput.VRActive)
            {
                return;
            }
            if (!started)
            {
                started = true;
                Begin();
            }
            GTMNet.Tick();
            if (panel != null && panel.IsOpen && !CanCarryPanel())
            {
                panel.Close();
            }
            if (GTMCharacterStage.IsOpen)
            {
                interact.Hide();
                stageWasOpen = true;
                return;
            }
            if (stageWasOpen)
            {
                // the pause screen has closed: the hands have moved while the game stood still, so they start over,
                // and the time spent there does not count towards any of the timeouts
                stageWasOpen = false;
                settle = true;
                GTMPerformance.Foveation(GTMQuality.FoveationLevel);
                float total = GTMPause.Total;
                float gap = total - seenPause;
                seenPause = total;
                if (gap > 0f)
                {
                    introStart += gap;
                    wakeStart += gap;
                    death.Postpone(gap);
                }
            }
            others.Poll(false);
            GTMPerformance.TrimCameras();
            RefreshHead();
            WatchDays();
            try
            {
                modes.Tick();
            }
            catch (Exception e)
            {
                Report(e);
            }

            if (!attached)
            {
                if (Time.unscaledTime >= nextSearch)
                {
                    nextSearch = Time.unscaledTime + 0.3f;
                    TryAttach();
                }
                CheckIntroTimeout();
                CutsceneStep();
                return;
            }
            if (root == null || cam == null)
            {
                attached = false;
                active = false;
                gorilla.SetFrozen(true);
                return;
            }

            bool alive = root.gameObject.activeInHierarchy && cam.gameObject.activeInHierarchy;
            if (alive != active)
            {
                active = alive;
                if (avatar != null)
                {
                    avatar.gameObject.SetActive(active);
                }
                if (active)
                {
                    OnAppeared();
                }
                else
                {
                    // the game switched the player off: hiding, the car, or being put to bed after a catch
                    bool caught = deathFrozen || death.Locked || fallDead;
                    gorilla.SetFrozen(true);
                    death.Forget();
                    traps.Forget(gorilla);
                    deathFrozen = false;
                    fallDead = false;
                    if (caught && introduced)
                    {
                        BeginWake();
                    }
                }
            }
            if (!active)
            {
                if (panel != null && panel.IsOpen)
                {
                    panel.Close();
                }
                if (waking && Time.unscaledTime - wakeStart > WakeTimeout)
                {
                    EndWake();
                }
                CheckIntroTimeout();
                CutsceneStep();
                return;
            }

            // Each part has its own guard: a problem in one (a trap, the hand, the hud) must not leave the player
            // frozen or take the rest of the frame with it.
            Vector3 lp = Vector3.zero, rp = Vector3.zero;
            Quaternion lr = Quaternion.identity, rr = Quaternion.identity;
            bool haveLeft = false, haveRight = false;
            try
            {
                if (controller != null && controller.enabled)
                {
                    controller.enabled = false;
                }
                FollowGameTeleports();
                if (Time.unscaledTime >= nextIgnore)
                {
                    // colliders on Granny's player object can come and go (hiding, being caught); keep them out of the way
                    nextIgnore = Time.unscaledTime + 2f;
                    gorilla.Ignore(root);
                }

                haveLeft = GTMInput.HandPose(false, out lp, out lr);
                haveRight = GTMInput.HandPose(true, out rp, out rr);
                gorilla.SetTracking(lastHeadPos, lastHeadRot, haveLeft, lp, lr, haveRight, rp, rr);
                if (settle)
                {
                    settle = false;
                    gorilla.ResetMotion();
                }
            }
            catch (Exception e)
            {
                Report(e);
            }

            try
            {
                if (death.Step(gorilla, lastHeadPos, lastHeadRot, true))
                {
                    // caught: the view belongs to Granny, nothing moves you
                    deathFrozen = true;
                    traps.Forget(gorilla);
                }
                else
                {
                    if (deathFrozen)
                    {
                        // the game let go of the player without putting them to bed: carry on from here
                        deathFrozen = false;
                        gorilla.SetFrozen(false);
                    }
                    if (!GTMPause.Paused)
                    {
                        fall.Watch(controller);
                    }
                    if (fallDead && Time.unscaledTime - fallDeadSince > FallDeathTimeout)
                    {
                        // the game never took the player to bed: carry on
                        fallDead = false;
                        gorilla.SetFrozen(false);
                    }
                    if (!fallDead)
                    {
                        gorilla.Tick(Time.deltaTime);
                    }
                    SafetyNet();
                    traps.Step(gorilla, capsule);
                }
            }
            catch (Exception e)
            {
                Report(e);
                if (!deathFrozen && !death.Locked)
                {
                    gorilla.SetFrozen(false);
                }
            }

            try
            {
                Place();
            }
            catch (Exception e)
            {
                Report(e);
            }

            try
            {
                if (panel != null && panel.IsOpen)
                {
                    panel.Tick(haveRight, gorilla.RightHand, gorilla.RightHandRotation);
                }
                PublishPose();
            }
            catch (Exception e)
            {
                Report(e);
            }

            try
            {
                Vector3 trapPoint;
                bool onTrap = traps.StuckPoint(out trapPoint);
                interact.SetAssist(onTrap, trapPoint);
                interact.Tick(haveLeft, gorilla.LeftHand, gorilla.LeftHandRotation, haveRight, gorilla.RightHand, gorilla.RightHandRotation, cam.transform, true);
                if (avatar != null)
                {
                    avatar.SetHolding(interact.Holding && !interact.HoldRight, interact.Holding && interact.HoldRight);
                }
                HudClick();
            }
            catch (Exception e)
            {
                Report(e);
            }
        }

        void LateUpdate()
        {
            try
            {
                if (started && attached && active && !GTMCharacterStage.IsOpen && GTMInput.VRActive)
                {
                    Place();
                }
            }
            catch (Exception e)
            {
                Report(e);
            }
        }

        // the last moment before the frame is drawn
        void BeforeRender()
        {
            try
            {
                if (!started || !GTMInput.VRActive)
                {
                    return;
                }
                RefreshHead();
                bool play = attached && active && !GTMCharacterStage.IsOpen;
                if (play)
                {
                    gorilla.SetHead(lastHeadPos, lastHeadRot);
                    Place();
                }
                others.Apply(lastHeadPos, lastHeadRot);
                PlaceHud(play);
                if (play && panel != null && panel.IsOpen)
                {
                    panel.Follow(gorilla.HeadWorld, gorilla.HeadRotation, leftTarget, Time.unscaledDeltaTime);
                }
                if (friends != null && play)
                {
                    friends.SetViewer(gorilla.HeadWorld);
                }
            }
            catch (Exception e)
            {
                Report(e);
            }
        }

        void RefreshHead()
        {
            Vector3 hp;
            Quaternion hr;
            if (GTMInput.HeadPose(out hp, out hr))
            {
                lastHeadPos = hp;
                lastHeadRot = hr;
            }
        }

        // while the game has the camera (hiding, being caught, the ending, the forest) there is no body, only the
        // pointer and the messages, so buttons in the game can still be pressed
        void CutsceneStep()
        {
            if (interact == null)
            {
                return;
            }
            if (!others.HasPrimary)
            {
                interact.Hide();
                return;
            }
            Vector3 lp, rp, wl, wr;
            Quaternion lr, rr, ql, qr;
            bool haveLeft = GTMInput.HandPose(false, out lp, out lr);
            bool haveRight = GTMInput.HandPose(true, out rp, out rr);
            others.ToWorld(lp, lr, out wl, out ql);
            others.ToWorld(rp, rr, out wr, out qr);
            interact.Tick(haveLeft, wl, ql, haveRight, wr, qr, others.PrimaryCamera.transform, !intro);
            HudClick();
        }

        void HudClick()
        {
            if (hud == null || interact == null || GTMHandPanel.IsShown)
            {
                return;
            }
            // the trigger presses the game's buttons; the grip does too when it has nothing else to use
            bool right = interact.AimRight;
            bool press = GTMInput.Pressed(right ? Btn.RTrigger : Btn.LTrigger)
                || (GTMInput.NothingToUse && GTMInput.Pressed(right ? Btn.RGrip : Btn.LGrip));
            if (press && hud.Click(interact.AimRay))
            {
                GTMInput.Buzz(right, 0.5f, 0.06f);
            }
        }

        void PlaceHud(bool play)
        {
            if (hud == null)
            {
                return;
            }
            if (GTMCharacterStage.IsOpen)
            {
                hud.Place(Vector3.zero, Quaternion.identity, false, Vector3.zero, false);
                PlaceDay(Vector3.zero, Quaternion.identity, false);
            }
            else if (play)
            {
                hud.Place(gorilla.HeadWorld, gorilla.HeadRotation, interact.HasHit, interact.HitPoint, true);
                PlaceDay(gorilla.HeadWorld, gorilla.HeadRotation, true);
            }
            else if (others.HasPrimary)
            {
                Vector3 p;
                Quaternion r;
                others.ToWorld(lastHeadPos, lastHeadRot, out p, out r);
                hud.Place(p, r, interact.HasHit, interact.HitPoint, true);
                PlaceDay(p, r, true);
            }
            else
            {
                hud.Place(Vector3.zero, Quaternion.identity, false, Vector3.zero, false);
                PlaceDay(Vector3.zero, Quaternion.identity, false);
            }
        }

        void PlaceDay(Vector3 head, Quaternion rot, bool visible)
        {
            if (dayScreen == null)
            {
                return;
            }
            dayScreen.gameObject.SetActive(visible);
            if (visible)
            {
                dayScreen.transform.SetPositionAndRotation(head, rot);
                dayScreen.transform.localScale = Vector3.one * GTMWorld.Scale;
            }
        }

        // The game shows the day (1 to 5) as a picture. Those pictures are switched off and the day screen follows
        // their fade instead.
        void WatchDays()
        {
            if (dayScreen == null || dayScreen.Watching || Time.unscaledTime < nextDays)
            {
                return;
            }
            nextDays = Time.unscaledTime + 0.5f;
            startNewDay[] all = Resources.FindObjectsOfTypeAll<startNewDay>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].gameObject.scene.IsValid() && all[i].gameObject.scene.isLoaded)
                {
                    dayScreen.Watch(all[i]);
                    return;
                }
            }
        }

        // ------------------------------------------------------------ the wake up

        void Begin()
        {
            GTMLight.ApplyScene();
            GTMPerformance.Foveation(GTMQuality.FoveationLevel);

            gorilla = new GTMGorilla();
            gorilla.Create(transform);
            gorilla.onHandHit = delegate(bool right) { GTMInput.Buzz(right, 0.35f, 0.04f); };
            gorilla.onLanded = OnLanded;
            interact = new GTMInteract();
            interact.Create(transform);
            hud = new GTMHud();
            hud.Create(transform, null);
            dayScreen = GTMDayScreen.Create(transform);
            panel = new GTMHandPanel(hud);
            panel.onFreeze = OnPanelFreeze;
            friends = GTMRemotePlayers.Create(transform);
            JoinSavedRoom();

            TryAttach();
            others.Poll(true);
            if (attached && !root.gameObject.activeInHierarchy)
            {
                // the player is switched off until the wake up is over: keep the screen black and run it fast
                intro = true;
                introStart = Time.unscaledTime;
                GTMPause.SetScale(IntroSpeed);
                changedTime = true;
                others.SetBlackout(true);
            }
        }

        void EndIntro()
        {
            intro = false;
            if (changedTime)
            {
                GTMPause.SetScale(1f);
                changedTime = false;
            }
            others.SetBlackout(false);
        }

        void CheckIntroTimeout()
        {
            if (intro && Time.unscaledTime - introStart > IntroTimeout)
            {
                EndIntro();
            }
        }

        // The player was caught and the game has put them to bed for the next day: run that stretch faster. It is
        // not done for the last day, where the game goes on to its own ending.
        void BeginWake()
        {
            if (waking || intro)
            {
                return;
            }
            // the game has already counted the new day when the player is put to bed: 6 is the game over, not a night
            if (dayScreen != null && dayScreen.DayNumber >= 6f)
            {
                return;
            }
            waking = true;
            wakeStart = Time.unscaledTime;
            GTMPause.SetScale(WakeSpeed);
            changedTime = true;
        }

        void EndWake()
        {
            if (!waking)
            {
                return;
            }
            waking = false;
            if (!intro)
            {
                GTMPause.SetScale(1f);
                changedTime = false;
            }
        }

        // a fall has ended (GTMGorilla measured how hard): see GTMFall for what it does
        void OnLanded(float speed)
        {
            if (!active || intro || waking || deathFrozen || death.Locked || fallDead || gorilla.Holding)
            {
                return;
            }
            GTMFall.Result result = fall.Landed(speed, controller, gorilla, fade);
            if (result == GTMFall.Result.Kill)
            {
                fallDead = true;
                fallDeadSince = Time.unscaledTime;
                gorilla.SetFrozen(true);
                traps.Forget(gorilla);
            }
            else if (result == GTMFall.Result.Sting && toast != null)
            {
                toast.Show("Ouch! That was a long way down.\nMind the drops: from the top floor it would kill you.", 3.5f);
            }
        }

        // ------------------------------------------------------------ finding and taking over the player

        void TryAttach()
        {
            if (attached || !GTMInput.VRActive || gorilla == null)
            {
                return;
            }
            FirstPersonController_Egen found = null;
            FirstPersonController_Egen[] all = Resources.FindObjectsOfTypeAll<FirstPersonController_Egen>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].gameObject.scene.IsValid() && all[i].gameObject.scene.isLoaded)
                {
                    found = all[i];
                    break;
                }
            }
            if (found == null)
            {
                return;
            }
            Camera playerCam = found.m_Camera;
            if (playerCam == null)
            {
                playerCam = found.GetComponentInChildren<Camera>(true);
            }
            if (playerCam == null)
            {
                return;
            }

            controller = found;
            root = found.transform;
            cam = playerCam;
            others.player = cam;
            others.playerRoot = root;
            pivot = cam.transform.parent;
            if (pivot == null)
            {
                GameObject p = new GameObject("GTM Pivot");
                p.transform.position = cam.transform.position;
                cam.transform.SetParent(p.transform, true);
                pivot = p.transform;
            }

            // The player object is scaled up (about 1.55 wide and tall, 1 deep). A headset reads the scale of
            // everything above the camera as the scale of the world, so the part that carries the camera is scaled
            // back to 1, and the box Granny's eyes look for is made as big as it was.
            branch = cam.transform;
            while (branch.parent != null && branch.parent != root)
            {
                branch = branch.parent;
            }
            if (branch.parent != root)
            {
                branch = null;
            }
            else
            {
                Vector3 s = root.lossyScale;
                CharacterController eyes = cam.GetComponent<CharacterController>();
                if (eyes != null)
                {
                    // after this the branch is scaled to the house instead, so divide that out too
                    float across = Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.z)) / GTMWorld.Scale;
                    float up = Mathf.Abs(s.y) / GTMWorld.Scale;
                    eyes.radius *= across;
                    eyes.height *= up;
                    eyes.center = new Vector3(eyes.center.x * across, eyes.center.y * up, eyes.center.z * across);
                }
                NeutraliseScale();
            }

            controller.enabled = false;
            foreach (mouseLook look in root.GetComponentsInChildren<mouseLook>(true))
            {
                look.enabled = false;
            }
            foreach (Rigidbody body in root.GetComponentsInChildren<Rigidbody>(true))
            {
                body.isKinematic = true;
                body.useGravity = false;
            }
            capsule = root.GetComponent<CharacterController>();
            cam.stereoTargetEye = StereoTargetEyeMask.Both;
            cam.nearClipPlane = Mathf.Min(cam.nearClipPlane, 0.08f);
            GTMInput.DriveExternally(cam);

            leftTarget = new GameObject("Left Hand Target").transform;
            rightTarget = new GameObject("Right Hand Target").transform;
            leftTarget.SetParent(transform, false);
            rightTarget.SetParent(transform, false);
            avatar = GTMAvatar.Create(GTMCharacters.SelectedId, GTMWorld.Scale);
            if (avatar != null)
            {
                avatar.transform.SetParent(transform, false);
                avatar.headTarget = cam.transform;
                avatar.leftTarget = leftTarget;
                avatar.rightTarget = rightTarget;
                avatar.localFingers = true;
                avatar.SetHeadVisible(false);
                avatar.gameObject.SetActive(false);
            }
            toast = GTMToast.Create(cam.transform);
            fade = GTMFade.Create(cam.transform);
            interact.Retarget(root);

            attached = true;
            active = false;
            Debug.Log("GTM: took over the player '" + root.name + "' with camera '" + cam.name + "' (" + GTMInput.Describe() + "), " + others.Count + " other cameras handled");
        }

        // Sizes the body. The hands are the real hands, so nothing here depends on how tall you are: the virtual
        // floor is a little above the real one and the whole player is scaled up to the house.
        void ApplyBody()
        {
            GTMSettings.Body b = GTMSettings.CurrentBody;
            gorilla.Configure(b.head, b.radius, b.jumpCap, b.jumpMul, b.topSpeed);
            if (avatar != null)
            {
                avatar.size = GTMWorld.Scale;
            }
            if (capsule != null)
            {
                // Granny's player object is scaled up; the numbers below are in its own units. It is the box her
                // triggers (doors, traps, hiding places) see: as tall as a standing player, from the floor up.
                Vector3 s = root.lossyScale;
                float sy = Mathf.Max(0.01f, Mathf.Abs(s.y));
                float sxz = Mathf.Max(0.01f, Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.z)));
                float worldHeight = 1.45f * GTMWorld.Scale;
                capsule.height = worldHeight / sy;
                capsule.radius = Mathf.Min(b.radius * GTMWorld.Scale / sxz, capsule.height * 0.45f);
                capsule.center = new Vector3(0f, capsule.height * 0.5f, 0f);
                capsule.stepOffset = Mathf.Min(capsule.stepOffset, 0.1f);
            }
        }

        // the first time the player shows up (and every time the game puts them back after a hiding spot)
        void OnAppeared()
        {
            fallDead = false;
            if (intro)
            {
                EndIntro();
            }
            EndWake();
            bool first = !introduced;
            try
            {
                Arrive(first);
            }
            catch (Exception e)
            {
                Report(e);
            }
            // Whatever went wrong above, the player is put back in control: an exception here used to leave the
            // body frozen for good.
            try
            {
                lastRootPos = root.position;
                haveSafe = false;
                gorilla.SetFrozen(false);
                gorilla.Ignore(root);
                nextIgnore = Time.unscaledTime + 2f;
                Place();
                fade.Begin(first ? 1.6f : 0.6f);
            }
            catch (Exception e)
            {
                Report(e);
                gorilla.SetFrozen(false);
            }
        }

        void Arrive(bool first)
        {
            RefreshHead();
            ApplyBody();
            // how high the head is above the virtual floor, in the house, when the player stands as they do now
            float rest = gorilla.worldScale * (lastHeadPos.y - Mathf.Min(gorilla.floorLift, lastHeadPos.y - GTMWorld.MinHead)) + 0.03f;
            float ground;
            if (first)
            {
                introduced = true;

                // stand where Granny's camera was, looking where it looked
                Vector3 eye = cam.transform.position;
                float facing = Yaw(cam.transform.rotation);
                float yaw = facing - Yaw(lastHeadRot);

                Vector3 head = eye;
                head.y = (FindGround(eye, out ground) ? ground : root.position.y) + rest;
                gorilla.PlaceHead(head, yaw, lastHeadPos);

                haveSpawn = true;
                spawnRoot = root.position;
                spawnHead = head;
                spawnFacing = facing;

                if (GTMInput.HandTracked(false) || GTMInput.HandTracked(true))
                {
                    toast.Show("Push off the floor with your hands to move (walls are slippery)\nGrip: grab, open, use    Trigger: shoot    B: drop    X / Y: hide    Menu: pause\n" + GTMInput.Describe(), 12f);
                }
                else
                {
                    toast.Show("No controllers found. Pick them up and press a button.\n" + GTMInput.Describe(), 12f);
                }
            }
            else if (haveSpawn && (root.position - spawnRoot).sqrMagnitude < NearSpawn * NearSpawn)
            {
                // back in bed for a new day: stand exactly where the game started, looking the way it looked
                Vector3 head = spawnHead;
                head.y = (FindGround(spawnHead, out ground) ? ground : spawnHead.y - rest) + rest;
                gorilla.PlaceHead(head, spawnFacing - Yaw(lastHeadRot), lastHeadPos);
            }
            else
            {
                // the game may have put the player somewhere else (the car, a hiding spot): stand there, facing the
                // way the game turned the player object
                Vector3 at = root.position;
                Vector3 head = at;
                head.y = (FindGround(at + Vector3.up * 0.7f, out ground) ? ground : at.y) + rest;
                gorilla.PlaceHead(head, Yaw(root.rotation) - Yaw(lastHeadRot), lastHeadPos);
            }
        }

        bool FindGround(Vector3 from, out float groundY)
        {
            groundY = 0f;
            RaycastHit[] hits = Physics.RaycastAll(from + Vector3.up * 0.3f, Vector3.down, 14f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            bool found = false;
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].collider.transform.IsChildOf(root) || hits[i].collider.gameObject.layer == gorilla.layer)
                {
                    continue;
                }
                if (hits[i].distance < best)
                {
                    best = hits[i].distance;
                    groundY = hits[i].point.y;
                    found = true;
                }
            }
            return found;
        }

        // Granny moves the player object when you leave a bed, a coffin or the car; follow it
        void FollowGameTeleports()
        {
            Vector3 moved = root.position - lastRootPos;
            if (moved.sqrMagnitude > 0.0025f)
            {
                gorilla.Shift(moved);
                lastRootPos = root.position;
                haveSafe = false;
            }
        }

        // if something goes badly wrong (a bad number, falling out of the world), go back to the last good spot
        void SafetyNet()
        {
            Vector3 head = gorilla.HeadWorld;
            bool bad = float.IsNaN(head.x) || float.IsNaN(head.y) || float.IsNaN(head.z) ||
                       float.IsInfinity(head.x) || float.IsInfinity(head.y) || float.IsInfinity(head.z);
            if (!bad && haveSafe && head.y < safeHead.y - 30f)
            {
                bad = true;
            }
            if (bad)
            {
                if (haveSafe)
                {
                    gorilla.PlaceHead(safeHead, gorilla.Root.eulerAngles.y, lastHeadPos);
                    Debug.LogWarning("GTM: the body left the world and was put back");
                }
                return;
            }
            if (Time.unscaledTime >= nextSafe && (gorilla.IsGrounded || gorilla.Velocity.sqrMagnitude < 0.25f))
            {
                nextSafe = Time.unscaledTime + 0.5f;
                safeHead = head + Vector3.up * 0.1f;
                haveSafe = true;
            }
        }

        static float Inverse(float v)
        {
            return 1f / Mathf.Max(0.01f, Mathf.Abs(v));
        }

        void NeutraliseScale()
        {
            if (branch == null || root == null)
            {
                return;
            }
            Vector3 s = root.lossyScale;
            // the camera carries the scale of the house: a headset reads the scale above the camera as the scale of
            // the world, eye distance included
            Vector3 want = new Vector3(Inverse(s.x), Inverse(s.y), Inverse(s.z)) * GTMWorld.Scale;
            if ((branch.localScale - want).sqrMagnitude > 0.000001f)
            {
                branch.localScale = want;
            }
        }

        // ------------------------------------------------------------ putting everything where the tracking says

        // the way the head faces on the ground plane, steady even when looking straight up or down
        public static float Yaw(Quaternion q)
        {
            Vector3 f = q * Vector3.forward;
            Vector3 flat = new Vector3(f.x, 0f, f.z);
            if (flat.sqrMagnitude < 0.04f)
            {
                Vector3 u = q * Vector3.up;
                flat = new Vector3(u.x, 0f, u.z);
                if (f.y > 0f)
                {
                    flat = -flat;
                }
            }
            if (flat.sqrMagnitude < 0.0001f)
            {
                return 0f;
            }
            return Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
        }

        void Place()
        {
            Vector3 headWorld = gorilla.HeadWorld;
            Quaternion headRotWorld = gorilla.HeadRotation;
            float yaw = Yaw(headRotWorld);

            // the player object is a thin body under the head, so Granny's triggers keep working
            root.SetPositionAndRotation(new Vector3(headWorld.x, gorilla.FloorWorldY, headWorld.z), Quaternion.Euler(0f, yaw, 0f));
            lastRootPos = root.position;

            // the camera goes exactly where the head is (set in world space, so nothing above it matters)
            NeutraliseScale();
            pivot.SetPositionAndRotation(headWorld, Quaternion.Euler(0f, yaw, 0f));
            cam.transform.SetPositionAndRotation(headWorld, headRotWorld);

            leftTarget.SetPositionAndRotation(gorilla.LeftHand, gorilla.LeftHandRotation);
            rightTarget.SetPositionAndRotation(gorilla.RightHand, gorilla.RightHandRotation);
            if (avatar != null)
            {
                avatar.Pose();
            }
        }
    }
}
