using UnityEngine;

namespace GTM
{
    // The bendable hand of one avatar. It keeps the four finger amounts (see GTMFingerMath), eases them toward what
    // the controller or the network says, and re-shapes the hand mesh when they have moved. Nothing is allocated
    // after it is made, and a hand that is not moving costs nothing.
    public sealed class GTMHandPose
    {
        // how far the fingers curl when nobody is touching anything: a relaxed hand, not a flat board
        const float Relaxed = 0.12f;
        // how fast the fingers follow (per second); about a fifth of a second to close
        const float Rate = 18f;
        // the mesh is only rebuilt when an amount has moved this much
        const float Threshold = 0.004f;

        readonly GTMFingerMath math;
        readonly Mesh mesh;
        readonly float[] positions;
        readonly float[] normals;
        readonly Vector3[] vertexBuffer;
        readonly Vector3[] normalBuffer;
        readonly Bounds bounds;

        // swing, fold, index, other
        readonly float[] want = new float[4];
        readonly float[] have = new float[4];
        readonly float[] drawn = new float[4];
        bool shown;

        // Only a mesh that looks like the gorilla hand can be bent: the joints are placed by position.
        public static GTMHandPose TryCreate(Mesh mesh, bool left)
        {
            if (mesh == null)
            {
                return null;
            }
            Vector3[] v = mesh.vertices;
            Vector3[] n = mesh.normals;
            Bounds b = mesh.bounds;
            if (v.Length < 800 || v.Length > 1400 || n.Length != v.Length || b.size.z < 0.25f || b.size.z > 0.4f)
            {
                return null;
            }
            return new GTMHandPose(mesh, v, n, b, left);
        }

        GTMHandPose(Mesh target, Vector3[] v, Vector3[] n, Bounds restBounds, bool left)
        {
            mesh = target;
            int count = v.Length;
            positions = new float[count * 3];
            normals = new float[count * 3];
            float[] restP = new float[count * 3];
            float[] restN = new float[count * 3];
            for (int i = 0; i < count; i++)
            {
                restP[i * 3] = v[i].x;
                restP[i * 3 + 1] = v[i].y;
                restP[i * 3 + 2] = v[i].z;
                restN[i * 3] = n[i].x;
                restN[i * 3 + 1] = n[i].y;
                restN[i * 3 + 2] = n[i].z;
            }
            math = new GTMFingerMath(restP, restN, left);
            math.Reset(positions, normals);
            vertexBuffer = v;
            normalBuffer = n;
            // a fist reaches past the open hand on the palm side: keep the box generous so it is never culled
            restBounds.Expand(0.12f);
            bounds = restBounds;
            mesh.MarkDynamic();
            mesh.bounds = bounds;
            for (int i = 0; i < 4; i++)
            {
                have[i] = Relaxed;
                drawn[i] = -1f;
            }
        }

        // what the hand should be doing: each amount 0 (open) to 1 (closed)
        public void Set(float swing, float fold, float index, float other)
        {
            want[0] = Mathf.Clamp01(swing);
            want[1] = Mathf.Clamp01(fold);
            want[2] = Mathf.Clamp01(index);
            want[3] = Mathf.Clamp01(other);
        }

        public void Step(float dt)
        {
            float k = 1f - Mathf.Exp(-Rate * Mathf.Clamp(dt, 0f, 0.1f));
            bool changed = !shown;
            for (int i = 0; i < 4; i++)
            {
                float target = Relaxed + (1f - Relaxed) * want[i];
                float h = Mathf.Lerp(have[i], target, k);
                if (Mathf.Abs(h - target) < 0.002f)
                {
                    h = target;
                }
                have[i] = h;
                if (Mathf.Abs(h - drawn[i]) > Threshold)
                {
                    changed = true;
                }
            }
            if (!changed)
            {
                return;
            }
            math.Pose(have[0], have[1], have[2], have[3], positions, normals);
            for (int i = 0; i < vertexBuffer.Length; i++)
            {
                int p = i * 3;
                vertexBuffer[i] = new Vector3(positions[p], positions[p + 1], positions[p + 2]);
                normalBuffer[i] = new Vector3(normals[p], normals[p + 1], normals[p + 2]);
            }
            mesh.vertices = vertexBuffer;
            mesh.normals = normalBuffer;
            mesh.bounds = bounds;
            for (int i = 0; i < 4; i++)
            {
                drawn[i] = have[i];
            }
            shown = true;
        }
    }
}
