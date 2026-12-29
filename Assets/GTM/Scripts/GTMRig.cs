using UnityEngine;
using UnityStandardAssets.Characters.FirstPerson;

namespace GTM
{
    // Takes over Granny's player in VR.
    //
    // Granny's own first person controller (sticks, mouse look, head bob) is switched off. The headset drives
    // the camera, the controllers drive two hands, and GTMLocomotion moves the whole tracking space when a
    // hand pushes on something. Granny's player object is kept as a small body that follows the head, so her
    // triggers, doors and hiding spots still work.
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
        CharacterController capsule;
        GTMAvatar avatar;
        GTMHandTracker hands;
        GTMToast toast;
        GTMFade fade;
        readonly GTMLocomotion loco = new GTMLocomotion();
        readonly GTMCameras others = new GTMCameras();

        Vector3 anchor;
        Quaternion rigRot = Quaternion.identity;
        Vector3 lastHeadPos = new Vector3(0f, 1.6f, 0f);
        Quaternion lastHeadRot = Quaternion.identity;
        Vector3 lastRootPos;

        bool started;
        bool attached;
        bool active;
        bool introduced;
        bool intro;
        bool changedTime;
        float introStart;
        float nextSearch;

        public static GTMRig Create()
        {
            GameObject go = new GameObject("GTM Rig");
            return go.AddComponent<GTMRig>();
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
                Time.timeScale = 1f;
            }
            others.SetBlackout(false);
            others.Restore();
        }

        // ------------------------------------------------------------ per frame

        void Update()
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
                return;
            }
            others.Poll(false);

            if (!attached)
            {
                if (Time.unscaledTime >= nextSearch)
                {
                    nextSearch = Time.unscaledTime + 0.3f;
                    TryAttach();
                }
                CheckIntroTimeout();
                return;
            }
            if (root == null || cam == null)
            {
                attached = false;
                active = false;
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
            }
            if (!active)
            {
                CheckIntroTimeout();
                return;
            }

            if (controller != null && controller.enabled)
            {
                controller.enabled = false;
            }
            FollowGameTeleports();

            RefreshHead();
            Vector3 lp, rp;
            Quaternion lr, rr;
            bool haveLeft = GTMInput.HandPose(false, out lp, out lr);
            bool haveRight = GTMInput.HandPose(true, out rp, out rr);
            anchor = loco.Step(anchor, rigRot, lastHeadPos, haveLeft, lp, haveRight, rp, Time.deltaTime);
            Place();
        }

        void LateUpdate()
        {
            if (started && attached && active && !GTMCharacterStage.IsOpen)
            {
                Place();
            }
        }

        // the last moment before the frame is drawn
        void BeforeRender()
        {
            if (!started || !GTMInput.VRActive)
            {
                return;
            }
            if (attached && active && !GTMCharacterStage.IsOpen)
            {
                Place();
            }
            else
            {
                RefreshHead();
            }
            others.Apply(lastHeadPos, lastHeadRot);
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

        // ------------------------------------------------------------ the wake up

        void Begin()
        {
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
            if (attached || !GTMInput.VRActive)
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
            if (capsule != null)
            {
                capsule.radius = loco.bodyRadius;
                capsule.stepOffset = Mathf.Min(capsule.stepOffset, 0.1f);
            }
            cam.stereoTargetEye = StereoTargetEyeMask.Both;
            cam.nearClipPlane = Mathf.Min(cam.nearClipPlane, 0.05f);
            GTMInput.DriveExternally(cam);
            loco.ignoreRoot = root;

            hands = GTMHandTracker.Create(cam.transform, pivot, transform);
            avatar = GTMAvatar.Create(GTMCharacters.SelectedId, 1f);
            if (avatar != null)
            {
                avatar.transform.SetParent(transform, false);
                avatar.headTarget = cam.transform;
                avatar.leftTarget = hands.left;
                avatar.rightTarget = hands.right;
                avatar.SetHeadVisible(false);
                avatar.gameObject.SetActive(false);
            }
            toast = GTMToast.Create(cam.transform);
            fade = GTMFade.Create(cam.transform);
            GTMSettings.ApplyLighting(cam.transform, hands.left, hands.right);

            attached = true;
            active = false;
            Debug.Log("GTM: took over the player '" + root.name + "' with camera '" + cam.name + "' (" + GTMInput.Describe() + "), " + others.Count + " other cameras handled");
        }

        // the first time the player shows up (and every time the game puts them back after a hiding spot)
        void OnAppeared()
        {
            if (intro)
            {
                EndIntro();
            }
            RefreshHead();
            bool first = !introduced;
            if (first)
            {
                introduced = true;

                // stand where Granny's camera was, looking where it looked
                Vector3 eye = cam.transform.position;
                float facing = Yaw(cam.transform.rotation);
                rigRot = Quaternion.Euler(0f, facing - Yaw(lastHeadRot), 0f);

                float ground;
                Vector3 head = eye;
                head.y = FindGround(eye, out ground) ? ground + loco.RestHeadHeight : root.position.y + loco.RestHeadHeight;
                anchor = head - rigRot * lastHeadPos;
                loco.Reset();
                lastRootPos = root.position;
                Place();

                if (GTMInput.HandTracked(false) || GTMInput.HandTracked(true))
                {
                    toast.Show("Push off walls and the floor with your hands to move\nGrip or A: use    Trigger: shoot    X / Y: hide    B: drop\n" + GTMInput.Describe(), 12f);
                }
                else
                {
                    toast.Show("No controllers found. Pick them up and press a button.\n" + GTMInput.Describe(), 12f);
                }
            }
            else
            {
                FollowGameTeleports();
                loco.Reset();
                lastRootPos = root.position;
            }
            fade.Begin(first ? 1.6f : 0.6f);
        }

        bool FindGround(Vector3 from, out float groundY)
        {
            groundY = 0f;
            RaycastHit[] hits = Physics.RaycastAll(from + Vector3.up * 0.3f, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            bool found = false;
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].collider.transform.IsChildOf(root))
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
                anchor += moved;
                loco.Reset();
                lastRootPos = root.position;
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
            RefreshHead();
            Vector3 hp = lastHeadPos;
            Quaternion hr = lastHeadRot;
            Vector3 headWorld = anchor + rigRot * hp;
            Quaternion headRotWorld = rigRot * hr;
            float yaw = Yaw(headRotWorld);

            // the player object is a small body under the head, so Granny's triggers keep working
            float below = loco.bodyDrop + loco.bodyRadius;
            root.SetPositionAndRotation(new Vector3(headWorld.x, headWorld.y - below, headWorld.z), Quaternion.Euler(0f, yaw, 0f));
            lastRootPos = root.position;
            if (capsule != null)
            {
                float bodyHeight = below + 0.15f;
                capsule.height = bodyHeight;
                capsule.center = new Vector3(0f, bodyHeight * 0.5f, 0f);
            }

            // the camera's parent is the tracking space; the camera sits in it exactly where the head is
            pivot.SetPositionAndRotation(anchor, rigRot);
            cam.transform.localPosition = hp;
            cam.transform.localRotation = hr;

            hands.Apply();
            Quaternion facing = Quaternion.Euler(0f, yaw, 0f);
            if (hands.leftTracked)
            {
                hands.left.position = loco.ClampHand(headWorld + facing * new Vector3(-0.18f, -0.2f, 0f), hands.left.position);
            }
            if (hands.rightTracked)
            {
                hands.right.position = loco.ClampHand(headWorld + facing * new Vector3(0.18f, -0.2f, 0f), hands.right.position);
            }
            if (avatar != null)
            {
                avatar.Pose();
            }
        }
    }
}
