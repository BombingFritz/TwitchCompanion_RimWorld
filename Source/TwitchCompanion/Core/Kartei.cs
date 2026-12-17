// SPDX-License-Identifier: AGPL-3.0-or-later
// Twitch Companion for RimWorld – Daten für die Stream-Kartei (Personalakten und Kolonie-Statistik; Spec docs/specs/kartei.md).
// Format ist ein Vorschlag der Mod (Server-Spec stream-kartei.md, Stufe 2: „Inhalt und Felder entscheiden Mod und Nutzer“).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace TwitchCompanion.RimWorld.Core
{
    public sealed class KarteiSkill
    {
        public string Name;
        public int Level;
        /// <summary>„keine“, „Interesse“, „Leidenschaft“.</summary>
        public string Passion;
        public bool Disabled;
    }

    public sealed class KarteiStory
    {
        public string Title;
        public string Description;
    }

    public sealed class KarteiCondition
    {
        public string Label;
        public string Part;
    }

    public sealed class KarteiRelation
    {
        public string Label;
        /// <summary>Kennung (<see cref="KarteiPawn.Id"/>) der anderen Figur. Keine Namen: Die Website setzt den Namen aus der
        /// veröffentlichten Liste ein; fehlt die Figur dort (etwa wegen <c>!privat</c>), zeigt sie die Beziehung nicht (#57).</summary>
        public string OtherId;
    }

    /// <summary>Beziehung im sozialen Geflecht: <c>def</c> aus dem Spiel (z. B. <c>Spouse</c>), <c>label</c> deutsch aus Sicht der Figur.</summary>
    public sealed class KarteiSocialRelation
    {
        public string Def, Label;
    }

    /// <summary>Verbindung zu einer anderen Figur des Stands (Spec kartei.md, „Soziales Geflecht“).</summary>
    public sealed class KarteiSocial
    {
        public string OtherId;
        /// <summary>Meinung dieser Figur über die andere (−100 bis 100), <c>null</c>, wenn eine der beiden verstorben ist.</summary>
        public int? Opinion;
        public List<KarteiSocialRelation> Relations = new List<KarteiSocialRelation>();
    }

    /// <summary>Verwandte Person außerhalb der Kolonie. <c>Ref</c> bezeichnet im ganzen Stand dieselbe Person.</summary>
    public sealed class KarteiFamilyOutside
    {
        public string Ref, Name, Def, Label;
        public bool Dead;
    }

    /// <summary>Wann eine Verbindung ins Geflecht kommt.</summary>
    public static class KarteiSocialRules
    {
        /// <summary>Mit Beziehung immer; sonst, wenn die Meinung mindestens die halbe Grenze für Freund bzw. Rivale erreicht (Spec: ab ±10).</summary>
        public static bool Include(int relationCount, int? opinion, int friendThreshold, int rivalThreshold)
        {
            if (relationCount > 0) return true;
            if (!opinion.HasValue) return false;
            return opinion.Value * 2 >= friendThreshold || opinion.Value * 2 <= rivalThreshold;
        }
    }

    /// <summary>Personalakte einer Figur. Nur Spieldaten, keine Twitch-Daten (Server-Spec stream-kartei.md).</summary>
    public sealed class KarteiPawn
    {
        /// <summary>Neutrale Kennung aus dem Spiel („p“ + <c>thingIDNumber</c>), ohne Bezug zum Zuschauer. Verweise auf Figuren laufen nur hierüber (#57).</summary>
        public string Id;
        public string Name, NameFirst, NameNick, NameLast;
        public string Title;
        public string GenderLabel;
        public int? AgeBiological, AgeChronological;
        public string Xenotype;
        public KarteiStory Childhood, Adulthood;
        public List<string> Traits = new List<string>();
        public List<KarteiSkill> Skills = new List<KarteiSkill>();
        public List<KarteiCondition> Health = new List<KarteiCondition>();
        /// <summary>Stimmung in Prozent, <c>null</c> wenn unbekannt (z. B. verstorben).</summary>
        public int? Mood;
        public string StatusLabel;
        public string Weapon;
        public List<string> Apparel = new List<string>();
        public List<KarteiRelation> Relations = new List<KarteiRelation>();
        /// <summary>Soziales Geflecht: Verbindungen zu anderen Figuren des Stands, nur über Kennungen.</summary>
        public List<KarteiSocial> Social = new List<KarteiSocial>();
        /// <summary>Verwandte außerhalb der Kolonie, mit Namen (Nutzer, 17.12.2026), bei bekannten <c>!privat</c>-Zuschauern ohne.</summary>
        public List<KarteiFamilyOutside> FamilyOutside = new List<KarteiFamilyOutside>();
        public int KillsHumanlike, KillsAnimals;
        public double DaysAsColonist;
        /// <summary>Gehört zu einem Zuschauer (ohne zu sagen, zu welchem).</summary>
        public bool ViewerLinked;
        /// <summary>Nur für den Server: Twitch-ID des verknüpften Zuschauers, damit er bei <c>!privat</c> ausblenden kann. Wird nie veröffentlicht.</summary>
        public string LinkedUserId;
        /// <summary>Spieldatum des Todes als Text, nur bei Verstorbenen.</summary>
        public string DiedLabel;
    }

    /// <summary>Summe einer Sorte von Vorräten (Spec kartei.md, „Vorräte“): Stückzahl und Marktwert in Silber.</summary>
    public sealed class KarteiSupplyGroup
    {
        public string Key, Label;
        public int Count;
        public float Value;
    }

    /// <summary>Sorten der Vorräte in fester Reihenfolge; <c>Add</c> zählt zusammen (Summen je Sorte, Nutzer 17.12.2026).</summary>
    public sealed class KarteiSupplies
    {
        public static readonly string[] Keys = { "food", "meals", "medicine", "drugs", "weapons", "apparel", "resources", "silver" };
        public float? Nutrition;
        private readonly Dictionary<string, KarteiSupplyGroup> _groups = new Dictionary<string, KarteiSupplyGroup>();

        public void Add(string key, string label, int count, float value)
        {
            if (key == null || Array.IndexOf(Keys, key) < 0 || count <= 0) return;
            if (!_groups.TryGetValue(key, out KarteiSupplyGroup g)) _groups[key] = g = new KarteiSupplyGroup { Key = key, Label = label };
            if (g.Label == null) g.Label = label;
            g.Count += count;
            g.Value += Math.Max(0f, value);
        }

        /// <summary>Sorten mit Bestand, in der Reihenfolge von <see cref="Keys"/>.</summary>
        public List<KarteiSupplyGroup> Groups => Keys.Where(_groups.ContainsKey).Select(k => _groups[k]).ToList();
    }

    /// <summary>Tier der Kolonie (Spec kartei.md, „Tiere“). Verweise nur über Kennungen.</summary>
    public sealed class KarteiAnimal
    {
        public string Id, Name, Species, GenderLabel, LifeStage;
        public int? AgeBiological;
        public List<string> Trainings = new List<string>();
        /// <summary>Kennung einer Figur aus pawns.json (<c>p…</c>), an die das Tier gebunden ist.</summary>
        public string BondedWithId;
        public string MotherId, FatherId;
        public List<KarteiCondition> Health = new List<KarteiCondition>();
    }

    /// <summary>Verstorbenes Tier, nur als Elternteil eines lebenden (Kennung, Name, Art).</summary>
    public sealed class KarteiAnimalDeceased
    {
        public string Id, Name, Species;
    }

    /// <summary>Kürzen der Tierliste auf höchstens <see cref="Max"/> Einträge.</summary>
    public static class KarteiAnimals
    {
        public const int Max = 300;

        /// <summary>
        /// Sortiert nach Art und Name; bei mehr als <see cref="Max"/> Tieren bleiben zuerst die mit Namen oder Bindung.
        /// Gibt zurück, ob gekürzt wurde.
        /// </summary>
        public static bool SortAndTrim(List<KarteiAnimal> animals)
        {
            animals.RemoveAll(a => a == null || a.Id == null);
            bool trimmed = animals.Count > Max;
            if (trimmed)
            {
                List<KarteiAnimal> keep = animals.OrderByDescending(a => a.Name != null || a.BondedWithId != null).Take(Max).ToList();
                animals.Clear();
                animals.AddRange(keep);
            }
            animals.Sort((a, b) =>
            {
                int c = string.Compare(a.Species ?? "", b.Species ?? "", StringComparison.CurrentCulture);
                if (c != 0) return c;
                if ((a.Name == null) != (b.Name == null)) return a.Name == null ? 1 : -1;
                c = string.Compare(a.Name ?? "", b.Name ?? "", StringComparison.CurrentCulture);
                return c != 0 ? c : string.CompareOrdinal(a.Id, b.Id);
            });
            return trimmed;
        }
    }

    /// <summary>
    /// Wörterbuch für Wiki-Links (Spec kartei.md, „Wiki-Links“): angezeigter Begriff (Spielsprache) → englischer Name,
    /// mit dem die Website das englische RimWorld-Wiki durchsucht. Erster Eintrag je Begriff gilt.
    /// </summary>
    public sealed class KarteiWiki
    {
        private readonly List<KeyValuePair<string, string>> _entries = new List<KeyValuePair<string, string>>();
        private readonly HashSet<string> _keys = new HashSet<string>();

        public void Add(string shown, string english)
        {
            shown = shown?.Trim();
            english = english?.Trim();
            if (string.IsNullOrEmpty(shown) || string.IsNullOrEmpty(english) || english.Length > 80 || !_keys.Add(shown)) return;
            _entries.Add(new KeyValuePair<string, string>(shown, char.ToUpperInvariant(english[0]) + english.Substring(1)));
        }

        public int Count => _entries.Count;
        public IEnumerable<KeyValuePair<string, string>> Entries => _entries;
        public string this[string shown] => _entries.FirstOrDefault(e => e.Key == shown).Value;
    }

    public sealed class KarteiColony
    {
        public KarteiWiki Wiki = new KarteiWiki();
        /// <summary>Tiere der Spielerfraktion auf allen Karten und in Karawanen; <c>null</c>, wenn nicht ermittelt.</summary>
        public List<KarteiAnimal> ColonyAnimals;
        public List<KarteiAnimalDeceased> ColonyAnimalsDeceased = new List<KarteiAnimalDeceased>();
        public bool ColonyAnimalsTruncated;
        /// <summary>Vorräte der Heimatkarte, <c>null</c> ohne Heimatkarte.</summary>
        public KarteiSupplies Supplies;
        public string ColonyName, FactionName;
        public string DateLabel;
        public int DaysPassed;
        public string Storyteller, Difficulty, Biome;
        public float WealthTotal, WealthItems, WealthBuildings, WealthPawns;
        public int Colonists, Prisoners, Animals, Deceased;
        public int? AverageMood;
        public float? ColonyKarma;
        public string ColonyKarmaLabel;
        public List<string> Mods = new List<string>();
    }

    public sealed class KarteiSnapshot
    {
        public const int SchemaVersion = 1;
        public string GameVersion;
        public DateTime GeneratedAtUtc;
        public List<KarteiPawn> Colonists = new List<KarteiPawn>();
        /// <summary>Verstorbene (Nutzer, 24.11.2026: „Verstorbene“, auf der Seite „Wir gedenken: …“).</summary>
        public List<KarteiPawn> Deceased = new List<KarteiPawn>();
        public KarteiColony Colony = new KarteiColony();
        /// <summary>Grenzen des Spiels für „Freund“ und „Rivale“ (<c>Pawn_RelationsTracker</c>).</summary>
        public int FriendThreshold = 20, RivalThreshold = -20;
        /// <summary>Wiki-Wörterbuch für pawns.json (Begriffe der Personalakten).</summary>
        public KarteiWiki Wiki = new KarteiWiki();

        /// <summary>
        /// Weder Kolonisten noch Verstorbene, etwa während eine neue Kolonie angelegt wird. So ein Stand geht nicht an den Server,
        /// sonst zeigt die Website eine leere Kolonie (Stream vom 02.12.2026, Nutzer 11.12.2026).
        /// </summary>
        public bool IsEmpty => Colonists.Count == 0 && Deceased.Count == 0;

        /// <summary>
        /// Entfernt Figuren der bekannten <c>!privat</c>-Zuschauer und alle Beziehungen, deren andere Figur danach nicht in
        /// <see cref="Colonists"/> oder <see cref="Deceased"/> steht (#57). So nennt der Stand keine Figur, die er nicht zeigt.
        /// </summary>
        public void ApplyPrivacy(ICollection<string> privateUserIds)
        {
            Predicate<KarteiPawn> hidden = p => p == null || (p.LinkedUserId != null && privateUserIds != null && privateUserIds.Contains(p.LinkedUserId));
            Colonists.RemoveAll(hidden);
            Deceased.RemoveAll(hidden);
            var shown = new HashSet<string>(Colonists.Concat(Deceased).Where(p => p.Id != null).Select(p => p.Id));
            foreach (KarteiPawn p in Colonists.Concat(Deceased))
            {
                p.Relations.RemoveAll(r => r == null || r.OtherId == null || r.OtherId == p.Id || !shown.Contains(r.OtherId));
                p.Social.RemoveAll(x => x == null || x.OtherId == null || x.OtherId == p.Id || !shown.Contains(x.OtherId));
                p.FamilyOutside.RemoveAll(f => f == null || f.Ref == null || f.Label == null);
            }
        }
    }

    /// <summary>JSON für den Server (Vorschlag) und Vergleich, ob sich etwas geändert hat.</summary>
    public static class KarteiJson
    {
        /// <summary>
        /// Personalakten (<c>rimworld/pawns.json</c>). <paramref name="forServer"/>: mit <c>linkedUserId</c> (nur lokal an
        /// den Server, der sie vor dem Veröffentlichen entfernt); sonst ohne.
        /// </summary>
        public static string Pawns(KarteiSnapshot s, bool forServer, bool withTimestamp = true)
        {
            var w = new Writer();
            w.Open();
            w.Num("schemaVersion", KarteiSnapshot.SchemaVersion).Str("game", "rimworld").Str("gameVersion", s.GameVersion);
            if (withTimestamp) w.Str("generatedAt", Iso(s.GeneratedAtUtc));
            w.Key("socialThresholds"); w.Open(); w.Num("friend", s.FriendThreshold).Num("rival", s.RivalThreshold); w.CloseInner();
            w.Arr("colonists", s.Colonists, p => PawnObject(w, p, forServer));
            w.Arr("deceased", s.Deceased, p => PawnObject(w, p, forServer));
            WikiObject(w, s.Wiki);
            return w.Close();
        }

        /// <summary>Kolonie-Statistik für die Unterseite (<c>rimworld/colony.json</c>).</summary>
        public static string Colony(KarteiSnapshot s, bool withTimestamp = true)
        {
            KarteiColony c = s.Colony;
            var w = new Writer();
            w.Open();
            w.Num("schemaVersion", KarteiSnapshot.SchemaVersion).Str("game", "rimworld").Str("gameVersion", s.GameVersion);
            if (withTimestamp) w.Str("generatedAt", Iso(s.GeneratedAtUtc));
            w.Str("colonyName", c.ColonyName).Str("factionName", c.FactionName).Str("dateLabel", c.DateLabel).Num("daysPassed", c.DaysPassed)
             .Str("storyteller", c.Storyteller).Str("difficulty", c.Difficulty).Str("biome", c.Biome);
            w.Key("wealth"); w.Open();
            w.Num("total", Round(c.WealthTotal)).Num("items", Round(c.WealthItems)).Num("buildings", Round(c.WealthBuildings)).Num("pawns", Round(c.WealthPawns));
            w.CloseInner();
            w.Num("colonists", c.Colonists).Num("prisoners", c.Prisoners).Num("animals", c.Animals).Num("deceased", c.Deceased)
             .NumOrNull("averageMood", c.AverageMood);
            w.Key("colonyKarma");
            if (c.ColonyKarma.HasValue) { w.Open(); w.Num("value", Round(c.ColonyKarma.Value)).Str("label", c.ColonyKarmaLabel); w.CloseInner(); }
            else w.Raw("null");
            w.StrArr("mods", c.Mods);
            if (c.ColonyAnimals != null)
            {
                w.Arr("colonyAnimals", c.ColonyAnimals, a =>
                {
                    w.Open();
                    w.Str("id", a.Id).Str("name", a.Name).Str("species", a.Species).Str("genderLabel", a.GenderLabel)
                     .NumOrNull("ageBiological", a.AgeBiological).Str("lifeStage", a.LifeStage).StrArr("trainings", a.Trainings)
                     .Str("bondedWithId", a.BondedWithId).Str("motherId", a.MotherId).Str("fatherId", a.FatherId);
                    w.Arr("health", a.Health, h => { w.Open(); w.Str("label", h.Label).Str("part", h.Part); w.CloseInner(); });
                    w.CloseInner();
                });
                w.Arr("colonyAnimalsDeceased", c.ColonyAnimalsDeceased, d => { w.Open(); w.Str("id", d.Id).Str("name", d.Name).Str("species", d.Species); w.CloseInner(); });
                w.Bool("colonyAnimalsTruncated", c.ColonyAnimalsTruncated);
            }
            WikiObject(w, c.Wiki);
            w.Key("supplies");
            if (c.Supplies == null) w.Raw("null");
            else
            {
                w.Open();
                w.Key("nutrition");
                if (c.Supplies.Nutrition.HasValue) w.Raw(Math.Round(c.Supplies.Nutrition.Value, 1).ToString("0.#", CultureInfo.InvariantCulture)); else w.Raw("null");
                w.Arr("groups", c.Supplies.Groups, g => { w.Open(); w.Str("key", g.Key).Str("label", g.Label).Num("count", g.Count).Num("value", Round(g.Value)); w.CloseInner(); });
                w.CloseInner();
            }
            return w.Close();
        }

        private static void PawnObject(Writer w, KarteiPawn p, bool forServer)
        {
            w.Open();
            w.Str("id", p.Id).Str("name", p.Name).Str("nameFirst", p.NameFirst).Str("nameNick", p.NameNick).Str("nameLast", p.NameLast)
             .Str("title", p.Title).Str("genderLabel", p.GenderLabel).NumOrNull("ageBiological", p.AgeBiological).NumOrNull("ageChronological", p.AgeChronological)
             .Str("xenotype", p.Xenotype).Str("statusLabel", p.StatusLabel).NumOrNull("mood", p.Mood);
            Story(w, "childhood", p.Childhood);
            Story(w, "adulthood", p.Adulthood);
            w.StrArr("traits", p.Traits);
            w.Arr("skills", p.Skills, k => { w.Open(); w.Str("name", k.Name).Num("level", k.Level).Str("passion", k.Passion).Bool("disabled", k.Disabled); w.CloseInner(); });
            w.Arr("health", p.Health, h => { w.Open(); w.Str("label", h.Label).Str("part", h.Part); w.CloseInner(); });
            w.Str("weapon", p.Weapon).StrArr("apparel", p.Apparel);
            w.Arr("relations", p.Relations, r => { w.Open(); w.Str("label", r.Label).Str("otherId", r.OtherId); w.CloseInner(); });
            w.Arr("social", p.Social, x =>
            {
                w.Open(); w.Str("otherId", x.OtherId).NumOrNull("opinion", x.Opinion);
                w.Arr("relations", x.Relations, r => { w.Open(); w.Str("def", r.Def).Str("label", r.Label); w.CloseInner(); });
                w.CloseInner();
            });
            w.Arr("familyOutside", p.FamilyOutside, f => { w.Open(); w.Str("ref", f.Ref).Str("name", f.Name).Str("def", f.Def).Str("label", f.Label).Bool("dead", f.Dead); w.CloseInner(); });
            w.Num("killsHumanlike", p.KillsHumanlike).Num("killsAnimals", p.KillsAnimals).Num("daysAsColonist", Math.Round(p.DaysAsColonist, 1))
             .Bool("viewerLinked", p.ViewerLinked).Str("diedLabel", p.DiedLabel);
            // Ohne Zuschauer kein Feld (nicht null): Der Server nimmt linkedUserId nur fehlend oder als Text aus Ziffern an.
            if (forServer && p.LinkedUserId != null) w.Str("linkedUserId", p.LinkedUserId);
            w.CloseInner();
        }

        private static void WikiObject(Writer w, KarteiWiki wiki)
        {
            w.Key("wiki"); w.Open();
            foreach (KeyValuePair<string, string> e in wiki.Entries) w.Str(e.Key, e.Value);
            w.CloseInner();
        }

        private static void Story(Writer w, string key, KarteiStory s)
        {
            w.Key(key);
            if (s == null) { w.Raw("null"); return; }
            w.Open(); w.Str("title", s.Title).Str("description", s.Description); w.CloseInner();
        }

        /// <summary>Körper für <c>POST /api/kartei/rimworld</c> (Server-Spec <c>stream-kartei.md</c>, Stufe 2): beide Teile, Personalakten mit <c>linkedUserId</c>.</summary>
        public static string ServerBody(KarteiSnapshot s) => "{\"pawns\":" + Pawns(s, forServer: true) + ",\"colony\":" + Colony(s) + "}";

        /// <summary>Fingerabdruck ohne Zeitstempel: gleich, wenn sich am Inhalt nichts geändert hat.</summary>
        public static string Fingerprint(KarteiSnapshot s)
        {
            using (var sha = SHA256.Create())
            {
                byte[] bytes = Encoding.UTF8.GetBytes(Pawns(s, true, false) + "\n" + Colony(s, false));
                return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", string.Empty).Substring(0, 16);
            }
        }

        private static string Iso(DateTime utc) => utc.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
        private static double Round(float v) => Math.Round(v, 0);

        /// <summary>Kleiner JSON-Schreiber mit Kommasetzung; Texte über <see cref="Json.Quote"/>.</summary>
        private sealed class Writer
        {
            private readonly StringBuilder _sb = new StringBuilder();
            private readonly Stack<bool> _first = new Stack<bool>();

            public void Open() { _sb.Append('{'); _first.Push(true); }
            public void CloseInner() { _sb.Append('}'); _first.Pop(); }
            public string Close() { CloseInner(); return _sb.ToString(); }

            public void Key(string k)
            {
                if (_first.Count > 0)
                {
                    if (!_first.Peek()) _sb.Append(',');
                    _first.Pop(); _first.Push(false);
                }
                _sb.Append(Json.Quote(k)).Append(':');
            }

            public void Raw(string v) => _sb.Append(v);
            public Writer Str(string k, string v) { Key(k); _sb.Append(v == null ? "null" : Json.Quote(v)); return this; }
            public Writer Num(string k, double v) { Key(k); _sb.Append(v.ToString("0.###", CultureInfo.InvariantCulture)); return this; }
            public Writer NumOrNull(string k, double? v) { Key(k); _sb.Append(v.HasValue ? v.Value.ToString("0.###", CultureInfo.InvariantCulture) : "null"); return this; }
            public Writer Bool(string k, bool v) { Key(k); _sb.Append(v ? "true" : "false"); return this; }

            public Writer StrArr(string k, IEnumerable<string> values)
            {
                Key(k);
                _sb.Append('[').Append(string.Join(",", (values ?? Enumerable.Empty<string>()).Select(Json.Quote))).Append(']');
                return this;
            }

            public Writer Arr<T>(string k, IEnumerable<T> items, Action<T> write)
            {
                Key(k);
                _sb.Append('[');
                bool first = true;
                foreach (T item in items ?? Enumerable.Empty<T>())
                {
                    if (!first) _sb.Append(',');
                    first = false;
                    write(item);
                }
                _sb.Append(']');
                return this;
            }
        }
    }

    /// <summary>Wann die Mod einen neuen Stand baut: höchstens alle <c>interval</c>, und nur weiter, wenn er sich geändert hat.</summary>
    public static class KarteiSchedule
    {
        public static bool IsDue(DateTime? lastBuildUtc, DateTime nowUtc, TimeSpan interval) =>
            !lastBuildUtc.HasValue || nowUtc - lastBuildUtc.Value >= interval;
    }
}

namespace TwitchCompanion.RimWorld.Core
{
    /// <summary>
    /// Antwort von <c>POST /api/kartei/rimworld</c> (Server-Spec <c>stream-kartei.md</c>, Stufe 2, gemergt mit Server-PR #138,
    /// umgesetzt mit #139, <c>main</c> @ <c>d3a4ccc</c>).
    /// </summary>
    public sealed class KarteiReply
    {
        public bool Accepted;
        /// <summary>„scheduled“ oder „unchanged“ bei Annahme.</summary>
        public string Status;
        public DateTime? NextPublishAt;
        /// <summary>Grund einer Ablehnung: <c>invalid</c>, <c>forbidden</c>, <c>disabled</c>, <c>not_configured</c>; eigene: <c>not_supported</c>, <c>unreachable</c>, <c>http_…</c>.</summary>
        public string Reason;
        public string Error;
        /// <summary>HTTP-Status; 0, wenn der Server nicht erreichbar war.</summary>
        public int HttpStatus;

        public static KarteiReply Parse(int status, string body, string transportError = null)
        {
            var r = new KarteiReply { HttpStatus = status };
            if (status == 0) { r.Reason = "unreachable"; r.Error = transportError; return r; }
            Dictionary<string, object> o = Json.TryParseObject(body);
            if (status == 404 && (o == null || !o.ContainsKey("reason"))) { r.Reason = "not_supported"; return r; }
            if (status == 200 && o != null && Json.GetBool(o, "ok"))
            {
                r.Accepted = true;
                r.Status = Json.GetString(o, "status");
                r.NextPublishAt = Json.GetTime(o, "nextPublishAt");
                return r;
            }
            // Jeder 403 heißt „verboten“, auch ohne reason (fremde Herkunft, allgemeiner Zugriffsschutz des Servers).
            r.Reason = status == 403 ? "forbidden"
                : Json.GetString(o, "reason") ?? (status == 413 || status == 415 || status == 400 ? "invalid" : "http_" + status);
            r.Error = Json.GetString(o, "error");
            return r;
        }

        /// <summary>Denselben Stand später erneut senden? Nur, wenn es am Weg lag (nicht erreichbar, Modul aus, älterer Server), nicht am Inhalt.</summary>
        public bool RetrySameContent =>
            !Accepted && (Reason == "unreachable" || Reason == "disabled" || Reason == "not_configured" || Reason == "not_supported" || HttpStatus >= 500);

        public string Describe()
        {
            if (Accepted)
                return Status == "unchanged" ? "unverändert, nichts zu veröffentlichen"
                    : "angenommen" + (NextPublishAt.HasValue ? ", geht um " + NextPublishAt.Value.ToLocalTime().ToString("HH:mm") + " raus" : string.Empty);
            switch (Reason)
            {
                case "not_supported": return "Server zu alt, kennt die Stream-Kartei für RimWorld noch nicht (ab Server-main d3a4ccc)";
                case "unreachable": return "Server nicht erreichbar";
                case "disabled": return "Stream-Kartei im Server ausgeschaltet";
                case "not_configured": return "Stream-Kartei im Server nicht eingerichtet (Token oder Repository fehlt)";
                case "forbidden": return "Server lehnt ab (nur lokal erlaubt)";
                case "error": return "Fehler im Server, später erneut";
                case "invalid": return "Server lehnt den Stand ab: " + Error;
                default: return "nicht angenommen (" + Reason + (string.IsNullOrEmpty(Error) ? string.Empty : ": " + Error) + ")";
            }
        }
    }

    /// <summary>Prüft den Körper vor dem Senden nach den Pflichtfeldern der Server-Spec (<c>stream-kartei.md</c>, Stufe 2).</summary>
    public static class KarteiValidation
    {
        /// <summary>
        /// Vorgabe für die größte Sendung in KB, wie der Server (Server-Spec, „Größe: höchstens 256 KB“). Der Server schützt so
        /// seinen lokalen Endpunkt vor versehentlich riesigen Anfragen. In den Mod-Einstellungen änderbar, damit die Mod einer
        /// höheren Grenze des Servers folgen kann (Server-Issue BombingFritz/Twitch-Companion-JS-server#217).
        /// </summary>
        public const int DefaultMaxKb = 256;
        public const int MinMaxKb = 64, MaxMaxKb = 8192;

        /// <summary>Größe des Körpers in KB (aufgerundet).</summary>
        public static int SizeKb(string body) => string.IsNullOrEmpty(body) ? 0 : (Encoding.UTF8.GetByteCount(body) + 1023) / 1024;

        /// <summary><c>null</c>, wenn der Körper passt, sonst ein kurzer Grund. <paramref name="maxKb"/>: Grenze aus den Einstellungen.</summary>
        public static string Check(string body, int maxKb = DefaultMaxKb)
        {
            if (string.IsNullOrEmpty(body)) return "leer";
            maxKb = Math.Max(MinMaxKb, Math.Min(MaxMaxKb, maxKb));
            if (Encoding.UTF8.GetByteCount(body) > maxKb * 1024) return "größer als " + maxKb + " KB (" + SizeKb(body) + " KB)";
            Dictionary<string, object> o = Json.TryParseObject(body);
            if (o == null) return "kein JSON-Objekt";
            Dictionary<string, object> pawns = Json.GetObject(o, "pawns"), colony = Json.GetObject(o, "colony");
            if (pawns == null || colony == null) return "pawns und colony erwartet";
            foreach (var (part, name) in new[] { (pawns, "pawns"), (colony, "colony") })
            {
                if (Json.GetNumber(part, "schemaVersion") != 1) return name + ".schemaVersion muss 1 sein";
                if (Json.GetString(part, "game") != "rimworld") return name + ".game muss rimworld sein";
            }
            foreach (string list in new[] { "colonists", "deceased" })
            {
                List<object> items = Json.GetArray(pawns, list);
                if (items == null) return "pawns." + list + " fehlt";
                foreach (object item in items)
                {
                    if (!(item is Dictionary<string, object> p)) return "pawns." + list + ": Eintrag ist kein Objekt";
                    if (string.IsNullOrWhiteSpace(Json.GetString(p, "name"))) return "pawns." + list + ": name fehlt";
                    if (p.TryGetValue("linkedUserId", out object id) && !(id is string s && IsDigits(s)))
                        return "pawns." + list + ": linkedUserId nur Ziffern";
                }
            }
            return null;
        }

        public static bool IsDigits(string s) => !string.IsNullOrEmpty(s) && s.All(char.IsDigit);

        /// <summary>Twitch-ID aus der Plattform-ID von RICS („twitch:123“); nur Ziffern, sonst <c>null</c>.</summary>
        public static string UserIdFromPlatformId(string platformId)
        {
            if (string.IsNullOrEmpty(platformId)) return null;
            int i = platformId.IndexOf(':');
            if (i <= 0 || !platformId.Substring(0, i).Equals("twitch", StringComparison.OrdinalIgnoreCase)) return null;
            string id = platformId.Substring(i + 1);
            return IsDigits(id) ? id : null;
        }
    }
}

namespace TwitchCompanion.RimWorld.Core
{
    /// <summary>
    /// Wann ein Stand (erneut) rausgeht: nur bei geändertem Fingerabdruck, nach einem Fehler am Weg erneut, nach einem neuen <c>hello</c>
    /// auch unverändert (der Server hält den Stand nur im Arbeitsspeicher). Reine Logik, im Hauptthread benutzt.
    /// </summary>
    public sealed class KarteiSendGate
    {
        public string LastFingerprint { get; private set; }
        /// <summary>Takt überspringen und sofort bauen (nach <c>hello</c>).</summary>
        public bool BuildNow { get; private set; }

        /// <summary><c>true</c>: Stand weitergeben und als weitergegeben merken.</summary>
        public bool TryTake(string fingerprint, bool force)
        {
            BuildNow = false;
            if (!force && fingerprint == LastFingerprint) return false;
            LastFingerprint = fingerprint;
            return true;
        }

        public void OnReply(string fingerprint, KarteiReply reply)
        {
            if (reply.RetrySameContent && fingerprint == LastFingerprint) LastFingerprint = null;
        }

        public void OnHello()
        {
            LastFingerprint = null;
            BuildNow = true;
        }
    }
}
