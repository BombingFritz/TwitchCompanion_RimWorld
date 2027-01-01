// SPDX-License-Identifier: AGPL-3.0-or-later
using System;
using System.Collections.Generic;
using TwitchCompanion.RimWorld.Core;
using Xunit;

namespace TwitchCompanion.RimWorld.Tests
{
    /// <summary>Folgeraids und „Der böse …“ (Nutzer, 03.12.2026).</summary>
    public class RaidRulesTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 12, 2, 23, 0, 0, DateTimeKind.Utc);

        [Theory]
        [InlineData(null, RaidMode.Hostile)]
        [InlineData(0.0, RaidMode.Peaceful)]
        [InlineData(9.9, RaidMode.Peaceful)]
        [InlineData(10.0, RaidMode.Half)]       // Stream 02.12.2026: Raids nach 15 und 14 min → halbe Stärke
        [InlineData(15.0, RaidMode.Half)]
        [InlineData(19.9, RaidMode.Half)]
        [InlineData(20.0, RaidMode.Vote)]
        [InlineData(29.9, RaidMode.Vote)]
        [InlineData(30.0, RaidMode.Hostile)]
        [InlineData(120.0, RaidMode.Hostile)]
        public void ArtNachAbstandZumLetztenAngriff(double? minutes, RaidMode expected)
        {
            DateTime? last = minutes.HasValue ? T0 : (DateTime?)null;
            DateTime now = T0.AddMinutes(minutes ?? 0);
            Assert.Equal(expected, RaidRules.ModeFor(last, now));
        }

        [Fact]
        public void UhrZurueckGestelltZaehltAlsGerade() =>
            Assert.Equal(RaidMode.Peaceful, RaidRules.ModeFor(T0, T0.AddMinutes(-5)));

        [Fact]
        public void AbstimmungOhneErgebnisIstHalbeStaerke()
        {
            Assert.Equal(RaidMode.Half, RaidRules.Effective(RaidMode.Vote));
            Assert.Equal(0.5f, RaidRules.StrengthFactor(RaidMode.Vote));
            Assert.Equal(0.5f, RaidRules.StrengthFactor(RaidMode.Half));
            Assert.Equal(1f, RaidRules.StrengthFactor(RaidMode.Hostile));
            Assert.True(RaidRules.IsAttack(RaidMode.Vote));
            Assert.False(RaidRules.IsAttack(RaidMode.Peaceful));
        }

        private static PollResult Result(string status, int peaceful, int hostile, params string[] winners)
        {
            var r = new PollResult { PollId = "p", Status = status, TotalVotes = peaceful + hostile };
            r.Choices.Add(new PollChoiceResult { Id = "1", Title = RaidRules.OptionPeaceful, Votes = peaceful });
            r.Choices.Add(new PollChoiceResult { Id = "2", Title = RaidRules.OptionHostile, Votes = hostile });
            r.WinnerTitles.AddRange(winners);
            return r;
        }

        [Fact]
        public void AbstimmungEntscheidet()
        {
            Assert.Equal(RaidMode.Peaceful, RaidRules.FromVote(Result("COMPLETED", 5, 2, RaidRules.OptionPeaceful)));
            Assert.Equal(RaidMode.Hostile, RaidRules.FromVote(Result("COMPLETED", 1, 4, RaidRules.OptionHostile)));
        }

        [Fact]
        public void OhneEindeutigesErgebnisHalbeStaerke()
        {
            Assert.Equal(RaidMode.Half, RaidRules.FromVote(Result("COMPLETED", 3, 3, RaidRules.OptionPeaceful, RaidRules.OptionHostile)));
            Assert.Equal(RaidMode.Half, RaidRules.FromVote(Result("TERMINATED", 5, 0, RaidRules.OptionPeaceful)));
            Assert.Equal(RaidMode.Half, RaidRules.FromVote(Result("COMPLETED", 0, 0, RaidRules.OptionPeaceful)));
            Assert.Equal(RaidMode.Half, RaidRules.FromVote(Result("COMPLETED", 2, 1, "etwas anderes")));
            Assert.Equal(RaidMode.Half, RaidRules.FromVote(null));
        }

        [Theory]
        [InlineData(240, 120)]
        [InlineData(120, 75)]
        [InlineData(30, 15)]
        public void AbstimmungEndetVorDemBeitrittsfenster(int window, int expected) =>
            Assert.Equal(expected, RaidRules.VoteSeconds(window));

        /// <summary>Einladung im Chat (Nutzer, 27.12.2026).</summary>
        [Fact]
        public void EinladungNenntBefehlPlatzUndZeit()
        {
            Assert.Equal("⚔️ Gleich wird geraidet! Wer mitraiden will, schreibt $joinraid in den Chat und nimmt teil, wenn noch Platz ist. Zeit: 4 Minuten.",
                RaidRules.Invite(RaidMode.Hostile, 240));
            Assert.Contains("geraidet", RaidRules.Invite(RaidMode.Half, 240));
            Assert.Contains("geraidet", RaidRules.Invite(RaidMode.Vote, 240));
            Assert.EndsWith("Zeit: 90 Sekunden.", RaidRules.Invite(RaidMode.Hostile, 90));
            Assert.EndsWith("Zeit: 2 Minuten.", RaidRules.Invite(RaidMode.Hostile, 120));
            Assert.EndsWith("Zeit: 150 Sekunden.", RaidRules.Invite(RaidMode.Hostile, 150)); // nicht auf 2 Minuten runden
            string visit = RaidRules.Invite(RaidMode.Peaceful, 240);
            Assert.Contains("friedlicher Besuch", visit);
            Assert.DoesNotContain("raidet", visit);
            Assert.Contains("$joinraid", visit);
        }

        [Fact]
        public void AbstimmungInDenTwitchGrenzen()
        {
            string body = RaidRules.BuildVoteBody("rimworld", "EinSehrSehrLangerKanalnameMitVielenZeichen_123456", 120);
            var o = Json.TryParseObject(body);
            Assert.Equal("rimworld", Json.GetString(o, "client"));
            Assert.True(Json.GetString(o, "title").Length <= VoteRound.TitleMax);
            var choices = Json.GetArray(o, "choices");
            Assert.Equal(2, choices.Count);
            Assert.All(choices, c => Assert.True(((string)c).Length <= VoteRound.OptionMax));
            Assert.Equal(120, Json.GetNumber(o, "durationS"));
            Assert.False(o.ContainsKey("channelPointsPerVote"));
        }

        [Fact]
        public void ZuschauerMitKolonistWirdBoese()
        {
            var colonists = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Bob", "Kanal" };
            List<string> names = RaidRules.MarkEvil(new[] { "Kanal", "Bob", "Anna", " ", "Der böse Carl" }, colonists.Contains, out var evil);
            Assert.Equal(new[] { "Der böse Kanal", "Der böse Bob", "Anna", "Der böse Carl" }, names);
            Assert.Equal("Bob", evil["Der böse Bob"]);
            Assert.Equal("Kanal", evil["der böse kanal"]);
            Assert.Equal(2, evil.Count);
        }

        [Fact]
        public void OhneKolonistenBleibtAllesGleich()
        {
            List<string> names = RaidRules.MarkEvil(new[] { "Anna", "Bert" }, _ => false, out var evil);
            Assert.Equal(new[] { "Anna", "Bert" }, names);
            Assert.Empty(evil);
        }
    }
}
