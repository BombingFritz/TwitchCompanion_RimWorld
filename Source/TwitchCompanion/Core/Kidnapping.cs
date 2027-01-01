// SPDX-License-Identifier: AGPL-3.0-or-later
// Twitch Companion for RimWorld – Ziele der Angreifer, Entführung und Lösegeld über den Chat (Nutzer, 12.12.2026).
// Reine Logik ohne RimWorld.

using System;
using System.Collections.Generic;
using System.Linq;

namespace TwitchCompanion.RimWorld.Core
{
    /// <summary>Was ein Trupp erreichen will.</summary>
    public enum RaidMotive
    {
        /// <summary>Kämpfen, wie ein normaler Raid.</summary>
        Assault,
        /// <summary>Kolonisten niederschlagen und verschleppen, dann abziehen.</summary>
        Kidnap,
        /// <summary>Vorräte stehlen und abziehen.</summary>
        Steal,
        /// <summary>Ein Tier der Kolonie „befreien“ und damit davonrennen.</summary>
        StealAnimal,
        /// <summary>Wildtiere der Karte schießen und mitnehmen; Kolonisten nur, wenn sie zu nahe kommen (#73).</summary>
        Poach,
        /// <summary>Erzadern der Karte abbauen und mit Erz abziehen (#73).</summary>
        MineOre,
        /// <summary>Chemfuel der Kolonie holen, notfalls durch die Wand; ohne Chemfuel ein Buch dalassen (#77).</summary>
        StealFuel,
    }

    /// <summary>Wer entführt hat; bestimmt Brief und Folge nach der Rückkehr.</summary>
    public enum KidnapSource { TwitchRaid, Nackidei, Genies, Other }

    public static class Kidnapping
    {
        /// <summary>Motive der Trupps (Nutzer, 12.12.2026, Vorschlag von Claude übernommen).</summary>
        public static RaidMotive MotiveOf(DulliVariant v)
        {
            switch (v)
            {
                case DulliVariant.Nackidei:
                case DulliVariant.Genies: return RaidMotive.Kidnap;
                case DulliVariant.Tierschutz: return RaidMotive.StealAnimal;
                case DulliVariant.Wilderer: return RaidMotive.Poach;
                case DulliVariant.Raubzwerge: return RaidMotive.MineOre;
                case DulliVariant.Amerikaner: return RaidMotive.StealFuel;
                default: return RaidMotive.Steal; // Tattergreise, Weihnachtsmarkt, Kegelclub, Wichtel
            }
        }

        public static KidnapSource SourceOf(DulliVariant v) =>
            v == DulliVariant.Nackidei ? KidnapSource.Nackidei : v == DulliVariant.Genies ? KidnapSource.Genies : KidnapSource.Other;

        /// <summary>Wie viele Kolonisten ein Trupp entführen will: einen, ab 6 Angreifern zwei (Nutzer, 12.12.2026).</summary>
        public static int VictimTarget(int attackers) => attackers >= 6 ? 2 : 1;

        /// <summary>
        /// Wann der Trupp vom Kämpfen zum Entführen wechselt: wenn so viele Kolonisten am Boden liegen, wie er will, oder wenn
        /// wenigstens einer am Boden liegt und der Trupp schon die Hälfte seiner Leute verloren hat.
        /// </summary>
        public static bool ShouldGrab(int downedColonists, int target, int standingAttackers, int initialAttackers)
        {
            if (downedColonists <= 0 || standingAttackers <= 0) return false;
            if (downedColonists >= Math.Max(1, target)) return true;
            return standingAttackers * 2 <= Math.Max(1, initialAttackers);
        }

        /// <summary>Wie viele Entführer jetzt noch ein Opfer holen sollen: was der Trupp will, ohne die schon Verschleppten und die, die gerade einen holen.</summary>
        public static int GrabbersNeeded(int target, int taken, int active, int downedColonists) =>
            Math.Max(0, Math.Min(Math.Max(1, target) - taken - active, downedColonists));

        /// <summary>Lösegeld in Pfennig nach dem Marktwert des Kolonisten: 40 %, auf 50 gerundet, zwischen 300 und 1200 (Nutzer: nach Wert).</summary>
        public static int RansomFor(float marketValue)
        {
            int raw = (int)Math.Round(Math.Max(0f, marketValue) * 0.4f / 50f) * 50;
            return Math.Max(300, Math.Min(1200, raw));
        }

        public static readonly TimeSpan RansomWindow = TimeSpan.FromMinutes(10);

        public const string KidnappedPrefixMale = "Der entführte ", KidnappedPrefixFemale = "Die entführte ";

        public static string KidnappedName(string name, bool female) =>
            (female ? KidnappedPrefixFemale : KidnappedPrefixMale) + (name ?? string.Empty).Trim();

        /// <summary>Spitzname ohne „Der entführte “/„Die entführte “.</summary>
        public static string WithoutPrefix(string nick)
        {
            string n = (nick ?? string.Empty).Trim();
            foreach (string p in new[] { KidnappedPrefixMale, KidnappedPrefixFemale })
                if (n.StartsWith(p, StringComparison.Ordinal)) return n.Substring(p.Length).Trim();
            return n;
        }

        /// <summary>Neuer Spitzname; ein „Der entführte “ davor bleibt stehen.</summary>
        public static string KeepPrefix(string oldNick, string newNick)
        {
            string n = (oldNick ?? string.Empty).Trim();
            foreach (string p in new[] { KidnappedPrefixMale, KidnappedPrefixFemale })
                if (n.StartsWith(p, StringComparison.Ordinal)) return p + newNick;
            return newNick;
        }

        /// <summary>Befehl <c>!lösegeld</c> (auch <c>!loesegeld</c>, <c>!losegeld</c>).</summary>
        public static readonly string[] Commands = { "lösegeld", "loesegeld", "losegeld" };

        /// <summary>Betrag aus <c>!lösegeld 50</c>; <c>null</c> ohne gültige Zahl.</summary>
        public static int? ParseAmount(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            string[] parts = text.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2) return null;
            return int.TryParse(parts[1].Trim(), out int n) && n > 0 ? n : (int?)null;
        }

        /// <summary>Ein Pronomen-Paar für die Briefe.</summary>
        public static string Him(bool female) => female ? "sie" : "ihn";
        public static string He(bool female) => female ? "sie" : "er";

        /// <summary>Lösegeldbrief je Entführer (Nutzer, 12.12.2026: Text passend zum Trupp).</summary>
        public static string RansomLetter(KidnapSource source, string name, bool female, int amount, string kidnappers)
        {
            string chat = "\n\nDer Chat kann mit $lösegeld <Betrag> zusammenlegen, " + (int)RansomWindow.TotalMinutes + " Minuten lang. Kommt nicht genug zusammen, bekommt jeder sein Geld zurück.";
            switch (source)
            {
                case KidnapSource.Nackidei:
                    return "„Wir hatten unseren Spaß mit " + name + ", aber man lebt ja nicht nur von Luft und Liebe. Wenn ihr " + Him(female)
                        + " zurückhaben wollt, gebt uns " + amount + " Pfennig. Ansonsten will " + He(female) + " ehrlich gesagt am liebsten hier bleiben.“" + chat;
                case KidnapSource.Genies:
                    return "„Unser Forschungsprojekt mit " + name + " ist abgeschlossen. Die Ergebnisse waren … ernüchternd. Gegen " + amount
                        + " Pfennig Aufwandsentschädigung schicken wir " + Him(female) + " zurück. Andernfalls behalten wir " + Him(female) + " als Laborassistenz.“" + chat;
                case KidnapSource.TwitchRaid:
                    return "Die Raider" + (string.IsNullOrEmpty(kidnappers) ? string.Empty : " von " + kidnappers) + " haben " + name + " verschleppt und verlangen "
                        + amount + " Pfennig Lösegeld. Zahlt – oder " + name + " bleibt bei ihnen." + chat;
                default:
                    return name + " wurde entführt. Die Entführer verlangen " + amount + " Pfennig Lösegeld." + chat;
            }
        }

        /// <summary>Brief zur Rückkehr. Hat der Streamer die Sammlung vorzeitig abgeschlossen, fehlt noch etwas.</summary>
        public static string ReleasedLetter(string name, int amount, int paid, int contributors) =>
            (paid >= amount ? "Der Chat hat " + amount + " Pfennig Lösegeld zusammengelegt (" + contributors + " Spender)."
                : paid > 0 ? "Der Chat hat " + paid + " von " + amount + " Pfennig Lösegeld zusammengelegt (" + contributors + " Spender), den Rest haben die Entführer erlassen."
                : "Die Entführer haben das Lösegeld erlassen.")
            + " " + name + " ist wieder da.";

        /// <summary>Stand einer Sammlung für die Einstellungen.</summary>
        public static string CollectionStatus(RansomCollection c, DateTime nowUtc) =>
            c.Paid + " von " + c.Amount + " Pfennig, noch " + Math.Max(0, (int)Math.Ceiling((c.DeadlineUtc - nowUtc).TotalMinutes)) + " min";

        /// <summary>Wie gut die Entführer die Wunden versorgen (0 bis 1): mäßig, aber die Blutung steht.</summary>
        public const float TendQuality = 0.5f;

        /// <summary>Brief, wenn das Lösegeld nicht zusammenkam. <paramref name="gone"/>: nicht mehr bei den Entführern, aus welchem Grund auch immer.</summary>
        public static string FailedLetter(string name, bool dead, bool gone) =>
            (dead ? name + " hat die Entführung nicht überlebt."
                : gone ? name + " ist nicht mehr bei den Entführern."
                : "Die Frist ist um: " + name + " bleibt bei den Entführern.")
            + " Wer etwas gegeben hat, bekommt es zurück.";

        /// <summary>Nackideis geben einen nicht ausgelösten Kolonisten mit 50 % nach 2 bis 4 Spieltagen doch zurück (Nutzer, 13.12.2026).</summary>
        public const double LateReturnChance = 0.5;
        public const int LateReturnMinDays = 2, LateReturnMaxDays = 4;

        public static string LateReturnLetter(string name, bool female) =>
            "Die Nackideis bringen " + name + " zurück, ganz ohne Lösegeld. Ihre Begründung: „Auch wir Nudisten haben Ansprüche. "
            + (female ? "Sie" : "Er") + " könnte sich wenigstens einmal in der Woche an allen Stellen waschen.“";

        /// <summary>Folge nach der Rückkehr: mit 35 % eine passende schlechte Eigenschaft (Nutzer, 12.12.2026). <c>null</c> = keine.</summary>
        public const double AfterEffectChance = 0.35;

        /// <summary>Art der Folge: Eigenschaft (TraitDef und Grad) oder Zustand (HediffDef).</summary>
        public static (string defName, int degree, bool isHediff) AfterEffect(KidnapSource source)
        {
            switch (source)
            {
                case KidnapSource.Nackidei: return ("Nudist", 0, false);
                case KidnapSource.Genies: return ("TooSmart", 0, false);
                case KidnapSource.TwitchRaid: return ("Nerves", -1, false);   // nervös
                default: return ("Nerves", -1, false);
            }
        }
    }

    /// <summary>Beute der stehlenden Trupps. Das Spiel selbst sucht nur wenige Felder um den Dieb herum (Spieltest vom 19.12.2026).</summary>
    public static class Loot
    {
        /// <summary>Wie viele Stück eines Stapels ein Dieb tragen kann, mindestens eins.</summary>
        public static int Count(int stackCount, float carryingCapacity, float volumePerUnit)
        {
            if (stackCount <= 1) return 1;
            if (volumePerUnit <= 0f) return stackCount;
            return Math.Max(1, Math.Min(stackCount, (int)(Math.Max(0f, carryingCapacity) / volumePerUnit)));
        }

        /// <summary>Beute nach Wert, das Wertvollste zuerst; Wertloses fällt weg.</summary>
        public static List<T> Order<T>(IEnumerable<T> items, Func<T, float> value) =>
            items.Select(i => new KeyValuePair<T, float>(i, value(i))).Where(p => p.Value > 0f).OrderByDescending(p => p.Value).Select(p => p.Key).ToList();
    }

    /// <summary>Eine laufende Lösegeld-Sammlung im Chat.</summary>
    public sealed class RansomCollection
    {
        public readonly int Amount;
        public readonly DateTime DeadlineUtc;
        private readonly Dictionary<string, (string login, int coins)> _paid = new Dictionary<string, (string, int)>();

        public RansomCollection(int amount, DateTime nowUtc, TimeSpan window)
        {
            Amount = Math.Max(1, amount);
            DeadlineUtc = nowUtc + window;
        }

        public int Paid => _paid.Values.Sum(v => v.coins);
        public int Missing => Math.Max(0, Amount - Paid);
        public bool Complete => Paid >= Amount;
        public bool Expired(DateTime nowUtc) => !Complete && nowUtc >= DeadlineUtc;
        public int Contributors => _paid.Count;

        /// <summary>Wie viel von <paramref name="offered"/> tatsächlich gebraucht wird (nie mehr als fehlt).</summary>
        public int Needed(int offered) => Math.Max(0, Math.Min(offered, Missing));

        public void Add(string userId, string login, int coins)
        {
            if (coins <= 0) return;
            string key = string.IsNullOrEmpty(userId) ? login : userId;
            _paid[key] = _paid.TryGetValue(key, out var v) ? (login, v.coins + coins) : (login, coins);
        }

        /// <summary>Rückzahlungen, wenn das Lösegeld nicht zusammenkommt: je Zuschauer (ID, Login, Pfennig).</summary>
        public List<(string userId, string login, int coins)> Refunds() => _paid.Select(p => (p.Key, p.Value.login, p.Value.coins)).ToList();
    }
}
