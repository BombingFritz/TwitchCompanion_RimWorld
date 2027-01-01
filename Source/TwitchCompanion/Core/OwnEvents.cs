// SPDX-License-Identifier: AGPL-3.0-or-later
// Twitch Companion for RimWorld – eigene Ereignisse für die Abstimmung (Nutzer, 01.01.2027): Polizei-Razzia, flammender Komet, mordlustiges
// Rudel. Reine Regeln ohne RimWorld; das Spiel dazu steht in OwnEvents.cs und Police.cs.

using System;
using System.Collections.Generic;
using System.Linq;

namespace TwitchCompanion.RimWorld.Core
{
    /// <summary>
    /// Kennungen der eigenen Ereignisse. Bewusst keine <c>IncidentDef</c>: Sonst könnte sie auch der Erzähler des Spiels auslösen oder RICS
    /// verkaufen.
    /// </summary>
    public static class OwnEvent
    {
        public const string Police = "TC_PoliceRaid", Comet = "TC_FlamingComet", Pack = "TC_ManhunterPack";
    }

    /// <summary>Rudel mordlustiger Tiere: zufällige Stärke, bleibt nicht lange.</summary>
    public static class PackRules
    {
        public const float MinFactor = 0.4f, MaxFactor = 1f;
        /// <summary>Weniger Punkte ergeben im Spiel kein Tier.</summary>
        public const float MinPoints = 35f;
        public const int TicksPerHour = 2500, MinHours = 6, MaxHours = 10;

        /// <param name="roll">0 bis 1</param>
        public static float Points(float threat, double roll) => Math.Max(MinPoints, threat * (float)(MinFactor + (MaxFactor - MinFactor) * Clamp01(roll)));

        public static int StayTicks(double roll) => (int)((MinHours + (MaxHours - MinHours) * Clamp01(roll)) * TicksPerHour);

        public static string StayText(int ticks) => "Das Rudel zieht in etwa " + Math.Max(1, (int)Math.Round(ticks / (double)TicksPerHour)) + " Stunden wieder ab.";

        private static double Clamp01(double v) => Math.Max(0, Math.Min(1, v));
    }

    /// <summary>Flammender Komet: schlägt im Freien ein, legt Feuer und lässt etwas Erz zurück.</summary>
    public static class CometRules
    {
        /// <summary>Abstand des Einschlags zu Gebäuden, Kolonisten und Tieren der Kolonie; lieber nicht weiter weg als <see cref="NearEnough"/>.</summary>
        public const float MinDistance = 15f, NearEnough = 45f;
        public const float FireRadius = 6.9f, FuelRadius = 3f;
        public const int MinOre = 4, MaxOre = 6;
        private static readonly (string def, int weight)[] Ores =
        {
            ("MineableSteel", 50), ("MineableComponentsIndustrial", 20), ("MineableSilver", 15), ("MineableGold", 10), ("MineablePlasteel", 5),
        };

        public static bool FarEnough(float distance) => distance >= MinDistance;
        public static bool GoodSpot(float distance) => distance >= MinDistance && distance <= NearEnough;
        /// <summary>In der Mitte brennt es sicher, außen seltener.</summary>
        public static double FireChance(float distance) => Math.Max(0, Math.Min(1, 1.1 - distance / 8.0));

        public static string Ore(Random rng)
        {
            int r = rng.Next(Ores.Sum(o => o.weight));
            foreach (var (def, weight) in Ores) { if (r < weight) return def; r -= weight; }
            return Ores[0].def;
        }

        public const string LetterTitle = "Flammender Komet!";
        public const string LetterText = "Ein brennender Brocken rast auf die Karte zu! Der Chat hat ihn bestellt, gleich schlägt er ein und legt Feuer. "
            + "Bleibt von der markierten Stelle weg und haltet die Löscher bereit. Mit etwas Glück bleibt danach Erz liegen.";
    }

    /// <summary>
    /// Polizei-Razzia: Ein Einsatzwagen hält am Kartenrand, die Beamten stecken Drogen ein und fahren wieder. Sie kämpfen nur, wenn die Kolonie
    /// sie angreift. Bier und Arznei bleiben da.
    /// </summary>
    public static class PoliceRules
    {
        public const int MinOfficers = 3, MaxOfficers = 5;
        /// <summary>So lange rollt der Wagen herein bzw. hinaus, sucht die Polizei höchstens und wartet der Wagen auf Nachzügler (Ticks).</summary>
        public const int DriveTicks = 180, SearchTicks = 10000, LookAroundTicks = 2500, ReturnTicks = 7500;

        public static int Officers(int colonists) => Math.Max(MinOfficers, Math.Min(MaxOfficers, 2 + colonists / 4));

        /// <summary>Höchstens die Hälfte des Bestands, aufgerundet: schmerzt, ruiniert aber niemanden.</summary>
        public static int Cap(int stock) => stock <= 0 ? 0 : (stock + 1) / 2;

        /// <summary>So viel nimmt jeder je Griff, damit alle mit anpacken und nicht einer allein sammelt.</summary>
        public static int Share(int cap, int officers) => officers <= 0 ? cap : Math.Max(1, (cap + officers - 1) / officers);

        /// <summary>Genuss- und harte Drogen; nicht Arznei (Penoxycylin, Luciferium), nichts mit Alkohol.</summary>
        public static bool Seizes(string drugCategory, bool alcohol) => !alcohol && (drugCategory == "Social" || drugCategory == "Hard");

        /// <summary>Abwechselnd Pistole und Schlagstock; der Erste hat die Pistole.</summary>
        public static string Weapon(int index) => index % 2 == 0 ? "Gun_Autopistol" : "MeleeWeapon_Club";

        /// <summary>Blaulicht: −1 links, 1 rechts, 0 aus. Zweimal je Sekunde, nicht schneller: Der Stream soll niemandem schaden, der auf Blitze empfindlich reagiert.</summary>
        public static int Light(double seconds)
        {
            double t = seconds - Math.Floor(seconds);
            return t < 0.25 ? -1 : t >= 0.5 && t < 0.75 ? 1 : 0;
        }

        /// <summary>Anteil der Strecke, 0 = Kartenrand, 1 = am Halteplatz; bremst weich ab.</summary>
        public static float Driven(int ticks)
        {
            float t = Math.Max(0f, Math.Min(1f, ticks / (float)DriveTicks));
            return 1f - (1f - t) * (1f - t);
        }

        public const string LetterTitle = "Polizei-Razzia!";
        public static string LetterText(int officers) => "Tatütata! Der Chat hat die Polizei gerufen: " + officers + " Beamte suchen bei euch nach Drogen und nehmen mit, was sie tragen dürfen. "
            + "Bier und Arznei interessieren sie nicht.\n\nSie tun niemandem etwas, solange ihr sie nicht angreift.";

        public const string FightTitle = "Widerstand gegen die Polizei!";
        public const string FightText = "Ihr habt die Polizei angegriffen. Jetzt ist Schluss mit freundlich: Die Beamten wehren sich.";

        public static string Result(IEnumerable<KeyValuePair<string, int>> seized)
        {
            var list = (seized ?? Enumerable.Empty<KeyValuePair<string, int>>()).Where(x => x.Value > 0).OrderByDescending(x => x.Value).ToList();
            return list.Count == 0 ? "Die Polizei hat nichts gefunden und zieht enttäuscht ab."
                : "Die Polizei hat beschlagnahmt: " + string.Join(", ", list.Select(x => x.Value + "× " + x.Key)) + ".";
        }
    }
}