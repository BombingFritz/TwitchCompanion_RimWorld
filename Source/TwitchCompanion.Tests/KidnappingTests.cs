// SPDX-License-Identifier: AGPL-3.0-or-later
using System;
using System.Linq;
using TwitchCompanion.RimWorld.Core;
using Xunit;

namespace TwitchCompanion.RimWorld.Tests
{
    /// <summary>Ziele der Trupps, Entführung und Lösegeld (Nutzer, 12.12.2026).</summary>
    public class KidnappingTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 12, 12, 21, 0, 0, DateTimeKind.Utc);

        [Theory]
        [InlineData(DulliVariant.Nackidei, RaidMotive.Kidnap)]
        [InlineData(DulliVariant.Genies, RaidMotive.Kidnap)]
        [InlineData(DulliVariant.Tattergreise, RaidMotive.Steal)]
        [InlineData(DulliVariant.Weihnachtsmarkt, RaidMotive.Steal)]
        [InlineData(DulliVariant.Kegelclub, RaidMotive.Steal)]
        [InlineData(DulliVariant.Wichtel, RaidMotive.Steal)]
        [InlineData(DulliVariant.Tierschutz, RaidMotive.StealAnimal)]
        public void MotivJeTrupp(DulliVariant v, RaidMotive expected) => Assert.Equal(expected, Kidnapping.MotiveOf(v));

        [Theory]
        [InlineData(1, 1)]
        [InlineData(5, 1)]
        [InlineData(6, 2)]
        [InlineData(15, 2)]
        public void OpferNachGroesse(int attackers, int expected) => Assert.Equal(expected, Kidnapping.VictimTarget(attackers));

        [Theory]
        [InlineData(0, 1, 5, 5, false)]   // niemand am Boden
        [InlineData(1, 1, 5, 5, true)]    // Ziel erreicht
        [InlineData(1, 2, 6, 6, false)]   // will zwei, noch stark
        [InlineData(1, 2, 3, 6, true)]    // Hälfte verloren: nimmt, was da ist
        [InlineData(2, 2, 6, 6, true)]
        [InlineData(1, 1, 0, 5, false)]   // keiner steht mehr
        public void WannEntfuehrtWird(int downed, int target, int standing, int initial, bool expected) =>
            Assert.Equal(expected, Kidnapping.ShouldGrab(downed, target, standing, initial));

        [Theory]
        [InlineData(0f, 300)]
        [InlineData(500f, 300)]
        [InlineData(1500f, 600)]
        [InlineData(2210f, 900)]
        [InlineData(10000f, 1200)]
        public void LoesegeldNachWert(float value, int expected) => Assert.Equal(expected, Kidnapping.RansomFor(value));

        [Fact]
        public void NamenszusatzNachGeschlecht()
        {
            Assert.Equal("Der entführte Bob", Kidnapping.KidnappedName("Bob", false));
            Assert.Equal("Die entführte Kiwi", Kidnapping.KidnappedName(" Kiwi ", true));
        }

        [Theory]
        [InlineData("!lösegeld 50", 50)]
        [InlineData("!loesegeld   120 danke", 120)]
        [InlineData("!lösegeld", null)]
        [InlineData("!lösegeld -5", null)]
        [InlineData("!lösegeld viel", null)]
        public void BetragAusDemBefehl(string text, int? expected) => Assert.Equal(expected, Kidnapping.ParseAmount(text));

        [Fact]
        public void SammlungNimmtNieMehrAlsFehlt()
        {
            var c = new RansomCollection(300, T0, Kidnapping.RansomWindow);
            Assert.Equal(100, c.Needed(100));
            c.Add("1", "anna", 100);
            c.Add("2", "bert", 150);
            Assert.Equal(50, c.Missing);
            Assert.Equal(50, c.Needed(500));
            c.Add("1", "anna", 50);
            Assert.True(c.Complete);
            Assert.Equal(0, c.Needed(10));
            Assert.Equal(2, c.Contributors);
            Assert.False(c.Expired(T0.AddHours(1))); // fertig läuft nicht ab
        }

        [Fact]
        public void StreamerKannVorzeitigAbschliessen()
        {
            Assert.Contains("600 Pfennig Lösegeld zusammengelegt (3 Spender). Bob ist wieder da.", Kidnapping.ReleasedLetter("Bob", 600, 600, 3));
            Assert.Contains("200 von 600 Pfennig", Kidnapping.ReleasedLetter("Bob", 600, 200, 2));
            Assert.StartsWith("Die Entführer haben das Lösegeld erlassen.", Kidnapping.ReleasedLetter("Bob", 600, 0, 0));
            var c = new RansomCollection(600, T0, Kidnapping.RansomWindow);
            c.Add("1", "a", 150);
            Assert.Equal("150 von 600 Pfennig, noch 8 min", Kidnapping.CollectionStatus(c, T0.AddMinutes(2.5)));
            Assert.Equal("150 von 600 Pfennig, noch 0 min", Kidnapping.CollectionStatus(c, T0.AddHours(1)));
        }

        [Fact]
        public void FristUndRueckzahlung()
        {
            var c = new RansomCollection(600, T0, Kidnapping.RansomWindow);
            c.Add("1", "anna", 100);
            c.Add(null, "gast", 30);
            c.Add("1", "anna", 20);
            Assert.False(c.Expired(T0.AddMinutes(9)));
            Assert.True(c.Expired(T0.AddMinutes(10)));
            var refunds = c.Refunds().OrderBy(r => r.login).ToList();
            Assert.Equal(("1", "anna", 120), refunds[0]);
            Assert.Equal(("gast", "gast", 30), refunds[1]);
        }

        [Theory]
        [InlineData(KidnapSource.Nackidei, "Luft und Liebe")]
        [InlineData(KidnapSource.Genies, "Forschungsprojekt")]
        [InlineData(KidnapSource.TwitchRaid, "Lösegeld")]
        [InlineData(KidnapSource.Other, "Lösegeld")]
        public void BriefPasstZumTrupp(KidnapSource source, string expected)
        {
            string text = Kidnapping.RansomLetter(source, "Bob", false, 600, "SpargelKanal");
            Assert.Contains(expected, text);
            Assert.Contains("600 Pfennig", text);
            Assert.Contains("$lösegeld", text);
        }

        [Fact]
        public void FolgenJeTrupp()
        {
            Assert.Equal("Nudist", Kidnapping.AfterEffect(KidnapSource.Nackidei).defName);
            Assert.Equal("TooSmart", Kidnapping.AfterEffect(KidnapSource.Genies).defName);
            Assert.InRange(Kidnapping.AfterEffectChance, 0.1, 0.5);
        }

        [Fact]
        public void NudistenGebenManchmalSpaeterZurueck()
        {
            Assert.Equal(0.5, Kidnapping.LateReturnChance);
            Assert.True(Kidnapping.LateReturnMinDays >= 1 && Kidnapping.LateReturnMaxDays >= Kidnapping.LateReturnMinDays);
            Assert.Contains("an allen Stellen waschen", Kidnapping.LateReturnLetter("Bob", false));
            Assert.Contains("Er könnte", Kidnapping.LateReturnLetter("Bob", false));
            Assert.Contains("Sie könnte", Kidnapping.LateReturnLetter("Kiwi", true));
        }
    }
}
