using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace HexFall.Net
{
    // What a process was asked to do at launch, read from its command line: whether it is the match server, which
    // port it listens on and on which address. Free of Unity so it can be tested; whether the process is a
    // dedicated server build is decided by the caller (it is not visible from the arguments) and passed in.
    //
    //   -server            run as the match server (implied when the process is a dedicated server)
    //   -port <1..65535>   port to listen on, default 7777
    //   -listen <ip>       local address to bind, default 0.0.0.0 (all interfaces)
    //
    // A value that is missing or not valid never stops the server from starting: the default is used and a
    // warning text is returned for the caller to log.
    public sealed class ServerLaunchOptions
    {
        public const ushort DefaultPort = 7777;
        public const string DefaultListenAddress = "0.0.0.0";

        private const string ServerFlag = "-server";
        private const string PortFlag = "-port";
        private const string ListenFlag = "-listen";

        private ServerLaunchOptions(bool isServer, ushort port, string listenAddress, IReadOnlyList<string> warnings)
        {
            IsServer = isServer;
            Port = port;
            ListenAddress = listenAddress;
            Warnings = warnings;
        }

        public bool IsServer { get; }
        public ushort Port { get; }
        public string ListenAddress { get; }
        public IReadOnlyList<string> Warnings { get; }

        public static ServerLaunchOptions Parse(IReadOnlyList<string> args, bool dedicatedProcess)
        {
            var warnings = new List<string>();
            var isServer = dedicatedProcess;
            var port = DefaultPort;
            var listen = DefaultListenAddress;

            if (args != null)
            {
                for (var i = 0; i < args.Count; i++)
                {
                    var arg = args[i];
                    if (string.Equals(arg, ServerFlag, StringComparison.OrdinalIgnoreCase))
                        isServer = true;
                    else if (string.Equals(arg, PortFlag, StringComparison.OrdinalIgnoreCase))
                        port = ReadPort(Value(args, i), warnings);
                    else if (string.Equals(arg, ListenFlag, StringComparison.OrdinalIgnoreCase))
                        listen = ReadListen(Value(args, i), warnings);
                }
            }

            return new ServerLaunchOptions(isServer, port, listen, warnings);
        }

        // The argument after a flag, unless it is missing or is itself a flag.
        private static string Value(IReadOnlyList<string> args, int flagIndex)
        {
            var next = flagIndex + 1;
            if (next >= args.Count) return null;
            var value = args[next];
            return string.IsNullOrEmpty(value) || value.StartsWith("-", StringComparison.Ordinal) && !int.TryParse(value, out _)
                ? null
                : value;
        }

        private static ushort ReadPort(string value, List<string> warnings)
        {
            if (value != null
                && int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed)
                && parsed >= 1 && parsed <= ushort.MaxValue)
                return (ushort)parsed;

            warnings.Add(value == null
                ? $"{PortFlag} needs a port from 1 to 65535; using {DefaultPort}."
                : $"{PortFlag} '{value}' is not a port from 1 to 65535; using {DefaultPort}.");
            return DefaultPort;
        }

        private static string ReadListen(string value, List<string> warnings)
        {
            // The transport only accepts an IP address here, not a host name.
            if (IsFullIPv4(value) || IsIPv6(value)) return value;

            warnings.Add(value == null
                ? $"{ListenFlag} needs an IP address; using {DefaultListenAddress}."
                : $"{ListenFlag} '{value}' is not an IP address; using {DefaultListenAddress}.");
            return DefaultListenAddress;
        }

        // Four dotted decimal octets. The platform parser would also take "10.1" or "127.1" as shorthand, which the
        // transport does not understand.
        private static bool IsFullIPv4(string value)
        {
            if (value == null) return false;
            var parts = value.Split('.');
            if (parts.Length != 4) return false;
            foreach (var part in parts)
            {
                if (part.Length == 0 || part.Length > 3) return false;
                foreach (var c in part)
                    if (c < '0' || c > '9') return false;
            }
            return IPAddress.TryParse(value, out var address) && address.AddressFamily == AddressFamily.InterNetwork;
        }

        private static bool IsIPv6(string value) =>
            value != null && value.IndexOf(':') >= 0 && IPAddress.TryParse(value, out var address)
            && address.AddressFamily == AddressFamily.InterNetworkV6;
    }
}