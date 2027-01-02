using System;
using System.Collections.Generic;
using UnityEngine;

namespace GTM
{
    // Rooms. Friends who type the same code see each other's gorillas in the house: where the head and hands are, the
    // fingers, and a name tag. Nothing else is shared: everybody still has their own Granny, their own doors and their
    // own things lying about. It is "being there together", not a shared game.
    //
    // How: each headset talks to a free public message server (MQTT, no account) on a topic made from the code, about
    // ten times a second. What is said is sealed with a key made from the code (GTMRoomCrypto), so the server only
    // carries scrambled bytes. Players who are not heard from for a few seconds are dropped.
    public static class GTMNet
    {
        public sealed class Remote
        {
            public GTMPoseData data;
            public float seen;               // Time.unscaledTime of the last message
        }

        // free servers that need no account, tried in this order
        public static readonly string[] Servers =
        {
            "broker.hivemq.com:1883",
            "broker.emqx.io:1883",
            "test.mosquitto.org:1883",
            "mqtt.eclipseprojects.io:1883"
        };

        public const int MaxPlayers = 8;
        const float Expire = 8f;
        const float SendInterval = 0.1f;
        const string CodeLetters = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

        static GTMMqtt mqtt;
        static GTMRoomCrypto crypto;
        static string code = "";
        static ulong selfId;
        static float nextSend;
        static float joined;
        static readonly Dictionary<ulong, Remote> remotes = new Dictionary<ulong, Remote>();
        static readonly List<ulong> scratch = new List<ulong>();

        // A code typed on the computer in the settings room (where there is no house to meet anyone in yet): it is
        // joined, once, when the house loads.
        static string pending = "";

        public static string Pending { get { return pending; } }

        public static void SetPending(string typed)
        {
            pending = GTMRoomCrypto.Normalize(typed);
        }

        public static bool JoinPending(out string error)
        {
            string code = pending;
            pending = "";
            return Join(code, out error);
        }

        public static bool InRoom { get { return mqtt != null; } }
        public static string Code { get { return code; } }
        public static Dictionary<ulong, Remote> Remotes { get { return remotes; } }

        // the others in the room, and you
        public static int PlayerCount { get { return mqtt == null ? 0 : remotes.Count + 1; } }

        public static bool Connected
        {
            get { return mqtt != null && mqtt.State == GTMMqtt.Status.Connected; }
        }

        // a new random code, from letters and digits that cannot be mistaken for each other
        public static string NewCode()
        {
            byte[] r = GTMRoomCrypto.RandomBytes(6);
            char[] c = new char[6];
            for (int i = 0; i < c.Length; i++)
            {
                c[i] = CodeLetters[r[i] % CodeLetters.Length];
            }
            return new string(c);
        }

        // Joins (or makes) a room. False, and a sentence to show, when the code cannot be used.
        public static bool Join(string typed, out string error)
        {
            error = "";
            string normal = GTMRoomCrypto.Normalize(typed);
            if (normal.Length < 3)
            {
                error = "A code needs at least 3 letters or numbers.";
                return false;
            }
            if (normal.Length > 12)
            {
                error = "A code can be up to 12 letters or numbers.";
                return false;
            }
            Leave();
            try
            {
                crypto = new GTMRoomCrypto(normal);
                selfId = BitConverter.ToUInt64(GTMRoomCrypto.RandomBytes(8), 0);
                byte[] will = crypto.Seal(GTMPoseCodec.EncodeLeave(selfId));
                mqtt = new GTMMqtt("gtm" + selfId.ToString("x16").Substring(0, 12), crypto.Topic, will);
                mqtt.Start(Servers);
            }
            catch (Exception e)
            {
                mqtt = null;
                crypto = null;
                error = "Could not start the room: " + e.Message;
                Debug.LogWarning("GTM: could not join a room: " + e);
                return false;
            }
            code = normal;
            joined = Time.unscaledTime;
            nextSend = 0f;
            remotes.Clear();
            return true;
        }

        public static void Leave()
        {
            if (mqtt != null)
            {
                try
                {
                    mqtt.Stop(crypto.Seal(GTMPoseCodec.EncodeLeave(selfId)));
                }
                catch (Exception e)
                {
                    Debug.LogWarning("GTM: could not say goodbye to the room: " + e.Message);
                    mqtt.Stop(null);
                }
            }
            mqtt = null;
            crypto = null;
            code = "";
            remotes.Clear();
        }

        // once a frame: the messages that arrived, and the players who went quiet
        public static void Tick()
        {
            if (mqtt == null)
            {
                return;
            }
            float now = Time.unscaledTime;
            byte[] packet;
            for (int n = 0; n < 64 && mqtt.TryTake(out packet); n++)
            {
                byte[] plain;
                byte type;
                GTMPoseData d;
                if (!crypto.Open(packet, out plain) || !GTMPoseCodec.Decode(plain, out type, out d) || d.id == selfId)
                {
                    continue;
                }
                if (type == GTMPoseCodec.TypeLeave)
                {
                    remotes.Remove(d.id);
                    continue;
                }
                Remote r;
                if (!remotes.TryGetValue(d.id, out r))
                {
                    if (remotes.Count >= MaxPlayers - 1)
                    {
                        continue;
                    }
                    r = new Remote();
                    remotes[d.id] = r;
                }
                r.data = d;
                r.seen = now;
            }
            scratch.Clear();
            foreach (KeyValuePair<ulong, Remote> pair in remotes)
            {
                if (now - pair.Value.seen > Expire)
                {
                    scratch.Add(pair.Key);
                }
            }
            for (int i = 0; i < scratch.Count; i++)
            {
                remotes.Remove(scratch[i]);
            }
        }

        // is it time to tell the room where you are again?
        public static bool DueToSend
        {
            get { return mqtt != null && mqtt.State == GTMMqtt.Status.Connected && Time.unscaledTime >= nextSend; }
        }

        // tells the room where you are, at most ten times a second
        public static void Publish(GTMPoseData mine)
        {
            if (mqtt == null || Time.unscaledTime < nextSend)
            {
                return;
            }
            nextSend = Time.unscaledTime + SendInterval;
            mine.id = selfId;
            mqtt.Publish(crypto.Seal(GTMPoseCodec.EncodePose(mine)));
        }

        // a few words for the panel
        public static string StatusLine()
        {
            if (mqtt == null)
            {
                return "You are not in a room.";
            }
            switch (mqtt.State)
            {
                case GTMMqtt.Status.Connected:
                    return remotes.Count == 0
                        ? "In room " + code + ". Waiting for friends..."
                        : "In room " + code + ": " + (remotes.Count + 1) + " players here.";
                case GTMMqtt.Status.Connecting:
                {
                    string why = mqtt.Problem;
                    bool slow = Time.unscaledTime - joined > 12f;
                    string line = "Connecting to the server...";
                    if (slow && why.Length > 0)
                    {
                        line = "Cannot reach the server yet. Is the headset online?\n" + why;
                    }
                    return line;
                }
                default:
                    return "The room has closed.";
            }
        }
    }
}
