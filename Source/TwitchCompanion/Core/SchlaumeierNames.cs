// SPDX-License-Identifier: AGPL-3.0-or-later
// Twitch Companion for RimWorld – „Schlaumeier“: Figuren von Zuschauern mit !privat (Nutzer, 17. bis 19.12.2026, #57).
// Reine Logik ohne RimWorld.

using System;
using System.Collections.Generic;
using System.Linq;

namespace TwitchCompanion.RimWorld.Core
{
    /// <summary>Durchnummerierte Namen: „Dulli“, „Dulli 2“, … bzw. „Schlaumeier“, „Schlaumeier 2“, …</summary>
    public static class NumberedName
    {
        public static string Next(string baseName, IEnumerable<string> usedNicks)
        {
            var used = new HashSet<string>((usedNicks ?? Enumerable.Empty<string>()).Where(n => n != null).Select(n => n.Trim()),
                StringComparer.OrdinalIgnoreCase);
            if (!used.Contains(baseName)) return baseName;
            for (int i = 2; ; i++)
                if (!used.Contains(baseName + " " + i)) return baseName + " " + i;
        }
    }

    /// <summary>
    /// Wer <c>!privat</c> einschaltet, nachdem er eine Figur übernommen hat, dessen Figur heißt „Schlaumeier“. Die Zuordnung in RICS
    /// bleibt. Nach dem Ausschalten bleibt auch der Name; erst wenn RICS wieder den Zuschauernamen setzt und er <c>!privat</c> noch
    /// einmal einschaltet, bekommt die Figur ihren früheren Schlaumeier-Namen zurück.
    /// </summary>
    public static class SchlaumeierNames
    {
        public const string Base = "Schlaumeier";
        /// <summary>Ersetzt den Namen eines <c>!privat</c>-Zuschauers im Gedanken „Gruß von …“.</summary>
        public const string AnonymousSender = "einem Schlaumeier";

        /// <summary>Heißt die Figur „Schlaumeier“ oder „Schlaumeier N“ (auch als „Der entführte …“)?</summary>
        public static bool Is(string nick)
        {
            string n = Kidnapping.WithoutPrefix(nick);
            if (n.Equals(Base, StringComparison.OrdinalIgnoreCase)) return true;
            return n.StartsWith(Base + " ", StringComparison.OrdinalIgnoreCase)
                && int.TryParse(n.Substring(Base.Length + 1), out int i) && i >= 2;
        }

        /// <summary>
        /// Neuer Spitzname für die Figur eines <c>!privat</c>-Zuschauers oder <c>null</c>, wenn nichts zu tun ist.
        /// </summary>
        /// <param name="nick">jetziger Spitzname, auch „Der entführte …“</param>
        /// <param name="former">früher vergebener Schlaumeier-Name dieser Figur, sonst <c>null</c></param>
        /// <param name="viewerName">Twitch-Name des Zuschauers, <c>null</c> = unbekannt</param>
        /// <param name="used">alle schon vergebenen Namen, auch frühere</param>
        public static string Rename(string nick, string former, string viewerName, IEnumerable<string> used)
        {
            if (Is(nick)) return null;
            if (string.IsNullOrEmpty(former)) return NumberedName.Next(Base, used);
            // Schon einmal umbenannt und trotzdem anders: Nur eingreifen, wenn wieder der Zuschauername dransteht. Einen Namen,
            // den der Streamer selbst vergeben hat, lässt die Mod stehen.
            bool viewerNameBack = !string.IsNullOrEmpty(viewerName)
                && Kidnapping.WithoutPrefix(nick).Equals(viewerName.Trim(), StringComparison.OrdinalIgnoreCase);
            return viewerNameBack ? former : null;
        }

        /// <summary>Ersetzt in den Absendern eines Grußes die Namen von <c>!privat</c>-Zuschauern; liefert, wie viele.</summary>
        public static int HideSenders(IList<string> senders, ICollection<string> privateNames)
        {
            if (senders == null || privateNames == null || privateNames.Count == 0) return 0;
            int n = 0;
            for (int i = 0; i < senders.Count; i++)
            {
                string s = senders[i]?.Trim();
                if (string.IsNullOrEmpty(s) || !privateNames.Any(p => s.Equals(p, StringComparison.OrdinalIgnoreCase))) continue;
                senders[i] = AnonymousSender;
                n++;
            }
            return n;
        }
    }
}
