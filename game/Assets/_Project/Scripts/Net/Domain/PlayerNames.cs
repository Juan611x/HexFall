using System;
using System.Collections.Generic;
using HexFall.UI;

namespace HexFall.Net
{
    // The display name of a networked wizard: what the owner asks for, cleaned by the same rule as a wizard name,
    // the default when it is not valid, and a number when somebody already has it. The server applies it; clients
    // only show what it decided. Pure logic.
    public static class PlayerNames
    {
        public static string DefaultFor(ulong clientId) => "Wizard " + (clientId + 1);

        // Shown while the server's name has not reached this machine yet.
        public static string Display(string replicated, ulong clientId) =>
            string.IsNullOrEmpty(replicated) ? DefaultFor(clientId) : replicated;

        // `taken` holds the names the other players already have. Names compare ignoring case.
        public static string Resolve(string requested, ulong clientId, IEnumerable<string> taken)
        {
            var name = requested?.Trim();
            if (!WizardNameRule.IsValid(name)) name = DefaultFor(clientId);
            return Unique(name, taken);
        }

        private static string Unique(string name, IEnumerable<string> taken)
        {
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (taken != null)
                foreach (var other in taken)
                    if (!string.IsNullOrEmpty(other)) used.Add(other);
            if (!used.Contains(name)) return name;

            var separator = name.IndexOf(' ') >= 0 ? " " : string.Empty;
            for (var number = 2; ; number++)
            {
                var suffix = separator + number;
                var stem = name.Length + suffix.Length > WizardNameRule.MaxLength
                    ? name.Substring(0, Math.Max(0, WizardNameRule.MaxLength - suffix.Length))
                    : name;
                var candidate = stem + suffix;
                if (!used.Contains(candidate)) return candidate;
            }
        }
    }

    // Where this machine's wizard name comes from. The match scene has no sign-in of its own: the menu flow (its
    // SessionState keeps the signed-in or guest nickname) sets Source before the match starts. Without a source
    // the server picks "Wizard <n>".
    public static class LocalPlayerName
    {
        public static Func<string> Source { get; set; }

        public static string Current
        {
            get
            {
                try
                {
                    return Source?.Invoke() ?? string.Empty;
                }
                catch (Exception)
                {
                    return string.Empty;
                }
            }
        }
    }
}
