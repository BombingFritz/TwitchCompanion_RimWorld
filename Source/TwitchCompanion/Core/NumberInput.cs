// SPDX-License-Identifier: AGPL-3.0-or-later
// Twitch Companion for RimWorld – Eingabe in ein Zahlenfeld der Einstellungen.

using System.Globalization;

namespace TwitchCompanion.RimWorld.Core
{
    /// <summary>
    /// Übernimmt eine Zahl erst, wenn sie im erlaubten Bereich liegt. Das Zahlenfeld des Spiels hebt dagegen schon die erste Ziffer
    /// auf den Mindestwert an: Aus „55“ wurde bei mindestens 15 erst 15, dann 515 (Spieltest, 01.01.2027).
    /// </summary>
    public static class NumberInput
    {
        public static bool TryRead(string text, float min, float max, bool whole, out float value)
        {
            value = 0f;
            string s = text?.Trim().Replace(',', '.');
            if (string.IsNullOrEmpty(s)) return false;
            NumberStyles style = whole ? NumberStyles.None : NumberStyles.AllowDecimalPoint;
            return float.TryParse(s, style, CultureInfo.InvariantCulture, out value) && value >= min && value <= max;
        }
    }
}
