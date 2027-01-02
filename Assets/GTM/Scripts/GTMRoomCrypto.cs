using System;
using System.Security.Cryptography;
using System.Text;

namespace GTM
{
    // Everything that goes through the public message server is sealed with a key made from the room code, so the
    // server (and anybody listening to it) sees only scrambled bytes, and a room is found only by the topic made from
    // its code. The code is the only secret: a short code is a weak one, and anyone who knows it can join.
    //
    // A sealed message is  [1: version][16: random IV][AES-256-CBC ciphertext][32: HMAC-SHA256 of all before it].
    // Nothing here touches Unity.
    public sealed class GTMRoomCrypto
    {
        const byte Version = 1;
        const int Iterations = 10000;

        readonly byte[] aesKey = new byte[32];
        readonly byte[] macKey = new byte[32];
        static readonly object randomGate = new object();
        static readonly RNGCryptoServiceProvider random = new RNGCryptoServiceProvider();

        // the topic the room talks on (derived from the code, and not the code itself)
        public readonly string Topic;

        // the code as it is used: letters and digits in capitals, nothing else
        public static string Normalize(string typed)
        {
            StringBuilder sb = new StringBuilder();
            if (typed != null)
            {
                for (int i = 0; i < typed.Length; i++)
                {
                    char c = char.ToUpperInvariant(typed[i]);
                    if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))
                    {
                        sb.Append(c);
                    }
                }
            }
            return sb.ToString();
        }

        public GTMRoomCrypto(string code)
        {
            string normal = Normalize(code);
            byte[] salt = Encoding.UTF8.GetBytes("GrannyGTM room keys v1");
            byte[] material;
            using (Rfc2898DeriveBytes kdf = new Rfc2898DeriveBytes(normal, salt, Iterations))
            {
                material = kdf.GetBytes(64);
            }
            Buffer.BlockCopy(material, 0, aesKey, 0, 32);
            Buffer.BlockCopy(material, 32, macKey, 0, 32);
            using (SHA256Managed sha = new SHA256Managed())
            {
                byte[] h = sha.ComputeHash(Encoding.UTF8.GetBytes("topic|" + normal + "|GrannyGTM"));
                StringBuilder sb = new StringBuilder("grannygtm/v1/");
                for (int i = 0; i < 16; i++)
                {
                    sb.Append(h[i].ToString("x2"));
                }
                Topic = sb.ToString();
            }
        }

        public static byte[] RandomBytes(int count)
        {
            byte[] b = new byte[count];
            lock (randomGate)
            {
                random.GetBytes(b);
            }
            return b;
        }

        public static byte[] NewIv()
        {
            return RandomBytes(16);
        }

        public byte[] Seal(byte[] plain)
        {
            return Seal(plain, NewIv());
        }

        // with an IV that was chosen earlier: for the goodbye the server keeps ready in case the connection dies
        public byte[] Seal(byte[] plain, byte[] iv)
        {
            byte[] cipher;
            using (AesManaged aes = new AesManaged())
            {
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                aes.Key = aesKey;
                using (ICryptoTransform t = aes.CreateEncryptor(aes.Key, iv))
                {
                    cipher = t.TransformFinalBlock(plain, 0, plain.Length);
                }
            }
            byte[] packet = new byte[1 + 16 + cipher.Length + 32];
            packet[0] = Version;
            Buffer.BlockCopy(iv, 0, packet, 1, 16);
            Buffer.BlockCopy(cipher, 0, packet, 17, cipher.Length);
            int body = 17 + cipher.Length;
            byte[] mac = Mac(packet, body);
            Buffer.BlockCopy(mac, 0, packet, body, 32);
            return packet;
        }

        // false when it was not made with this room's code (or was changed on the way)
        public bool Open(byte[] packet, out byte[] plain)
        {
            plain = null;
            if (packet == null || packet.Length < 1 + 16 + 16 + 32 || packet[0] != Version || (packet.Length - 49) % 16 != 0)
            {
                return false;
            }
            int body = packet.Length - 32;
            byte[] mac = Mac(packet, body);
            int diff = 0;
            for (int i = 0; i < 32; i++)
            {
                diff |= mac[i] ^ packet[body + i];
            }
            if (diff != 0)
            {
                return false;
            }
            try
            {
                byte[] iv = new byte[16];
                Buffer.BlockCopy(packet, 1, iv, 0, 16);
                using (AesManaged aes = new AesManaged())
                {
                    aes.Mode = CipherMode.CBC;
                    aes.Padding = PaddingMode.PKCS7;
                    aes.Key = aesKey;
                    using (ICryptoTransform t = aes.CreateDecryptor(aes.Key, iv))
                    {
                        plain = t.TransformFinalBlock(packet, 17, body - 17);
                    }
                }
                return true;
            }
            catch (CryptographicException)
            {
                return false;
            }
        }

        byte[] Mac(byte[] data, int length)
        {
            using (HMACSHA256 h = new HMACSHA256(macKey))
            {
                return h.ComputeHash(data, 0, length);
            }
        }
    }
}
