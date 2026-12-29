using UnityEngine;

namespace GTM
{
    // Keeps two transforms on the controllers. "space" is the object the headset is tracked relative to.
    // Without a headset the hands just hang in front of the camera so desktop tests still show something.
    public class GTMHandTracker : MonoBehaviour
    {
        public Transform head;
        public Transform space;
        public Transform left;
        public Transform right;

        public bool leftTracked;
        public bool rightTracked;

        bool leftSeen;
        bool rightSeen;

        public static GTMHandTracker Create(Transform head, Transform space, Transform parent)
        {
            GameObject go = new GameObject("GTM Hands");
            go.transform.SetParent(parent, false);
            GTMHandTracker t = go.AddComponent<GTMHandTracker>();
            t.head = head;
            t.space = space;
            t.left = new GameObject("Left Hand").transform;
            t.right = new GameObject("Right Hand").transform;
            t.left.SetParent(go.transform, false);
            t.right.SetParent(go.transform, false);
            t.Apply();
            return t;
        }

        public void Apply()
        {
            if (head == null)
            {
                return;
            }
            leftTracked = Place(left, false, ref leftSeen);
            rightTracked = Place(right, true, ref rightSeen);
        }

        bool Place(Transform t, bool isRight, ref bool seen)
        {
            Vector3 pos;
            Quaternion rot;
            if (space != null && GTMInput.HandPose(isRight, out pos, out rot))
            {
                t.SetPositionAndRotation(space.TransformPoint(pos), space.rotation * rot);
                seen = true;
                return true;
            }
            if (seen && GTMInput.VRActive)
            {
                // tracking blinked; stay where the hand was
                return false;
            }
            float side = isRight ? 1f : -1f;
            Quaternion yaw = Quaternion.Euler(0f, head.eulerAngles.y, 0f);
            t.position = head.position + yaw * new Vector3(0.28f * side, -0.5f, 0.3f);
            t.rotation = yaw * Quaternion.Euler(40f, 0f, 0f);
            return false;
        }
    }
}
