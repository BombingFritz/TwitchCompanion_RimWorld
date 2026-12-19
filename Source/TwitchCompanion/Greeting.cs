// SPDX-License-Identifier: AGPL-3.0-or-later
// Twitch Companion for RimWorld – Gruß aus dem Chat (Nutzer, 12.12.2026): $Gruß @Name grüßt den Kolonisten eines anderen Zuschauers.

using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using TwitchCompanion.RimWorld.Core;
using TwitchCompanion.RimWorld.Rics;
using Verse;

namespace TwitchCompanion.RimWorld
{
    /// <summary>Gedanke „Gruß von …“: +3 Stimmung; jeder weitere Gruß verlängert um einen Tag.</summary>
    public class Thought_ChatGreeting : Thought_Memory
    {
        public List<string> senders = new List<string>();

        public override string LabelCap
        {
            get
            {
                string who = senders.Count == 0 ? "dem Chat" : senders.Count <= 2 ? string.Join(" und ", senders) : senders[senders.Count - 1] + " und " + (senders.Count - 1) + " weiteren";
                return "Gruß von " + who;
            }
        }

        public override string Description => "Jemand aus dem Chat hat mir Grüße geschickt. Das freut mich.";

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref senders, "senders", LookMode.Value);
            if (senders == null) senders = new List<string>();
        }
    }

    internal static class Greeting
    {
        private const string LogPrefix = "[Twitch Companion] ";
        private static CompanionSettings Settings => TwitchCompanionMod.Settings;

        /// <summary>Kauf über <c>$Gruß @Name</c> (Hauptthread). Liefert die Antwort für die Einblendung; bezahlt wird erst bei Erfolg.</summary>
        public static string Buy(ChatLine line, string rest)
        {
            if (!Settings.greetEnabled) return "Grüße gibt es gerade nicht.";
            if (Current.Game == null) return "Gerade keine Kolonie geladen.";
            ThoughtDef def = DefDatabase<ThoughtDef>.GetNamedSilentFail("TC_ChatGreeting");
            if (def == null) return "Gruß nicht möglich (Mod-Dateien unvollständig).";
            string typed = Greetings.Target(rest);
            if (typed == null) return "Wen willst du grüßen? Zum Beispiel: $Gruß @Name";

            string ownId = "twitch:" + (line.UserId ?? string.Empty);
            var candidates = new List<KeyValuePair<Pawn, IEnumerable<string>>>();
            Dictionary<string, string> links = KarteiExport.ViewerLinks(); // thingId → Plattform-ID
            Pawn own = null; // eigene Figur über die Twitch-ID, nicht über den Namen (Stream vom 16.12.2026)
            foreach (Pawn p in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists)
            {
                if (p?.needs?.mood == null || !links.TryGetValue(p.ThingID, out string platformId)) continue; // nur Kolonisten von Zuschauern
                if (string.Equals(platformId, ownId, StringComparison.OrdinalIgnoreCase)) { own = p; continue; } // nicht den eigenen
                var names = new List<string> { p.Name?.ToStringShort };
                // „Schlaumeier“ nicht über den Twitch-Namen finden: Die Antwort würde verraten, wem die Figur gehört (#57).
                string user = SchlaumeierNames.Is(Schlaumeier.NickOf(p)) ? null : RicsQueue.UsernameOf(platformId);
                if (!string.IsNullOrEmpty(user)) names.Add(user);
                candidates.Add(new KeyValuePair<Pawn, IEnumerable<string>>(p, names));
            }
            if (candidates.Count == 0) return "Gerade hat kein anderer Zuschauer einen Kolonisten.";

            Greetings.Match<Pawn> match = Greetings.Find(typed, candidates);
            if (!match.Found)
                return match.Ambiguous.Count > 0
                    ? "Wen meinst du? " + string.Join(", ", match.Ambiguous.Take(5)) + ". Bitte genauer schreiben, nichts bezahlt."
                    : "Keinen Kolonisten zu „" + typed + "“ gefunden. Grüßen kannst du nur Kolonisten anderer Zuschauer; nichts bezahlt.";

            int price = Math.Max(1, Settings.greetPrice);
            if (!RicsEconomy.TakeCoins(line, price)) return "Zu wenig Pfennig: Ein Gruß kostet " + price + ".";

            Pawn target = match.Value;
            float days = Apply(target, def, line.NameForRics);
            KarmaKeeper.Record(KarmaAction.Greeting, line);
            GreetingSocial social = AddSocial(target, own ?? KarmaKeeper.AssignedPawn(line.NameForRics));
            string name = target.Name?.ToStringShort ?? "?";
            Messages.Message("💌 " + line.NameForRics + " grüßt " + name + " (+" + (int)Greetings.MoodEffect + " Stimmung, noch " + days.ToString("0.#") + " Tage)."
                + (social == GreetingSocial.Added ? " Ihre Figuren mögen sich jetzt ein bisschen mehr." : string.Empty),
                target, MessageTypeDefOf.PositiveEvent, false);
            Log.Message(LogPrefix + "Gruß verschickt (" + price + " Pfennig), noch " + days.ToString("0.#") + " Tage, Meinung: " + social + "."); // ohne Namen (LIZENZ.md)
            return "Gruß an " + name + " verschickt (" + price + " Pfennig)." + Greetings.SocialNote(social);
        }

        /// <summary>
        /// Haben beide Zuschauer eine Figur im Spiel, steigt die Meinung zueinander ein wenig (Nutzer, 13.12.2026):
        /// gegenseitig +1 für 7 Tage, höchstens einmal je Spieltag und Paar; so stapelt es sich bei täglichen Grüßen (höchstens 7).
        /// </summary>
        private static GreetingSocial AddSocial(Pawn target, Pawn sender)
        {
            ThoughtDef def = DefDatabase<ThoughtDef>.GetNamedSilentFail("TC_GreetingSocial");
            if (def == null || sender == null || sender == target || sender.Dead || sender.needs?.mood == null || target.needs?.mood == null) return GreetingSocial.NoOwnPawn;
            bool today = target.needs.mood.thoughts.memories.Memories.Any(m => m.def == def && m.otherPawn == sender && m.age < GenDate.TicksPerDay);
            if (today) return GreetingSocial.AlreadyToday;
            target.needs.mood.thoughts.memories.TryGainMemory(def, sender);
            sender.needs.mood.thoughts.memories.TryGainMemory(def, target);
            return GreetingSocial.Added;
        }

        /// <summary>Gedanke anlegen oder um einen Tag verlängern; liefert die neue Restdauer in Tagen.</summary>
        private static float Apply(Pawn pawn, ThoughtDef def, string sender)
        {
            MemoryThoughtHandler memories = pawn.needs.mood.thoughts.memories;
            if (memories.GetFirstMemoryOfDef(def) is Thought_ChatGreeting existing)
            {
                int duration = existing.durationTicksOverride >= 0 ? existing.durationTicksOverride : def.DurationTicks;
                float remaining = Math.Max(0, duration - existing.age) / (float)GenDate.TicksPerDay;
                float days = Greetings.NewDurationDays(remaining);
                existing.durationTicksOverride = existing.age + (int)(days * GenDate.TicksPerDay);
                existing.senders.Add(sender);
                return days;
            }
            var thought = (Thought_ChatGreeting)ThoughtMaker.MakeThought(def);
            thought.senders.Add(sender);
            memories.TryGainMemory(thought);
            return Greetings.NewDurationDays(null);
        }
    }
}
