// SPDX-License-Identifier: AGPL-3.0-or-later
using System;
using System.Linq;
using System.Threading;
using TwitchCompanion.RimWorld.Core;
using Xunit;

namespace TwitchCompanion.RimWorld.Tests
{
    /// <summary>Name und Version an jeder Anfrage (Issue #47, Server-Spec <c>verbraucher-kennung.md</c>).</summary>
    public class ClientInfoTests
    {
        [Theory]
        [InlineData("0.1.0+c983dd460c1f636e41166aa93caba50e3223abee", "0.1.0+c983dd4")]
        [InlineData("0.1.0", "0.1.0")]
        [InlineData(" 0.2.0-beta.1 ", "0.2.0-beta.1")]
        [InlineData("0.1.0+", "0.1.0")]
        [InlineData("0.1.0+ab_cd", "0.1.0")]           // ungültige Metadaten fallen weg
        [InlineData("1.0 beta", null)]                  // Leerzeichen: ungültig
        [InlineData("", null)]
        [InlineData(null, null)]
        public void VersionWirdPassendGemacht(string informational, string expected) =>
            Assert.Equal(expected, ClientInfo.NormalizeVersion(informational));

        [Fact]
        public void HoechstensZweiunddreissigZeichen()
        {
            Assert.True(ClientInfo.IsValidVersion(new string('1', 32)));
            Assert.False(ClientInfo.IsValidVersion(new string('1', 33)));
            Assert.Null(ClientInfo.NormalizeVersion(new string('1', 33)));
        }

        [Theory]
        [InlineData("http://localhost:3000/api/chat/active", "0.1.0+abc1234", "http://localhost:3000/api/chat/active?client=rimworld&client_version=0.1.0%2Babc1234")]
        [InlineData("http://localhost:3000/api/chat/stream?client=rimworld&prefixes=%21", "0.1.0", "http://localhost:3000/api/chat/stream?client=rimworld&prefixes=%21&client_version=0.1.0")]
        [InlineData("http://localhost:3000/api/chat/send", null, "http://localhost:3000/api/chat/send?client=rimworld")]
        [InlineData("http://localhost:3000/status?x=1", "bad version", "http://localhost:3000/status?x=1&client=rimworld")]
        public void ParameterWerdenAngehaengt(string url, string version, string expected) =>
            Assert.Equal(expected, ClientInfo.AppendTo(url, version));

        private static void WaitFor(Func<bool> condition, string what, int ms = 8000)
        {
            var until = DateTime.UtcNow.AddMilliseconds(ms);
            while (DateTime.UtcNow < until) { if (condition()) return; Thread.Sleep(20); }
            Assert.Fail("Zeitüberschreitung: " + what);
        }

        [Fact]
        public void JedeAnfrageTraegtNameUndVersion()
        {
            using var server = new FakeServer();
            // Frisch aufgelöste Wette, damit die Mod auch die Privat-Liste abfragt.
            server.PredictionJson = "{\"predictionId\":\"p1\",\"status\":\"RESOLVED\",\"winningOutcomeId\":\"o1\",\"endedAt\":\""
                + DateTime.UtcNow.AddMinutes(-1).ToString("yyyy-MM-ddTHH:mm:ssZ") + "\",\"outcomes\":[{\"id\":\"o1\",\"topPredictors\":[]}]}";
            var cfg = new LinkConfig { Enabled = true, BaseUrl = server.BaseUrl, Prefixes = new[] { "!" }, BetBonus = true, ClientVersion = "0.1.0+abc1234" };
            var link = new ServerLink(() => cfg, _ => { }) { ReconnectDelay = TimeSpan.FromMilliseconds(200), PollInterval = TimeSpan.FromMilliseconds(300) };
            link.Start();
            try
            {
                WaitFor(() => link.Connected, "verbunden");
                link.EnqueueSend("Hallo");
                link.StartPoll("r1", "{\"client\":\"rimworld\",\"title\":\"T\",\"choices\":[\"a\",\"b\"],\"durationS\":15}");
                link.SendKartei("{}", "f");
                string[] paths = { "/api/chat/stream", "/api/twitch/channel", "/api/chat/active", "/api/twitch/prediction/current",
                    "/api/privacy/optouts", "/api/chat/send", "/api/twitch/poll/start", "/api/kartei/rimworld" };
                WaitFor(() => paths.All(p => server.AllRequests.Any(r => r.Contains(" " + p + "?"))), "alle Endpunkte angefragt");
                foreach (string r in server.AllRequests)
                {
                    Assert.Contains("client=rimworld", r);
                    Assert.Contains("client_version=0.1.0%2Babc1234", r);
                    Assert.Equal(1, r.Split(new[] { "client=" }, StringSplitOptions.None).Length - 1);
                }
                Assert.Contains(server.AllRequests, r => r.StartsWith("GET /api/chat/stream?client=rimworld&prefixes=", StringComparison.Ordinal));
            }
            finally { link.Stop(); }
        }

        [Fact]
        public void OhneVersionNurDerName()
        {
            using var server = new FakeServer();
            var cfg = new LinkConfig { Enabled = true, BaseUrl = server.BaseUrl, Prefixes = new[] { "!" } };
            var link = new ServerLink(() => cfg, _ => { }) { ReconnectDelay = TimeSpan.FromMilliseconds(200), PollInterval = TimeSpan.FromMilliseconds(300) };
            link.Start();
            try
            {
                WaitFor(() => link.Connected && server.AllRequests.Any(r => r.Contains("/api/twitch/channel")), "verbunden und abgefragt");
                Assert.All(server.AllRequests, r => Assert.Contains("client=rimworld", r));
                Assert.DoesNotContain(server.AllRequests, r => r.Contains("client_version"));
            }
            finally { link.Stop(); }
        }
    }
}
