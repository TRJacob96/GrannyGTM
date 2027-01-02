using System;

namespace GTM
{
    // Bends the gorilla's hand. The hand is one mesh with two finger prongs and a thumb. Four numbers bend it, each
    // from 0 (open) to 1 (closed): the index finger (the prong next to the thumb), the other fingers (the far
    // prong), and the thumb, which has two: how far it swings across the palm and how far it folds over the
    // fingers. Every joint is a hinge; a vertex follows the joints in front of it, blended across each joint so the
    // skin bends instead of breaking.
    //
    // This is plain arithmetic on float arrays (no Unity types), so it can be tried out on its own. The numbers are
    // in the right hand's own space: fingers along +z, thumb up (+y), the palm faces -x. A left hand is the mirror
    // image and is turned into a right hand on the way in and back on the way out.
    public sealed class GTMFingerMath
    {
        // the three finger joints (z, in model metres), how wide each blends, and where they hinge across the finger
        static readonly float[] JointZ = { 0.105f, 0.205f, 0.262f };
        static readonly float[] JointBlend = { 0.022f, 0.022f, 0.016f };
        const float PivotX = 0.012f;
        // the bend of each joint, degrees, at a full fist
        static readonly float[] FingerDegrees = { 78f, 92f, 56f };
        // the thumb: base joint and tip joint; it swings across the palm and folds toward the fingers
        static readonly float[] ThumbPivot1 = { -0.035f, 0.058f, 0.085f };
        static readonly float[] ThumbPivot2 = { -0.040f, 0.105f, 0.095f };
        static readonly float[] ThumbSwing = { 50f, 35f };
        static readonly float[] ThumbFold = { 48f, 42f };

        readonly int count;
        readonly bool mirror;
        readonly float[] rest;          // 3 per vertex
        readonly float[] restNormal;    // 3 per vertex
        readonly int[] moving;          // the vertices that can move at all
        readonly float[] maskIndex;     // per vertex, how much the index finger moves it
        readonly float[] maskOther;
        readonly float[] maskThumb;
        readonly float[] fingerWeight;  // 4 per vertex: palm, and the three finger segments
        readonly float[] thumbWeight;   // 3 per vertex: palm, and the two thumb segments

        readonly float[][] indexBones = NewBones(4);
        readonly float[][] otherBones = NewBones(4);
        readonly float[][] thumbBones = NewBones(3);

        public int VertexCount { get { return count; } }

        // positions and normals of the mesh at rest (x, y, z for each vertex)
        public GTMFingerMath(float[] positions, float[] normals, bool left)
        {
            count = positions.Length / 3;
            mirror = left;
            rest = new float[count * 3];
            restNormal = new float[count * 3];
            for (int i = 0; i < count; i++)
            {
                float sign = mirror ? -1f : 1f;
                rest[i * 3] = positions[i * 3] * sign;
                rest[i * 3 + 1] = positions[i * 3 + 1];
                rest[i * 3 + 2] = positions[i * 3 + 2];
                restNormal[i * 3] = normals[i * 3] * sign;
                restNormal[i * 3 + 1] = normals[i * 3 + 1];
                restNormal[i * 3 + 2] = normals[i * 3 + 2];
            }
            maskIndex = new float[count];
            maskOther = new float[count];
            maskThumb = new float[count];
            fingerWeight = new float[count * 4];
            thumbWeight = new float[count * 3];
            int[] list = new int[count];
            int used = 0;
            for (int i = 0; i < count; i++)
            {
                float y = rest[i * 3 + 1];
                float z = rest[i * 3 + 2];
                float fingers = 1f - Smooth(0.062f, 0.078f, y);
                float upper = Smooth(-0.012f, 0.014f, y);
                maskIndex[i] = fingers * upper;
                maskOther[i] = fingers * (1f - upper);
                maskThumb[i] = Smooth(0.052f, 0.082f, y);

                float t1 = Smooth(JointZ[0] - JointBlend[0], JointZ[0] + JointBlend[0], z);
                float t2 = Smooth(JointZ[1] - JointBlend[1], JointZ[1] + JointBlend[1], z);
                float t3 = Smooth(JointZ[2] - JointBlend[2], JointZ[2] + JointBlend[2], z);
                fingerWeight[i * 4] = 1f - t1;
                fingerWeight[i * 4 + 1] = t1 * (1f - t2);
                fingerWeight[i * 4 + 2] = t2 * (1f - t3);
                fingerWeight[i * 4 + 3] = t3;

                float s1 = Smooth(0.055f, 0.085f, y);
                float s2 = Smooth(0.095f, 0.125f, y);
                thumbWeight[i * 3] = 1f - s1;
                thumbWeight[i * 3 + 1] = s1 * (1f - s2);
                thumbWeight[i * 3 + 2] = s2;

                float fingerMove = (maskIndex[i] + maskOther[i]) * (1f - fingerWeight[i * 4]);
                float thumbMove = maskThumb[i] * (1f - thumbWeight[i * 3]);
                if (fingerMove > 0f || thumbMove > 0f)
                {
                    list[used++] = i;
                }
            }
            moving = new int[used];
            Array.Copy(list, moving, used);
        }

        // Writes the bent hand into outPositions / outNormals (same layout as the rest arrays). Vertices that cannot
        // move are not touched, so the output arrays should start as a copy of the rest pose (see Reset).
        public void Pose(float thumbSwing, float thumbFold, float index, float other, float[] outPositions, float[] outNormals)
        {
            FingerBones(index, indexBones);
            FingerBones(other, otherBones);
            ThumbBones(thumbSwing, thumbFold, thumbBones);
            bool doIndex = index > 0.0005f;
            bool doOther = other > 0.0005f;
            bool doThumb = thumbSwing > 0.0005f || thumbFold > 0.0005f;
            float sign = mirror ? -1f : 1f;

            for (int m = 0; m < moving.Length; m++)
            {
                int i = moving[m];
                int p = i * 3;
                float px = rest[p], py = rest[p + 1], pz = rest[p + 2];
                float nx = restNormal[p], ny = restNormal[p + 1], nz = restNormal[p + 2];
                float ox = px, oy = py, oz = pz;
                float onx = nx, ony = ny, onz = nz;
                float sx, sy, sz, snx, sny, snz;

                if (doIndex && maskIndex[i] > 0f)
                {
                    SkinFinger(indexBones, i, px, py, pz, nx, ny, nz, out sx, out sy, out sz, out snx, out sny, out snz);
                    float k = maskIndex[i];
                    ox += k * (sx - px); oy += k * (sy - py); oz += k * (sz - pz);
                    onx += k * (snx - nx); ony += k * (sny - ny); onz += k * (snz - nz);
                }
                if (doOther && maskOther[i] > 0f)
                {
                    SkinFinger(otherBones, i, px, py, pz, nx, ny, nz, out sx, out sy, out sz, out snx, out sny, out snz);
                    float k = maskOther[i];
                    ox += k * (sx - px); oy += k * (sy - py); oz += k * (sz - pz);
                    onx += k * (snx - nx); ony += k * (sny - ny); onz += k * (snz - nz);
                }
                if (doThumb && maskThumb[i] > 0f)
                {
                    SkinThumb(thumbBones, i, px, py, pz, nx, ny, nz, out sx, out sy, out sz, out snx, out sny, out snz);
                    float k = maskThumb[i];
                    ox += k * (sx - px); oy += k * (sy - py); oz += k * (sz - pz);
                    onx += k * (snx - nx); ony += k * (sny - ny); onz += k * (snz - nz);
                }

                float len = (float)Math.Sqrt(onx * onx + ony * ony + onz * onz);
                if (len > 0.0001f)
                {
                    onx /= len; ony /= len; onz /= len;
                }
                outPositions[p] = ox * sign;
                outPositions[p + 1] = oy;
                outPositions[p + 2] = oz;
                outNormals[p] = onx * sign;
                outNormals[p + 1] = ony;
                outNormals[p + 2] = onz;
            }
        }

        // the open hand, as it was given
        public void Reset(float[] outPositions, float[] outNormals)
        {
            float sign = mirror ? -1f : 1f;
            for (int i = 0; i < count; i++)
            {
                int p = i * 3;
                outPositions[p] = rest[p] * sign;
                outPositions[p + 1] = rest[p + 1];
                outPositions[p + 2] = rest[p + 2];
                outNormals[p] = restNormal[p] * sign;
                outNormals[p + 1] = restNormal[p + 1];
                outNormals[p + 2] = restNormal[p + 2];
            }
        }

        // ------------------------------------------------------------ skinning

        void SkinFinger(float[][] b, int i, float px, float py, float pz, float nx, float ny, float nz,
            out float ox, out float oy, out float oz, out float onx, out float ony, out float onz)
        {
            int w = i * 4;
            float w0 = fingerWeight[w];
            ox = w0 * px; oy = w0 * py; oz = w0 * pz;
            onx = w0 * nx; ony = w0 * ny; onz = w0 * nz;
            for (int k = 1; k < 4; k++)
            {
                float wk = fingerWeight[w + k];
                if (wk <= 0f)
                {
                    continue;
                }
                float[] m = b[k];
                ox += wk * (m[0] * px + m[1] * py + m[2] * pz + m[3]);
                oy += wk * (m[4] * px + m[5] * py + m[6] * pz + m[7]);
                oz += wk * (m[8] * px + m[9] * py + m[10] * pz + m[11]);
                onx += wk * (m[0] * nx + m[1] * ny + m[2] * nz);
                ony += wk * (m[4] * nx + m[5] * ny + m[6] * nz);
                onz += wk * (m[8] * nx + m[9] * ny + m[10] * nz);
            }
        }

        void SkinThumb(float[][] b, int i, float px, float py, float pz, float nx, float ny, float nz,
            out float ox, out float oy, out float oz, out float onx, out float ony, out float onz)
        {
            int w = i * 3;
            float w0 = thumbWeight[w];
            ox = w0 * px; oy = w0 * py; oz = w0 * pz;
            onx = w0 * nx; ony = w0 * ny; onz = w0 * nz;
            for (int k = 1; k < 3; k++)
            {
                float wk = thumbWeight[w + k];
                if (wk <= 0f)
                {
                    continue;
                }
                float[] m = b[k];
                ox += wk * (m[0] * px + m[1] * py + m[2] * pz + m[3]);
                oy += wk * (m[4] * px + m[5] * py + m[6] * pz + m[7]);
                oz += wk * (m[8] * px + m[9] * py + m[10] * pz + m[11]);
                onx += wk * (m[0] * nx + m[1] * ny + m[2] * nz);
                ony += wk * (m[4] * nx + m[5] * ny + m[6] * nz);
                onz += wk * (m[8] * nx + m[9] * ny + m[10] * nz);
            }
        }

        // ------------------------------------------------------------ the joints

        static float[][] NewBones(int n)
        {
            float[][] b = new float[n][];
            for (int i = 0; i < n; i++)
            {
                b[i] = new float[12];
                Identity(b[i]);
            }
            return b;
        }

        static void Identity(float[] m)
        {
            for (int i = 0; i < 12; i++)
            {
                m[i] = 0f;
            }
            m[0] = 1f;
            m[5] = 1f;
            m[10] = 1f;
        }

        // the palm does not move; segment k follows every joint up to k
        static void FingerBones(float curl, float[][] bones)
        {
            Identity(bones[0]);
            float[] chain = new float[12];
            float[] joint = new float[12];
            float[] next = new float[12];
            Identity(chain);
            for (int j = 0; j < 3; j++)
            {
                float angle = -FingerDegrees[j] * curl * (float)(Math.PI / 180.0);   // toward the palm
                float c = (float)Math.Cos(angle), s = (float)Math.Sin(angle);
                // rotation about y: x' = c x + s z, z' = -s x + c z
                float[] r = { c, 0f, s, 0f, 1f, 0f, -s, 0f, c };
                About(r, PivotX, 0f, JointZ[j], joint);
                Multiply(chain, joint, next);
                Array.Copy(next, chain, 12);
                Array.Copy(chain, bones[j + 1], 12);
            }
        }

        static void ThumbBones(float swing, float fold, float[][] bones)
        {
            Identity(bones[0]);
            float[] joint = new float[12];
            float[] chain = new float[12];
            float[] next = new float[12];
            float[] pivot = ThumbPivot1;
            ThumbJoint(ThumbSwing[0] * swing, ThumbFold[0] * fold, pivot, joint);
            Array.Copy(joint, chain, 12);
            Array.Copy(chain, bones[1], 12);
            pivot = ThumbPivot2;
            ThumbJoint(ThumbSwing[1] * swing, ThumbFold[1] * fold, pivot, joint);
            Multiply(chain, joint, next);
            Array.Copy(next, bones[2], 12);
        }

        // swing about z (the thumb crosses the palm), then fold about x (toward the fingers)
        static void ThumbJoint(float swingDegrees, float foldDegrees, float[] pivot, float[] result)
        {
            float a = swingDegrees * (float)(Math.PI / 180.0);
            float b = foldDegrees * (float)(Math.PI / 180.0);
            float ca = (float)Math.Cos(a), sa = (float)Math.Sin(a);
            float cb = (float)Math.Cos(b), sb = (float)Math.Sin(b);
            // Rz(a): x' = c x - s y, y' = s x + c y
            float[] rz = { ca, -sa, 0f, sa, ca, 0f, 0f, 0f, 1f };
            // Rx(b): y' = c y - s z, z' = s y + c z
            float[] rx = { 1f, 0f, 0f, 0f, cb, -sb, 0f, sb, cb };
            float[] r = new float[9];
            for (int i = 0; i < 3; i++)
            {
                for (int j = 0; j < 3; j++)
                {
                    r[i * 3 + j] = rx[i * 3] * rz[j] + rx[i * 3 + 1] * rz[3 + j] + rx[i * 3 + 2] * rz[6 + j];
                }
            }
            About(r, pivot[0], pivot[1], pivot[2], result);
        }

        // a rotation (row major 3x3) about a point, as a 3x4 matrix
        static void About(float[] r, float px, float py, float pz, float[] m)
        {
            m[0] = r[0]; m[1] = r[1]; m[2] = r[2];
            m[4] = r[3]; m[5] = r[4]; m[6] = r[5];
            m[8] = r[6]; m[9] = r[7]; m[10] = r[8];
            m[3] = px - (r[0] * px + r[1] * py + r[2] * pz);
            m[7] = py - (r[3] * px + r[4] * py + r[5] * pz);
            m[11] = pz - (r[6] * px + r[7] * py + r[8] * pz);
        }

        // result = a * b for 3x4 affine matrices (b is applied first)
        static void Multiply(float[] a, float[] b, float[] result)
        {
            for (int i = 0; i < 3; i++)
            {
                int r = i * 4;
                for (int j = 0; j < 3; j++)
                {
                    result[r + j] = a[r] * b[j] + a[r + 1] * b[4 + j] + a[r + 2] * b[8 + j];
                }
                result[r + 3] = a[r] * b[3] + a[r + 1] * b[7] + a[r + 2] * b[11] + a[r + 3];
            }
        }

        static float Smooth(float a, float b, float x)
        {
            float t = (x - a) / (b - a);
            if (t < 0f)
            {
                t = 0f;
            }
            else if (t > 1f)
            {
                t = 1f;
            }
            return t * t * (3f - 2f * t);
        }
    }
}
