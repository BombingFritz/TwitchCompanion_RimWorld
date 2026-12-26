// SPDX-License-Identifier: AGPL-3.0-or-later
// Twitch Companion for RimWorld – eigene Käufe an RICS vorbei: Gruß aus dem Chat und Dulli-Trupp (Nutzer, 12.12.2026).
// Reine Logik ohne RimWorld.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace TwitchCompanion.RimWorld.Core
{
    /// <summary>Erkennt eigene Käufe: <c>$Name …</c> oder <c>!buy Name …</c>.</summary>
    public static class SpecialPurchase
    {
        /// <summary>Artikelwort (klein) und der Rest dahinter; <c>null</c>, wenn kein Kauf.</summary>
        public static string Item(string text, out string rest, string prefix = "!", string buyPrefix = "$")
        {
            rest = null;
            if (string.IsNullOrWhiteSpace(text)) return null;
            string[] parts = text.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            int next;
            string item;
            if (!string.IsNullOrEmpty(buyPrefix) && parts[0].StartsWith(buyPrefix, StringComparison.Ordinal))
            {
                if (parts[0].Length > buyPrefix.Length) { item = parts[0].Substring(buyPrefix.Length); next = 1; }
                else if (parts.Length > 1) { item = parts[1]; next = 2; }
                else return null;
            }
            else if (CommandFilter.CommandWord(text, prefix, buyPrefix) == "buy" && parts.Length > 1) { item = parts[1]; next = 2; }
            else return null;
            rest = string.Join(" ", parts.Skip(next)).Trim();
            return item.ToLowerInvariant();
        }

        public static bool Is(string text, IEnumerable<string> names) => Item(text, out _) is string i && names.Contains(i);
    }

    /// <summary>Ergebnis der Meinung zwischen zwei Figuren beim Gruß.</summary>
    public enum GreetingSocial
    {
        /// <summary>Beide mögen sich jetzt ein wenig mehr.</summary>
        Added,
        /// <summary>Das Paar hat sich an diesem Spieltag schon gegrüßt (höchstens einmal je Spieltag).</summary>
        AlreadyToday,
        /// <summary>Der Absender hat keine lebende Figur in der Kolonie.</summary>
        NoOwnPawn,
    }

    /// <summary>
    /// Gruß aus dem Chat (Nutzer, 12.12.2026): <c>$Gruß @Name</c> grüßt den Kolonisten eines anderen Zuschauers, +3 Stimmung für
    /// einen Tag; jeder weitere Gruß verlängert um einen Tag, ohne Grenze. Preis 150 Pfennig. Karma kaum.
    /// </summary>
    public static class Greetings
    {
        public static readonly string[] Names = { "gruß", "gruss", "grüße", "gruesse" };
        public const int DefaultPrice = 150;
        public const float MoodEffect = 3f;
        public const float DaysPerGreeting = 1f;

        /// <summary>
        /// Zusatz zur Antwort, damit sichtbar ist, warum die Meinung steigt oder nicht (Stream vom 16.12.2026: „hat einmal
        /// geklappt, einmal nicht“). Ohne eigene Figur kein Zusatz: Das ist der Normalfall.
        /// </summary>
        public static string SocialNote(GreetingSocial social)
        {
            switch (social)
            {
                case GreetingSocial.Added: return " Eure Figuren mögen sich jetzt ein bisschen mehr.";
                case GreetingSocial.AlreadyToday: return " Mehr Sympathie gibt es erst am nächsten Spieltag wieder.";
                default: return string.Empty;
            }
        }

        /// <summary>Vergleichsform: klein, ohne @, Umlaute ausgeschrieben, nur Buchstaben und Ziffern.</summary>
        public static string Normalize(string name)
        {
            if (string.IsNullOrEmpty(name)) return string.Empty;
            string s = name.Trim().TrimStart('@').ToLowerInvariant()
                .Replace("ä", "ae").Replace("ö", "oe").Replace("ü", "ue").Replace("ß", "ss");
            var sb = new StringBuilder();
            foreach (char c in s.Normalize(NormalizationForm.FormD))
                if (char.IsLetterOrDigit(c) && CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
            return sb.ToString();
        }

        /// <summary>Ziel aus dem Text hinter dem Befehl: erstes Wort, ohne @ und Satzzeichen am Ende.</summary>
        public static string Target(string rest)
        {
            if (string.IsNullOrWhiteSpace(rest)) return null;
            string first = rest.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries)[0].Trim().TrimStart('@').TrimEnd('.', ',', '!', '?', ':', ';');
            return first.Length == 0 ? null : first;
        }

        public static int Distance(string a, string b)
        {
            a = a ?? string.Empty; b = b ?? string.Empty;
            var d = new int[a.Length + 1, b.Length + 1];
            for (int i = 0; i <= a.Length; i++) d[i, 0] = i;
            for (int j = 0; j <= b.Length; j++) d[0, j] = j;
            for (int i = 1; i <= a.Length; i++)
                for (int j = 1; j <= b.Length; j++)
                {
                    int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                    d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + cost);
                    if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1]) d[i, j] = Math.Min(d[i, j], d[i - 2, j - 2] + 1);
                }
            return d[a.Length, b.Length];
        }

        /// <summary>Erlaubte Tippfehler: bis 4 Zeichen keiner, bis 8 einer, sonst zwei.</summary>
        public static int Tolerance(int length) => length <= 4 ? 0 : length <= 8 ? 1 : 2;

        public sealed class Match<T>
        {
            public T Value;
            public bool Found;
            /// <summary>Mehrere gleich gute Treffer: Namen zur Auswahl.</summary>
            public List<string> Ambiguous = new List<string>();
        }

        /// <summary>
        /// Sucht den gemeinten Kolonisten. Jeder Kandidat hat mehrere Namen (Spitzname im Spiel, Twitch-Name). Reihenfolge: genau,
        /// eindeutiger Anfang (mindestens 3 Zeichen), kleinster Tippfehler-Abstand innerhalb der Toleranz. Gleich gute Treffer: keiner.
        /// </summary>
        public static Match<T> Find<T>(string typed, IEnumerable<KeyValuePair<T, IEnumerable<string>>> candidates)
        {
            var result = new Match<T>();
            string q = Normalize(typed);
            if (q.Length == 0) return result;
            var list = candidates.Select(c => new { c.Key, Names = c.Value.Where(n => !string.IsNullOrWhiteSpace(n)).ToList(), Norm = c.Value.Select(Normalize).Where(n => n.Length > 0).Distinct().ToList() })
                .Where(c => c.Norm.Count > 0).ToList();

            var exact = list.Where(c => c.Norm.Contains(q)).ToList();
            if (exact.Count == 1) { result.Value = exact[0].Key; result.Found = true; return result; }
            if (exact.Count > 1) { result.Ambiguous = exact.Select(c => c.Names[0]).ToList(); return result; }

            if (q.Length >= 3)
            {
                var prefix = list.Where(c => c.Norm.Any(n => n.StartsWith(q, StringComparison.Ordinal))).ToList();
                if (prefix.Count == 1) { result.Value = prefix[0].Key; result.Found = true; return result; }
                if (prefix.Count > 1) { result.Ambiguous = prefix.Select(c => c.Names[0]).ToList(); return result; }
            }

            var scored = list.Select(c => new { c.Key, c.Names, Dist = c.Norm.Min(n => Distance(q, n)) })
                .Where(c => c.Dist <= Tolerance(q.Length)).ToList();
            if (scored.Count == 0) return result;
            int min = scored.Min(c => c.Dist);
            var best = scored.Where(c => c.Dist == min).ToList();
            if (best.Count == 1) { result.Value = best[0].Key; result.Found = true; }
            else result.Ambiguous = best.Select(c => c.Names[0]).ToList();
            return result;
        }

        /// <summary>Neue Dauer in Tagen: Restdauer plus ein Tag; ohne laufenden Gruß ein Tag (Nutzer: ohne Grenze).</summary>
        public static float NewDurationDays(float? remainingDays) => Math.Max(0f, remainingDays ?? 0f) + DaysPerGreeting;
    }

    /// <summary>Varianten des Dulli-Trupps (Nutzer, 12.12.2026). Im Regelwerk steht nur „Angriff eines zufälligen Dulli-Trupps“.</summary>
    public enum DulliVariant
    {
        /// <summary>Nackte, unbewaffnete Wilde.</summary>
        Nackidei,
        /// <summary>Alte Leute (70+) mit Rückenproblemen, unbewaffnet.</summary>
        Tattergreise,
        /// <summary>Im Spiel Winter: Weihnachtsmarktbesucher, nur mit Bier bewaffnet (im Spiel eine Nahkampfwaffe).</summary>
        Weihnachtsmarkt,
        /// <summary>Im Spiel Frühling bis Herbst: Kegelclub, nur mit Bier bewaffnet.</summary>
        Kegelclub,
        /// <summary>Genies (Biotech) in Hemd und Hose mit Nahkampfwaffen; einer hat ein Buch dabei.</summary>
        Genies,
        /// <summary>
        /// Im Dezember (echte Zeit): Weihnachtswichtel mit roter Strickmütze, unbewaffnet; jeder hat eine Schoki in der Tasche
        /// (vom 17. bis 19.12.2026 ohne, weil sie zu Unrecht als Grund fürs sofortige Abziehen galt).
        /// </summary>
        Wichtel,
        /// <summary>Tierschutz-Aktivisten: groß, schnell, unbewaffnet, Nahkampf 0; wollen ein Tier „befreien“ (Nutzer, 12.12.2026). Nur mit Tieren in der Kolonie.</summary>
        Tierschutz,
        /// <summary>Wilderer: zwei bis drei mit guten Gewehren, jagen Wildtiere (Nutzer, 19.12.2026, #73). Nur mit Wildtieren auf der Karte.</summary>
        Wilderer,
        /// <summary>Raubzwerge: besonders zäh und gut im Nahkampf, bauen Erzadern ab (Nutzer, 19.12.2026, #73). Nur mit erreichbarem Erz.</summary>
        Raubzwerge,
        /// <summary>Amerikaner: zwei bis vier, hochklassig ausgerüstet, stark übergewichtig und langsam; wollen nur Chemfuel (Nutzer, 19.12.2026, #77).</summary>
        Amerikaner,
    }

    public static class DulliTroop
    {
        public static readonly string[] Names = { "dullitrupp" };
        public const string DisplayName = "Dulli-Trupp";
        /// <summary>
        /// Teurer als das Killerkaninchen (Nutzer, 12.12.2026). Nach dem Stream vom 16.12.2026 mit mehr Abstand: 75 % statt 60 %
        /// (Kaninchen 40 % statt 50 %); die genaue Zahl ist ein Vorschlag von Claude.
        /// </summary>
        public const float DefaultPriceShare = 0.75f;
        /// <summary>
        /// Angenommene Kampfkraft je Dulli für die Begrenzung nach Bedrohung. Bewusst höher als ein einfacher Dorfbewohner (35):
        /// Viele Angreifer im Nahkampf sind auch unbewaffnet gefährlich (Nutzer, 12.12.2026). Vorschlag von Claude, im Spiel zu prüfen.
        /// </summary>
        public static float CombatPower(DulliVariant v)
        {
            switch (v)
            {
                case DulliVariant.Tattergreise: return 45f;       // langsam durch Rückenprobleme
                case DulliVariant.Weihnachtsmarkt:
                case DulliVariant.Kegelclub: return 75f;          // Bier als Waffe, seit 24.12.2026 kräftig und im Rausch (vorher 65)
                case DulliVariant.Genies: return 85f;             // Messer oder Keule
                case DulliVariant.Tierschutz: return 30f;         // Nahkampf 0, viele (Nutzer: „recht groß“)
                // Wichtel sind seit dem 12.12.2026 schmal, zart und schwach im Nahkampf; mit 55 kamen bei Bedrohung 118 nur 2 statt
                // der 4 Gemeldeten (Stream vom 16.12.2026). Jetzt wie die Tierschutz-Aktivisten.
                case DulliVariant.Wichtel: return 30f;
                case DulliVariant.Wilderer: return 75f;           // Gewehre, aber nicht auf die Kolonie aus; Größe siehe Size
                case DulliVariant.Raubzwerge: return 100f;        // zäh und stark im Nahkampf; Größe siehe Size
                case DulliVariant.Amerikaner: return 150f;        // Flak und Sturmgewehr bzw. Schrotflinte (Nutzer, 20.12.2026); Größe siehe Size
                default: return 55f;                              // Nackidei: Fäuste
            }
        }

        /// <summary>Kleinste und größte Kampfkraft aller Varianten, für die Anzeige in den Einstellungen.</summary>
        public static float MinPower => ((DulliVariant[])Enum.GetValues(typeof(DulliVariant))).Min(CombatPower);
        public static float MaxPower => ((DulliVariant[])Enum.GetValues(typeof(DulliVariant))).Max(CombatPower);

        public static string NoRoom(int count) => count == 1 ? "1 Gemeldeter hatte keinen Platz." : count + " Gemeldete hatten keinen Platz.";

        public static string ShortName(DulliVariant v)
        {
            switch (v)
            {
                case DulliVariant.Nackidei: return "Nackidei";
                case DulliVariant.Tattergreise: return "Tattergreise";
                case DulliVariant.Weihnachtsmarkt: return "Weihnachtsmarkt";
                case DulliVariant.Kegelclub: return "Kegelclub";
                case DulliVariant.Genies: return "Genies";
                case DulliVariant.Tierschutz: return "Tierschutz";
                case DulliVariant.Wilderer: return "Wilderer";
                case DulliVariant.Raubzwerge: return "Raubzwerge";
                case DulliVariant.Amerikaner: return "Amerikaner";
                default: return "Wichtel";
            }
        }
        /// <summary>Name in Chatnachrichten, im Dativ („ein Dulli-Trupp mit …“).</summary>
        public static string ChatName(DulliVariant v)
        {
            switch (v)
            {
                case DulliVariant.Nackidei: return "Nackideis";
                case DulliVariant.Tattergreise: return "Tattergreisen";
                case DulliVariant.Weihnachtsmarkt: return "Weihnachtsmarktbesuchern";
                case DulliVariant.Kegelclub: return "Kegelbrüdern";
                case DulliVariant.Tierschutz: return "Tierschutz-Aktivisten";
                case DulliVariant.Raubzwerge: return "Raubzwergen";
                case DulliVariant.Amerikaner: return "Amerikanern";
                case DulliVariant.Wichtel: return "Weihnachtswichteln";
                case DulliVariant.Wilderer: return "Wilderern";
                default: return ShortName(v); // Genies
            }
        }

        /// <summary>Ein Trupp hat mindestens so viele, wenn die Bedrohung es trägt; fehlende Namen vergibt das Spiel.</summary>
        public const int MinTroop = 3;
        /// <summary>
        /// Auch ohne Mitmacher kommt mindestens die Hälfte dessen, was die Bedrohung trägt (Nutzer, 24.12.2026: „halbstark“); so aufgefüllt
        /// wird höchstens bis zu dieser Zahl, sonst käme in einer reichen Kolonie eine Hundertschaft Wichtel.
        /// </summary>
        public const int MaxFill = 20;
        /// <summary>Wilderer sind immer zu zweit oder zu dritt (Nutzer, 19.12.2026).</summary>
        public const int MinPoachers = 2, MaxPoachers = 3;
        /// <summary>Raubzwerge kommen als Bande, auch bei kleiner Bedrohung: Sie wollen nur schürfen (Nutzer, 19.12.2026).</summary>
        public const int MinDwarves = 3, MaxDwarves = 5;
        /// <summary>Amerikaner: der dritte ab Bedrohung 450, der vierte ab 600 (Nutzer, 20.12.2026).</summary>
        public const int MinAmericans = 2, MaxAmericans = 4;

        /// <summary>
        /// Mögliche Varianten: Weihnachtsmarkt nur im Spiel-Winter, sonst Kegelclub; Genies nur mit Biotech; Wichtel nur im Dezember;
        /// Tierschutz nur, wenn die Kolonie Tiere hat; Wilderer nur mit Wildtieren, Raubzwerge nur mit erreichbarem Erz auf der Karte;
        /// Amerikaner immer, denn ohne Chemfuel lassen sie ein Buch da.
        /// </summary>
        public static List<DulliVariant> Possible(bool gameWinter, bool december, bool biotech, bool hasAnimals = false, bool hasWildlife = false, bool hasOre = false)
        {
            var v = new List<DulliVariant> { DulliVariant.Nackidei, DulliVariant.Tattergreise, gameWinter ? DulliVariant.Weihnachtsmarkt : DulliVariant.Kegelclub };
            if (biotech) v.Add(DulliVariant.Genies);
            if (december) v.Add(DulliVariant.Wichtel);
            if (hasAnimals) v.Add(DulliVariant.Tierschutz);
            if (hasWildlife) v.Add(DulliVariant.Wilderer);
            if (hasOre) v.Add(DulliVariant.Raubzwerge);
            v.Add(DulliVariant.Amerikaner);
            return v;
        }

        public static DulliVariant Pick(bool gameWinter, bool december, bool biotech, bool hasAnimals, Random rng, bool hasWildlife = false, bool hasOre = false)
        {
            List<DulliVariant> v = Possible(gameWinter, december, biotech, hasAnimals, hasWildlife, hasOre);
            return v[rng.Next(v.Count)];
        }

        /// <summary>
        /// Größe: höchstens, was die Bedrohung trägt; mindestens alle Namen bis dahin, die Hälfte (<see cref="MaxFill"/>) und
        /// <see cref="MinTroop"/>, wenn es trägt; mindestens 1.
        /// </summary>
        public static int Size(float threatPoints, float strengthFactor, int names, DulliVariant variant)
        {
            int byPoints = (int)Math.Floor(Math.Max(0f, threatPoints) * Math.Max(0f, strengthFactor) / CombatPower(variant));
            if (variant == DulliVariant.Wilderer) return Math.Max(MinPoachers, Math.Min(MaxPoachers, byPoints));
            if (variant == DulliVariant.Raubzwerge) return Math.Max(MinDwarves, Math.Min(MaxDwarves, byPoints));
            if (variant == DulliVariant.Amerikaner) return Math.Max(MinAmericans, Math.Min(MaxAmericans, byPoints));
            int half = Math.Min(MaxFill, (byPoints + 1) / 2);
            int wanted = Math.Max(Math.Max(names, half), MinTroop);
            return Math.Max(1, Math.Min(wanted, byPoints));
        }

        public static string Title(DulliVariant v)
        {
            switch (v)
            {
                case DulliVariant.Nackidei: return "Nackidei-Raid!";
                case DulliVariant.Tattergreise: return "Tattergreis-Attacke!";
                case DulliVariant.Weihnachtsmarkt: return "Angriff der Weihnachtsmarktbesucher!";
                case DulliVariant.Kegelclub: return "Der Kegelclub kommt!";
                case DulliVariant.Genies: return "Angriff der Genies!";
                case DulliVariant.Tierschutz: return "Tierschutz-Aktivisten!";
                case DulliVariant.Wilderer: return "Wilderer!";
                case DulliVariant.Raubzwerge: return "Raubzwerge!";
                case DulliVariant.Amerikaner: return "Die Amerikaner kommen!";
                default: return "Weihnachtswichtel-Angriff!";
            }
        }

        /// <summary>Brief bei Ankunft: wer kommt, wie sie ausgerüstet sind und was sie wollen (Nutzer, 12.12.2026: ausführlicher und lustiger).</summary>
        public static string Text(DulliVariant v, string buyer)
        {
            string by = string.IsNullOrEmpty(buyer) ? "Jemand aus dem Chat" : buyer;
            switch (v)
            {
                case DulliVariant.Nackidei:
                    return "Angriff einer Horde Nackideis, geschickt von " + by + "! Kleidung, Waffen, Schamgefühl – alles haben sie zu Hause gelassen. "
                        + "Beute wollen sie keine, sie wollen Gesellschaft: Wer ihnen am Boden in die Hände fällt, wird mitgenommen.\n\nZiel: einen Kolonisten entführen.";
                case DulliVariant.Tattergreise:
                    return "Ein Seniorenausflug, umgeleitet von " + by + "! Die Herrschaften haben Rücken und kommen nur im Schneckentempo voran, "
                        + "aber jemand hat ihnen erzählt, bei euch gäbe es Kaffee und Kuchen. Sie nehmen mit, was sie tragen können – am liebsten Essen.\n\nZiel: Vorräte stehlen.";
                case DulliVariant.Weihnachtsmarkt:
                    return "Angriff einer fröhlichen Weihnachtsmarktbesuchertruppe, eingeladen von " + by + "! Die Stimmung ist bestens, und das liegt nicht nur am Glühwein: Sie spüren keinen Schmerz und sind erstaunlich flott. Die Waffen sind improvisiert: Bierflaschen. "
                        + "Sie haben es auf eure Vorräte abgesehen, vor allem auf alles, was man trinken kann.\n\nZiel: Vorräte stehlen.";
                case DulliVariant.Kegelclub:
                    return "Der Kegelclub „Alle Neune“ ist auf Vereinsausflug – und " + by + " hat ihnen den Weg zu euch beschrieben. Bewaffnet mit Bierflaschen, bester Laune und etwas, das bestimmt kein Traubenzucker war, "
                        + "wollen sie die Vereinskasse auffüllen, und zwar mit euren Vorräten.\n\nZiel: Vorräte stehlen.";
                case DulliVariant.Genies:
                    return "Angriff der Genies, angeworben von " + by + "! Ein Trupp Hochbegabter in Hemd und Hose, bewaffnet mit Messern und Keulen, die sie bestimmt nur für Experimente brauchen. "
                        + "Sie suchen eine Versuchsperson für ihr Forschungsprojekt. Einer hat schon das passende Fachbuch dabei.\n\nZiel: einen Kolonisten entführen.";
                case DulliVariant.Tierschutz:
                    return "Tierschutz-Aktivisten, alarmiert von " + by + "! Eine große, entschlossene Gruppe will eines eurer Tiere „befreien“. "
                        + "Sie sind schnell, unbewaffnet und haben vom Kämpfen keine Ahnung – aber sie sind viele. Schnappen sie sich ein Tier, rennen sie damit davon.\n\nZiel: ein Tier stehlen.";
                case DulliVariant.Wilderer:
                    return "Wilderer streifen durch eure Gegend, den Tipp haben sie von " + by + "! Sie sind schwer bewaffnet und interessieren sich nur für das Wild. "
                        + "Eure Kolonisten lassen sie in Ruhe, solange ihnen niemand zu nahe kommt oder auf sie schießt.\n\nZiel: ein paar Wildtiere erlegen und mitnehmen.";
                case DulliVariant.Raubzwerge:
                    return "Raubzwerge, auf die Spur gebracht von " + by + "! Eine Bande bärtiger Bergleute hat das Erz in euren Bergen gerochen. Sie sind zäh wie Granit und schlagen hart zu, "
                        + "wollen aber nur schürfen. Wird es ihnen zu ungemütlich, packen sie schnell ein.\n\nZiel: ein paar Brocken vom besten Erz herausschlagen und damit verschwinden.";
                case DulliVariant.Amerikaner:
                    return "Die Amerikaner kommen, gerufen von " + by + "! Schwer gepanzert, schwer bewaffnet und vor allem: schwer. Jemand hat ihnen erzählt, bei euch gäbe es Öl. "
                        + "Dafür gehen sie auch durch die Wand, nur eben langsam. Wer ihnen zu nahe kommt oder auf sie schießt, bekommt Ärger; fällt der Erste, treten alle den Rückzug an.\n\n"
                        + "Ziel: euer Chemfuel. Habt ihr keines, lassen sie euch etwas anderes da.";
                default:
                    return "Weihnachtswichtel-Angriff, bestellt von " + by + "! Rote Mützen, flinke Füße, null Kampfkraft. Sie sammeln „Geschenke“ ein – also alles, was bei euch herumliegt. "
                        + "Als Entschuldigung hat jeder eine Schoki in der Tasche.\n\nZiel: Vorräte stehlen.";
            }
        }
    }
}
