// SPDX-License-Identifier: AGPL-3.0-or-later
// Twitch Companion for RimWorld – Figuren von Zuschauern mit !privat heißen „Schlaumeier“ (Nutzer, 17. bis 19.12.2026, #57).
// Nur der Name ändert sich. Die Zuordnung in RICS bleibt, ebenso Pfennig, Karma und Warteschlange.

using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using TwitchCompanion.RimWorld.Core;
using TwitchCompanion.RimWorld.Rics;
using Verse;

namespace TwitchCompanion.RimWorld
{
    internal static class Schlaumeier
    {
        private const string LogPrefix = "[Twitch Companion] ";

        /// <summary>
        /// Benennt die Figuren aller genannten Zuschauer um, lebende wie verstorbene, und nimmt ihre Namen aus „Gruß von …“.
        /// Darf beliebig oft laufen: Was schon stimmt, bleibt. Im Hauptthread; ohne geladenen Spielstand passiert nichts.
        /// </summary>
        public static void Apply(ICollection<string> privateUserIds)
        {
            CompanionGameComponent comp = Current.Game?.GetComponent<CompanionGameComponent>();
            if (comp == null || privateUserIds == null || privateUserIds.Count == 0) return;
            try
            {
                List<Pawn> pawns = PawnsFinder.AllMapsWorldAndTemporary_AliveOrDead
                    .Where(p => p != null && p.Name != null && p.RaceProps?.Humanlike == true).Distinct().ToList();
                int renamed = RenamePawns(comp, pawns, privateUserIds);
                int greetings = HideGreetings(pawns, privateUserIds);
                if (renamed > 0 || greetings > 0) // ohne Namen (LIZENZ.md)
                    Log.Message(LogPrefix + "!privat: " + renamed + " Figur(en) heißen jetzt „" + SchlaumeierNames.Base + "“, " + greetings + " Gruß-Name(n) entfernt.");
            }
            catch (Exception ex) { Log.Warning(LogPrefix + "Schlaumeier: " + ex.Message); }
        }

        private static int RenamePawns(CompanionGameComponent comp, List<Pawn> pawns, ICollection<string> privateUserIds)
        {
            int renamed = 0;
            List<string> used = null;
            foreach (KeyValuePair<string, string> link in KarteiExport.ViewerLinks()) // thingId → „twitch:123“
            {
                string userId = KarteiValidation.UserIdFromPlatformId(link.Value);
                if (userId == null || !privateUserIds.Contains(userId)) continue;
                Pawn pawn = pawns.FirstOrDefault(p => p.ThingID == link.Key);
                if (pawn == null) continue;

                if (used == null) used = pawns.Select(NickOf).Concat(comp.SchlaumeierNicks.Values).ToList();
                comp.SchlaumeierNicks.TryGetValue(link.Key, out string former);
                string old = NickOf(pawn);
                string nick = SchlaumeierNames.Rename(old, former, RicsQueue.UsernameOf(link.Value), used);
                if (nick == null) continue;

                string shown = Kidnapping.KeepPrefix(old, nick);
                pawn.Name = pawn.Name is NameTriple n ? new NameTriple(n.First, shown, n.Last) : (Name)new NameSingle(shown);
                comp.SchlaumeierNicks[link.Key] = nick;
                used.Add(nick);
                RaidGoals.RenameVictim(pawn, nick);
                renamed++;
                if (!pawn.Dead && pawn.Faction == Faction.OfPlayer)
                    Messages.Message("Ein Zuschauer ist jetzt privat: Seine Figur heißt „" + nick + "“.", pawn, MessageTypeDefOf.SilentInput, false);
            }
            return renamed;
        }

        /// <summary>„Gruß von …“ in den Gedanken anderer Kolonisten. Gilt auch für Zuschauer ohne eigene Figur.</summary>
        private static int HideGreetings(List<Pawn> pawns, ICollection<string> privateUserIds)
        {
            var greeted = pawns.Where(p => !p.Dead && p.needs?.mood?.thoughts?.memories != null)
                .SelectMany(p => p.needs.mood.thoughts.memories.Memories).OfType<Thought_ChatGreeting>().ToList();
            if (greeted.Count == 0) return 0;
            var names = new HashSet<string>(privateUserIds.Select(id => RicsQueue.UsernameOf("twitch:" + id)).Where(n => n != null), StringComparer.OrdinalIgnoreCase);
            return greeted.Sum(t => SchlaumeierNames.HideSenders(t.senders, names));
        }

        public static string NickOf(Pawn p) => p?.Name is NameTriple t ? t.Nick : p?.Name?.ToStringShort;
    }
}
