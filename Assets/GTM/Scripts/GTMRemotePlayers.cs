using System.Collections.Generic;
using UnityEngine;

namespace GTM
{
    // The other players of the room, as gorillas in the house: head, body, arms and hands with their fingers, and a
    // name tag over the head. The positions come from GTMNet about ten times a second and are smoothed here so they
    // move like a person and not like a slideshow.
    public class GTMRemotePlayers : MonoBehaviour
    {
        class Ghost
        {
            public GTMAvatar avatar;
            public Transform root, head, left, right;
            public GTMLabel tag;
            public string shownName = "";
            public int shownColour = -1;
            public bool placed;
        }

        // how high over the head the name tag floats, and how tall its letters are (metres)
        const float TagHeight = 0.36f;
        const float TagLetters = 0.055f;

        readonly Dictionary<ulong, Ghost> ghosts = new Dictionary<ulong, Ghost>();
        readonly HashSet<ulong> failed = new HashSet<ulong>();      // players whose gorilla could not be made: not retried
        readonly List<ulong> scratch = new List<ulong>();
        Vector3 viewer;
        bool haveViewer;

        public static GTMRemotePlayers Create(Transform parent)
        {
            GameObject go = new GameObject("GTM Remote Players");
            go.transform.SetParent(parent, false);
            return go.AddComponent<GTMRemotePlayers>();
        }

        // where the local player's head is: the name tags turn to face it
        public void SetViewer(Vector3 head)
        {
            viewer = head;
            haveViewer = true;
        }

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            float k = 1f - Mathf.Exp(-14f * dt);

            foreach (KeyValuePair<ulong, GTMNet.Remote> pair in GTMNet.Remotes)
            {
                GTMPoseData d = pair.Value.data;
                if (d == null)
                {
                    continue;
                }
                Ghost g;
                if (!ghosts.TryGetValue(pair.Key, out g))
                {
                    if (failed.Contains(pair.Key))
                    {
                        continue;
                    }
                    g = Make(d);
                    if (g == null)
                    {
                        failed.Add(pair.Key);
                        continue;
                    }
                    ghosts[pair.Key] = g;
                }
                try
                {
                    Follow(g, d, k);
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning("GTM: could not place a player of the room: " + e.Message);
                }
            }

            // players who left (or went quiet): their gorillas go away
            scratch.Clear();
            foreach (KeyValuePair<ulong, Ghost> pair in ghosts)
            {
                if (!GTMNet.Remotes.ContainsKey(pair.Key))
                {
                    scratch.Add(pair.Key);
                }
            }
            for (int i = 0; i < scratch.Count; i++)
            {
                Remove(scratch[i]);
            }
            if (failed.Count > 0)
            {
                failed.RemoveWhere(id => !GTMNet.Remotes.ContainsKey(id));
            }
        }

        Ghost Make(GTMPoseData d)
        {
            GameObject rootObject = null;
            try
            {
                GTMAvatar avatar = GTMAvatar.Create(GTMCharacters.SelectedId, GTMWorld.Scale);
                if (avatar == null)
                {
                    return null;
                }
                Ghost g = new Ghost();
                rootObject = new GameObject("Player " + d.name);
                g.root = rootObject.transform;
                g.root.SetParent(transform, false);
                g.head = Target("Head", g.root);
                g.left = Target("Left", g.root);
                g.right = Target("Right", g.root);
                g.avatar = avatar;
                avatar.transform.SetParent(g.root, false);
                avatar.headTarget = g.head;
                avatar.leftTarget = g.left;
                avatar.rightTarget = g.right;
                avatar.localFingers = false;
                float letters = TagLetters * GTMWorld.Scale;
                g.tag = GTMLabel.Create(g.root, d.name, Vector3.zero, Quaternion.identity, letters / 9.6f, 3100, 3f * GTMWorld.Scale);
                return g;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("GTM: could not make a gorilla for a player of the room: " + e.Message);
                if (rootObject != null)
                {
                    Destroy(rootObject);
                }
                return null;
            }
        }

        static Transform Target(string name, Transform parent)
        {
            Transform t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        void Follow(Ghost g, GTMPoseData d, float k)
        {
            bool snap = !g.placed;
            g.placed = true;
            Move(g.head, d.head, snap ? 1f : k);
            Move(g.left, d.left, snap ? 1f : k);
            Move(g.right, d.right, snap ? 1f : k);
            g.avatar.SetFingers(false, d.left[7], d.left[8], d.left[9], d.left[10]);
            g.avatar.SetFingers(true, d.right[7], d.right[8], d.right[9], d.right[10]);
            g.avatar.Pose();

            if (g.shownColour != d.colour)
            {
                g.shownColour = d.colour;
                g.avatar.SetColor(GTMCharacters.Palette[Mathf.Abs(d.colour) % GTMCharacters.Palette.Length]);
            }
            if (g.shownName != d.name && d.name.Length > 0)
            {
                g.shownName = d.name;
                g.tag.Text = d.name;
            }
            Transform tag = g.tag.Root.transform;
            tag.position = g.head.position + Vector3.up * (TagHeight * GTMWorld.Scale);
            if (haveViewer)
            {
                Vector3 away = tag.position - viewer;
                if (away.sqrMagnitude > 0.0001f)
                {
                    tag.rotation = Quaternion.LookRotation(away, Vector3.up);
                }
            }
        }

        // v is a position (3) and a rotation (4)
        static void Move(Transform t, float[] v, float k)
        {
            Vector3 p = new Vector3(v[0], v[1], v[2]);
            Quaternion r = new Quaternion(v[3], v[4], v[5], v[6]);
            t.position = Vector3.Lerp(t.position, p, k);
            t.rotation = Quaternion.Slerp(t.rotation, r, k);
        }

        void Remove(ulong id)
        {
            Ghost g;
            if (ghosts.TryGetValue(id, out g) && g.root != null)
            {
                Destroy(g.root.gameObject);
            }
            ghosts.Remove(id);
        }

        void OnDestroy()
        {
            ghosts.Clear();
        }
    }
}
