// SPDX-License-Identifier: AGPL-3.0-or-later
// Twitch Companion for RimWorld – Unterschiede zwischen RICS-Versionen, ohne RimWorld und RICS prüfbar.

using System;
using System.Globalization;

namespace TwitchCompanion.RimWorld.Core
{
    public static class RicsCompat
    {
        /// <summary>Karma-Obergrenze von RICS, wenn die Einstellung fehlt (RICS-Vorgabe).</summary>
        public const float DefaultMaxKarma = 200f;

        /// <summary>
        /// Argumente für <c>Bal.GetKarmaEmoji</c>: bis RICS 1.57 nur das Karma, ab 1.58 dazu die Obergrenze (<c>GlobalSettings.MaxKarma</c>).
        /// <c>null</c> bei einer unbekannten Signatur.
        /// </summary>
        public static object[] KarmaEmojiArgs(int parameterCount, float karma, object maxKarma)
        {
            switch (parameterCount)
            {
                case 1: return new object[] { karma };
                case 2: return new object[] { karma, ToPositiveFloat(maxKarma) ?? DefaultMaxKarma };
                default: return null;
            }
        }

        private static float? ToPositiveFloat(object value)
        {
            if (value == null) return null;
            try
            {
                float f = Convert.ToSingle(value, CultureInfo.InvariantCulture);
                return f > 0f ? f : (float?)null;
            }
            catch (FormatException) { return null; }
            catch (InvalidCastException) { return null; }
            catch (OverflowException) { return null; }
        }
    }

    /// <summary>
    /// RICS-Einstellung „Minimum raiders to trigger raid“ (<c>GlobalSettings.TwitchRaidMinRaiders</c>): Hat ein Twitch-Raid weniger
    /// Mitmacher (raidender Kanal plus <c>!joinraid</c>), lässt RICS ihn kommentarlos ausfallen (Stream vom 16.12.2026: 5 von 7).
    /// </summary>
    public static class RaidMinimum
    {
        /// <summary>Wahr, wenn RICS den Raid mit so vielen Mitmachern verwirft.</summary>
        public static bool Drops(int joined, int minRaiders) => minRaiders > 1 && joined < minRaiders;

        /// <summary>
        /// RICS versucht einen verworfenen Raid sofort noch einmal, dann nur mit dem raidenden Kanal („nur 1 Mitmacher“); diese zweite
        /// Meldung wäre falsch (Spieltest vom 19.12.2026).
        /// </summary>
        public static bool IsRepeat(System.DateTime? lastDropUtc, System.DateTime nowUtc) =>
            lastDropUtc.HasValue && nowUtc >= lastDropUtc.Value && (nowUtc - lastDropUtc.Value).TotalSeconds < 5;

        /// <summary>Hinweis beim Öffnen des Fensters; <c>null</c>, wenn RICS keine Mindestzahl verlangt.</summary>
        public static string WindowHint(int minRaiders) =>
            minRaiders > 1 ? "Mindestens " + minRaiders + " Mitmacher nötig (mit dem raidenden Kanal), sonst fällt der Raid aus." : null;

        /// <summary>Meldung, wenn RICS den Raid verworfen hat.</summary>
        public static string Dropped(string raider, int joined, int minRaiders) =>
            "Twitch-Raid von " + raider + " fällt aus: nur " + joined + " Mitmacher, RICS verlangt mindestens " + minRaiders
            + " (RICS-Einstellung „Minimum raiders to trigger raid“).";

        /// <summary>Warnung beim Laden; <c>null</c>, wenn es nichts zu warnen gibt.</summary>
        public static string LoadWarning(int minRaiders) =>
            minRaiders > 1
                ? "In RICS steht „Minimum raiders to trigger raid“ auf " + minRaiders + ": Twitch-Raids mit weniger Mitmachern (raidender Kanal plus !joinraid) fallen aus. "
                  + "Seit es kein automatisches Beitreten mehr gibt, reicht das oft nicht; für alle Raids in RICS auf 1 stellen und das RICS-Fenster schließen."
                : null;
    }
}
