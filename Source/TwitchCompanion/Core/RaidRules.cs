// SPDX-License-Identifier: AGPL-3.0-or-later
// Twitch Companion for RimWorld – Regeln für eingehende Twitch-Raids kurz nacheinander und für Raider mit eigenem Kolonisten
// (Nutzer, 03.12.2026, nach dem Stream vom 02.12.2026). Reine Logik ohne RimWorld.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace TwitchCompanion.RimWorld.Core
{
    /// <summary>Wie ein eingehender Raid ankommt.</summary>
    public enum RaidMode
    {
        /// <summary>Angriff mit voller Stärke (nach Bedrohung, Patch P15).</summary>
        Hostile,
        /// <summary>Angriff mit halber Stärke.</summary>
        Half,
        /// <summary>Besuchergruppe einer freundlichen Fraktion mit den Namen der Raider.</summary>
        Peaceful,
        /// <summary>Der Chat stimmt ab: friedlich oder feindlich. Ohne Ergebnis: halbe Stärke.</summary>
        Vote,
    }

    public static class RaidRules
    {
        /// <summary>Folgeraid innerhalb dieser Zeit nach dem letzten Angriff: friedlich, halbe Stärke, Abstimmung (Nutzer, 03.12.2026).</summary>
        public static readonly TimeSpan PeacefulWithin = TimeSpan.FromMinutes(10), HalfWithin = TimeSpan.FromMinutes(20), VoteWithin = TimeSpan.FromMinutes(30);

        public const string OptionPeaceful = "Friedlich (Besuch)", OptionHostile = "Feindlich (Angriff)";
        /// <summary>Vorangestellt, wenn ein Zuschauer mit eigenem Kolonisten beim Raid mitmacht (Nutzer, 03.12.2026).</summary>
        public const string EvilPrefix = "Der böse ";

        /// <summary>
        /// Wie ein neuer Raid ankommt. Bezug ist der letzte Angriff (voll oder halb), nicht ein friedlicher Besuch
        /// (Nutzer, 03.12.2026: „Seit letztem Angriff“).
        /// </summary>
        public static RaidMode ModeFor(DateTime? lastAttackUtc, DateTime nowUtc)
        {
            if (!lastAttackUtc.HasValue) return RaidMode.Hostile;
            TimeSpan since = nowUtc - lastAttackUtc.Value;
            if (since < TimeSpan.Zero) since = TimeSpan.Zero;
            if (since < PeacefulWithin) return RaidMode.Peaceful;
            if (since < HalfWithin) return RaidMode.Half;
            if (since < VoteWithin) return RaidMode.Vote;
            return RaidMode.Hostile;
        }

        /// <summary>Was beim Auslösen gilt: eine Abstimmung ohne Ergebnis wird zur halben Stärke (Nutzer, 03.12.2026).</summary>
        public static RaidMode Effective(RaidMode mode) => mode == RaidMode.Vote ? RaidMode.Half : mode;

        public static bool IsAttack(RaidMode mode) => Effective(mode) != RaidMode.Peaceful;

        /// <summary>Faktor auf die Kämpferzahl aus Patch P15.</summary>
        public static float StrengthFactor(RaidMode mode) => Effective(mode) == RaidMode.Half ? 0.5f : 1f;

        public static string Label(RaidMode mode)
        {
            switch (mode)
            {
                case RaidMode.Peaceful: return "friedlich (Besuch)";
                case RaidMode.Half: return "halbe Stärke";
                case RaidMode.Vote: return "Abstimmung friedlich/feindlich";
                default: return "Angriff";
            }
        }

        /// <summary>
        /// Einladung des Bots im Chat, wenn das Beitrittsfenster aufgeht (Wortlaut: Nutzer, 27.12.2026). „Wenn noch Platz ist“: P15 lost aus,
        /// wer mitkämpft, falls sich mehr melden, als die Bedrohung trägt.
        /// </summary>
        public static string Invite(RaidMode mode, int seconds) =>
            (mode == RaidMode.Peaceful ? "🕊️ Gleich kommt friedlicher Besuch! Wer mitkommen will" : "⚔️ Gleich wird geraidet! Wer mitraiden will")
            + ", schreibt $joinraid in den Chat und nimmt teil, wenn noch Platz ist. Zeit: "
            + (seconds >= 120 && seconds % 60 == 0 ? seconds / 60 + " Minuten." : seconds + " Sekunden.");

        /// <summary>Ergebnis der Abstimmung: eindeutiger Sieger nach Stimmen, sonst halbe Stärke (Gleichstand, abgebrochen, keine Stimmen).</summary>
        public static RaidMode FromVote(PollResult result)
        {
            if (result == null || !result.IsCompleted || result.WinnerTitles.Count != 1) return RaidMode.Half;
            if (result.TotalVotes <= 0 && result.Choices.All(c => c.Votes <= 0)) return RaidMode.Half;
            string w = result.WinnerTitles[0];
            if (string.Equals(w, OptionPeaceful, StringComparison.OrdinalIgnoreCase)) return RaidMode.Peaceful;
            if (string.Equals(w, OptionHostile, StringComparison.OrdinalIgnoreCase)) return RaidMode.Hostile;
            return RaidMode.Half;
        }

        /// <summary>Dauer der Abstimmung: endet sicher vor dem Beitrittsfenster von RICS (dann löst RICS den Raid aus), höchstens 120 s.</summary>
        public static int VoteSeconds(int joinWindowSeconds) =>
            Math.Max(VoteRound.MinSeconds, Math.Min(120, joinWindowSeconds - 45));

        public static string VoteTitle(string raiderName) =>
            VoteRound.Shorten("Raid von " + (raiderName ?? "?") + ": friedlich oder feindlich?", VoteRound.TitleMax);

        public static string BuildVoteBody(string client, string raiderName, int seconds)
        {
            var sb = new StringBuilder();
            sb.Append("{\"client\":").Append(Json.Quote(client))
              .Append(",\"title\":").Append(Json.Quote(VoteTitle(raiderName)))
              .Append(",\"choices\":[").Append(Json.Quote(OptionPeaceful)).Append(',').Append(Json.Quote(OptionHostile)).Append(']')
              .Append(",\"durationS\":").Append(seconds.ToString(CultureInfo.InvariantCulture))
              .Append('}');
            return sb.ToString();
        }

        public static string EvilName(string name) => EvilPrefix + (name ?? string.Empty).Trim();

        /// <summary>
        /// Stellt Zuschauern mit eigenem Kolonisten „Der böse …“ voran. <paramref name="hasColonist"/> prüft je Name.
        /// Liefert die neue Liste und die umbenannten Paare (Name im Raid → ursprünglicher Name).
        /// </summary>
        public static List<string> MarkEvil(IList<string> names, Func<string, bool> hasColonist, out Dictionary<string, string> evil)
        {
            evil = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var result = new List<string>();
            foreach (string n in names ?? new List<string>())
            {
                if (string.IsNullOrWhiteSpace(n)) continue;
                string name = n.Trim();
                if (!name.StartsWith(EvilPrefix, StringComparison.Ordinal) && hasColonist != null && hasColonist(name))
                {
                    string marked = EvilName(name);
                    evil[marked] = name;
                    result.Add(marked);
                }
                else result.Add(name);
            }
            return result;
        }
    }
}
