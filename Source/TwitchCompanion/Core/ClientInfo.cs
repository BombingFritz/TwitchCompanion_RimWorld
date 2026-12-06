// SPDX-License-Identifier: AGPL-3.0-or-later
// Twitch Companion for RimWorld – Name und Version der Mod an jeder Anfrage an den Server
// (Server-Spec verbraucher-kennung.md, Schritt 1, Server main eb3f6b3; Issue #47).

using System;
using System.Text.RegularExpressions;

namespace TwitchCompanion.RimWorld.Core
{
    public static class ClientInfo
    {
        /// <summary>Name der Mod beim Server, gleich wie an der Chat-Brücke.</summary>
        public const string Name = "rimworld";

        private static readonly Regex VersionPattern = new Regex(@"^[0-9A-Za-z.+\-]{1,32}$", RegexOptions.CultureInvariant);

        public static bool IsValidVersion(string version) => version != null && VersionPattern.IsMatch(version);

        /// <summary>
        /// Version für <c>client_version</c> aus der InformationalVersion der DLL („0.1.0+&lt;Commit&gt;“): Commit auf 7 Zeichen gekürzt,
        /// höchstens 32 Zeichen aus <c>0-9A-Za-z.+-</c>. Passt nichts, <c>null</c> (dann ohne <c>client_version</c>).
        /// </summary>
        public static string NormalizeVersion(string informational)
        {
            string v = (informational ?? string.Empty).Trim();
            if (v.Length == 0) return null;
            int plus = v.IndexOf('+');
            if (plus >= 0)
            {
                string core = v.Substring(0, plus), meta = v.Substring(plus + 1);
                if (meta.Length > 7) meta = meta.Substring(0, 7);
                v = meta.Length > 0 ? core + "+" + meta : core;
                if (!IsValidVersion(v)) v = core;
            }
            return IsValidVersion(v) ? v : null;
        }

        /// <summary>Hängt <c>client</c> (falls noch nicht da) und <c>client_version</c> an eine Adresse.</summary>
        public static string AppendTo(string url, string version)
        {
            if (string.IsNullOrEmpty(url)) return url;
            bool hasQuery = url.IndexOf('?') >= 0;
            bool hasClient = hasQuery && Regex.IsMatch(url, @"[?&]client=");
            string sep = hasQuery ? "&" : "?";
            if (!hasClient) { url += sep + "client=" + Name; sep = "&"; }
            if (IsValidVersion(version)) url += sep + "client_version=" + Uri.EscapeDataString(version);
            return url;
        }
    }
}
