// SPDX-License-Identifier: AGPL-3.0-or-later
using System;
using System.Linq;
using TwitchCompanion.RimWorld.Core;
using Xunit;

namespace TwitchCompanion.RimWorld.Tests
{
    /// <summary>Funde aus dem Spieltest vom 19.12.2026 (RimWorld 1.7.5041, RICS 1.58, Attrappe).</summary>
    public class SpieltestFundeTests
    {
        // ── Diebe: das Wertvollste zuerst, so viel wie sie tragen können ──

        [Fact]
        public void BeuteNachWertOhneWertloses()
        {
            var items = new[] { ("Holz", 60f), ("Dreck", 0f), ("Silber", 500f), ("Bier", 12f) };
            Assert.Equal(new[] { "Silber", "Holz", "Bier" }, Loot.Order(items, i => i.Item2).Select(i => i.Item1));
        }

        [Fact]
        public void KeineBeuteOhneSachen() => Assert.Empty(Loot.Order(new (string, float)[0], i => i.Item2));

        [Theory]
        [InlineData(500, 75f, 1f, 75)]     // mehr da, als einer tragen kann
        [InlineData(20, 75f, 1f, 20)]
        [InlineData(1, 75f, 200f, 1)]      // einzelnes schweres Stück geht immer
        [InlineData(10, 75f, 200f, 1)]
        [InlineData(10, 0f, 1f, 1)]
        [InlineData(10, 75f, 0f, 10)]      // Volumen unbekannt
        public void DiebTraegtNurWasErKann(int stack, float capacity, float volume, int expected) =>
            Assert.Equal(expected, Loot.Count(stack, capacity, volume));

        // ── Entführer: so viele losschicken, wie der Trupp noch Opfer will ──

        [Theory]
        [InlineData(1, 0, 0, 1, 1)]
        [InlineData(1, 0, 1, 1, 0)]        // einer ist schon unterwegs
        [InlineData(1, 1, 0, 2, 0)]        // Ziel erreicht
        [InlineData(2, 0, 0, 1, 1)]        // nur ein Opfer am Boden
        [InlineData(2, 1, 0, 3, 1)]
        [InlineData(2, 0, 1, 3, 1)]
        [InlineData(1, 0, 0, 0, 0)]
        public void EntfuehrerJeOpfer(int target, int taken, int active, int downed, int expected) =>
            Assert.Equal(expected, Kidnapping.GrabbersNeeded(target, taken, active, downed));

        [Fact]
        public void BriefSagtWarumDasLoesegeldHinfaelligIst()
        {
            Assert.Contains("nicht überlebt", Kidnapping.FailedLetter("Testfigur", dead: true, gone: true));
            Assert.Contains("nicht mehr bei den Entführern", Kidnapping.FailedLetter("Testfigur", dead: false, gone: true));
            Assert.Contains("Frist ist um", Kidnapping.FailedLetter("Testfigur", dead: false, gone: false));
            foreach (bool gone in new[] { true, false })
                Assert.Contains("bekommt es zurück", Kidnapping.FailedLetter("Testfigur", gone, gone));
        }

        // ── Raid unter der Mindestzahl: nur eine Meldung ──

        [Fact]
        public void VerworfenerRaidWirdNurEinmalGemeldet()
        {
            var t = new DateTime(2026, 12, 19, 0, 18, 39, DateTimeKind.Utc);
            Assert.False(RaidMinimum.IsRepeat(null, t));
            Assert.True(RaidMinimum.IsRepeat(t, t));                 // RICS ruft im selben Augenblick noch einmal auf
            Assert.False(RaidMinimum.IsRepeat(t, t.AddSeconds(5)));
            Assert.False(RaidMinimum.IsRepeat(t, t.AddMinutes(-1))); // Uhr zurückgestellt
        }

        // ── Anzeige ──

        [Fact]
        public void EinstellungenNennenDieEchteSpanne()
        {
            Assert.Equal(30f, DulliTroop.MinPower);
            Assert.Equal(100f, DulliTroop.MaxPower); // seit den Raubzwergen (#73)
        }

        [Theory]
        [InlineData(1, "1 Gemeldeter hatte keinen Platz.")]
        [InlineData(5, "5 Gemeldete hatten keinen Platz.")]
        public void KeinPlatz(int count, string expected) => Assert.Equal(expected, DulliTroop.NoRoom(count));
    }
}
