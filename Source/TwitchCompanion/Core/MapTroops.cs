// SPDX-License-Identifier: AGPL-3.0-or-later
// Twitch Companion for RimWorld – Trupps, die es auf die Karte statt auf die Kolonie abgesehen haben (Nutzer, 19.12.2026, #73):
// Wilderer jagen Wildtiere, Raubzwerge bauen Erzadern ab. Dazu die Amerikaner (#77), die nur Chemfuel holen. Reine Logik ohne RimWorld.

using System;
using System.Collections.Generic;
using System.Linq;

namespace TwitchCompanion.RimWorld.Core
{
    /// <summary>Wann Wilderer schießen und Raubzwerge zuschlagen (Nutzer, 19.12.2026).</summary>
    public static class TroopTemper
    {
        /// <summary>Wilderer: Kommt ihnen ein Kolonist so nahe (Felder), schießen sie.</summary>
        public const float PoacherNear = 15f;
        /// <summary>Wilderer: Zieht er sich so weit zurück, hören sie auf; etwas mehr als <see cref="PoacherNear"/>, damit es nicht flackert.</summary>
        public const float PoacherGiveUp = 18f;
        /// <summary>Wilderer: Wer auf sie schießt, wird auch aus dieser Entfernung bekämpft.</summary>
        public const float PoacherReturnFire = 45f;
        /// <summary>Raubzwerge: so nahe, dass sie zuschlagen, ohne gereizt zu sein.</summary>
        public const float DwarfNear = 3f;
        /// <summary>Raubzwerge: so weit gehen sie auf jemanden los, der sie verletzt hat.</summary>
        public const float DwarfAngry = 12f;
        /// <summary>So viele Ticks gilt ein Angreifer nach einem Treffer als gereizt (5 s bei einfacher Geschwindigkeit).</summary>
        public const int AngryTicks = 300;

        public static bool Angry(int lastHarmTick, int now) => lastHarmTick > 0 && now - lastHarmTick <= AngryTicks;

        /// <summary>Reichweite, in der ein Kolonist gerade als Gegner gilt.</summary>
        public static float PoacherRange(bool angry, bool alreadyShooting) => angry ? PoacherReturnFire : alreadyShooting ? PoacherGiveUp : PoacherNear;
        /// <summary>Amerikaner ohne Chemfuel in Sicht: nur gegen jemanden, der selbst schießt („greifen sie nicht an“).</summary>
        public static float PeacefulRange(bool angry) => angry ? PoacherReturnFire : -1f;
        public static float DwarfRange(bool angry) => angry ? DwarfAngry : DwarfNear;

        /// <summary>
        /// Feuerschutz (Nutzer, 31.12.2026): Wer seine Beute schon am Kartenrand hat, schießt auch auf Kolonisten, die einem Kameraden näher als
        /// <see cref="PoacherNear"/> kommen, so weit seine Waffe reicht. 0: kein Verfolger.
        /// </summary>
        public static float CoverRange(float distanceToComrade, float weaponRange) => distanceToComrade <= PoacherNear ? Math.Min(PoacherReturnFire, weaponRange) : 0f;

        /// <summary>
        /// Wilderer ziehen ab, wenn die Hälfte ausfällt; Raubzwerge schon nach einem Drittel („fliehen früh“), mindestens einem;
        /// Amerikaner, sobald der Erste ausfällt (#77).
        /// </summary>
        public static bool ShouldFlee(int initial, int standing, RaidMotive motive)
        {
            int lost = Math.Max(0, initial - standing);
            if (lost == 0) return false;
            return motive == RaidMotive.StealFuel || lost * (motive == RaidMotive.MineOre ? 3 : 2) >= initial;
        }
    }

    /// <summary>
    /// Wilderer jagen zusammen (Nutzer, 01.01.2027; im Test tötete ein Karibu einen, der allein jagte): Alle schießen auf dasselbe Tier, höchstens
    /// einer sammelt das Erlegte am Kartenrand, die übrigen nehmen sich das nächste vor.
    /// </summary>
    public static class PoacherHunt
    {
        /// <summary>So viele Tiere nehmen sie sich höchstens vor, auch wenn einige entkommen.</summary>
        public const int MaxHunts = 10;
        /// <summary>So oft setzen sie auf dasselbe Tier an, und so lange (Ticks) sind sie höchstens hinter ihm her.</summary>
        public const int MaxTries = 6, MaxTicksPerPrey = 10000;
        /// <summary>Ein tollwütiges Tier so nahe (Felder) geht vor.</summary>
        public const float AttackerNear = 12f;

        /// <summary>Für jeden ein Tier, mehr können sie nicht tragen.</summary>
        public static bool KeepHunting(int bagged, int standing, int hunts) => bagged < standing && hunts < MaxHunts;

        /// <summary>Wer einsammelt: weiter derselbe, sonst der Nächste.</summary>
        public static T Carrier<T>(IReadOnlyCollection<T> able, T current, Func<T, float> distance) where T : class =>
            current != null && able.Contains(current) ? current : able.OrderBy(distance).FirstOrDefault();

        /// <summary>Beute beim Abzug verteilen: jedem höchstens eine, die kürzesten Wege zuerst.</summary>
        public static Dictionary<TPawn, TLoot> Share<TPawn, TLoot>(IEnumerable<TPawn> pawns, IEnumerable<TLoot> loot, Func<TPawn, TLoot, float> distance)
        {
            var result = new Dictionary<TPawn, TLoot>();
            var taken = new HashSet<TLoot>();
            List<TLoot> all = loot.ToList();
            foreach (var x in pawns.SelectMany(p => all.Select(l => (p, l, d: distance(p, l)))).OrderBy(x => x.d).ToList())
                if (!result.ContainsKey(x.p) && taken.Add(x.l)) result[x.p] = x.l;
            return result;
        }

        /// <summary>So weit neben der Schusslinie (Felder) ist ein Kamerad sicher; direkt neben dem Schützen trifft das Spiel niemanden.</summary>
        public const float LaneWidth = 1.5f, LaneStart = 5f;

        /// <summary>Steht jemand bei (<paramref name="ox"/>, <paramref name="oz"/>) zwischen Schütze (s) und Ziel (t)?</summary>
        public static bool InLane(float sx, float sz, float tx, float tz, float ox, float oz)
        {
            float dx = tx - sx, dz = tz - sz, length = (float)Math.Sqrt(dx * dx + dz * dz);
            if (length < 0.01f) return false;
            float along = ((ox - sx) * dx + (oz - sz) * dz) / length;
            float beside = Math.Abs((ox - sx) * dz - (oz - sz) * dx) / length;
            return along >= LaneStart && along <= length + 1f && beside < LaneWidth;
        }
    }

    /// <summary>Womit Wilderer kommen.</summary>
    public static class PoacherGuns
    {
        /// <summary>Für nahe Gegner; die Gewehre sind dort zu langsam (Stream vom 30.12.2026).</summary>
        public const string Close = "Gun_HeavySMG";
        private static readonly string[] Rifles = { "Gun_SniperRifle", "Gun_AssaultRifle", "Gun_BoltActionRifle" };

        /// <summary>Waffe des <paramref name="index"/>-ten Wilderers (ab 0): Sind sie zu dritt, hat der dritte eine schwere MP (Nutzer, 31.12.2026).</summary>
        public static string Pick(int index, Random rng) => index == 2 ? Close : Rifles[rng.Next(Rifles.Length)];
    }

    /// <summary>Amerikaner (Nutzer, 19. und 20.12.2026, #77): holen nur Chemfuel, notfalls durch die Wand.</summary>
    public static class FuelRun
    {
        /// <summary>Ab dieser Bedrohung der Kolonie tragen sie Sturmgewehre, darunter Schrotflinten.</summary>
        public const float RifleThreat = 300f;
        public static string Weapon(float threatPoints) => threatPoints >= RifleThreat ? "Gun_AssaultRifle" : "Gun_PumpShotgun";

        /// <summary>Durch so viele Wände, Türen oder Felsen brechen sie höchstens.</summary>
        public const int MaxWalls = 12;

        public const string BookTitle = "Freiheit & Demokratie";
        public const string BookText = "Ein dickes Buch über Freiheit & Demokratie, mit vielen Adlern und wenig Handlung. Als Lesezeichen steckt eine Tankquittung darin.";

        /// <summary>Welcher Stapel zuerst: der, von dem der Träger am meisten mitbekommt; unter gleich guten der nächste.</summary>
        public static List<T> Order<T>(IEnumerable<T> stacks, Func<T, int> count, Func<T, float> distance, int capacity) =>
            stacks.OrderByDescending(s => Math.Min(count(s), Math.Max(1, capacity))).ThenBy(distance).ToList();
    }

    /// <summary>Ein Erzfeld der Karte.</summary>
    public struct OreCell
    {
        public int X, Z;
        /// <summary>Art des Erzes (defName des Felsens).</summary>
        public string Ore;
        public OreCell(int x, int z, string ore) { X = x; Z = z; Ore = ore; }
    }

    /// <summary>Zusammenhängende Erzfelder einer Sorte.</summary>
    public sealed class OreVein
    {
        public string Ore;
        public List<OreCell> Cells = new List<OreCell>();
    }

    public static class OreVeins
    {
        /// <summary>So viele Felder baut jeder Zwerg ab, dann zieht er ab (Nutzer, 19.12.2026: „etwa 1-2 Felder“).</summary>
        public const int MinFields = 1, MaxFields = 2;
        /// <summary>Wie viele Felder sich ein Zwerg vornimmt.</summary>
        public static int Fields(Random rng) => rng.Next(MinFields, MaxFields + 1);

        /// <summary>Fasst Felder derselben Sorte zusammen, die sich berühren, auch über Eck.</summary>
        public static List<OreVein> Group(IEnumerable<OreCell> cells)
        {
            var open = new Dictionary<(int, int), OreCell>();
            foreach (OreCell c in cells ?? Enumerable.Empty<OreCell>()) open[(c.X, c.Z)] = c;
            var veins = new List<OreVein>();
            while (open.Count > 0)
            {
                OreCell start = open.Values.First();
                open.Remove((start.X, start.Z));
                var vein = new OreVein { Ore = start.Ore };
                var todo = new Queue<OreCell>();
                todo.Enqueue(start);
                while (todo.Count > 0)
                {
                    OreCell c = todo.Dequeue();
                    vein.Cells.Add(c);
                    for (int dx = -1; dx <= 1; dx++)
                        for (int dz = -1; dz <= 1; dz++)
                            if (open.TryGetValue((c.X + dx, c.Z + dz), out OreCell n) && n.Ore == vein.Ore)
                            {
                                open.Remove((n.X, n.Z));
                                todo.Enqueue(n);
                            }
                }
                veins.Add(vein);
            }
            return veins;
        }

        /// <summary>
        /// Das wertvollste Vorkommen für eine Bande, die <paramref name="fields"/> Felder abbauen will; mehr Felder zählen nicht, sonst schlüge
        /// eine riesige Stahlader jedes Gold. <paramref name="valuePerCell"/>: Marktwert der Ausbeute eines Feldes.
        /// </summary>
        public static OreVein Best(IEnumerable<OreVein> veins, Func<string, float> valuePerCell, int fields) =>
            veins.Select(v => new KeyValuePair<OreVein, float>(v, valuePerCell(v.Ore) * Math.Min(v.Cells.Count, Math.Max(1, fields))))
                .Where(p => p.Value > 0f).OrderByDescending(p => p.Value).Select(p => p.Key).FirstOrDefault();
    }
}
