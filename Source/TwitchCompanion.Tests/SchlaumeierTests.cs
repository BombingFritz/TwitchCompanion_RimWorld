// SPDX-License-Identifier: AGPL-3.0-or-later
using System.Collections.Generic;
using TwitchCompanion.RimWorld.Core;
using Xunit;

namespace TwitchCompanion.RimWorld.Tests
{
    /// <summary>„Schlaumeier“: <c>!privat</c> nach der Übernahme einer Figur (#57).</summary>
    public class SchlaumeierTests
    {
        private static readonly string[] None = new string[0];

        [Theory]
        [InlineData("Schlaumeier", true)]
        [InlineData("schlaumeier 2", true)]
        [InlineData("Schlaumeier 17", true)]
        [InlineData("Der entführte Schlaumeier", true)]
        [InlineData("Die entführte Schlaumeier 3", true)]
        [InlineData("Schlaumeier 1", false)]
        [InlineData("Schlaumeierin", false)]
        [InlineData("Schlaumeier Max", false)]
        [InlineData("Der böse Schlaumeier", false)]
        [InlineData("", false)]
        [InlineData(null, false)]
        public void ErkenntSchlaumeier(string nick, bool expected) => Assert.Equal(expected, SchlaumeierNames.Is(nick));

        [Fact]
        public void NummernLaufenWeiter()
        {
            var used = new List<string>();
            foreach (string expected in new[] { "Schlaumeier", "Schlaumeier 2", "Schlaumeier 3" })
            {
                string n = SchlaumeierNames.Rename("anna", null, "anna", used);
                Assert.Equal(expected, n);
                used.Add(n);
            }
        }

        [Fact]
        public void DoppelteEreignisseAendernNichts()
        {
            Assert.Null(SchlaumeierNames.Rename("Schlaumeier", "Schlaumeier", "anna", new[] { "Schlaumeier" }));
            Assert.Null(SchlaumeierNames.Rename("Schlaumeier 2", null, "anna", None)); // z. B. alter Spielstand ohne Merkliste
        }

        [Fact]
        public void ErneutesPrivatGibtDenFrueherenNamenZurueck() =>
            // aus, RICS setzt den neuen Anzeigenamen, wieder an
            Assert.Equal("Schlaumeier 2", SchlaumeierNames.Rename("Anna", "Schlaumeier 2", "anna", new[] { "Schlaumeier", "Schlaumeier 2" }));

        [Fact]
        public void NameVomStreamerBleibtStehen()
        {
            Assert.Null(SchlaumeierNames.Rename("Köchin", "Schlaumeier", "anna", new[] { "Schlaumeier" }));
            Assert.Null(SchlaumeierNames.Rename("Köchin", "Schlaumeier", null, None));
        }

        [Fact]
        public void EntfuehrteBehaltenIhrenZusatz()
        {
            Assert.Equal("Schlaumeier", SchlaumeierNames.Rename("Die entführte anna", null, "anna", None));
            Assert.Equal("Die entführte Schlaumeier", Kidnapping.KeepPrefix("Die entführte anna", "Schlaumeier"));
            Assert.Equal("Der entführte Schlaumeier", Kidnapping.KeepPrefix("Der entführte bert", "Schlaumeier"));
            Assert.Equal("Schlaumeier", Kidnapping.KeepPrefix("anna", "Schlaumeier"));
            Assert.Equal("anna", Kidnapping.WithoutPrefix("Die entführte anna"));
            Assert.Equal(string.Empty, Kidnapping.WithoutPrefix(null));
        }

        [Fact]
        public void GrussNenntPrivateNichtMehr()
        {
            var senders = new List<string> { "Anna", "bert", "anna", null };
            Assert.Equal(2, SchlaumeierNames.HideSenders(senders, new HashSet<string> { "anna" }));
            Assert.Equal(new[] { "einem Schlaumeier", "bert", "einem Schlaumeier", null }, senders);
            Assert.Equal(0, SchlaumeierNames.HideSenders(senders, new HashSet<string> { "anna" }));
            Assert.Equal(0, SchlaumeierNames.HideSenders(null, new HashSet<string> { "anna" }));
        }

        [Fact]
        public void DulliZaehltWieBisher()
        {
            Assert.Equal("Dulli", DulliNames.Next(None));
            Assert.Equal("Dulli 2", DulliNames.Next(new[] { "dulli" }));
        }
    }
}
