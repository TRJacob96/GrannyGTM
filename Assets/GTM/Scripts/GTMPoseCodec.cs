using System;
using System.IO;
using System.Text;

namespace GTM
{
    // What a player tells the room about themselves: who they are, and where their head and hands are and how the
    // fingers are bent. Positions are in the house's own space, so everybody sees the others in the right place.
    public sealed class GTMPoseData
    {
        public ulong id;
        public string name = "";
        public int colour;
        // position (x y z), rotation (x y z w)
        public readonly float[] head = new float[7];
        // position, rotation, then the four finger amounts 0..1 (thumb across, thumb over, index, the others)
        public readonly float[] left = new float[11];
        public readonly float[] right = new float[11];
    }

    public static class GTMPoseCodec
    {
        public const byte TypePose = 1;
        public const byte TypeLeave = 2;
        public const int MaxName = 14;

        public static byte[] EncodePose(GTMPoseData d)
        {
            byte[] name = Encoding.ASCII.GetBytes(Clean(d.name));
            using (MemoryStream ms = new MemoryStream(96))
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                w.Write(TypePose);
                w.Write(d.id);
                w.Write((byte)name.Length);
                w.Write(name);
                w.Write((byte)d.colour);
                WriteBody(w, d.head, false);
                WriteBody(w, d.left, true);
                WriteBody(w, d.right, true);
                w.Flush();
                return ms.ToArray();
            }
        }

        public static byte[] EncodeLeave(ulong id)
        {
            using (MemoryStream ms = new MemoryStream(9))
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                w.Write(TypeLeave);
                w.Write(id);
                w.Flush();
                return ms.ToArray();
            }
        }

        // Reads what was sent. False for anything that does not make sense (a message is never trusted).
        public static bool Decode(byte[] plain, out byte type, out GTMPoseData d)
        {
            type = 0;
            d = null;
            try
            {
                using (MemoryStream ms = new MemoryStream(plain))
                using (BinaryReader r = new BinaryReader(ms))
                {
                    type = r.ReadByte();
                    if (type != TypePose && type != TypeLeave)
                    {
                        return false;
                    }
                    d = new GTMPoseData();
                    d.id = r.ReadUInt64();
                    if (type == TypeLeave)
                    {
                        return true;
                    }
                    int length = r.ReadByte();
                    if (length > MaxName)
                    {
                        return false;
                    }
                    d.name = Clean(Encoding.ASCII.GetString(r.ReadBytes(length)));
                    d.colour = r.ReadByte();
                    return ReadBody(r, d.head, false) && ReadBody(r, d.left, true) && ReadBody(r, d.right, true);
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        // capitals, digits, and a few marks: what a name on a name tag can be
        public static string Clean(string name)
        {
            StringBuilder sb = new StringBuilder();
            if (name != null)
            {
                for (int i = 0; i < name.Length && sb.Length < MaxName; i++)
                {
                    char c = char.ToUpperInvariant(name[i]);
                    if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '-')
                    {
                        sb.Append(c);
                    }
                }
            }
            return sb.ToString();
        }

        static void WriteBody(BinaryWriter w, float[] v, bool fingers)
        {
            w.Write(v[0]);
            w.Write(v[1]);
            w.Write(v[2]);
            float x = v[3], y = v[4], z = v[5], q = v[6];
            float len = (float)Math.Sqrt(x * x + y * y + z * z + q * q);
            if (len < 0.0001f)
            {
                x = 0f; y = 0f; z = 0f; q = 1f; len = 1f;
            }
            w.Write(Pack(x / len));
            w.Write(Pack(y / len));
            w.Write(Pack(z / len));
            w.Write(Pack(q / len));
            if (fingers)
            {
                for (int i = 0; i < 4; i++)
                {
                    float f = v[7 + i];
                    w.Write((byte)Math.Round(Math.Max(0f, Math.Min(1f, f)) * 255f));
                }
            }
        }

        static bool ReadBody(BinaryReader r, float[] v, bool fingers)
        {
            for (int i = 0; i < 3; i++)
            {
                float f = r.ReadSingle();
                if (float.IsNaN(f) || float.IsInfinity(f) || Math.Abs(f) > 5000f)
                {
                    return false;
                }
                v[i] = f;
            }
            float x = r.ReadInt16() / 32767f;
            float y = r.ReadInt16() / 32767f;
            float z = r.ReadInt16() / 32767f;
            float q = r.ReadInt16() / 32767f;
            float len = (float)Math.Sqrt(x * x + y * y + z * z + q * q);
            if (len < 0.5f)
            {
                return false;
            }
            v[3] = x / len;
            v[4] = y / len;
            v[5] = z / len;
            v[6] = q / len;
            if (fingers)
            {
                for (int i = 0; i < 4; i++)
                {
                    v[7 + i] = r.ReadByte() / 255f;
                }
            }
            return true;
        }

        static short Pack(float f)
        {
            return (short)Math.Round(Math.Max(-1f, Math.Min(1f, f)) * 32767f);
        }
    }
}
