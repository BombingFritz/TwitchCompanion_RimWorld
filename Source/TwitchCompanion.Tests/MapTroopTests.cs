// SPDX-License-Identifier: AGPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using TwitchCompanion.RimWorld.Core;
using Xunit;

namespace TwitchCompanion.RimWorld.Tests
{
    /// <summary>Wilderer und Raubzwerge (#73).</summary>
    public class MapTroopTests
    {
        // ── Erzadern ──

        [Fact]
        public void BeruehrendeFelderEinerSorteSindEineAder()
        {
            var cells = new[]
            {
                new OreCell(1, 1, "Steel"), new OreCell(2, 1, "Steel"), new OreCell(3, 2, "Steel"), // über Eck
                new OreCell(4, 3, "Gold"),                                                         // berührt, andere Sorte
                new OreCell(9, 9, "Steel"),                                                        // weit weg
                new OreCell(1, 1, "Steel"),                                                        // doppelt gemeldet
            };
            List<OreVein> veins = OreVeins.Group(cells);
            Assert.Equal(new[] { 1, 1, 3 }, veins.Select(v => v.Cells.Count).OrderBy(n => n));
            Assert.Equal(5, veins.Sum(v => v.Cells.Count));
            Assert.Equal("Gold", veins.Single(v => v.Cells[0].X == 4).Ore);
            Assert.Empty(OreVeins.Group(null));
        }

        [Fact]
        public void WertvollstesVorkommenFuerDieBande()
        {
            OreVein Vein(string ore, int cells) => new OreVein { Ore = ore, Cells = Enumerable.Range(0, cells).Select(i => new OreCell(i, 0, ore)).ToList() };
            float Value(string ore) => ore == "Gold" ? 400f : ore == "Steel" ? 76f : 0f;
            var veins = new[] { Vein("Steel", 60), Vein("Gold", 3), Vein("Steel", 5), Vein("Wertlos", 50) };
            Assert.Equal("Gold", OreVeins.Best(veins, Value, 5).Ore); // die riesige Stahlader schlägt das Gold nicht
            Assert.Equal(60, OreVeins.Best(new[] { veins[2], veins[0] }, Value, 10).Cells.Count); // sonst das, an dem alle genug finden
            Assert.Null(OreVeins.Best(new[] { veins[3] }, Value, 5));
        }

        [Fact]
        public void JederZwergBautEinBisZweiFelderAb()
        {
            var rng = new Random(1);
            Assert.Equal(new[] { 1, 2 }, Enumerable.Range(0, 200).Select(_ => OreVeins.Fields(rng)).Distinct().OrderBy(n => n));
        }

        // ── Gemeinsame Jagd ──

        [Theory]
        [InlineData(0, 3, 0, true)]
        [InlineData(2, 3, 2, true)]
        [InlineData(3, 3, 3, false)]  // für jeden eins
        [InlineData(2, 2, 2, false)]
        [InlineData(1, 3, PoacherHunt.MaxHunts, false)] // zu viele entkommen
        public void WildererJagenBisJederEinTierHat(int bagged, int standing, int hunts, bool expected) =>
            Assert.Equal(expected, PoacherHunt.KeepHunting(bagged, standing, hunts));

        [Fact]
        public void EinerSammeltUndBleibtDabei()
        {
            var distance = new Dictionary<string, float> { ["a"] = 30f, ["b"] = 5f, ["c"] = 9f };
            Assert.Equal("b", PoacherHunt.Carrier(distance.Keys.ToList(), null, p => distance[p]));
            Assert.Equal("a", PoacherHunt.Carrier(distance.Keys.ToList(), "a", p => distance[p])); // weiter derselbe, obwohl er weiter weg ist
            Assert.Equal("b", PoacherHunt.Carrier(distance.Keys.ToList(), "tot", p => distance[p]));
            Assert.Null(PoacherHunt.Carrier(new List<string>(), "a", p => 0f));
        }

        [Fact]
        public void BeimAbzugBekommtJederHoechstensEinTier()
        {
            Dictionary<int, int> viel = PoacherHunt.Share(new[] { 0, 10, 20 }, new[] { 1, 19 }, (p, l) => Math.Abs(p - l));
            Assert.Equal(new Dictionary<int, int> { [0] = 1, [20] = 19 }, viel);
            Dictionary<int, int> wenig = PoacherHunt.Share(new[] { 0 }, new[] { 5, 3 }, (p, l) => Math.Abs(p - l));
            Assert.Equal(new Dictionary<int, int> { [0] = 3 }, wenig);
            Assert.Empty(PoacherHunt.Share(new[] { 1 }, new int[0], (p, l) => 0f));
        }

        [Theory]
        [InlineData(10f, 0f, true)]    // genau dazwischen
        [InlineData(10f, 1f, true)]
        [InlineData(10f, 3f, false)]   // daneben
        [InlineData(2f, 0f, false)]    // direkt beim Schützen
        [InlineData(-8f, 0f, false)]   // hinter ihm
        [InlineData(25f, 0f, false)]   // hinter dem Ziel
        public void NiemandSchiesstDurchEinenKameraden(float x, float z, bool expected) =>
            Assert.Equal(expected, PoacherHunt.InLane(0f, 0f, 20f, 0f, x, z));

        // ── Verhalten gegenüber Kolonisten ──

        [Fact]
        public void WildererSchiessenNurAufWerZuNaheKommt()
        {
            Assert.Equal(15f, TroopTemper.PoacherRange(angry: false, alreadyShooting: false));
            Assert.Equal(18f, TroopTemper.PoacherRange(angry: false, alreadyShooting: true)); // Rückzug beendet es
            Assert.True(TroopTemper.PoacherRange(angry: true, alreadyShooting: false) > 40f);  // wer schießt, wird bekämpft
        }

        [Fact]
        public void GereiztNurKurzNachEinemTreffer()
        {
            Assert.False(TroopTemper.Angry(-99999, 500));
            Assert.False(TroopTemper.Angry(0, 100));
            Assert.True(TroopTemper.Angry(400, 500));
            Assert.False(TroopTemper.Angry(400, 701));
            Assert.True(TroopTemper.DwarfRange(true) > TroopTemper.DwarfRange(false));
        }

        [Theory]
        [InlineData(3, 3, true, false)]
        [InlineData(3, 2, true, true)]    // Zwerge fliehen früh
        [InlineData(6, 5, true, false)]
        [InlineData(6, 4, true, true)]
        [InlineData(3, 2, false, false)]
        [InlineData(2, 1, false, true)]
        [InlineData(3, 1, false, true)]
        [InlineData(1, 1, true, false)]
        public void Flucht(int initial, int standing, bool dwarves, bool expected) =>
            Assert.Equal(expected, TroopTemper.ShouldFlee(initial, standing, dwarves ? RaidMotive.MineOre : RaidMotive.Poach));

        // ── Trupp ──

        [Theory]
        [InlineData(35f, 1f, 1, 2)]
        [InlineData(149f, 1f, 9, 2)]
        [InlineData(225f, 1f, 1, 3)]
        [InlineData(5000f, 3f, 20, 3)]
        [InlineData(0f, 1f, 1, 2)]
        public void WildererSindZuZweitOderZuDritt(float points, float factor, int names, int expected) =>
            Assert.Equal(expected, DulliTroop.Size(points, factor, names, DulliVariant.Wilderer));

        [Theory]
        [InlineData(35f, 1, 3)]      // auch bei kleiner Bedrohung eine Bande
        [InlineData(420f, 1, 4)]
        [InlineData(5000f, 20, 5)]
        public void RaubzwergeSindImmerEineBande(float points, int names, int expected)
        {
            Assert.Equal(expected, DulliTroop.Size(points, 1f, names, DulliVariant.Raubzwerge));
            Assert.True(DulliTroop.CombatPower(DulliVariant.Raubzwerge) > DulliTroop.CombatPower(DulliVariant.Genies));
        }

        [Fact]
        public void NurMitWildUndErz()
        {
            List<DulliVariant> none = DulliTroop.Possible(false, false, false);
            Assert.DoesNotContain(DulliVariant.Wilderer, none);
            Assert.DoesNotContain(DulliVariant.Raubzwerge, none);
            Assert.Contains(DulliVariant.Wilderer, DulliTroop.Possible(false, false, false, hasWildlife: true));
            Assert.Contains(DulliVariant.Raubzwerge, DulliTroop.Possible(false, false, false, hasOre: true));
            Assert.Equal(RaidMotive.Poach, Kidnapping.MotiveOf(DulliVariant.Wilderer));
            Assert.Equal(RaidMotive.MineOre, Kidnapping.MotiveOf(DulliVariant.Raubzwerge));
        }
    }
}
