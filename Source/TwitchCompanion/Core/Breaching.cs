// SPDX-License-Identifier: AGPL-3.0-or-later
// Twitch Companion for RimWorld – Wer sein Ziel nicht erreicht, bricht durch Türen und Wände (Nutzer, 23.12.2026, #81). Reine Logik ohne RimWorld.

using System;
using System.Collections.Generic;
using System.Linq;

namespace TwitchCompanion.RimWorld.Core
{
    public static class Breaching
    {
        /// <summary>So lange versuchen es Diebe und Tierschützer höchstens, dann ziehen sie ab (16 Spielstunden).</summary>
        public const int GiveUpTicks = 40000;
        /// <summary>Mindestens so geübt im Bergbau sind alle Dullis; sonst bräuchten manche für eine Wand Stunden.</summary>
        public const int MinMining = 8;

        /// <summary>Hat der Trupp die Hälfte verloren, bricht er nicht weiter durch.</summary>
        public static bool May(int initial, int fallen) => fallen * 2 < Math.Max(1, initial);

        /// <summary>
        /// Welches Tier: das kleinste, das sie erreichen. Eingesperrte nur, wenn es keine anderen gibt; dann bleiben sie beim bisherigen, sonst
        /// liefen sie zwischen zwei Küken hin und her.
        /// </summary>
        public static T Animal<T>(IEnumerable<T> animals, T current, Func<T, bool> reachable, Func<T, float> size) where T : class
        {
            List<T> bySize = animals.OrderBy(size).ToList();
            if (current != null && !bySize.Contains(current)) current = null;
            if (current != null && reachable(current)) return current;
            return bySize.FirstOrDefault(reachable) ?? current ?? bySize.FirstOrDefault();
        }
    }
}