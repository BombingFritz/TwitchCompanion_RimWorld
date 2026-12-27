// SPDX-License-Identifier: AGPL-3.0-or-later
using System;
using TwitchCompanion.RimWorld.Core;
using Xunit;

namespace TwitchCompanion.RimWorld.Tests
{
    /// <summary>Einladung, Belohnung und Mindestgröße beim Dulli-Trupp (Nutzer, 24.12.2026).</summary>
    public class DulliChatTests
    {
        private static readonly DateTime T = new DateTime(2026, 12, 24, 20, 0, 0, DateTimeKind.Utc);

        [Fact]
        public void EinladungNenntTruppAnfuehrerFristUndBelohnung()
        {
            string s = DulliChat.Invite(DulliVariant.Weihnachtsmarkt, "Anna", 60, 600, 900);
            foreach (string part in new[] { "Weihnachtsmarktbesuchern", "Anna", "60 Sekunden", "!joinraid", "wenn noch Platz ist", "600", "900" }) Assert.Contains(part, s);
            Assert.DoesNotContain("kassiert", DulliChat.Invite(DulliVariant.Genies, "Anna", 60, 0, 0)); // Belohnung abgeschaltet
        }

        [Fact]
        public void JedeNachrichtPasstInEineChatzeile()
        {
            foreach (DulliVariant v in Enum.GetValues(typeof(DulliVariant)))
            {
                Assert.InRange(DulliChat.Invite(v, new string('x', 25), 600, 100000, 100000).Length, 1, 400);
                Assert.InRange(DulliChat.Reminder(v, 20, 12).Length, 1, 200);
                Assert.False(string.IsNullOrEmpty(DulliTroop.ChatName(v)));
            }
        }

        [Fact]
        public void ErinnertEinmalKurzVorSchluss()
        {
            DateTime end = T.AddSeconds(60);
            Assert.False(DulliChat.RemindNow(end, T.AddSeconds(30), 60, false));
            Assert.True(DulliChat.RemindNow(end, T.AddSeconds(41), 60, false));
            Assert.False(DulliChat.RemindNow(end, T.AddSeconds(41), 60, true));  // nur einmal
            Assert.False(DulliChat.RemindNow(end, T.AddSeconds(61), 60, false)); // zu spät
            Assert.False(DulliChat.RemindNow(T.AddSeconds(30), T.AddSeconds(15), 30, false)); // kurzes Fenster: keine zweite Nachricht
        }

        [Fact]
        public void GewinnerMitAnfuehrerZuerst()
        {
            Assert.Null(DulliChat.Winners(DulliVariant.Wichtel, new DulliWinner[0]));
            string s = DulliChat.Winners(DulliVariant.Tierschutz, new[] { new DulliWinner { Name = "Ben", Pfennig = 600 }, new DulliWinner { Name = "Anna", Leader = true, Pfennig = 900 } });
            Assert.Contains("einem Tier", s);
            Assert.True(s.IndexOf("Anna (Anführer) +900", StringComparison.Ordinal) < s.IndexOf("Ben +600", StringComparison.Ordinal));
        }

        [Fact]
        public void BelohnungNurMitTwitchId()
        {
            var a = new RabbitAttack("4001", "Anna", T, TimeSpan.FromSeconds(60));
            Assert.True(a.Join("4002", "Ben", T));
            Assert.Equal("4001", a.UserIdOf("anna"));
            Assert.Equal("4002", a.UserIdOf("Ben"));
            Assert.Null(a.UserIdOf("Niemand"));
            Assert.Null(new RabbitAttack(null, "Testdulli", T, TimeSpan.FromSeconds(1)).UserIdOf("Testdulli")); // Testknopf
        }

        [Theory]
        [InlineData(420f, 1, DulliVariant.Wichtel, 7)]          // trägt 14, allein kommt die Hälfte
        [InlineData(420f, 1, DulliVariant.Weihnachtsmarkt, 3)]  // trägt 5
        [InlineData(420f, 1, DulliVariant.Nackidei, 4)]         // trägt 7
        [InlineData(420f, 10, DulliVariant.Wichtel, 10)]        // mehr Mitmacher als die Hälfte
        [InlineData(420f, 30, DulliVariant.Wichtel, 14)]        // nie mehr, als die Bedrohung trägt
        [InlineData(5000f, 1, DulliVariant.Wichtel, 20)]        // aufgefüllt höchstens bis 20
        [InlineData(35f, 1, DulliVariant.Wichtel, 1)]
        public void MindestensHalbeStaerke(float points, int names, DulliVariant v, int expected) => Assert.Equal(expected, DulliTroop.Size(points, 1f, names, v));

        [Fact]
        public void MitmachenKostetWeiterKarma() // Nutzer, 24.12.2026: „so wie vorher“
        {
            Assert.Equal(-5f, KarmaRules.ViewerDelta(KarmaAction.DulliJoin));
            Assert.Equal(-10f, KarmaRules.ViewerDelta(KarmaAction.DulliPurchase));
        }
    }
}