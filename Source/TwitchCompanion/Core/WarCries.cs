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
    /// Kriegsschrei. Ein Grundschrei wird je Figur in Tonhöhe und Lautstärke verändert (Nutzer, 17.12.2026). Höher heißt im Spiel
    /// zugleich schneller. Alle Zahlen, Preis und Wartezeit sind Vorschläge von Claude.
    /// </summary>
    public static class WarCries
    {
        public const string DisplayName = "Kriegsschrei";
        public const int DefaultPrice = 50;
        /// <summary>Wartezeit je Zuschauer in Minuten.</summary>
        public const int DefaultCooldownMinutes = 5;
        /// <summary>Mindestabstand zwischen zwei Schreien verschiedener Zuschauer, damit sie sich nicht überlagern.</summary>
        public const int GapSeconds = 5;

        public const float MinPitch = 0.6f, MaxPitch = 2.2f, MinVolume = 0.3f, MaxVolume = 1.7f;

        private static readonly Regex Growl = new Regex("^g+r{2,}[gh]*$", RegexOptions.CultureInvariant);
        private static readonly string[] Names = { "kriegsschrei", "kriegschrei" };

        /// <summary><c>$Grrr</c> mit beliebig vielen „r“ (ab zwei), auch mit Ausrufezeichen, oder <c>$Kriegsschrei</c>.</summary>
        public static bool IsPurchase(string text, string prefix = "!", string buyPrefix = "$")
        {
            string item = SpecialPurchase.Item(text, out _, prefix, buyPrefix)?.TrimEnd('!', '.', '?', '…');
            return !string.IsNullOrEmpty(item) && (Growl.IsMatch(item) || Names.Contains(item));
        }

        /// <summary>Tonhöhe als Faktor; <paramref name="luck"/> von −1 bis 1 ergibt ±5 %.</summary>
        public static float Pitch(CryTraits t, float luck)
        {
            float p = 1f; // der Grundschrei ist eine tiefe Männerstimme
            if (t.Animal) p = 1.9f;
            else
            {
                if (t.Female) p *= 1.25f;
                if (t.Age == CryAge.Child) p *= 1.4f;
                else if (t.Age == CryAge.Old) p *= 0.92f;
                if (t.Build == CryBuild.Big) p *= 0.85f;
                else if (t.Build == CryBuild.Thin) p *= 1.12f;
            }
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