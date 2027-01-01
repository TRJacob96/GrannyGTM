using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace GTM
{
    // Every camera in Granny that is not the player's own: the wake up, hiding, car and ending cameras.
    //
    // A headset drives every camera that renders to it, and it sets the camera's pose relative to the camera's
    // parent. These cameras are placed and animated by the game, so that would throw them somewhere random.
    // They are told to leave their transform alone; the game's pose stays the base and the head turning and
    // moving is added on top of it just before the frame is drawn, then taken off again.
    public class GTMCameras
    {
        class Shot
        {
            public Camera cam;
            public Vector3 pos;
            public Quaternion rot;
            public bool moved;
            public int lastFrame = -100;
            public Vector3 refPos;
            public float refYaw;
            public bool blanked;
            public int mask;
            public CameraClearFlags flags;
            public Color back;
        }

        public Camera player;      // the player's own camera is never touched
        public Transform playerRoot;

        readonly Dictionary<int, Shot> shots = new Dictionary<int, Shot>();
        readonly HashSet<int> ignored = new HashSet<int>();
        float nextPoll;
        bool blackout;

        // the camera that is on screen right now (the one drawn last), so hands and messages can follow it
        bool primaryFound;
        Camera primaryCam;
        Vector3 primaryPos;
        Quaternion primaryRot = Quaternion.identity;
        Vector3 primaryRef;
        Quaternion primaryLevel = Quaternion.identity;
        float primaryDepth;

        public bool HasPrimary
        {
            get { return primaryFound; }
        }

        public Camera PrimaryCamera
        {
            get { return primaryCam; }
        }

        // turns a pose measured in the headset's own space into a pose in the world, through the camera on screen
        public void ToWorld(Vector3 trackedPos, Quaternion trackedRot, out Vector3 pos, out Quaternion rot)
        {
            pos = primaryPos + primaryRot * (primaryLevel * ((trackedPos - primaryRef) * GTMWorld.Scale));
            rot = primaryRot * (primaryLevel * trackedRot);
        }

        public int Count
        {
            get { return shots.Count; }
        }

        // finds cameras that are new since the last time
        public void Poll(bool force)
        {
            if (!force && Time.unscaledTime < nextPoll)
            {
                return;
            }
            nextPoll = Time.unscaledTime + 0.25f;
            Camera[] all = Resources.FindObjectsOfTypeAll<Camera>();
            for (int i = 0; i < all.Length; i++)
            {
                Register(all[i]);
            }
        }

        void Register(Camera c)
        {
            if (c == null || c == player)
            {
                return;
            }
            int id = c.GetInstanceID();
            if (ignored.Contains(id) || shots.ContainsKey(id))
            {
                return;
            }
            if (!c.gameObject.scene.IsValid() || c.targetTexture != null)
            {
                ignored.Add(id);
                return;
            }
            if (playerRoot != null && c.transform.IsChildOf(playerRoot))
            {
                ignored.Add(id);
                return;
            }
            if (c.GetComponentsInParent<GTMCharacterStage>(true).Length > 0 || c.GetComponentsInParent<GTMRig>(true).Length > 0)
            {
                ignored.Add(id);
                return;
            }
            if (c.GetComponent<EnemyEye>() != null)
            {
                // Granny only needs this camera for its view cone, so it stays as it is but draws nothing
                c.stereoTargetEye = StereoTargetEyeMask.None;
                c.cullingMask = 0;
                c.clearFlags = CameraClearFlags.Nothing;
                ignored.Add(id);
                return;
            }

            XRDevice.DisableAutoXRCameraTracking(c, true);
            Shot s = new Shot();
            s.cam = c;
            shots[id] = s;
            if (blackout)
            {
                Blank(s, true);
            }
        }

        // ------------------------------------------------------------ black screen while the intro runs

        public void SetBlackout(bool on)
        {
            blackout = on;
            foreach (Shot s in shots.Values)
            {
                Blank(s, on);
            }
        }

        static void Blank(Shot s, bool on)
        {
            Camera c = s.cam;
            if (c == null || s.blanked == on)
            {
                return;
            }
            if (on)
            {
                s.mask = c.cullingMask;
                s.flags = c.clearFlags;
                s.back = c.backgroundColor;
                c.cullingMask = 0;
                c.clearFlags = CameraClearFlags.SolidColor;
                c.backgroundColor = Color.black;
            }
            else
            {
                c.cullingMask = s.mask;
                c.clearFlags = s.flags;
                c.backgroundColor = s.back;
            }
            s.blanked = on;
        }

        // ------------------------------------------------------------ head on top of the game's camera

        // call right before the frame is drawn
        public void Apply(Vector3 head, Quaternion headRot)
        {
            int frame = Time.frameCount;
            float yaw = headRot.eulerAngles.y;
            primaryFound = false;
            primaryCam = null;
            primaryDepth = float.MinValue;
            foreach (Shot s in shots.Values)
            {
                Camera c = s.cam;
                if (c == null || !c.isActiveAndEnabled)
                {
                    continue;
                }
                Transform t = c.transform;
                if (s.moved)
                {
                    t.SetPositionAndRotation(s.pos, s.rot);
                    s.moved = false;
                }
                s.pos = t.position;
                s.rot = t.rotation;
                if (frame - s.lastFrame > 2)
                {
                    // a new shot: whichever way the head faces now is "forward" for the camera
                    s.refPos = head;
                    s.refYaw = yaw;
                    XRDevice.DisableAutoXRCameraTracking(c, true);
                }
                s.lastFrame = frame;

                Quaternion level = Quaternion.Euler(0f, -s.refYaw, 0f);
                t.SetPositionAndRotation(s.pos + s.rot * (level * ((head - s.refPos) * GTMWorld.Scale)), s.rot * (level * headRot));
                s.moved = true;

                if (c.stereoTargetEye != StereoTargetEyeMask.None && c.depth >= primaryDepth)
                {
                    primaryFound = true;
                    primaryCam = c;
                    primaryDepth = c.depth;
                    primaryPos = s.pos;
                    primaryRot = s.rot;
                    primaryRef = s.refPos;
                    primaryLevel = level;
                }
            }
        }

        // call at the start of the next frame, before the game looks at the cameras again
        public void Restore()
        {
            foreach (Shot s in shots.Values)
            {
                if (!s.moved)
                {
                    continue;
                }
                s.moved = false;
                if (s.cam != null)
                {
                    s.cam.transform.SetPositionAndRotation(s.pos, s.rot);
                }
            }
        }
    }
}
