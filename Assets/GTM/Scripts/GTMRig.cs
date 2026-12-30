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
    [DefaultExecutionOrder(-200)]
    public class GTMRig : MonoBehaviour
    {
        // the wake up at the start of the game is a long animated shot; in a headset it is skipped past quickly
        const float IntroSpeed = 6f;
        const float IntroTimeout = 45f;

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

        bool started;
        bool attached;
        bool active;
        bool introduced;
        bool intro;
        bool changedTime;
        float introStart;
        float nextSearch;
        readonly HashSet<string> reported = new HashSet<string>();

        public static GTMRig Current { get; private set; }

        // true once the player has woken up and the game is running (not during the wake up or a cutscene)
        public bool Playing { get { return attached && !intro && gorilla != null && gorilla.Ready && root != null && root.gameObject.activeInHierarchy; } }
        public Vector3 HeadPosition { get { return gorilla.HeadWorld; } }
        public Transform PlayerRoot { get { return root; } }

        // the camera that shows the headset's view
        public static Transform EyeCamera
        {
            get
            {
                if (Current == null || Current.others.PrimaryCamera == null)
                {
                    return null;
                }
                return Current.others.PrimaryCamera.transform;
            }
        }
        public GTMInteract Interact { get { return interact; } }

        public static GTMRig Create()
        {
            GameObject go = new GameObject("GTM Rig");
            return go.AddComponent<GTMRig>();
        }

        void OnEnable()
        {
            Current = this;
            Application.onBeforeRender += BeforeRender;
        }

        void OnDisable()
        {
            Application.onBeforeRender -= BeforeRender;
        }

        void OnDestroy()
        {
            if (Current == this)
            {
                Current = null;
            }
            if (changedTime)
            {
                Time.timeScale = 1f;
            }
            others.SetBlackout(false);
            others.Restore();
        }

        // a problem in one frame must never take the whole game down: log it once and carry on
        void Report(Exception e)
        {
            string key = e.GetType().Name + ":" + e.Message;
            if (reported.Add(key) && reported.Count < 12)
            {
                Debug.LogError("GTM: " + e);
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
            if (GTMCharacterStage.IsOpen)
            {
                interact.Hide();
                return;
            }
            others.Poll(false);
            RefreshHead();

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
                    gorilla.SetFrozen(true);
                }
            }
            if (!active)
            {
                CheckIntroTimeout();
                CutsceneStep();
                return;
            }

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

            Vector3 lp, rp;
            Quaternion lr, rr;
            bool haveLeft = GTMInput.HandPose(false, out lp, out lr);
            bool haveRight = GTMInput.HandPose(true, out rp, out rr);
            gorilla.SetTracking(lastHeadPos, lastHeadRot, haveLeft, lp, lr, haveRight, rp, rr);
            gorilla.Tick(Time.deltaTime);
            SafetyNet();
            Place();

            interact.Tick(haveLeft, gorilla.LeftHand, gorilla.LeftHandRotation, haveRight, gorilla.RightHand, gorilla.RightHandRotation, cam.transform, true);
            HudClick();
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
            if (hud == null || interact == null)
            {
                return;
            }
            bool right = interact.AimRight;
            if (GTMInput.Pressed(right ? Btn.RTrigger : Btn.LTrigger) && hud.Click(interact.AimRay))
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
            }
            else if (play)
            {
                hud.Place(gorilla.HeadWorld, gorilla.HeadRotation, interact.HasHit, interact.HitPoint, true);
            }
            else if (others.HasPrimary)
            {
                Vector3 p;
                Quaternion r;
                others.ToWorld(lastHeadPos, lastHeadRot, out p, out r);
                hud.Place(p, r, interact.HasHit, interact.HitPoint, true);
            }
            else
            {
                hud.Place(Vector3.zero, Quaternion.identity, false, Vector3.zero, false);
            }
        }

        // ------------------------------------------------------------ the wake up

        void Begin()
        {
            GTMLight.ApplyScene();

            gorilla = new GTMGorilla();
            gorilla.Create(transform);
            gorilla.onHandHit = delegate(bool right) { GTMInput.Buzz(right, 0.35f, 0.04f); };
            interact = new GTMInteract();
            interact.Create(transform);
            hud = new GTMHud();
            hud.Create(transform, null);

            TryAttach();
            others.Poll(true);
            if (attached && !root.gameObject.activeInHierarchy)
            {
                // the player is switched off until the wake up is over: keep the screen black and run it fast
                intro = true;
                introStart = Time.unscaledTime;
                Time.timeScale = IntroSpeed;
                changedTime = true;
                others.SetBlackout(true);
            }
        }

        void EndIntro()
        {
            intro = false;
            if (changedTime)
            {
                Time.timeScale = 1f;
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
                    float across = Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.z));
                    float up = Mathf.Abs(s.y);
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
            cam.nearClipPlane = Mathf.Min(cam.nearClipPlane, 0.05f);
            GTMInput.DriveExternally(cam);

            leftTarget = new GameObject("Left Hand Target").transform;
            rightTarget = new GameObject("Right Hand Target").transform;
            leftTarget.SetParent(transform, false);
            rightTarget.SetParent(transform, false);
            avatar = GTMAvatar.Create(GTMCharacters.SelectedId, 1f);
            if (avatar != null)
            {
                avatar.transform.SetParent(transform, false);
                avatar.headTarget = cam.transform;
                avatar.leftTarget = leftTarget;
                avatar.rightTarget = rightTarget;
                avatar.SetHeadVisible(false);
                avatar.gameObject.SetActive(false);
            }
            toast = GTMToast.Create(cam.transform);
            fade = GTMFade.Create(cam.transform);
            GTMLight.AttachLamp(cam.transform);
            interact.Retarget(root);

            attached = true;
            active = false;
            Debug.Log("GTM: took over the player '" + root.name + "' with camera '" + cam.name + "' (" + GTMInput.Describe() + "), " + others.Count + " other cameras handled");
        }

        // sizes the body from the choice on the start screen and from how tall the player really is
        void ApplyBody()
        {
            GTMSettings.Body b = GTMSettings.CurrentBody;
            // standing with the arms hanging, the hands are about half a body height under the head; the virtual
            // arms are made long enough that a small reach down touches the floor
            float stand = Mathf.Clamp(lastHeadPos.y, 1.2f, 2.0f);
            float arms = Mathf.Clamp(b.rest / (0.55f * stand), 1.35f, 2.3f);
            gorilla.Configure(b.rest, b.head, b.radius, arms, b.jumpCap, b.jumpMul);

            if (avatar != null && avatar.Info != null)
            {
                float drop = Mathf.Max(0.3f, -Mathf.Min(avatar.Info.wristL.y, avatar.Info.wristR.y));
                avatar.size = Mathf.Clamp(b.rest / drop, 0.9f, 1.5f);
            }
            if (capsule != null)
            {
                // Granny's player object is scaled up; the numbers below are in its own units
                Vector3 s = root.lossyScale;
                float sy = Mathf.Max(0.01f, Mathf.Abs(s.y));
                float sxz = Mathf.Max(0.01f, Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.z)));
                float worldHeight = b.rest + 0.15f;
                capsule.height = worldHeight / sy;
                capsule.radius = Mathf.Min(0.22f / sxz, capsule.height * 0.45f);
                capsule.center = new Vector3(0f, capsule.height * 0.5f, 0f);
                capsule.stepOffset = Mathf.Min(capsule.stepOffset, 0.1f);
            }
        }

        // the first time the player shows up (and every time the game puts them back after a hiding spot)
        void OnAppeared()
        {
            if (intro)
            {
                EndIntro();
            }
            RefreshHead();
            ApplyBody();
            bool first = !introduced;
            float rest = gorilla.restHeight + 0.03f;
            if (first)
            {
                introduced = true;

                // stand where Granny's camera was, looking where it looked
                Vector3 eye = cam.transform.position;
                float facing = Yaw(cam.transform.rotation);
                float yaw = facing - Yaw(lastHeadRot);

                float ground;
                Vector3 head = eye;
                head.y = (FindGround(eye, out ground) ? ground : root.position.y) + rest;
                gorilla.PlaceHead(head, yaw, lastHeadPos);

                if (GTMInput.HandTracked(false) || GTMInput.HandTracked(true))
                {
                    toast.Show("Push off walls and the floor with your hands to move\nGrip: grab, open, use    Trigger: shoot    B: drop    X / Y: hide\n" + GTMInput.Describe(), 12f);
                }
                else
                {
                    toast.Show("No controllers found. Pick them up and press a button.\n" + GTMInput.Describe(), 12f);
                }
            }
            else
            {
                // the game may have put the player somewhere else (a bed, the car, a hiding spot): stand there
                float ground;
                Vector3 at = root.position;
                Vector3 head = at;
                head.y = (FindGround(at + Vector3.up * 0.7f, out ground) ? ground : at.y) + rest;
                gorilla.PlaceHead(head, gorilla.Root.eulerAngles.y, lastHeadPos);
            }
            lastRootPos = root.position;
            haveSafe = false;
            gorilla.SetFrozen(false);
            gorilla.Ignore(root);
            nextIgnore = Time.unscaledTime + 2f;
            Place();
            fade.Begin(first ? 1.6f : 0.6f);
        }

        bool FindGround(Vector3 from, out float groundY)
        {
            groundY = 0f;
            RaycastHit[] hits = Physics.RaycastAll(from + Vector3.up * 0.3f, Vector3.down, 8f, ~0, QueryTriggerInteraction.Ignore);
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
            Vector3 want = new Vector3(Inverse(s.x), Inverse(s.y), Inverse(s.z));
            if ((branch.localScale - want).sqrMagnitude > 0.000001f)
            {
                branch.localScale = want;
            }
        }

        // ------------------------------------------------------------ putting everything where the tracking says

        // the way the head faces on the ground plane, steady even when looking straight up or down
        static float Yaw(Quaternion q)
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
            root.SetPositionAndRotation(new Vector3(headWorld.x, headWorld.y - gorilla.restHeight, headWorld.z), Quaternion.Euler(0f, yaw, 0f));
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
