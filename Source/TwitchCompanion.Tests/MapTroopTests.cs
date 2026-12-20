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
