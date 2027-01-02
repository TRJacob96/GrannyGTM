using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace GTM
{
    // A very small MQTT 3.1.1 client, just enough for a room: it connects to a public message server, listens on one
    // topic, publishes to it (QoS 0), keeps the connection alive, asks the server to announce a goodbye if the
    // connection dies, and reconnects by itself. Everything happens on its own thread, and nothing in this file touches
    // Unity, so it can be tried out on its own.
    public sealed class GTMMqtt
    {
        public enum Status
        {
            Idle,
            Connecting,
            Connected,
            Stopped
        }

        const int KeepAliveSeconds = 30;
        const int MaxPacket = 8192;
        const int MaxQueue = 256;

        readonly string clientId;
        readonly string topic;
        readonly byte[] will;
        readonly object gate = new object();
        readonly Queue<byte[]> incoming = new Queue<byte[]>();
        readonly Queue<byte[]> outgoing = new Queue<byte[]>();
        Thread thread;
        volatile bool stop;
        volatile Status status = Status.Idle;
        volatile string server = "";
        volatile string problem = "";
        volatile byte[] goodbye;

        // The client id is at most 23 plain characters (older servers insist). The will is what the server sends to
        // the topic for us if the connection dies without a goodbye.
        public GTMMqtt(string clientId, string topic, byte[] willPayload)
        {
            this.clientId = clientId;
            this.topic = topic;
            this.will = willPayload;
        }

        public Status State { get { return status; } }

        // the server we are connected to, or are trying
        public string Server { get { return server; } }

        // what went wrong last, for showing to a person; empty when nothing did
        public string Problem { get { return problem; } }

        // servers are "host:port"
        public void Start(string[] servers)
        {
            if (thread != null || servers == null || servers.Length == 0)
            {
                return;
            }
            status = Status.Connecting;
            thread = new Thread(delegate () { Run(servers); });
            thread.IsBackground = true;
            thread.Name = "GTM room";
            thread.Start();
        }

        // sent at the next chance; dropped when there is no connection (poses are stale a moment later anyway)
        public void Publish(byte[] payload)
        {
            if (status != Status.Connected || payload == null)
            {
                return;
            }
            lock (gate)
            {
                if (outgoing.Count >= MaxQueue)
                {
                    outgoing.Dequeue();
                }
                outgoing.Enqueue(payload);
            }
        }

        // the next message that arrived, if any
        public bool TryTake(out byte[] payload)
        {
            lock (gate)
            {
                if (incoming.Count > 0)
                {
                    payload = incoming.Dequeue();
                    return true;
                }
            }
            payload = null;
            return false;
        }

        // says goodbye (when connected), closes the connection and ends the thread
        public void Stop(byte[] goodbyePayload)
        {
            goodbye = goodbyePayload;
            stop = true;
        }

        // ------------------------------------------------------------ the thread

        void Run(string[] servers)
        {
            int preferred = 0;
            int wait = 2;
            try
            {
                while (!stop)
                {
                    bool reached = false;
                    for (int i = 0; i < servers.Length && !stop; i++)
                    {
                        int index = (preferred + i) % servers.Length;
                        server = servers[index];
                        status = Status.Connecting;
                        try
                        {
                            if (Session(servers[index]))
                            {
                                reached = true;
                                preferred = index;
                                break;
                            }
                        }
                        catch (Exception e)
                        {
                            problem = servers[index] + ": " + Describe(e);
                        }
                    }
                    if (stop)
                    {
                        break;
                    }
                    wait = reached ? 2 : Math.Min(wait * 2, 15);
                    status = Status.Connecting;
                    for (int t = 0; t < wait * 10 && !stop; t++)
                    {
                        Thread.Sleep(100);
                    }
                }
            }
            catch (Exception e)
            {
                problem = Describe(e);
            }
            status = Status.Stopped;
        }

        static string Describe(Exception e)
        {
            string m = e.Message ?? e.GetType().Name;
            int line = m.IndexOf('\n');
            if (line >= 0)
            {
                m = m.Substring(0, line);
            }
            return m.Length > 80 ? m.Substring(0, 80) : m;
        }

        // One connection, from connecting to losing it (or being stopped). True when it got as far as being usable.
        bool Session(string address)
        {
            string host;
            int port;
            Split(address, out host, out port);
            using (TcpClient tcp = new TcpClient())
            {
                tcp.NoDelay = true;
                IAsyncResult connecting = tcp.BeginConnect(host, port, null, null);
                if (!connecting.AsyncWaitHandle.WaitOne(6000))
                {
                    throw new TimeoutException("no answer");
                }
                tcp.EndConnect(connecting);
                tcp.ReceiveTimeout = 10000;
                tcp.SendTimeout = 10000;
                NetworkStream stream = tcp.GetStream();

                Write(stream, ConnectPacket());
                int type;
                byte[] body;
                if (!Read(tcp, stream, 8000, out type, out body) || type != 0x20 || body.Length < 2)
                {
                    throw new IOException("no welcome from the server");
                }
                if (body[1] != 0)
                {
                    throw new IOException("the server said no (" + body[1] + ")");
                }
                Write(stream, SubscribePacket());
                bool subscribed = false;
                DateTime until = DateTime.UtcNow.AddSeconds(8);
                while (!subscribed && DateTime.UtcNow < until && !stop)
                {
                    if (Read(tcp, stream, 500, out type, out body))
                    {
                        if (type == 0x90)
                        {
                            if (body.Length < 3 || body[2] == 0x80)
                            {
                                throw new IOException("the server refused the room");
                            }
                            subscribed = true;
                        }
                        else
                        {
                            Handle(type, body);
                        }
                    }
                }
                if (!subscribed)
                {
                    if (stop)
                    {
                        return false;
                    }
                    throw new IOException("the server did not answer the room");
                }

                problem = "";
                status = Status.Connected;
                DateTime lastSent = DateTime.UtcNow;
                DateTime lastHeard = DateTime.UtcNow;
                while (!stop)
                {
                    byte[] payload;
                    while (TakeOutgoing(out payload))
                    {
                        Write(stream, PublishPacket(payload));
                        lastSent = DateTime.UtcNow;
                    }
                    if ((DateTime.UtcNow - lastSent).TotalSeconds > KeepAliveSeconds / 2)
                    {
                        Write(stream, new byte[] { 0xC0, 0x00 });
                        lastSent = DateTime.UtcNow;
                    }
                    if (Read(tcp, stream, 50, out type, out body))
                    {
                        lastHeard = DateTime.UtcNow;
                        Handle(type, body);
                    }
                    else if ((DateTime.UtcNow - lastHeard).TotalSeconds > KeepAliveSeconds * 1.6)
                    {
                        throw new IOException("the server stopped answering");
                    }
                }
                // a goodbye for the others, then a polite disconnect (which also stops the server sending the will)
                try
                {
                    byte[] bye = goodbye;
                    if (bye != null)
                    {
                        Write(stream, PublishPacket(bye));
                    }
                    Write(stream, new byte[] { 0xE0, 0x00 });
                }
                catch (Exception)
                {
                }
                return true;
            }
        }

        bool TakeOutgoing(out byte[] payload)
        {
            lock (gate)
            {
                if (outgoing.Count > 0)
                {
                    payload = outgoing.Dequeue();
                    return true;
                }
            }
            payload = null;
            return false;
        }

        // a message for the topic arrived: keep the payload
        void Handle(int type, byte[] body)
        {
            if ((type & 0xF0) != 0x30 || body.Length < 2)
            {
                return;
            }
            int qos = (type >> 1) & 3;
            int nameLength = (body[0] << 8) | body[1];
            int at = 2 + nameLength + (qos > 0 ? 2 : 0);
            if (at > body.Length)
            {
                return;
            }
            byte[] payload = new byte[body.Length - at];
            Buffer.BlockCopy(body, at, payload, 0, payload.Length);
            lock (gate)
            {
                if (incoming.Count >= MaxQueue)
                {
                    incoming.Dequeue();
                }
                incoming.Enqueue(payload);
            }
        }

        // ------------------------------------------------------------ packets

        static void Split(string address, out string host, out int port)
        {
            int colon = address.LastIndexOf(':');
            if (colon <= 0 || !int.TryParse(address.Substring(colon + 1), out port))
            {
                host = address;
                port = 1883;
                return;
            }
            host = address.Substring(0, colon);
        }

        byte[] ConnectPacket()
        {
            using (MemoryStream body = new MemoryStream())
            {
                PutString(body, "MQTT");
                body.WriteByte(4);                                   // protocol level 3.1.1
                body.WriteByte((byte)(will != null ? 0x06 : 0x02));  // clean session, and a will with QoS 0
                body.WriteByte((byte)(KeepAliveSeconds >> 8));
                body.WriteByte((byte)(KeepAliveSeconds & 0xFF));
                PutString(body, clientId);
                if (will != null)
                {
                    PutString(body, topic);
                    body.WriteByte((byte)(will.Length >> 8));
                    body.WriteByte((byte)(will.Length & 0xFF));
                    body.Write(will, 0, will.Length);
                }
                return Frame(0x10, body.ToArray());
            }
        }

        byte[] SubscribePacket()
        {
            using (MemoryStream body = new MemoryStream())
            {
                body.WriteByte(0);
                body.WriteByte(1);                                   // packet id
                PutString(body, topic);
                body.WriteByte(0);                                   // QoS 0
                return Frame(0x82, body.ToArray());
            }
        }

        byte[] PublishPacket(byte[] payload)
        {
            using (MemoryStream body = new MemoryStream())
            {
                PutString(body, topic);
                body.Write(payload, 0, payload.Length);
                return Frame(0x30, body.ToArray());
            }
        }

        static void PutString(Stream s, string text)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            s.WriteByte((byte)(bytes.Length >> 8));
            s.WriteByte((byte)(bytes.Length & 0xFF));
            s.Write(bytes, 0, bytes.Length);
        }

        // the fixed header: the type, and how long the rest is (seven bits at a time)
        static byte[] Frame(int first, byte[] body)
        {
            using (MemoryStream packet = new MemoryStream())
            {
                packet.WriteByte((byte)first);
                int length = body.Length;
                do
                {
                    int digit = length % 128;
                    length /= 128;
                    if (length > 0)
                    {
                        digit |= 0x80;
                    }
                    packet.WriteByte((byte)digit);
                }
                while (length > 0);
                packet.Write(body, 0, body.Length);
                return packet.ToArray();
            }
        }

        static void Write(NetworkStream stream, byte[] packet)
        {
            stream.Write(packet, 0, packet.Length);
            stream.Flush();
        }

        // Waits up to "wait" milliseconds for a packet. False when none came (a closed connection is an error).
        static bool Read(TcpClient tcp, NetworkStream stream, int wait, out int type, out byte[] body)
        {
            type = 0;
            body = null;
            if (!tcp.Client.Poll(wait * 1000, SelectMode.SelectRead))
            {
                return false;
            }
            int first = stream.ReadByte();
            if (first < 0)
            {
                throw new IOException("the server closed the connection");
            }
            int length = 0;
            int shift = 0;
            for (int i = 0; i < 4; i++)
            {
                int b = stream.ReadByte();
                if (b < 0)
                {
                    throw new IOException("the server closed the connection");
                }
                length |= (b & 0x7F) << shift;
                shift += 7;
                if ((b & 0x80) == 0)
                {
                    break;
                }
            }
            byte[] data = new byte[Math.Min(length, MaxPacket)];
            ReadExactly(stream, data, data.Length);
            for (int skipped = data.Length; skipped < length; skipped++)
            {
                if (stream.ReadByte() < 0)
                {
                    throw new IOException("the server closed the connection");
                }
            }
            type = first;
            body = length > MaxPacket ? new byte[0] : data;
            return true;
        }

        static void ReadExactly(NetworkStream stream, byte[] buffer, int count)
        {
            int got = 0;
            while (got < count)
            {
                int n = stream.Read(buffer, got, count - got);
                if (n <= 0)
                {
                    throw new IOException("the server closed the connection");
                }
                got += n;
            }
        }
    }
}
