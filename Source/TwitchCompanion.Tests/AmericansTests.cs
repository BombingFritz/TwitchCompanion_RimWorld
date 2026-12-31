// SPDX-License-Identifier: AGPL-3.0-or-later
using System.Collections.Generic;
using TwitchCompanion.RimWorld.Core;
using Xunit;

namespace TwitchCompanion.RimWorld.Tests
{
    /// <summary>„Die Amerikaner kommen“ (#77).</summary>
    public class AmericansTests
    {
        [Theory]
        [InlineData(0f, 1f, 1, 2)]
        [InlineData(449f, 1f, 9, 2)]
        [InlineData(450f, 1f, 1, 3)]
        [InlineData(600f, 1f, 1, 4)]
        [InlineData(5000f, 3f, 20, 4)]
        [InlineData(600f, 0.5f, 20, 2)]
        public void ZweiBisVier(float points, float factor, int names, int expected) =>
            Assert.Equal(expected, DulliTroop.Size(points, factor, names, DulliVariant.Amerikaner));

        [Theory]
        [InlineData(0f, "Gun_PumpShotgun")]
        [InlineData(299.9f, "Gun_PumpShotgun")]
        [InlineData(300f, "Gun_AssaultRifle")]
        [InlineData(5000f, "Gun_AssaultRifle")]
        public void SturmgewehrErstAbBedrohung300(float points, string weapon) => Assert.Equal(weapon, FuelRun.Weapon(points));

        [Theory]
        [InlineData(4, 4, false)]
        [InlineData(4, 3, true)]
        [InlineData(2, 1, true)]
        public void AbzugBeimErstenVerlust(int initial, int standing, bool expected) =>
            Assert.Equal(expected, TroopTemper.ShouldFlee(initial, standing, RaidMotive.StealFuel));

        [Fact]
        public void Drei_Wilderer_haben_eine_schwere_MP()
        {
            for (int seed = 0; seed < 20; seed++)
            {
                var rng = new System.Random(seed);
                var guns = new[] { PoacherGuns.Pick(0, rng), PoacherGuns.Pick(1, rng), PoacherGuns.Pick(2, rng) };
                Assert.Equal(PoacherGuns.Close, guns[2]);
                Assert.DoesNotContain(PoacherGuns.Close, new[] { guns[0], guns[1] });
            }
        }

        [Fact]
        public void Feuerschutz_nur_gegen_Verfolger_und_so_weit_die_Waffe_reicht()
        {
            Assert.Equal(0f, TroopTemper.CoverRange(TroopTemper.PoacherNear + 1f, 45f));
            Assert.Equal(23f, TroopTemper.CoverRange(5f, 23f));
            Assert.Equal(TroopTemper.PoacherReturnFire, TroopTemper.CoverRange(5f, 60f));
        }

        [Fact]
        public void OhneChemfuelNurGegenwehr()
        {
            Assert.True(TroopTemper.PeacefulRange(angry: false) < 0f);
            Assert.Equal(TroopTemper.PoacherReturnFire, TroopTemper.PeacefulRange(angry: true));
        }

        [Fact]
        public void BesterStapelFuerDenTraeger()
        {
            var stacks = new[] { (n: 10, d: 1f), (n: 150, d: 50f), (n: 75, d: 20f), (n: 40, d: 2f) };
            List<(int n, float d)> order = FuelRun.Order(stacks, s => s.n, s => s.d, 75);
            Assert.Equal(new[] { 75, 150, 40, 10 }, order.ConvertAll(s => s.n)); // volle Last vom nächsten Stapel, 150 bringt ihm nicht mehr
        }

        [Fact]
        public void KommenImmerUndWollenChemfuel()
        {
            Assert.Contains(DulliVariant.Amerikaner, DulliTroop.Possible(false, false, false));
            Assert.Equal(RaidMotive.StealFuel, Kidnapping.MotiveOf(DulliVariant.Amerikaner));
            Assert.Contains("Chemfuel", DulliTroop.Text(DulliVariant.Amerikaner, "Anna"));
        }
    }
}