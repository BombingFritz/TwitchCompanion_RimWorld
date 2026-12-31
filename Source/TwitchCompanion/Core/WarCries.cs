// SPDX-License-Identifier: AGPL-3.0-or-later
// Twitch Companion for RimWorld – Kriegsschrei (Nutzer, 17.12.2026; #68): $Grrr lässt die eigene Figur hörbar schreien.
// Reine Logik ohne RimWorld.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace TwitchCompanion.RimWorld.Core
{
    public enum CryAge { Child, Adult, Old }

    public enum CryBuild { Thin, Normal, Big }

    /// <summary>Welcher Grundschrei: tief für Männer, hoch für Frauen, Kinder und Tiere (Nutzer, 30.12.2026: Männer und Frauen klangen fast gleich).</summary>
    public enum CryVoice { Low, High }

    /// <summary>Merkmale einer Figur, die ihre Stimme prägen.</summary>
    public struct CryTraits
    {
        public bool Female;
        public CryAge Age;
        public CryBuild Build;
        /// <summary>Weichei: leiser.</summary>
        public bool Meek;
        /// <summary>Psychopath, blutrünstig oder Schläger: lauter.</summary>
        public bool Fierce;
        /// <summary>Tier, also ein Killerkaninchen: sehr hoch.</summary>
        public bool Animal;
    }

    /// <summary>
    /// Kriegsschrei. Zwei Grundschreie, einer tief, einer hoch, werden je Figur in Tonhöhe und Lautstärke verändert (Nutzer, 17. und
    /// 30.12.2026). Höher heißt im Spiel zugleich schneller. Wartezeit und Lautstärke vom Nutzer, Preis und Stimmfaktoren von Claude.
    /// </summary>
    public static class WarCries
    {
        public const string DisplayName = "Kriegsschrei";
        public const int DefaultPrice = 50;
        /// <summary>Wartezeit je Zuschauer in Minuten (Nutzer, 30.12.2026).</summary>
        public const int DefaultCooldownMinutes = 10;
        /// <summary>Vorgabe des Lautstärkereglers (Nutzer, 30.12.2026: 20 bis 30 % passen).</summary>
        public const float DefaultVolume = 0.25f;
        /// <summary>Mindestabstand zwischen zwei Schreien verschiedener Zuschauer, damit sie sich nicht überlagern.</summary>
        public const int GapSeconds = 5;

        /// <summary>So lange wirkt der Schrei (Nutzer, 31.12.2026), in Sekunden bei einfachem Spieltempo; 0 schaltet die Wirkung ab.</summary>
        public const int DefaultBoostSeconds = 30;
        /// <summary>Spanne der eigenen Stimme: So viel höher oder tiefer kann eine Figur dauerhaft klingen (Nutzer, 31.12.2026: alle klangen gleich).</summary>
        public const float PersonSpread = 1.22f;

        public const float MinPitch = 0.6f, MaxPitch = 2.2f, MinVolume = 0.3f, MaxVolume = 1.7f;

        private static readonly Regex Growl = new Regex("^g+r{2,}[gh]*$", RegexOptions.CultureInvariant);
        private static readonly string[] Names = { "kriegsschrei", "kriegschrei" };

        /// <summary><c>$Grrr</c> mit beliebig vielen „r“ (ab zwei), auch mit Ausrufezeichen, oder <c>$Kriegsschrei</c>.</summary>
        public static bool IsPurchase(string text, string prefix = "!", string buyPrefix = "$")
        {
            string item = SpecialPurchase.Item(text, out _, prefix, buyPrefix)?.TrimEnd('!', '.', '?', '…');
            return !string.IsNullOrEmpty(item) && (Growl.IsMatch(item) || Names.Contains(item));
        }

        public static CryVoice Voice(CryTraits t) => t.Animal || t.Female || t.Age == CryAge.Child ? CryVoice.High : CryVoice.Low;

        /// <summary>So viel höher als die Aufnahme ist der Grundschrei in der Tondatei selbst.</summary>
        public static float BasePitch(CryVoice voice) => voice == CryVoice.High ? 3.01f : 1.82f; // darin 40 % schneller abgespielt (Nutzer, 30.12.2026)

        /// <summary>Eigene Stimme einer Figur von −1 (tief) bis 1 (hoch); dieselbe Nummer ergibt immer dieselbe Stimme.</summary>
        public static float Person(int id) => unchecked((uint)id * 2654435761u) / (float)uint.MaxValue * 2f - 1f;

        /// <summary>
        /// Stärke der Wirkung: Blutrünstige und Raufbolde anderthalbfach, Weicheier halb (Nutzer, 31.12.2026). Zugleich der Schweregrad des
        /// Zustands <c>TC_WarCry</c>, dessen Stufen die Werte enthalten.
        /// </summary>
        public static float Boost(CryTraits t) => t.Fierce == t.Meek ? 1f : t.Fierce ? 1.5f : 0.5f;

        /// <summary>
        /// Tonhöhe als Faktor auf den Grundschrei aus <see cref="Voice"/>; <paramref name="luck"/> von −1 bis 1 ergibt ±5 %,
        /// <paramref name="person"/> (<see cref="Person"/>) bis zu <see cref="PersonSpread"/>.
        /// </summary>
        public static float Pitch(CryTraits t, float luck, float person = 0f)
        {
            float p = 1f;
            if (t.Animal) p = 1.5f;
            else
            {
                if (t.Age == CryAge.Child) p *= 1.2f;
                else if (t.Age == CryAge.Old) p *= 0.92f;
                if (t.Build == CryBuild.Big) p *= 0.85f;
                else if (t.Build == CryBuild.Thin) p *= 1.12f;
            }
            p *= (float)Math.Pow(PersonSpread, Clamp(person, -1f, 1f));
            return Clamp(p * (1f + 0.05f * Clamp(luck, -1f, 1f)), MinPitch, MaxPitch);
        }

        /// <summary>Lautstärke als Faktor; <paramref name="luck"/> von −1 bis 1 ergibt ±10 %.</summary>
        public static float Volume(CryTraits t, float luck)
        {
            float v = 1f;
            if (t.Age == CryAge.Old) v *= 0.8f;
            if (t.Build == CryBuild.Big) v *= 1.2f;
            if (t.Meek) v *= 0.6f;
            if (t.Fierce) v *= 1.25f;
            return Clamp(v * (1f + 0.1f * Clamp(luck, -1f, 1f)), MinVolume, MaxVolume);
        }

        /// <summary>Text der Sprechblase: je lauter, desto größer.</summary>
        public static string Bubble(float volume) => volume < 0.75f ? "grrr…" : volume > 1.15f ? "GRRRAAAH!" : "Grrraaah!";

        /// <summary>Restzeit lesbar: unter einer Minute in Sekunden, sonst aufgerundete Minuten.</summary>
        public static string Wait(TimeSpan left) =>
            left.TotalSeconds < 60 ? Math.Max(1, (int)Math.Ceiling(left.TotalSeconds)) + " s" : (int)Math.Ceiling(left.TotalMinutes) + " min";

        private static float Clamp(float v, float min, float max) => v < min ? min : v > max ? max : v;
    }

    /// <summary>Wartezeit je Zuschauer und kurzer Abstand für alle; nur im Arbeitsspeicher.</summary>
    public sealed class CryCooldown
    {
        private readonly Dictionary<string, DateTime> _last = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        private DateTime? _lastAny;

        public TimeSpan Remaining(string viewer, DateTime nowUtc, TimeSpan perViewer, TimeSpan gap)
        {
            TimeSpan own = _last.TryGetValue(viewer ?? string.Empty, out DateTime last) ? PawnGate.Remaining(last, nowUtc, perViewer) : TimeSpan.Zero;
            TimeSpan any = PawnGate.Remaining(_lastAny, nowUtc, gap);
            return own > any ? own : any;
        }

        public void Mark(string viewer, DateTime nowUtc, TimeSpan perViewer)
        {
            foreach (string old in _last.Where(e => nowUtc - e.Value > perViewer).Select(e => e.Key).ToList()) _last.Remove(old);
            _last[viewer ?? string.Empty] = nowUtc;
            _lastAny = nowUtc;
        }
    }
}