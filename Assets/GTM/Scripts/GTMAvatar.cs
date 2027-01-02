using System.Collections.Generic;
using UnityEngine;

namespace GTM
{
    // Rigid head and body with stretchy arms. The hands are exactly where the controllers are; the arms are
    // stretched from the shoulder to the hand, so they always meet. "size" is how many house units one metre of
    // the model is (see GTMWorld).
    public class GTMAvatar : MonoBehaviour
    {
        public Transform headTarget;
        public Transform leftTarget;
        public Transform rightTarget;
        public float size = 1f;
        // the hand follows the touch point, which sits GTMWorld.HandReach ahead of the controller: the wrist goes
        // back by the same amount, so it stays on the real controller
        public Vector3 wristOffset = new Vector3(0f, 0f, -GTMWorld.HandReach);
        public float bodyTurnSpeed = 6f;
        // the fingers follow this player's own controllers (trigger, grip, face buttons); off for a hand that
        // somebody else drives with SetFingers
        public bool localFingers;

        AvatarInfo info;
        Transform head, body, armL, armR, handL, handR;
        GTMHandPose fingersL, fingersR;
        readonly List<Renderer> tintable = new List<Renderer>();
        float yaw;
        bool placed;

        public string CharacterId
        {
            get { return info == null ? null : info.id; }
        }

        public AvatarInfo Info
        {
            get { return info; }
        }

        public static GTMAvatar Create(string id, float size)
        {
            AvatarInfo data = GTMCharacters.LoadInfo(id);
            if (data == null)
            {
                return null;
            }
            GameObject go = new GameObject("Avatar " + id);
            GTMAvatar a = go.AddComponent<GTMAvatar>();
            a.size = size;
            a.Build(data);
            return a;
        }

        void Build(AvatarInfo data)
        {
            info = data;
            head = Part("Head");
            body = Part("Body");
            armL = Part("ArmL");
            armR = Part("ArmR");
            handL = Part("HandL");
            handR = Part("HandR");

            foreach (PieceInfo piece in info.pieces)
            {
                Mesh mesh = GTMCharacters.LoadMesh(info.id, piece.mesh);
                if (mesh == null)
                {
                    continue;
                }
                Transform parent = PartByName(piece.part);
                if (piece.part == "handL")
                {
                    fingersL = GTMHandPose.TryCreate(mesh, true);
                }
                else if (piece.part == "handR")
                {
                    fingersR = GTMHandPose.TryCreate(mesh, false);
                }
                GameObject go = new GameObject(piece.mesh);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                Color tint = new Color(piece.tint[0], piece.tint[1], piece.tint[2], 1f);
                mr.sharedMaterial = GTMCharacters.MakeMaterial(GTMCharacters.LoadTexture(info.id, piece.tex), tint);
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                if (piece.colorable)
                {
                    tintable.Add(mr);
                }
            }
            SetColor(GTMCharacters.SelectedTint);
        }

        Transform Part(string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            return go.transform;
        }

        Transform PartByName(string name)
        {
            switch (name)
            {
                case "head": return head;
                case "body": return body;
                case "armL": return armL;
                case "armR": return armR;
                case "handL": return handL;
                default: return handR;
            }
        }

        public void SetColor(Color c)
        {
            foreach (Renderer r in tintable)
            {
                r.sharedMaterial.color = c;
            }
        }

        public void SetHeadVisible(bool visible)
        {
            foreach (Renderer r in head.GetComponentsInChildren<Renderer>(true))
            {
                r.enabled = visible;
            }
        }

        public void SetLayer(int layer)
        {
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer = layer;
            }
        }

        void LateUpdate()
        {
            Pose();
            if (localFingers)
            {
                GTMInput.Fingers l = GTMInput.FingersOf(false);
                GTMInput.Fingers r = GTMInput.FingersOf(true);
                if (holdingLeft)
                {
                    l = Closed(l);
                }
                if (holdingRight)
                {
                    r = Closed(r);
                }
                SetFingers(false, l.swing, l.fold, l.index, l.other);
                SetFingers(true, r.swing, r.fold, r.index, r.other);
            }
            float dt = Time.unscaledDeltaTime;
            if (fingersL != null)
            {
                fingersL.Step(dt);
            }
            if (fingersR != null)
            {
                fingersR.Step(dt);
            }
        }

        static GTMInput.Fingers Closed(GTMInput.Fingers f)
        {
            f.index = Mathf.Max(f.index, 0.8f);
            f.other = Mathf.Max(f.other, 0.9f);
            f.swing = Mathf.Max(f.swing, 0.45f);
            return f;
        }

        // how closed one hand is: the thumb across the palm and over the fingers, the index finger, the other fingers
        public void SetFingers(bool right, float swing, float fold, float index, float other)
        {
            GTMHandPose pose = right ? fingersR : fingersL;
            if (pose != null)
            {
                pose.Set(swing, fold, index, other);
            }
        }

        // where a held thing sits: the middle of the closed hand, in the avatar's own space (metres at size 1)
        public Vector3 FistWorld(bool right)
        {
            Transform hand = right ? handR : handL;
            return hand.TransformPoint(new Vector3(right ? FistX : -FistX, 0f, FistZ));
        }

        public Transform HandTransform(bool right)
        {
            return right ? handR : handL;
        }

        // the hollow inside a closed hand (model metres, the right hand; the left one is mirrored)
        public const float FistX = -0.05f;
        public const float FistZ = 0.085f;

        // where the middle of a closed hand is, measured from the touch point the hand follows, in metres (times
        // the avatar's size for house units); the same point as FistWorld, without waiting for the avatar to move
        public static Vector3 FistOffset(bool right)
        {
            return new Vector3(right ? FistX : -FistX, 0f, FistZ - GTMWorld.HandReach);
        }

        bool holdingLeft, holdingRight;

        // a hand that carries something closes around it whatever the buttons say
        public void SetHolding(bool left, bool right)
        {
            holdingLeft = left;
            holdingRight = right;
        }

        // places the head, body, arms and hands from the three targets; safe to call more than once a frame
        public void Pose()
        {
            if (info == null || headTarget == null || leftTarget == null || rightTarget == null)
            {
                return;
            }

            head.SetPositionAndRotation(headTarget.position, headTarget.rotation);
            head.localScale = Vector3.one * size;

            Vector3 flat = Vector3.ProjectOnPlane(headTarget.forward, Vector3.up);
            if (flat.sqrMagnitude < 0.05f)
            {
                flat = Vector3.ProjectOnPlane(headTarget.up, Vector3.up);
            }
            if (flat.sqrMagnitude > 0.0001f)
            {
                float want = Quaternion.LookRotation(flat, Vector3.up).eulerAngles.y;
                yaw = placed ? Mathf.LerpAngle(yaw, want, 1f - Mathf.Exp(-bodyTurnSpeed * Mathf.Min(Time.unscaledDeltaTime, 0.1f))) : want;
                placed = true;
            }
            body.SetPositionAndRotation(headTarget.position, Quaternion.Euler(0f, yaw, 0f));
            body.localScale = Vector3.one * size;

            PoseArm(armL, handL, leftTarget, info.shoulderL, info.armLenL);
            PoseArm(armR, handR, rightTarget, info.shoulderR, info.armLenR);
        }

        void PoseArm(Transform arm, Transform hand, Transform target, Vector3 shoulderLocal, float restLength)
        {
            Vector3 wrist = target.TransformPoint(wristOffset * size);
            hand.SetPositionAndRotation(wrist, target.rotation);
            hand.localScale = Vector3.one * size;

            Vector3 shoulder = body.TransformPoint(shoulderLocal);
            Vector3 toHand = wrist - shoulder;
            float len = toHand.magnitude;
            if (len < 0.001f)
            {
                return;
            }
            Vector3 dir = toHand / len;
            Vector3 hint = Mathf.Abs(Vector3.Dot(dir, body.forward)) > 0.9f ? body.up : body.forward;
            arm.SetPositionAndRotation(shoulder, Quaternion.LookRotation(dir, hint));
            float stretch = len / (restLength * size);
            arm.localScale = new Vector3(size, size, size * stretch);
        }
    }
}
