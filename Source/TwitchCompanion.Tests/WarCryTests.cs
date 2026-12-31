// SPDX-License-Identifier: AGPL-3.0-or-later
using System;
using TwitchCompanion.RimWorld.Core;
using Xunit;

namespace TwitchCompanion.Tests
{
    /// <summary>Kriegsschrei (#68).</summary>
    public class WarCryTests
    {
        private static readonly DateTime Now = new DateTime(2026, 12, 27, 20, 0, 0, DateTimeKind.Utc);
        private static readonly TimeSpan Five = TimeSpan.FromMinutes(5), Gap = TimeSpan.FromSeconds(5);

        [Theory]
        [InlineData("$Grrr", true)]
        [InlineData("$grr", true)]
        [InlineData("$GRRRRRRRR!!!", true)]
        [InlineData("$Grrrh", true)]
        [InlineData("$Kriegsschrei", true)]
        [InlineData("!buy Grrr", true)]
        [InlineData("$ grrr", true)]
        [InlineData("$Gr", false)]
        [InlineData("$Gruß @Anna", false)]
        [InlineData("$Gras 3", false)]
        [InlineData("$!!!", false)]
        [InlineData("Grrr", false)]
        [InlineData("", false)]
        public void Erkennt_den_Kauf(string text, bool expected) => Assert.Equal(expected, WarCries.IsPurchase(text));

        [Fact]
        public void Kauf_ist_Zuschauern_erlaubt() =>
            Assert.True(CommandFilter.IsAllowed("$Grrr", CommandFilter.ParseList(CommandFilter.DefaultAllowed), false));

        [Fact]
        public void Stimme_passt_zur_Figur()
        {
            float man = WarCries.Pitch(new CryTraits { Age = CryAge.Adult, Build = CryBuild.Normal }, 0);
            float woman = WarCries.Pitch(new CryTraits { Female = true, Age = CryAge.Adult, Build = CryBuild.Normal }, 0);
            float child = WarCries.Pitch(new CryTraits { Age = CryAge.Child, Build = CryBuild.Normal }, 0);
            float old = WarCries.Pitch(new CryTraits { Age = CryAge.Old, Build = CryBuild.Normal }, 0);
            float big = WarCries.Pitch(new CryTraits { Age = CryAge.Adult, Build = CryBuild.Big }, 0);
            float thin = WarCries.Pitch(new CryTraits { Age = CryAge.Adult, Build = CryBuild.Thin }, 0);
            float rabbit = WarCries.Pitch(new CryTraits { Animal = true }, 0);
            Assert.Equal(1f, man);
            Assert.Equal(1f, woman);
            Assert.True(big < old && old < man && man < thin && woman < child && child < rabbit);
        }

        [Fact]
        public void Frauen_klingen_immer_hoeher_als_Maenner()
        {
            foreach (CryAge age in new[] { CryAge.Adult, CryAge.Old })
                foreach (CryBuild build in Enum.GetValues(typeof(CryBuild)))
                    foreach (float luck in new[] { -1f, 1f })
                    {
                        var m = new CryTraits { Age = age, Build = build };
                        var w = new CryTraits { Female = true, Age = age, Build = build };
                        Assert.Equal(CryVoice.Low, WarCries.Voice(m));
                        Assert.Equal(CryVoice.High, WarCries.Voice(w));
                        // Gleiches Alter, gleicher Körperbau: Auch der hellste Mann bleibt unter der tiefsten Frau.
                        Assert.True(WarCries.BasePitch(CryVoice.Low) * WarCries.Pitch(m, 1f, 1f) < WarCries.BasePitch(CryVoice.High) * WarCries.Pitch(w, luck, -1f));
                    }
        }

        [Fact]
        public void Jede_Figur_hat_ihre_eigene_feste_Stimme()
        {
            var t = new CryTraits { Female = true, Age = CryAge.Adult, Build = CryBuild.Normal };
            Assert.Equal(WarCries.Person(4711), WarCries.Person(4711));
            var voices = new System.Collections.Generic.HashSet<int>();
            float low = 9, high = 0;
            for (int id = 250000; id < 250010; id++) // Nachbarn wie in einem Trupp
            {
                float p = WarCries.Person(id), pitch = WarCries.Pitch(t, 0, p);
                Assert.InRange(p, -1f, 1f);
                voices.Add((int)(pitch * 50));
                low = Math.Min(low, pitch); high = Math.Max(high, pitch);
            }
            Assert.True(voices.Count >= 7);
            Assert.True(high / low > 1.3f);
        }

        [Fact]
        public void Wirkung_passt_zum_Wesen()
        {
            Assert.Equal(30, WarCries.DefaultBoostSeconds);
            Assert.Equal(1f, WarCries.Boost(new CryTraits()));
            Assert.Equal(1.5f, WarCries.Boost(new CryTraits { Fierce = true }));
            Assert.Equal(0.5f, WarCries.Boost(new CryTraits { Meek = true }));
            Assert.Equal(1f, WarCries.Boost(new CryTraits { Meek = true, Fierce = true }));
        }

        [Fact]
        public void Kinder_und_Kaninchen_haben_die_hohe_Stimme()
        {
            Assert.Equal(CryVoice.High, WarCries.Voice(new CryTraits { Age = CryAge.Child }));
            Assert.Equal(CryVoice.High, WarCries.Voice(new CryTraits { Animal = true }));
        }

        [Fact]
        public void Vorgaben_des_Nutzers()
        {
            Assert.Equal(10, WarCries.DefaultCooldownMinutes);
            Assert.InRange(WarCries.DefaultVolume, 0.2f, 0.3f);
        }

        [Fact]
        public void Lautstaerke_passt_zum_Wesen()
        {
            var normal = new CryTraits { Age = CryAge.Adult, Build = CryBuild.Normal };
            float v = WarCries.Volume(normal, 0);
            Assert.True(WarCries.Volume(new CryTraits { Age = CryAge.Adult, Build = CryBuild.Normal, Meek = true }, 0) < v);
            Assert.True(WarCries.Volume(new CryTraits { Age = CryAge.Old, Build = CryBuild.Normal }, 0) < v);
            Assert.True(WarCries.Volume(new CryTraits { Age = CryAge.Adult, Build = CryBuild.Big }, 0) > v);
            Assert.True(WarCries.Volume(new CryTraits { Age = CryAge.Adult, Build = CryBuild.Normal, Fierce = true }, 0) > v);
        }

        [Fact]
        public void Alle_Stimmen_bleiben_in_den_Grenzen()
        {
            foreach (bool flag in new[] { false, true })
                foreach (CryAge age in Enum.GetValues(typeof(CryAge)))
                    foreach (CryBuild build in Enum.GetValues(typeof(CryBuild)))
                        foreach (float luck in new[] { -5f, -1f, 0f, 1f, 5f })
                            foreach (bool animal in new[] { false, true })
                            {
                                var t = new CryTraits { Female = flag, Age = age, Build = build, Meek = flag, Fierce = !flag, Animal = animal };
                                Assert.InRange(WarCries.Pitch(t, luck), WarCries.MinPitch, WarCries.MaxPitch);
                                Assert.InRange(WarCries.Volume(t, luck), WarCries.MinVolume, WarCries.MaxVolume);
                            }
        }

        [Fact]
        public void Sprechblase_richtet_sich_nach_der_Lautstaerke()
        {
            Assert.Equal("grrr…", WarCries.Bubble(0.5f));
            Assert.Equal("Grrraaah!", WarCries.Bubble(1f));
            Assert.Equal("GRRRAAAH!", WarCries.Bubble(1.4f));
        }

        [Fact]
        public void Wartezeit_je_Zuschauer_und_kurzer_Abstand_fuer_alle()
        {
            var c = new CryCooldown();
            Assert.Equal(TimeSpan.Zero, c.Remaining("1", Now, Five, Gap));
            c.Mark("1", Now, Five);
            Assert.Equal(TimeSpan.FromMinutes(4), c.Remaining("1", Now.AddMinutes(1), Five, Gap));
            Assert.Equal(TimeSpan.FromSeconds(3), c.Remaining("2", Now.AddSeconds(2), Five, Gap));
            Assert.Equal(TimeSpan.Zero, c.Remaining("2", Now.AddSeconds(5), Five, Gap));
            Assert.Equal(TimeSpan.Zero, c.Remaining("1", Now.AddMinutes(5), Five, Gap));
        }

        [Fact]
        public void Ohne_Wartezeit_bleibt_nur_der_kurze_Abstand()
        {
            var c = new CryCooldown();
            c.Mark("1", Now, TimeSpan.Zero);
            Assert.Equal(TimeSpan.FromSeconds(4), c.Remaining("1", Now.AddSeconds(1), TimeSpan.Zero, Gap));
            Assert.Equal(TimeSpan.Zero, c.Remaining("1", Now.AddSeconds(6), TimeSpan.Zero, Gap));
        }

        [Theory]
        [InlineData(0.2, "1 s")]
        [InlineData(59, "59 s")]
        [InlineData(61, "2 min")]
        [InlineData(300, "5 min")]
        public void Restzeit_ist_lesbar(double seconds, string expected) => Assert.Equal(expected, WarCries.Wait(TimeSpan.FromSeconds(seconds)));
    }
}