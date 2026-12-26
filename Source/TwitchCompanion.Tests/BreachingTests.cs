// SPDX-License-Identifier: AGPL-3.0-or-later
using System.Collections.Generic;
using TwitchCompanion.RimWorld.Core;
using Xunit;

namespace TwitchCompanion.RimWorld.Tests
{
    /// <summary>Durchbruch der Diebe, Tierschützer und Entführer (#81).</summary>
    public class BreachingTests
    {
        private sealed class Tier
        {
            public string Name; public float Size; public bool Frei;
        }

        private static readonly Tier Kueken = new Tier { Name = "Küken im Stall", Size = 0.1f }, Kueken2 = new Tier { Name = "Küken 2 im Stall", Size = 0.1f };
        private static readonly Tier Schaf = new Tier { Name = "Schaf im Gehege", Size = 0.75f, Frei = true }, Pferd = new Tier { Name = "Pferd im Gehege", Size = 2.4f, Frei = true };

        private static Tier Pick(Tier current, params Tier[] all) => Breaching.Animal(all, current, t => t.Frei, t => t.Size);

        [Fact]
        public void ErreichbaresTierVorEingesperrtem()
        {
            Assert.Same(Schaf, Pick(null, Kueken, Pferd, Schaf));
            Assert.Same(Schaf, Pick(Kueken, Kueken, Pferd, Schaf)); // auch nachträglich, wenn das Gehege aufgeht
        }

        [Fact]
        public void BleibtBeimEinmalGewaehlten()
        {
            Assert.Same(Pferd, Pick(Pferd, Kueken, Schaf, Pferd));     // erreichbar: kein Wechsel
            Assert.Same(Kueken2, Pick(Kueken2, Kueken, Kueken2));      // nur Eingesperrte: nicht hin und her
        }

        [Fact]
        public void EingesperrtesNurWennEsKeinAnderesGibt()
        {
            Assert.Same(Kueken, Pick(null, Kueken));
            Assert.Same(Kueken, Pick(Schaf, Kueken)); // das Schaf ist nicht mehr da
            Assert.Null(Pick(Schaf));
        }

        [Theory]
        [InlineData(3, 0, true)]
        [InlineData(3, 1, true)]
        [InlineData(3, 2, false)]
        [InlineData(4, 2, false)]
        [InlineData(1, 0, true)]
        [InlineData(1, 1, false)]
        public void KeinDurchbruchNachHohenVerlusten(int initial, int fallen, bool expected) => Assert.Equal(expected, Breaching.May(initial, fallen));
    }
}