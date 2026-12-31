// SPDX-License-Identifier: AGPL-3.0-or-later
// Twitch Companion for RimWorld – Einladung und Belohnung beim Dulli-Trupp (Nutzer, 24.12.2026): Im Stream machte niemand mit, weil die
// Einladung nur kurz im Spiel stand. Jetzt lädt der Bot im Chat ein, und wer mit Beute entkommt, bekommt Pfennig. Reine Logik ohne RimWorld.

using System;
using System.Collections.Generic;
using System.Linq;

namespace TwitchCompanion.RimWorld.Core
{
    /// <summary>Ein Zuschauer, dessen Figur mit Beute von der Karte kam.</summary>
    public sealed class DulliWinner
    {
        public string Name;
        public bool Leader;
        public int Pfennig;
    }

    public static class DulliChat
    {
        /// <summary>Beitrittsfenster des Dulli-Trupps in Sekunden (Nutzer, 24.12.2026; vorher 45 wie beim Killerkaninchen).</summary>
        public const int DefaultWindowSeconds = 60;
        /// <summary>So viele Sekunden vor Schluss erinnert der Bot einmal; nur bei Fenstern, die mindestens doppelt so lang sind.</summary>
        public const int ReminderSeconds = 20;
        /// <summary>Belohnung, wenn die eigene Figur mit Beute entkommt; der Käufer führt den Trupp an und bekommt mehr (Nutzer, 24.12.2026).</summary>
        public const int DefaultBonus = 600, DefaultLeaderBonus = 900;

        /// <summary>Was man von der Karte bringen muss: „Wer mit … entkommt“.</summary>
        public static string Prize(DulliVariant v)
        {
            switch (Kidnapping.MotiveOf(v))
            {
                case RaidMotive.Kidnap: return "einem Kolonisten";
                case RaidMotive.StealAnimal: return "einem Tier";
                case RaidMotive.Poach: return "Wild";
                case RaidMotive.MineOre: return "Erz";
                case RaidMotive.StealFuel: return "Chemfuel";
                default: return "Beute";
            }
        }

        public static string Invite(DulliVariant v, string buyer, int seconds, int bonus, int leaderBonus) =>
            "🤪 Ein Dulli-Trupp mit " + DulliTroop.ChatName(v) + " ist unterwegs! Anführer: " + buyer + ". Schreibt in den nächsten " + seconds
            + " Sekunden $joinraid und greift mit an, wenn noch Platz ist!" + (bonus > 0 || leaderBonus > 0
                ? " Wer mit " + Prize(v) + " entkommt, kassiert " + bonus + " Pfennig, der Anführer " + leaderBonus + "." : string.Empty);

        public static string Reminder(DulliVariant v, int secondsLeft, int members) =>
            "⏳ Noch " + secondsLeft + " Sekunden: $joinraid und bei den " + DulliTroop.ChatName(v) + " mitmachen! "
            + (members <= 1 ? "Bisher ist der Anführer ganz allein." : "Bisher dabei: " + members + ".");

        /// <summary>Erinnern? Einmal, wenn nur noch <see cref="ReminderSeconds"/> bleiben.</summary>
        public static bool RemindNow(DateTime openUntilUtc, DateTime nowUtc, int windowSeconds, bool reminded) =>
            !reminded && windowSeconds >= 2 * ReminderSeconds && nowUtc < openUntilUtc && (openUntilUtc - nowUtc).TotalSeconds <= ReminderSeconds;

        /// <summary>Wer es geschafft hat, der Anführer zuerst; <c>null</c>, wenn niemand.</summary>
        public static string Winners(DulliVariant v, IEnumerable<DulliWinner> winners)
        {
            List<DulliWinner> list = winners.OrderByDescending(w => w.Leader).ToList();
            return list.Count == 0 ? null : "💰 Mit " + Prize(v) + " entkommen: "
                + string.Join(", ", list.Select(w => w.Name + (w.Leader ? " (Anführer)" : string.Empty) + " +" + w.Pfennig)) + " Pfennig!";
        }
    }
}