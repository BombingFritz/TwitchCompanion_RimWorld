// SPDX-License-Identifier: AGPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using TwitchCompanion.RimWorld.Core;
using Xunit;

namespace TwitchCompanion.RimWorld.Tests
{
    /// <summary>Eigene Ereignisse für die Abstimmung (Nutzer, 01.01.2027).</summary>
    public class OwnEventTests
    {
        private static List<CatalogEntry> Own => EventCatalog.Default.Where(e => e.IsOwn).ToList();

        [Fact]
        public void DreiEigeneEreignisseSindSchlechtUndPassenInDieTwitchAbstimmung()
        {
            Assert.Equal(new[] { OwnEvent.Police, OwnEvent.Comet, OwnEvent.Pack }, Own.Select(e => e.DefName));
            Assert.All(Own, e => Assert.Equal(EventKarma.Bad, e.Karma));
            Assert.All(Own, e => Assert.InRange(e.OwnLabel.Length, 1, 25)); // Twitch kürzt sonst
            Assert.Equal(EventCatalog.Default.Count, EventCatalog.Default.Select(e => e.DefName).Distinct().Count());
        }

        [Theory]
        [InlineData(1000f, 0.0, 400f)]
        [InlineData(1000f, 1.0, 1000f)]
        [InlineData(1000f, 0.5, 700f)]
        [InlineData(40f, 0.0, 35f)] // kleine Kolonie: trotzdem mindestens ein Tier
        [InlineData(1000f, 7.0, 1000f)]
        public void RudelHatZufaelligeStaerke(float threat, double roll, float expected) => Assert.Equal(expected, PackRules.Points(threat, roll), 1);

        [Fact]
        public void RudelBleibtSechsBisZehnStunden()
        {
            Assert.Equal(6 * 2500, PackRules.StayTicks(0));
            Assert.Equal(10 * 2500, PackRules.StayTicks(1));
            Assert.Equal("Das Rudel zieht in etwa 8 Stunden wieder ab.", PackRules.StayText(PackRules.StayTicks(0.5)));
        }

        [Fact]
        public void KometHaeltAbstandUndBrenntInDerMitte()
        {
            Assert.False(CometRules.FarEnough(14.9f));
            Assert.True(CometRules.GoodSpot(15f));
            Assert.True(CometRules.FarEnough(80f));
            Assert.False(CometRules.GoodSpot(80f));
            Assert.True(CometRules.FireRadius < CometRules.MinDistance);
            Assert.Equal(1, CometRules.FireChance(0));
            Assert.InRange(CometRules.FireChance(CometRules.FireRadius), 0.1, 0.5);
            Assert.Equal(0, CometRules.FireChance(20));
        }

        [Fact]
        public void KometBringtMeistStahl()
        {
            var rng = new Random(3);
            var counts = Enumerable.Range(0, 2000).Select(_ => CometRules.Ore(rng)).GroupBy(x => x).ToDictionary(g => g.Key, g => g.Count());
            Assert.Equal(5, counts.Count);
            Assert.Equal("MineableSteel", counts.OrderByDescending(x => x.Value).First().Key);
            Assert.Equal("MineablePlasteel", counts.OrderBy(x => x.Value).First().Key);
        }

        [Theory]
        [InlineData(0, 3)]
        [InlineData(4, 3)]
        [InlineData(8, 4)]
        [InlineData(13, 5)]
        [InlineData(40, 5)]
        public void DreiBisFuenfBeamte(int colonists, int expected) => Assert.Equal(expected, PoliceRules.Officers(colonists));

        [Theory]
        [InlineData(0, 0)]
        [InlineData(1, 1)]
        [InlineData(75, 38)]
        [InlineData(300, 150)]
        public void HoechstensDieHaelfteDerDrogen(int stock, int expected) => Assert.Equal(expected, PoliceRules.Cap(stock));

        [Theory]
        [InlineData(73, 3, 25)]
        [InlineData(1, 5, 1)]
        [InlineData(10, 0, 10)]
        public void AllePackenMitAn(int cap, int officers, int expected) => Assert.Equal(expected, PoliceRules.Share(cap, officers));

        [Theory]
        [InlineData("Social", false, true)]
        [InlineData("Hard", false, true)]
        [InlineData("Social", true, false)] // Bier
        [InlineData("Medical", false, false)]
        [InlineData("None", false, false)]
        public void BierUndArzneiBleibenDa(string category, bool alcohol, bool expected) => Assert.Equal(expected, PoliceRules.Seizes(category, alcohol));

        [Fact]
        public void PistoleUndSchlagstockImWechsel() =>
            Assert.Equal(new[] { "Gun_Autopistol", "MeleeWeapon_Club", "Gun_Autopistol" }, Enumerable.Range(0, 3).Select(PoliceRules.Weapon));

        [Fact]
        public void BlaulichtBlinktLangsam()
        {
            Assert.Equal(-1, PoliceRules.Light(10.1));
            Assert.Equal(0, PoliceRules.Light(10.3));
            Assert.Equal(1, PoliceRules.Light(10.6));
            Assert.Equal(0, PoliceRules.Light(10.9));
            // Höchstens drei Blitze je Sekunde gelten als unbedenklich.
            int flashes = Enumerable.Range(1, 999).Count(i => PoliceRules.Light(i / 1000.0) != 0 && PoliceRules.Light((i - 1) / 1000.0) == 0) + 1;
            Assert.InRange(flashes, 1, 3);
        }

        [Fact]
        public void WagenRolltVomRandZumHalteplatz()
        {
            Assert.Equal(0f, PoliceRules.Driven(0));
            Assert.Equal(1f, PoliceRules.Driven(PoliceRules.DriveTicks));
            Assert.Equal(1f, PoliceRules.Driven(PoliceRules.DriveTicks + 500));
            Assert.Equal(0f, PoliceRules.Driven(-5));
            Assert.True(PoliceRules.Driven(90) > PoliceRules.Driven(60));
        }

        [Fact]
        public void ErgebnisNenntDieBeute()
        {
            Assert.Equal("Die Polizei hat nichts gefunden und zieht enttäuscht ab.", PoliceRules.Result(null));
            Assert.Equal("Die Polizei hat beschlagnahmt: 40× Joint, 3× Yayo.",
                PoliceRules.Result(new Dictionary<string, int> { ["Yayo"] = 3, ["Joint"] = 40, ["Flocken"] = 0 }));
        }
    }
}