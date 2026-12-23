using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using UnityEngine;

namespace WrongWay
{
    // Advertise only while the navigator seat is free. Never trust an address in a packet.
    internal sealed class LanDiscovery : IDisposable
    {
        public const ushort GamePort = 7777;
        private const int BeaconPort = 47777;
        private const string Prefix = "WrongWay/15/";
        private readonly List<UdpClient> senders = new();
        private readonly List<string> addresses = new();
        private readonly Dictionary<string, (float time, string id)> lastSeen = new();
        private readonly List<string> expired = new();
        private readonly byte[] beacon = Encoding.ASCII.GetBytes(Prefix + Guid.NewGuid().ToString("N"));
        private readonly byte[] buffer = new byte[128];
        private UdpClient listener;
        private float nextSend;
        public readonly List<string> Rooms = new();
        public string Addresses => string.Join("  /  ", addresses);

        public static bool Valid(string text)
        {
            var parts = text.Split('.');
            if (parts.Length != 4) return false;
            foreach (var part in parts)
                if (!byte.TryParse(part, out var n) || n.ToString() != part) return false;
            return byte.Parse(parts[0]) is > 0 and < 224;
        }

        public void Advertise()
        {
            Dispose();
            nextSend = 0;
            try
            {
                foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (adapter.OperationalStatus != OperationalStatus.Up) continue;
                    foreach (var entry in adapter.GetIPProperties().UnicastAddresses)
                    {
                        var ip = entry.Address;
                        if (ip.AddressFamily != AddressFamily.InterNetwork) continue;
                        var b = ip.GetAddressBytes();
                        if (!(b[0] == 10 || b[0] == 192 && b[1] == 168 ||
                              b[0] == 172 && b[1] >= 16 && b[1] <= 31 || b[0] == 169 && b[1] == 254)) continue;
                        addresses.Add(ip.ToString());
                        try
                        {
                            var sender = new UdpClient(new IPEndPoint(ip, 0));
                            senders.Add(sender);
                            sender.EnableBroadcast = true;
                        }
                        catch (SocketException) { /* Manual connection remains available. */ }
                    }
                }
            }
            catch (NetworkInformationException) { }
            addresses.Sort((a,b) => b.StartsWith("192.168.").CompareTo(a.StartsWith("192.168.")));
        }

        public bool Search()
        {
            Dispose();
            try
            {
                listener = new UdpClient(BeaconPort);
                listener.Client.Blocking = false;
                return true;
            }
            catch (SocketException) { Dispose(); return false; }
        }

        public bool Tick()
        {
            float now = Time.realtimeSinceStartup;
            if (now >= nextSend && senders.Count > 0)
            {
                nextSend = now + 1;
                foreach (var sender in senders)
                {
                    try { sender.Send(beacon, beacon.Length, new IPEndPoint(IPAddress.Broadcast, BeaconPort)); }
                    catch (SocketException) { }
                }
            }
            if (listener == null) return false;
            bool changed = false;
            EndPoint source = new IPEndPoint(IPAddress.Any,0);
            for (int i = 0; i < 32; i++)
            {
                try
                {
                    if (!listener.Client.Poll(0, SelectMode.SelectRead)) break;
                    int length = listener.Client.ReceiveFrom(buffer, ref source);
                    if (length != beacon.Length) continue;
                    string packet = Encoding.ASCII.GetString(buffer,0,length);
                    if (!packet.StartsWith(Prefix,StringComparison.Ordinal) ||
                        !Guid.TryParseExact(packet.Substring(Prefix.Length),"N",out _)) continue;
                    var ip = ((IPEndPoint)source).Address.ToString();
                    if (!lastSeen.ContainsKey(ip))
                    {
                        if (lastSeen.Count >= 64) continue;
                        changed = true;
                    }
                    lastSeen[ip] = (now,packet);
                }
                catch (SocketException) { break; }
            }
            expired.Clear();
            foreach (var entry in lastSeen)
                if (now - entry.Value.time > 3.5f) expired.Add(entry.Key);
            if (!changed && expired.Count == 0) return false;
            foreach (var ip in expired) lastSeen.Remove(ip);

            // A host may broadcast from both a virtual adapter and the home network.
            var best = new Dictionary<string,string>();
            foreach (var entry in lastSeen)
            {
                string id = entry.Value.id;
                if (!best.ContainsKey(id) || entry.Key.StartsWith("192.168.")) best[id] = entry.Key;
            }
            Rooms.Clear();
            Rooms.AddRange(best.Values);
            Rooms.Sort(StringComparer.Ordinal);
            return true;
        }

        public void Dispose()
        {
            listener?.Dispose();
            listener = null;
            foreach (var sender in senders) sender.Dispose();
            senders.Clear();
            addresses.Clear();
            lastSeen.Clear();
            Rooms.Clear();
        }
    }
}
