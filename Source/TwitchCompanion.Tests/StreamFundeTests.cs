// SPDX-License-Identifier: AGPL-3.0-or-later
using TwitchCompanion.RimWorld.Core;
using Xunit;

namespace TwitchCompanion.RimWorld.Tests
{
    /// <summary>Funde aus dem Stream vom 16.12.2026 (RimWorld 1.7, RICS 1.58).</summary>
    public class StreamFundeTests
    {
        // ── Guthaben: GetKarmaEmoji hat in RICS 1.58 einen zweiten Parameter ──

        [Fact]
        public void KarmaEmojiBisRics157NurKarma()
        {
            object[] args = RicsCompat.KarmaEmojiArgs(1, 120f, 400f);
            Assert.Equal(new object[] { 120f }, args);
        }

        [Fact]
        public void KarmaEmojiAbRics158MitObergrenze()
        {
            Assert.Equal(new object[] { 120f, 400f }, RicsCompat.KarmaEmojiArgs(2, 120f, 400f));
            Assert.Equal(new object[] { 120f, 400f }, RicsCompat.KarmaEmojiArgs(2, 120f, 400));
        }

        [Theory]
        [InlineData(null)]
        [InlineData(0f)]
        [InlineData(-5f)]
        [InlineData("viel")]
        public void KarmaEmojiOhneBrauchbareObergrenzeNimmtDieRicsVorgabe(object max)
        {
            Assert.Equal(new object[] { 50f, RicsCompat.DefaultMaxKarma }, RicsCompat.KarmaEmojiArgs(2, 50f, max));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(3)]
        public void KarmaEmojiUnbekannteSignaturOhneGesicht(int parameters) => Assert.Null(RicsCompat.KarmaEmojiArgs(parameters, 50f, 200f));

        // ── Twitch-Raid: RICS verwirft Raids unter „Minimum raiders to trigger raid“ ──

        [Theory]
        [InlineData(5, 7, true)]   // Stream vom 16.12.2026, zweiter Raid
        [InlineData(7, 7, false)]
        [InlineData(11, 7, false)] // erster Raid
        [InlineData(1, 1, false)]
        [InlineData(1, 0, false)]  // Einstellung unbekannt
        public void MindestzahlDerMitmacher(int joined, int min, bool drops) => Assert.Equal(drops, RaidMinimum.Drops(joined, min));

        [Fact]
        public void MeldungNenntZahlenUndEinstellung()
        {
            string text = RaidMinimum.Dropped("Testkanal", 5, 7);
            Assert.Contains("Testkanal", text);
            Assert.Contains("nur 5", text);
            Assert.Contains("mindestens 7", text);
            Assert.Contains("Minimum raiders to trigger raid", text);
        }

        [Fact]
        public void HinweisUndWarnungNurMitMindestzahl()
        {
            Assert.Null(RaidMinimum.WindowHint(1));
            Assert.Null(RaidMinimum.LoadWarning(0));
            Assert.Contains("7", RaidMinimum.WindowHint(7));
            Assert.Contains("auf 1 stellen", RaidMinimum.LoadWarning(7));
        }

        // ── Gruß: sichtbar, warum die Meinung steigt oder nicht ──

        [Fact]
        public void GrussSagtWarumDieMeinungNichtSteigt()
        {
            Assert.Contains("mögen sich", Greetings.SocialNote(GreetingSocial.Added));
            Assert.Contains("nächsten Spieltag", Greetings.SocialNote(GreetingSocial.AlreadyToday));
            Assert.Equal(string.Empty, Greetings.SocialNote(GreetingSocial.NoOwnPawn));
        }

        // ── Wichtel: Kampfkraft passend zu ihrer Schwäche ──

        [Fact]
        public void WichtelBeiBedrohung118KommenMindestensDrei()
        {
            // Stream: 4 gemeldet, Bedrohung 118, nur 2 kamen (55 Kampfkraft je Wichtel).
            Assert.Equal(3, DulliTroop.Size(118f, 1f, 4, DulliVariant.Wichtel));
            Assert.Equal(4, DulliTroop.Size(120f, 1f, 4, DulliVariant.Wichtel));
            Assert.Equal(DulliTroop.CombatPower(DulliVariant.Tierschutz), DulliTroop.CombatPower(DulliVariant.Wichtel));
        }

        [Fact]
        public void WichtelBriefNenntDieSchoki()
        {
            Assert.Contains("Schoki", DulliTroop.Text(DulliVariant.Wichtel, "Testkäufer")); // wieder da (Nutzer, 19.12.2026)
        }

        // ── Preise und Beitrittsfenster (Nutzer, 17.12.2026) ──

        [Fact]
        public void KaninchenBilligerDullisTeurer()
        {
            const int pawn = 600; // Preis eines neuen Kolonisten im Stream
            int rabbit = KillerRabbits.Price(pawn, KillerRabbits.DefaultPriceShare);
            int dullis = KillerRabbits.Price(pawn, DulliTroop.DefaultPriceShare);
            Assert.True(rabbit < 300, "Kaninchen billiger als im Stream (300)");
            Assert.True(dullis > 360, "Dulli-Trupp teurer als im Stream (360)");
            Assert.True(dullis - rabbit > 60, "größerer Abstand als im Stream (60)");
        }

        [Fact]
        public void BeitrittsfensterNur45Sekunden() => Assert.Equal(45, KillerRabbits.DefaultWindowSeconds);
    }
}
