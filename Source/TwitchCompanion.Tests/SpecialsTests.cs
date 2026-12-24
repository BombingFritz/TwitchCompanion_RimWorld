// SPDX-License-Identifier: AGPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using TwitchCompanion.RimWorld.Core;
using Xunit;

namespace TwitchCompanion.RimWorld.Tests
{
    /// <summary>Gruß aus dem Chat und Dulli-Trupp (Nutzer, 12.12.2026).</summary>
    public class SpecialsTests
    {
        [Theory]
        [InlineData("$Gruß @Bob", "gruß", "@Bob")]
        [InlineData("$gruss Bob schön dich zu sehen", "gruss", "Bob schön dich zu sehen")]
        [InlineData("$ Dullitrupp", "dullitrupp", "")]
        [InlineData("!buy Dullitrupp", "dullitrupp", "")]
        [InlineData("$Killerkaninchen", "killerkaninchen", "")]
        public void KaufWirdErkannt(string text, string item, string rest)
        {
            Assert.Equal(item, SpecialPurchase.Item(text, out string r));
            Assert.Equal(rest, r);
        }

        [Theory]
        [InlineData("!bal")]
        [InlineData("Gruß an Bob")]
        [InlineData("$")]
        [InlineData("")]
        public void KeinKauf(string text) => Assert.Null(SpecialPurchase.Item(text, out _));

        [Fact]
        public void KillerkaninchenWeiterErkannt()
        {
            Assert.True(KillerRabbits.IsPurchase("$Killerkaninchen"));
            Assert.False(KillerRabbits.IsPurchase("$Dullitrupp"));
            Assert.True(SpecialPurchase.Is("$DULLITRUPP", DulliTroop.Names));
        }

        [Theory]
        [InlineData("@Bob,", "Bob")]
        [InlineData("  @Spargel_König!  hallo", "Spargel_König")]
        [InlineData("", null)]
        [InlineData("@", null)]
        public void ZielAusDemText(string rest, string expected) => Assert.Equal(expected, Greetings.Target(rest));

        [Theory]
        [InlineData("@Möhrchen", "moehrchen")]
        [InlineData("Spargel_König", "spargelkoenig")]
        [InlineData("x_Kyo-Satou", "xkyosatou")]
        public void NamenWerdenVergleichbar(string name, string expected) => Assert.Equal(expected, Greetings.Normalize(name));

        private static List<KeyValuePair<string, IEnumerable<string>>> Kolonie() => new List<KeyValuePair<string, IEnumerable<string>>>
        {
            new KeyValuePair<string, IEnumerable<string>>("p1", new[] { "Spargelkönig", "spargelkoenig42" }),
            new KeyValuePair<string, IEnumerable<string>>("p2", new[] { "Möhrchen", "moehrchen" }),
            new KeyValuePair<string, IEnumerable<string>>("p3", new[] { "FalkonHawk", "falkonhawkreal" }),
            new KeyValuePair<string, IEnumerable<string>>("p4", new[] { "Bob" }),
            new KeyValuePair<string, IEnumerable<string>>("p5", new[] { "Bobby" }),
        };

        [Theory]
        [InlineData("@Spargelkönig", "p1")]     // mit @
        [InlineData("spargelkoenig42", "p1")]   // Twitch-Name
        [InlineData("Moehrchen", "p2")]         // Umlaut ausgeschrieben
        [InlineData("Mörchen", "p2")]           // ein Buchstabe fehlt
        [InlineData("@falkonhwakreal", "p3")]   // vertauschte Buchstaben
        [InlineData("Falk", "p3")]              // eindeutiger Anfang
        [InlineData("bob", "p4")]               // genau vor Anfang
        public void NameWirdGefunden(string typed, string expected)
        {
            var m = Greetings.Find(typed, Kolonie());
            Assert.True(m.Found, typed);
            Assert.Equal(expected, m.Value);
        }

        [Fact]
        public void MehrdeutigWirdNichtGeraten()
        {
            var list = Kolonie();
            list.Add(new KeyValuePair<string, IEnumerable<string>>("p6", new[] { "Spargelkaiser" }));
            var m = Greetings.Find("Spargel", list);
            Assert.False(m.Found);
            Assert.Equal(2, m.Ambiguous.Count);
        }

        [Theory]
        [InlineData("Bo")]      // zu kurz für einen Anfang, kein Treffer
        [InlineData("Bab")]     // kurze Namen: kein Tippfehler erlaubt
        [InlineData("Zebra")]
        [InlineData("")]
        public void NichtsGefunden(string typed) => Assert.False(Greetings.Find(typed, Kolonie()).Found);

        [Fact]
        public void JederGrussVerlaengertUmEinenTagOhneGrenze()
        {
            Assert.Equal(1f, Greetings.NewDurationDays(null));
            Assert.Equal(1.5f, Greetings.NewDurationDays(0.5f));
            Assert.Equal(11f, Greetings.NewDurationDays(10f));
            Assert.Equal(1f, Greetings.NewDurationDays(-2f));
        }

        [Fact]
        public void GrussKaumKarma()
        {
            Assert.Equal(1f, KarmaRules.ViewerDelta(KarmaAction.Greeting));
            Assert.Equal(0.5f, KarmaRules.ColonyDelta(KarmaAction.Greeting));
            Assert.Equal(150, Greetings.DefaultPrice);
        }

        [Fact]
        public void DulliTruppKleinerNegativAlsKaninchen()
        {
            Assert.True(KarmaRules.ViewerDelta(KarmaAction.DulliPurchase) > KarmaRules.ViewerDelta(KarmaAction.RabbitPurchase));
            Assert.True(KarmaRules.ViewerDelta(KarmaAction.DulliJoin) > KarmaRules.ViewerDelta(KarmaAction.RabbitJoin));
            Assert.Equal(-5f, KarmaRules.ColonyDelta(KarmaAction.DulliPurchase, 5));
            Assert.Equal(0f, KarmaRules.ColonyDelta(KarmaAction.DulliPurchase, 0));
            Assert.True(DulliTroop.DefaultPriceShare > 0.5f); // etwas teurer als das Killerkaninchen
        }

        [Fact]
        public void VariantenNachJahreszeitUndDlc()
        {
            Assert.Equal(new[] { DulliVariant.Nackidei, DulliVariant.Tattergreise, DulliVariant.Kegelclub, DulliVariant.Amerikaner }, DulliTroop.Possible(false, false, false));
            Assert.Equal(new[] { DulliVariant.Nackidei, DulliVariant.Tattergreise, DulliVariant.Weihnachtsmarkt, DulliVariant.Genies, DulliVariant.Wichtel, DulliVariant.Amerikaner },
                DulliTroop.Possible(true, true, true));
            Assert.DoesNotContain(DulliVariant.Wichtel, DulliTroop.Possible(true, false, true));
            Assert.DoesNotContain(DulliVariant.Weihnachtsmarkt, DulliTroop.Possible(false, true, true));
            var seen = new HashSet<DulliVariant>();
            var rng = new Random(1);
            for (int i = 0; i < 300; i++) seen.Add(DulliTroop.Pick(true, true, true, true, rng));
            Assert.Equal(7, seen.Count);
            Assert.DoesNotContain(DulliVariant.Tierschutz, DulliTroop.Possible(true, true, true, hasAnimals: false));
        }

        [Theory]
        [InlineData(266f, 1f, 1, DulliVariant.Nackidei, 3)]      // Bedrohung wie im Stream: Trupp mindestens 3
        [InlineData(266f, 1f, 20, DulliVariant.Nackidei, 4)]     // Bedrohung begrenzt (266 / 55)
        [InlineData(266f, 1f, 20, DulliVariant.Tattergreise, 5)] // langsam, daher einer mehr
        [InlineData(266f, 1f, 20, DulliVariant.Kegelclub, 3)]    // seit 24.12.2026 kräftig und im Rausch (266 / 75)
        [InlineData(266f, 1f, 20, DulliVariant.Genies, 3)]       // bewaffnet, daher am wenigsten
        [InlineData(266f, 0.5f, 20, DulliVariant.Nackidei, 2)]   // Stärke-Faktor halbiert
        [InlineData(50f, 1f, 4, DulliVariant.Nackidei, 1)]       // trägt nur einen
        [InlineData(0f, 1f, 4, DulliVariant.Genies, 1)]          // mindestens einer
        public void GroesseDesTrupps(float points, float factor, int names, DulliVariant variant, int expected) =>
            Assert.Equal(expected, DulliTroop.Size(points, factor, names, variant));

        [Fact]
        public void BewaffneteSindTeurerAlsUnbewaffnete()
        {
            Assert.True(DulliTroop.CombatPower(DulliVariant.Genies) > DulliTroop.CombatPower(DulliVariant.Kegelclub));
            Assert.True(DulliTroop.CombatPower(DulliVariant.Kegelclub) > DulliTroop.CombatPower(DulliVariant.Nackidei));
            Assert.True(DulliTroop.CombatPower(DulliVariant.Nackidei) > 35f); // über einem Dorfbewohner
        }

        [Fact]
        public void JedeVarianteHatTitelUndText()
        {
            foreach (DulliVariant v in Enum.GetValues(typeof(DulliVariant)))
            {
                Assert.False(string.IsNullOrEmpty(DulliTroop.Title(v)));
                Assert.Contains("Anna", DulliTroop.Text(v, "Anna"));
            }
        }
    }
}
