// SPDX-License-Identifier: AGPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using TwitchCompanion.RimWorld.Core;
using Xunit;

namespace TwitchCompanion.RimWorld.Tests
{
    public class KarteiTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 11, 24, 20, 0, 0, DateTimeKind.Utc);

        private static KarteiSnapshot Sample(DateTime at)
        {
            var s = new KarteiSnapshot { GameVersion = "1.6.4871", GeneratedAtUtc = at };
            s.Colonists.Add(new KarteiPawn
            {
                Id = "p1", Name = "Kiwi", NameFirst = "Karla", NameNick = "Kiwi", NameLast = "Weber", Title = "Gärtnerin", GenderLabel = "Weiblich",
                AgeBiological = 31, AgeChronological = 95, Xenotype = "Baseliner", StatusLabel = "in der Kolonie", Mood = 64,
                Childhood = new KarteiStory { Title = "Bauernkind", Description = "Zeile 1\nZeile \"2\"" },
                Traits = new List<string> { "Fleißig" },
                Skills = new List<KarteiSkill> { new KarteiSkill { Name = "Pflanzen", Level = 9, Passion = "Leidenschaft" } },
                Health = new List<KarteiCondition> { new KarteiCondition { Label = "Narbe", Part = "Linker Arm" } },
                Weapon = "Revolver", Apparel = new List<string> { "Hemd" },
                Relations = new List<KarteiRelation> { new KarteiRelation { Label = "Schwester", OtherId = "p2" } },
                KillsHumanlike = 2, KillsAnimals = 5, DaysAsColonist = 12.345, ViewerLinked = true, LinkedUserId = "12345",
            });
            s.Deceased.Add(new KarteiPawn { Id = "p2", Name = "Rolf", StatusLabel = "verstorben", DiedLabel = "5. Frühsommer 5501" });
            s.Colony = new KarteiColony
            {
                ColonyName = "Spargelhof", FactionName = "Neue Siedler", DateLabel = "7. Aprimay 5501", DaysPassed = 37,
                Storyteller = "Cassandra", Difficulty = "Raue Welt", Biome = "Gemäßigter Wald",
                WealthTotal = 13166.4f, WealthItems = 6000f, WealthBuildings = 5000f, WealthPawns = 2166.4f,
                Colonists = 1, Prisoners = 0, Animals = 3, Deceased = 1, AverageMood = 64, ColonyKarma = 12.6f, ColonyKarmaLabel = "ausgeglichen",
                Mods = new List<string> { "RICS", "Twitch Companion" },
            };
            return s;
        }

        [Fact]
        public void PersonalaktenSindGueltigesJson()
        {
            var o = Json.TryParseObject(KarteiJson.Pawns(Sample(T0), forServer: false));
            Assert.NotNull(o);
            Assert.Equal(1, Json.GetNumber(o, "schemaVersion"));
            Assert.Equal("rimworld", Json.GetString(o, "game"));
            Assert.Equal("2026-11-24T20:00:00.000Z", Json.GetString(o, "generatedAt"));
            var kiwi = (Dictionary<string, object>)Json.GetArray(o, "colonists")[0];
            Assert.Equal("Kiwi", Json.GetString(kiwi, "name"));
            Assert.Equal("Zeile 1\nZeile \"2\"", Json.GetString(Json.GetObject(kiwi, "childhood"), "description"));
            Assert.Null(Json.GetObject(kiwi, "adulthood"));
            Assert.Equal(12.3, Json.GetNumber(kiwi, "daysAsColonist"));
            Assert.True(Json.GetBool(kiwi, "viewerLinked"));
            Assert.Single(Json.GetArray(o, "deceased"));
            Assert.Null(Json.GetArray(o, "fallen"));
        }

        [Fact]
        public void BeziehungenNurUeberKennungen()
        {
            var o = Json.TryParseObject(KarteiJson.Pawns(Sample(T0), forServer: false));
            var kiwi = (Dictionary<string, object>)Json.GetArray(o, "colonists")[0];
            Assert.Equal("p1", Json.GetString(kiwi, "id"));
            var rel = (Dictionary<string, object>)Json.GetArray(kiwi, "relations")[0];
            Assert.Equal("p2", Json.GetString(rel, "otherId"));
            Assert.False(rel.ContainsKey("other"));
        }

        [Fact]
        public void PrivatFigurFehltAuchInBeziehungen()
        {
            // #57: Ehepaar, eine Figur !privat -> ihr Name steht nirgends, die Beziehung beim Partner fehlt.
            var s = new KarteiSnapshot { GameVersion = "1.6", GeneratedAtUtc = T0 };
            s.Colonists.Add(new KarteiPawn { Id = "p1", Name = "Anna", Relations = new List<KarteiRelation> { new KarteiRelation { Label = "Ehemann", OtherId = "p2" } } });
            s.Colonists.Add(new KarteiPawn { Id = "p2", Name = "Geheimer Bert", LinkedUserId = "777", Relations = new List<KarteiRelation> { new KarteiRelation { Label = "Ehefrau", OtherId = "p1" } } });
            s.ApplyPrivacy(new HashSet<string> { "777" });
            Assert.Single(s.Colonists);
            Assert.Empty(s.Colonists[0].Relations);
            string json = KarteiJson.ServerBody(s);
            Assert.DoesNotContain("Geheimer Bert", json);
            Assert.DoesNotContain("p2", json);
        }

        [Fact]
        public void BeziehungZuUnbekannterFigurFaellt()
        {
            var s = new KarteiSnapshot { GameVersion = "1.6", GeneratedAtUtc = T0 };
            s.Colonists.Add(new KarteiPawn { Id = "p1", Name = "Anna", Relations = new List<KarteiRelation>
            {
                new KarteiRelation { Label = "Bruder", OtherId = "p9" }, null, new KarteiRelation { Label = "Ich", OtherId = "p1" },
                new KarteiRelation { Label = "Ohne" }, new KarteiRelation { Label = "Tochter", OtherId = "p3" },
            } });
            s.Deceased.Add(new KarteiPawn { Id = "p3", Name = "Lena" });
            s.ApplyPrivacy(null);
            Assert.Equal(new[] { "p3" }, s.Colonists[0].Relations.Select(r => r.OtherId).ToArray());
        }

        [Theory]
        [InlineData(1, null, true)]
        [InlineData(0, null, false)]
        [InlineData(0, 10, true)]
        [InlineData(0, 9, false)]
        [InlineData(0, -10, true)]
        [InlineData(0, -9, false)]
        public void GeflechtNimmtBeziehungenUndDeutlicheMeinungen(int relations, int? opinion, bool expected) =>
            Assert.Equal(expected, KarteiSocialRules.Include(relations, opinion, 20, -20));

        [Fact]
        public void GeflechtImJson()
        {
            var s = Sample(T0);
            s.Colonists[0].Social.Add(new KarteiSocial { OtherId = "p2", Opinion = null, Relations = new List<KarteiSocialRelation> { new KarteiSocialRelation { Def = "Sibling", Label = "Bruder" } } });
            s.Colonists[0].FamilyOutside.Add(new KarteiFamilyOutside { Ref = "x7", Name = "Hilde", Def = "Parent", Label = "Mutter", Dead = true });
            var o = Json.TryParseObject(KarteiJson.Pawns(s, forServer: false));
            var th = Json.GetObject(o, "socialThresholds");
            Assert.Equal(20, Json.GetNumber(th, "friend"));
            Assert.Equal(-20, Json.GetNumber(th, "rival"));
            var kiwi = (Dictionary<string, object>)Json.GetArray(o, "colonists")[0];
            var x = (Dictionary<string, object>)Json.GetArray(kiwi, "social")[0];
            Assert.Equal("p2", Json.GetString(x, "otherId"));
            Assert.True(x.ContainsKey("opinion") && x["opinion"] == null);
            Assert.Equal("Sibling", Json.GetString((Dictionary<string, object>)Json.GetArray(x, "relations")[0], "def"));
            var f = (Dictionary<string, object>)Json.GetArray(kiwi, "familyOutside")[0];
            Assert.Equal("Hilde", Json.GetString(f, "name"));
            Assert.True(Json.GetBool(f, "dead"));
        }

        [Fact]
        public void GeflechtNurZwischenFigurenDesStands()
        {
            var s = new KarteiSnapshot { GameVersion = "1.6", GeneratedAtUtc = T0 };
            s.Colonists.Add(new KarteiPawn { Id = "p1", Name = "Anna", Social = new List<KarteiSocial>
            {
                new KarteiSocial { OtherId = "p2", Opinion = 50 }, new KarteiSocial { OtherId = "p3", Opinion = -40 }, null, new KarteiSocial { OtherId = "p1", Opinion = 99 },
            } });
            s.Colonists.Add(new KarteiPawn { Id = "p2", Name = "Geheimer Bert", LinkedUserId = "777" });
            s.Deceased.Add(new KarteiPawn { Id = "p3", Name = "Lena" });
            s.ApplyPrivacy(new HashSet<string> { "777" });
            Assert.Equal(new[] { "p3" }, s.Colonists[0].Social.Select(x => x.OtherId).ToArray());
            Assert.DoesNotContain("p2", KarteiJson.ServerBody(s));
        }

        [Fact]
        public void VorraeteSummenJeSorteInFesterReihenfolge()
        {
            var sup = new KarteiSupplies { Nutrition = 12.345f };
            sup.Add("silver", "Silber", 100, 100f);
            sup.Add("food", "Nahrung", 10, 20f);
            sup.Add("food", "Nahrung", 5, 7.5f);
            sup.Add("unbekannt", "X", 3, 1f);
            sup.Add("weapons", "Waffen", 0, 50f);
            Assert.Equal(new[] { "food", "silver" }, sup.Groups.Select(g => g.Key).ToArray());
            Assert.Equal(15, sup.Groups[0].Count);
            Assert.Equal(27.5f, sup.Groups[0].Value);

            var s = Sample(T0);
            s.Colony.Supplies = sup;
            var o = Json.TryParseObject(KarteiJson.Colony(s));
            var j = Json.GetObject(o, "supplies");
            Assert.Equal(12.3, Json.GetNumber(j, "nutrition"));
            var food = (Dictionary<string, object>)Json.GetArray(j, "groups")[0];
            Assert.Equal("Nahrung", Json.GetString(food, "label"));
            Assert.Equal(28, Json.GetNumber(food, "value"));
        }

        [Fact]
        public void VorraeteOhneHeimatkarteSindNull()
        {
            var o = Json.TryParseObject(KarteiJson.Colony(Sample(T0)));
            Assert.True(o.ContainsKey("supplies") && o["supplies"] == null);
        }

        [Fact]
        public void TiereNachArtUndNameUnbenannteHinten()
        {
            var l = new List<KarteiAnimal>
            {
                new KarteiAnimal { Id = "a3", Species = "Husky" }, new KarteiAnimal { Id = "a1", Name = "Zora", Species = "Husky" },
                new KarteiAnimal { Id = "a2", Name = "Berta", Species = "Huhn" }, null, new KarteiAnimal { Name = "ohne Kennung" },
            };
            Assert.False(KarteiAnimals.SortAndTrim(l));
            Assert.Equal(new[] { "a2", "a1", "a3" }, l.Select(a => a.Id).ToArray());
        }

        [Fact]
        public void TiereKuerzenBehaeltBenannteUndGebundene()
        {
            var l = Enumerable.Range(0, KarteiAnimals.Max + 50).Select(i => new KarteiAnimal { Id = "a" + i, Species = "Huhn" }).ToList();
            l.Add(new KarteiAnimal { Id = "aX", Name = "Flocke", Species = "Husky" });
            l.Add(new KarteiAnimal { Id = "aY", Species = "Husky", BondedWithId = "p1" });
            Assert.True(KarteiAnimals.SortAndTrim(l));
            Assert.Equal(KarteiAnimals.Max, l.Count);
            Assert.Contains(l, a => a.Id == "aX");
            Assert.Contains(l, a => a.Id == "aY");
        }

        [Fact]
        public void TiereImJson()
        {
            var s = Sample(T0);
            Assert.False(Json.TryParseObject(KarteiJson.Colony(s)).ContainsKey("colonyAnimals")); // nicht ermittelt: kein Feld
            s.Colony.ColonyAnimals = new List<KarteiAnimal> { new KarteiAnimal { Id = "a1", Name = null, Species = "Huhn", MotherId = "a0", BondedWithId = "p1" } };
            s.Colony.ColonyAnimalsDeceased.Add(new KarteiAnimalDeceased { Id = "a0", Name = "Henne", Species = "Huhn" });
            var o = Json.TryParseObject(KarteiJson.Colony(s));
            var a = (Dictionary<string, object>)Json.GetArray(o, "colonyAnimals")[0];
            Assert.True(a.ContainsKey("name") && a["name"] == null);
            Assert.Equal("a0", Json.GetString(a, "motherId"));
            Assert.Equal("p1", Json.GetString(a, "bondedWithId"));
            Assert.Equal("Henne", Json.GetString((Dictionary<string, object>)Json.GetArray(o, "colonyAnimalsDeceased")[0], "name"));
            Assert.False(Json.GetBool(o, "colonyAnimalsTruncated"));
        }

        [Fact]
        public void WikiWoerterbuchErsterEintragGiltEnglischGrossgeschrieben()
        {
            var w = new KarteiWiki();
            w.Add("Revolver (gut)", "revolver");
            w.Add("Revolver (gut)", "anders");
            w.Add(" ", "leer");
            w.Add("Ohne", null);
            w.Add("Zu lang", new string('x', 81));
            Assert.Equal(1, w.Count);
            Assert.Equal("Revolver", w["Revolver (gut)"]);
        }

        [Fact]
        public void WikiInBeidenDateien()
        {
            var s = Sample(T0);
            s.Wiki.Add("Revolver", "revolver");
            s.Colony.Wiki.Add("Husky", "husky");
            var p = Json.TryParseObject(KarteiJson.Pawns(s, forServer: false));
            Assert.Equal("Revolver", Json.GetString(Json.GetObject(p, "wiki"), "Revolver"));
            var c = Json.TryParseObject(KarteiJson.Colony(s));
            Assert.Equal("Husky", Json.GetString(Json.GetObject(c, "wiki"), "Husky"));
            Assert.Empty(Json.GetObject(Json.TryParseObject(KarteiJson.Colony(Sample(T0))), "wiki"));
        }

        [Fact]
        public void TwitchIdNurFuerDenServer()
        {
            KarteiSnapshot s = Sample(T0);
            Assert.DoesNotContain("12345", KarteiJson.Pawns(s, forServer: false));
            Assert.DoesNotContain("linkedUserId", KarteiJson.Pawns(s, forServer: false));
            Assert.Contains("\"linkedUserId\":\"12345\"", KarteiJson.Pawns(s, forServer: true));
            Assert.DoesNotContain("12345", KarteiJson.Colony(s));
        }

        [Fact]
        public void KolonieStatistikIstGueltigesJson()
        {
            var o = Json.TryParseObject(KarteiJson.Colony(Sample(T0)));
            Assert.NotNull(o);
            Assert.Equal("Spargelhof", Json.GetString(o, "colonyName"));
            Assert.Equal(13166, Json.GetNumber(Json.GetObject(o, "wealth"), "total"));
            Assert.Equal(13, Json.GetNumber(Json.GetObject(o, "colonyKarma"), "value"));
            Assert.Equal(2, Json.GetArray(o, "mods").Count);
            var s = Sample(T0);
            s.Colony.ColonyKarma = null;
            Assert.Null(Json.GetObject(Json.TryParseObject(KarteiJson.Colony(s)), "colonyKarma"));
        }

        [Fact]
        public void FingerabdruckOhneZeitstempel()
        {
            Assert.Equal(KarteiJson.Fingerprint(Sample(T0)), KarteiJson.Fingerprint(Sample(T0.AddMinutes(30))));
            var changed = Sample(T0);
            changed.Colonists[0].Mood = 65;
            Assert.NotEqual(KarteiJson.Fingerprint(Sample(T0)), KarteiJson.Fingerprint(changed));
        }

        [Fact]
        public void Takt()
        {
            var ten = TimeSpan.FromMinutes(10);
            Assert.True(KarteiSchedule.IsDue(null, T0, ten));
            Assert.False(KarteiSchedule.IsDue(T0, T0.AddMinutes(9), ten));
            Assert.True(KarteiSchedule.IsDue(T0, T0.AddMinutes(10), ten));
        }
    }
}

namespace TwitchCompanion.RimWorld.Tests
{
    /// <summary>Senden an <c>POST /api/kartei/rimworld</c> gegen die Test-Attrappe.</summary>
    public class KarteiSendenTests
    {
        private static ServerLink NewLink(FakeServer server)
        {
            var cfg = new LinkConfig { Enabled = true, BaseUrl = server.BaseUrl, Prefixes = new[] { "!" } };
            var link = new ServerLink(() => cfg, _ => { }) { ReconnectDelay = TimeSpan.FromMilliseconds(200), PollInterval = TimeSpan.FromMilliseconds(300) };
            link.Start();
            return link;
        }

        private static void WaitFor(Func<bool> condition, string what, int ms = 5000)
        {
            var until = DateTime.UtcNow.AddMilliseconds(ms);
            while (DateTime.UtcNow < until) { if (condition()) return; System.Threading.Thread.Sleep(20); }
            Assert.Fail("Zeitüberschreitung: " + what);
        }

        [Fact]
        public void StandGehtAnDieAttrappe()
        {
            using var server = new FakeServer();
            var link = NewLink(server);
            try
            {
                WaitFor(() => link.Connected, "verbunden");
                link.SendKartei(KarteiJson.ServerBody(KarteiBeispiel.Snapshot()), "abc");
                WaitFor(() => link.Events.OfType<KarteiSendEvent>().Any(), "Antwort");
                var ev = link.Events.OfType<KarteiSendEvent>().Single();
                Assert.True(ev.Reply.Accepted);
                Assert.Equal("scheduled", ev.Reply.Status);
                Assert.NotNull(ev.Reply.NextPublishAt);
                Assert.Equal("abc", ev.Fingerprint);
                Assert.True(server.KarteiBodies.TryPeek(out string body));
                var o = Json.TryParseObject(body);
                Assert.NotNull(Json.GetObject(o, "pawns"));
                Assert.NotNull(Json.GetObject(o, "colony"));
            }
            finally { link.Stop(); }
        }

        [Fact]
        public void AeltererServerKenntDenEndpunktNicht()
        {
            using var server = new FakeServer { KarteiStatus = 404, KarteiJson = "{\"error\":\"not found\"}" };
            var link = NewLink(server);
            try
            {
                WaitFor(() => link.Connected, "verbunden");
                link.SendKartei("{}", "x");
                WaitFor(() => link.Events.OfType<KarteiSendEvent>().Any(), "Antwort");
                Assert.Equal("not_supported", link.Events.OfType<KarteiSendEvent>().Single().Reply.Reason);
            }
            finally { link.Stop(); }
        }

        [Fact]
        public void AbgelehnterStandNenntDenGrund()
        {
            using var server = new FakeServer { KarteiStatus = 503, KarteiJson = "{\"ok\":false,\"reason\":\"disabled\",\"error\":\"Modul aus\"}" };
            var link = NewLink(server);
            try
            {
                WaitFor(() => link.Connected, "verbunden");
                link.SendKartei("{}", "x");
                WaitFor(() => link.Events.OfType<KarteiSendEvent>().Any(), "Antwort");
                var ev = link.Events.OfType<KarteiSendEvent>().Single();
                Assert.Equal("disabled", ev.Reply.Reason);
                Assert.Equal("Modul aus", ev.Reply.Error);
                Assert.True(ev.Reply.RetrySameContent);
            }
            finally { link.Stop(); }
        }
    }
}

namespace TwitchCompanion.RimWorld.Tests
{
    /// <summary>Antworten und Pflichtfelder nach der Server-Spec <c>stream-kartei.md</c>, Stufe 2 (Server-main @ d3a4ccc).</summary>
    public class KarteiVertragsentwurfTests
    {
        [Fact]
        public void AngenommenUndGeplant()
        {
            var r = KarteiReply.Parse(200, "{\"ok\":true,\"status\":\"scheduled\",\"nextPublishAt\":\"2026-11-30T20:10:00.000Z\",\"neu\":1}");
            Assert.True(r.Accepted);
            Assert.Equal("scheduled", r.Status);
            Assert.Equal(new DateTime(2026, 11, 30, 20, 10, 0, DateTimeKind.Utc), r.NextPublishAt.Value.ToUniversalTime());
            Assert.False(r.RetrySameContent);
        }

        [Fact]
        public void AngenommenUnveraendert()
        {
            var r = KarteiReply.Parse(200, "{\"ok\":true,\"status\":\"unchanged\"}");
            Assert.True(r.Accepted);
            Assert.Equal("unchanged", r.Status);
            Assert.Null(r.NextPublishAt);
            Assert.Contains("unverändert", r.Describe());
        }

        [Theory]
        [InlineData(400, "{\"ok\":false,\"reason\":\"invalid\",\"error\":\"pawns.colonists[0].name fehlt\"}", "invalid", false)]
        [InlineData(413, "{\"ok\":false,\"reason\":\"invalid\",\"error\":\"zu groß\"}", "invalid", false)]
        [InlineData(415, "{\"ok\":false,\"reason\":\"invalid\",\"error\":\"kein JSON\"}", "invalid", false)]
        [InlineData(413, "", "invalid", false)]
        [InlineData(403, "{\"ok\":false,\"reason\":\"forbidden\"}", "forbidden", false)]
        [InlineData(503, "{\"ok\":false,\"reason\":\"disabled\"}", "disabled", true)]
        [InlineData(503, "{\"ok\":false,\"reason\":\"not_configured\"}", "not_configured", true)]
        [InlineData(404, "{\"error\":\"not found\"}", "not_supported", true)]
        [InlineData(404, "", "not_supported", true)]
        [InlineData(500, "kaputt", "http_500", true)]
        [InlineData(500, "{\"ok\":false,\"reason\":\"error\",\"error\":\"Interner Fehler\"}", "error", true)]
        [InlineData(502, "", "http_502", true)]
        [InlineData(403, "{\"error\":\"fremde Herkunft\",\"origin\":\"http://example.invalid\"}", "forbidden", false)]
        [InlineData(0, null, "unreachable", true)]
        public void AblehnungenWerdenErkannt(int status, string body, string reason, bool retry)
        {
            var r = KarteiReply.Parse(status, body);
            Assert.False(r.Accepted);
            Assert.Equal(reason, r.Reason);
            Assert.Equal(retry, r.RetrySameContent);
            Assert.False(string.IsNullOrEmpty(r.Describe()));
        }

        [Fact]
        public void UngueltigerGrundNenntDenFehler()
        {
            var r = KarteiReply.Parse(400, "{\"ok\":false,\"reason\":\"invalid\",\"error\":\"name fehlt\"}");
            Assert.Contains("name fehlt", r.Describe());
        }

        [Fact]
        public void BeispielkoerperPasstZurServerSpec() =>
            Assert.Null(KarteiValidation.Check(KarteiJson.ServerBody(KarteiBeispiel.Snapshot())));

        [Fact]
        public void LeereKolonieIstGueltig() =>
            Assert.Null(KarteiValidation.Check(KarteiJson.ServerBody(new KarteiSnapshot { GameVersion = "1.6", GeneratedAtUtc = DateTime.UtcNow, Colony = new KarteiColony() })));

        [Theory]
        [InlineData("{\"colony\":{\"schemaVersion\":1,\"game\":\"rimworld\"}}", "pawns und colony")]
        [InlineData("{\"pawns\":{\"schemaVersion\":2,\"game\":\"rimworld\",\"colonists\":[],\"deceased\":[]},\"colony\":{\"schemaVersion\":1,\"game\":\"rimworld\"}}", "pawns.schemaVersion")]
        [InlineData("{\"pawns\":{\"schemaVersion\":1,\"game\":\"uboat\",\"colonists\":[],\"deceased\":[]},\"colony\":{\"schemaVersion\":1,\"game\":\"rimworld\"}}", "pawns.game")]
        [InlineData("{\"pawns\":{\"schemaVersion\":1,\"game\":\"rimworld\",\"colonists\":[],\"deceased\":[]},\"colony\":{\"game\":\"rimworld\"}}", "colony.schemaVersion")]
        [InlineData("{\"pawns\":{\"schemaVersion\":1,\"game\":\"rimworld\",\"colonists\":[]},\"colony\":{\"schemaVersion\":1,\"game\":\"rimworld\"}}", "pawns.deceased fehlt")]
        [InlineData("{\"pawns\":{\"schemaVersion\":1,\"game\":\"rimworld\",\"colonists\":[{\"name\":\" \"}],\"deceased\":[]},\"colony\":{\"schemaVersion\":1,\"game\":\"rimworld\"}}", "name fehlt")]
        [InlineData("{\"pawns\":{\"schemaVersion\":1,\"game\":\"rimworld\",\"colonists\":[],\"deceased\":[{\"title\":\"x\"}]},\"colony\":{\"schemaVersion\":1,\"game\":\"rimworld\"}}", "pawns.deceased: name fehlt")]
        [InlineData("{\"pawns\":{\"schemaVersion\":1,\"game\":\"rimworld\",\"colonists\":[{\"name\":\"A\",\"linkedUserId\":\"twitch:1\"}],\"deceased\":[]},\"colony\":{\"schemaVersion\":1,\"game\":\"rimworld\"}}", "nur Ziffern")]
        [InlineData("{\"pawns\":{\"schemaVersion\":1,\"game\":\"rimworld\",\"colonists\":[{\"name\":\"A\",\"linkedUserId\":123}],\"deceased\":[]},\"colony\":{\"schemaVersion\":1,\"game\":\"rimworld\"}}", "nur Ziffern")]
        [InlineData("[]", "kein JSON-Objekt")]
        public void PflichtfelderWerdenGeprueft(string body, string expected) =>
            Assert.Contains(expected, KarteiValidation.Check(body));

        [Fact]
        public void ZuGrossWirdNichtGesendet()
        {
            var s = KarteiBeispiel.Snapshot();
            string lang = new string('x', 2000);
            for (int i = 0; i < 150; i++) s.Colonists.Add(new KarteiPawn { Name = "Figur " + i, Childhood = new KarteiStory { Title = "t", Description = lang } });
            string body = KarteiJson.ServerBody(s);
            Assert.StartsWith("größer als 256 KB (", KarteiValidation.Check(body));
            Assert.Null(KarteiValidation.Check(body, 1024)); // einstellbar (Server-Issue #217)
            Assert.StartsWith("größer als 64 KB", KarteiValidation.Check(body, 1)); // nicht unter 64 KB
            Assert.True(KarteiValidation.SizeKb(body) > 256);
        }

        [Theory]
        [InlineData("twitch:12345", "12345")]
        [InlineData("Twitch:9", "9")]
        [InlineData("twitch:abc", null)]
        [InlineData("youtube:12345", null)]
        [InlineData("12345", null)]
        [InlineData("twitch:", null)]
        [InlineData(null, null)]
        public void TwitchIdNurAusZiffern(string platformId, string expected) =>
            Assert.Equal(expected, KarteiValidation.UserIdFromPlatformId(platformId));

        [Fact]
        public void OhneZuschauerKeinFeldStattNull()
        {
            var s = KarteiBeispiel.Snapshot();
            string body = KarteiJson.ServerBody(s);
            Assert.DoesNotContain("\"linkedUserId\":null", body.Replace(" ", string.Empty));
            var dulli = Json.GetArray(Json.GetObject(Json.TryParseObject(body), "pawns"), "colonists")
                .Cast<Dictionary<string, object>>().Single(p => Json.GetString(p, "name") == "Dulli");
            Assert.False(dulli.ContainsKey("linkedUserId"));
            Assert.Null(KarteiValidation.Check(body));
        }

        [Fact]
        public void NullAlsIdLehntAuchDieModAb() =>
            Assert.Contains("nur Ziffern", KarteiValidation.Check("{\"pawns\":{\"schemaVersion\":1,\"game\":\"rimworld\",\"colonists\":[{\"name\":\"A\",\"linkedUserId\":null}],\"deceased\":[]},\"colony\":{\"schemaVersion\":1,\"game\":\"rimworld\"}}"));

        [Fact]
        public void VerstorbeneTragenDieIdAnDenServerAberNichtInDieVorschau()
        {
            var s = KarteiBeispiel.Snapshot();
            var server = Json.TryParseObject(KarteiJson.ServerBody(s));
            var dead = (Dictionary<string, object>)Json.GetArray(Json.GetObject(server, "pawns"), "deceased")[0];
            Assert.True(KarteiValidation.IsDigits(Json.GetString(dead, "linkedUserId")));
            // immer als Text, nie als Zahl (der Server lehnt eine Zahl ab)
            Assert.Matches("\"linkedUserId\":\\s*\"\\d+\"", KarteiJson.ServerBody(s));
            Assert.DoesNotMatch("\"linkedUserId\":\\s*\\d", KarteiJson.ServerBody(s));
            Assert.DoesNotContain("linkedUserId", KarteiJson.Pawns(s, forServer: false, withTimestamp: true));
        }

        [Fact]
        public void LeereKolonieIstLeer()
        {
            Assert.True(new KarteiSnapshot().IsEmpty);
            var nurVerstorbene = new KarteiSnapshot();
            nurVerstorbene.Deceased.Add(new KarteiPawn { Name = "Rübe" });
            Assert.False(nurVerstorbene.IsEmpty);
            Assert.False(KarteiBeispiel.Snapshot().IsEmpty);
        }

        [Fact]
        public void NurGeaenderterStandGehtRaus()
        {
            var g = new KarteiSendGate();
            Assert.True(g.TryTake("a", force: false));
            Assert.False(g.TryTake("a", force: false));
            Assert.True(g.TryTake("a", force: true));
            Assert.True(g.TryTake("b", force: false));
        }

        [Fact]
        public void NachFehlerAmWegErneut()
        {
            var g = new KarteiSendGate();
            g.TryTake("a", false);
            g.OnReply("a", KarteiReply.Parse(0, null));
            Assert.True(g.TryTake("a", false));
        }

        [Fact]
        public void NachAbgelehntemInhaltErstBeiAenderung()
        {
            var g = new KarteiSendGate();
            g.TryTake("a", false);
            g.OnReply("a", KarteiReply.Parse(400, "{\"ok\":false,\"reason\":\"invalid\"}"));
            Assert.False(g.TryTake("a", false));
            Assert.True(g.TryTake("b", false));
        }

        [Fact]
        public void SpaeteAntwortAufAeltereStaendeAendertNichts()
        {
            var g = new KarteiSendGate();
            g.TryTake("a", false);
            g.TryTake("b", false);
            g.OnReply("a", KarteiReply.Parse(0, null));
            Assert.False(g.TryTake("b", false));
        }

        [Fact]
        public void NachHelloAuchUnveraendertSofortErneut()
        {
            var g = new KarteiSendGate();
            g.TryTake("a", false);
            g.OnReply("a", KarteiReply.Parse(200, "{\"ok\":true,\"status\":\"scheduled\"}"));
            Assert.False(g.TryTake("a", false));
            g.OnHello();
            Assert.True(g.BuildNow);
            Assert.True(g.TryTake("a", false));
            Assert.False(g.BuildNow);
            Assert.False(g.TryTake("a", false));
        }
        }
}
