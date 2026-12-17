// SPDX-License-Identifier: AGPL-3.0-or-later
// Twitch Companion for RimWorld – Stand für die Stream-Kartei bauen (Spec docs/specs/kartei.md).
// Vorarbeit: Die Mod baut den Stand regelmäßig und schreibt ihn auf Wunsch als Vorschau-Datei. An den Server geht er erst,
// wenn dessen Vertrag gemergt ist (Serveranforderung, Server-Spec stream-kartei.md, Stufe 2).

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using TwitchCompanion.RimWorld.Core;
using Verse;

namespace TwitchCompanion.RimWorld
{
    internal static class KarteiExport
    {
        private const string LogPrefix = "[Twitch Companion] ";
        private static DateTime? _lastBuildUtc;
        private static readonly KarteiSendGate Gate = new KarteiSendGate();

        public static string LastResult { get; private set; }
        public static string LastSend { get; private set; }
        /// <summary>Größe der letzten Sendung an den Server in KB (0: noch keine).</summary>
        public static int LastSizeKb { get; private set; }

        /// <summary>Antwort des Servers (Hauptthread). Lag es am Weg, geht derselbe Stand beim nächsten Takt erneut raus.</summary>
        public static void OnSent(KarteiSendEvent ev)
        {
            KarteiReply r = ev.Reply;
            // Am Weg gescheitert (nicht erreichbar, Modul aus, älterer Server): beim nächsten Takt erneut. Am Inhalt gescheitert: erst wieder nach einer Änderung.
            Gate.OnReply(ev.Fingerprint, r);
            LastSend = DateTime.Now.ToString("HH:mm") + ": " + r.Describe();
            if (!r.Accepted) Log.Warning(LogPrefix + "Stream-Kartei: " + LastSend);
        }

        /// <summary>
        /// Neues <c>hello</c> der Chat-Brücke (Server neu gestartet oder neu verbunden): Der Server hält einen angenommenen Stand nur im
        /// Arbeitsspeicher. Daher beim nächsten Takt den aktuellen Stand erneut senden, auch ohne Änderung (Server-Spec, Stufe 2).
        /// </summary>
        public static void OnHello()
        {
            if (Settings.karteiSend) Gate.OnHello();
        }

        /// <summary>
        /// Schalter „An den Server senden“ eingeschaltet: sofort bauen und senden, auch wenn die Vorschau denselben Stand schon
        /// geschrieben hat (sonst gälte er als erledigt und ginge erst nach einer Änderung raus).
        /// </summary>
        public static void OnSendEnabled() => Gate.OnHello();
        public static KarteiSnapshot Last { get; private set; }

        private static CompanionSettings Settings => TwitchCompanionMod.Settings;

        /// <summary>Ordner der Vorschau: Konfigurationsordner von RimWorld, Unterordner „TwitchCompanion“.</summary>
        public static string PreviewFolder => Path.Combine(GenFilePaths.ConfigFolderPath, "TwitchCompanion");

        /// <summary>Im Hauptthread. Baut höchstens alle <c>karteiIntervalMinutes</c> einen Stand; schreibt nur bei Änderung.</summary>
        public static void Tick()
        {
            if (!(Settings.karteiPreview || Settings.karteiSend) || Current.Game == null || Find.TickManager == null) return;
            DateTime now = DateTime.UtcNow;
            if (!Gate.BuildNow && !KarteiSchedule.IsDue(_lastBuildUtc, now, TimeSpan.FromMinutes(Math.Max(1, Settings.karteiIntervalMinutes)))) return;
            _lastBuildUtc = now;
            BuildAndWrite(force: false);
        }

        /// <summary>Stand bauen und als Vorschau schreiben (Knopf in den Einstellungen: <paramref name="force"/>).</summary>
        public static void BuildAndWrite(bool force)
        {
            try
            {
                KarteiSnapshot s = Build();
                Last = s;
                if (s.IsEmpty)
                {
                    // Leere Kolonie (z. B. beim Anlegen): nichts senden und nicht als gesendet merken, die Website behält den letzten Stand.
                    LastResult = DateTime.Now.ToString("HH:mm") + ": keine Kolonisten und keine Verstorbenen, nichts gesendet";
                    if (Settings.karteiSend) LastSend = LastResult;
                    if (!force) return;
                }
                string fingerprint = KarteiJson.Fingerprint(s);
                if (!s.IsEmpty && !Gate.TryTake(fingerprint, force)) { LastResult = DateTime.Now.ToString("HH:mm") + ": unverändert"; return; }
                // An den Server nur mit eigenem Schalter, nicht im Testmodus und nie leer.
                if (!s.IsEmpty && Settings.karteiSend && !Settings.testMode && Bridge.Link != null)
                {
                    string body = KarteiJson.ServerBody(s);
                    LastSizeKb = KarteiValidation.SizeKb(body);
                    string problem = KarteiValidation.Check(body, Settings.karteiMaxKb);
                    if (problem != null)
                    {
                        LastSend = DateTime.Now.ToString("HH:mm") + ": nicht gesendet, " + problem;
                        Log.Warning(LogPrefix + "Stream-Kartei: " + LastSend);
                    }
                    else
                    {
                        Bridge.Link.SendKartei(body, fingerprint);
                        LastSend = DateTime.Now.ToString("HH:mm") + ": gesendet, Antwort steht aus";
                    }
                }
                if (!Settings.karteiPreview && !force) return;
                Directory.CreateDirectory(PreviewFolder);
                // Vorschau ohne Twitch-IDs (forServer: false).
                File.WriteAllText(Path.Combine(PreviewFolder, "kartei-rimworld-pawns.json"), KarteiJson.Pawns(s, forServer: false));
                File.WriteAllText(Path.Combine(PreviewFolder, "kartei-rimworld-colony.json"), KarteiJson.Colony(s));
                LastResult = DateTime.Now.ToString("HH:mm") + ": " + s.Colonists.Count + " Kolonisten, " + s.Deceased.Count + " Verstorbene";
                Log.Message(LogPrefix + "Stream-Kartei: Vorschau geschrieben (" + LastResult + ").");
            }
            catch (Exception ex)
            {
                LastResult = "Fehler: " + ex.Message;
                Log.Warning(LogPrefix + "Stream-Kartei: Stand nicht gebaut: " + ex);
            }
        }

        // ── Stand aus dem Spiel ───────────────────────────────────────────

        public static KarteiSnapshot Build()
        {
            var s = new KarteiSnapshot { GameVersion = VersionControl.CurrentVersionStringWithRev, GeneratedAtUtc = DateTime.UtcNow };
            Dictionary<string, string> links = ViewerLinks();
            HashSet<string> privateIds = Bridge.PrivateUserIds;

            _pawnWiki = s.Wiki;
            var pawnsById = new Dictionary<string, Pawn>();
            foreach (Pawn p in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists.OrderBy(x => x.Name?.ToStringShort))
            {
                KarteiPawn kp = FromPawn(p, links);
                if (kp != null) { s.Colonists.Add(kp); pawnsById[kp.Id] = p; }
            }
            foreach (Pawn p in DeadColonists().OrderBy(x => x.Name?.ToStringShort))
            {
                KarteiPawn kp = FromPawn(p, links);
                if (kp != null) { s.Deceased.Add(kp); pawnsById[kp.Id] = p; }
            }
            s.ApplyPrivacy(privateIds); // !privat: nie auf die Seite, auch nicht in Beziehungen anderer (#57)
            AddSocial(s, pawnsById, links, privateIds);
            s.ApplyPrivacy(privateIds); // auch das Geflecht nur zwischen Figuren des Stands
            s.Colony = ColonyStats(s);
            return s;
        }

        /// <summary>
        /// Soziales Geflecht (Spec kartei.md, „Soziales Geflecht“): je Figur alle Beziehungen und Meinungen zu den anderen
        /// Figuren des Stands, dazu Verwandte außerhalb der Kolonie. Nach <see cref="KarteiSnapshot.ApplyPrivacy"/>, damit
        /// nur Figuren vorkommen, die der Stand auch zeigt.
        /// </summary>
        private static void AddSocial(KarteiSnapshot s, Dictionary<string, Pawn> pawnsById, Dictionary<string, string> links, HashSet<string> privateIds)
        {
            s.FriendThreshold = Pawn_RelationsTracker.FriendOpinionThreshold;
            s.RivalThreshold = Pawn_RelationsTracker.RivalOpinionThreshold;
            List<KarteiPawn> all = s.Colonists.Concat(s.Deceased).Where(k => k.Id != null && pawnsById.ContainsKey(k.Id)).ToList();
            var shown = new HashSet<Pawn>(all.Select(k => pawnsById[k.Id]));
            foreach (KarteiPawn kp in all)
            {
                Pawn p = pawnsById[kp.Id];
                if (p.relations == null) continue;
                try
                {
                    foreach (KarteiPawn other in all)
                    {
                        if (other == kp) continue;
                        Pawn o = pawnsById[other.Id];
                        var rels = p.GetRelations(o).Where(r => r != null).Distinct()
                            .Select(r => new KarteiSocialRelation { Def = r.defName, Label = r.GetGenderSpecificLabelCap(o) }).ToList();
                        int? opinion = !p.Dead && !o.Dead ? p.relations.OpinionOf(o) : (int?)null;
                        if (KarteiSocialRules.Include(rels.Count, opinion, s.FriendThreshold, s.RivalThreshold))
                            kp.Social.Add(new KarteiSocial { OtherId = other.Id, Opinion = opinion, Relations = rels });
                    }
                    foreach (Pawn o in p.relations.RelatedPawns.Where(o => o != null && !shown.Contains(o) && o.RaceProps?.Humanlike == true).Distinct())
                    {
                        // !privat: Name nur, wenn die Figur keinem der Mod bekannten !privat-Zuschauer gehört.
                        bool hidden = links.TryGetValue(o.ThingID, out string pid) && privateIds.Contains(KarteiValidation.UserIdFromPlatformId(pid) ?? "");
                        foreach (PawnRelationDef r in p.GetRelations(o).Where(r => r != null && r.familyByBloodRelation).Distinct())
                            kp.FamilyOutside.Add(new KarteiFamilyOutside
                            {
                                Ref = "x" + o.thingIDNumber.ToString(System.Globalization.CultureInfo.InvariantCulture),
                                Name = hidden ? null : o.Name?.ToStringShort,
                                Def = r.defName, Label = r.GetGenderSpecificLabelCap(o), Dead = o.Dead,
                            });
                    }
                }
                catch (Exception ex)
                {
                    Log.Warning(LogPrefix + "Stream-Kartei: Geflecht einer Figur übersprungen: " + ex.Message);
                    kp.Social.Clear();
                    kp.FamilyOutside.Clear();
                }
            }
        }

        // ── Wiki-Links (Spec kartei.md, „Wiki-Links“) ──────────────────────

        private static KarteiWiki _pawnWiki = new KarteiWiki();
        private static Dictionary<string, string> _english;

        /// <summary>Trägt den angezeigten Begriff mit dem englischen Namen des Defs ins Wörterbuch ein und gibt ihn zurück.</summary>
        private static string Wiki(KarteiWiki wiki, string shown, Def def) => Wiki(wiki, shown, English(def));

        private static string Wiki(KarteiWiki wiki, string shown, string english)
        {
            if (wiki != null && shown != null && english != null) wiki.Add(shown, english);
            return shown;
        }

        /// <summary>
        /// Englischer Name eines Defs. Bei englischer Spielsprache das Label selbst; sonst der Text, den die Übersetzung
        /// beim Laden ersetzt hat (<c>DefInjection.replacedString</c>). <c>null</c>, wenn unbekannt.
        /// </summary>
        private static string English(Def def)
        {
            if (def == null) return null;
            try
            {
                if (LanguageDatabase.activeLanguage == null || LanguageDatabase.activeLanguage == LanguageDatabase.defaultLanguage) return def.label;
                if (_english == null) _english = EnglishLabels();
                for (Type t = def.GetType(); t != null && t != typeof(Def) && t != typeof(object); t = t.BaseType)
                    if (_english.TryGetValue(t.Name + "|" + def.defName, out string e)) return e;
                return _english.TryGetValue(nameof(Def) + "|" + def.defName, out string d) ? d : null;
            }
            catch (Exception ex)
            {
                Log.Warning(LogPrefix + "Stream-Kartei: englische Namen nicht lesbar: " + ex.Message);
                _english = new Dictionary<string, string>();
                return null;
            }
        }

        /// <summary>Def-Typ und defName → ersetzter englischer Text aller <c>….label</c>-Übersetzungen der aktiven Sprache.</summary>
        private static Dictionary<string, string> EnglishLabels()
        {
            var result = new Dictionary<string, string>();
            foreach (DefInjectionPackage pkg in LanguageDatabase.activeLanguage.defInjections)
            {
                if (pkg?.defType == null || pkg.injections == null) continue;
                foreach (KeyValuePair<string, DefInjectionPackage.DefInjection> kv in pkg.injections)
                {
                    DefInjectionPackage.DefInjection inj = kv.Value;
                    string path = inj?.normalizedPath ?? inj?.path;
                    if (path == null || string.IsNullOrEmpty(inj.replacedString) || !path.EndsWith(".label", StringComparison.Ordinal)) continue;
                    string defName = path.Substring(0, path.Length - ".label".Length);
                    if (defName.Length == 0 || defName.IndexOf('.') >= 0) continue;
                    result[pkg.defType.Name + "|" + defName] = inj.replacedString;
                }
            }
            return result;
        }

        /// <summary>Neutrale Kennung einer Figur für die Kartei (#57), gleichbleibend im Spielstand.</summary>
        private static string KarteiId(Pawn p) => "p" + p.thingIDNumber.ToString(System.Globalization.CultureInfo.InvariantCulture);

        private static IEnumerable<Pawn> DeadColonists() =>
            PawnsFinder.AllMapsWorldAndTemporary_AliveOrDead
                .Where(p => p != null && p.Dead && p.RaceProps?.Humanlike == true && p.Faction == Faction.OfPlayer && p.Name != null)
                .Distinct();

        private static KarteiPawn FromPawn(Pawn p, Dictionary<string, string> links)
        {
            try
            {
                var kp = new KarteiPawn
                {
                    Id = KarteiId(p),
                    Name = p.Name.ToStringShort, // Spitzname = Hauptname im Spiel, bei Zuschauer-Figuren der Twitch-Name (Nutzer, 24.11.2026)
                    GenderLabel = p.gender.GetLabel().CapitalizeFirst(),
                    AgeBiological = p.ageTracker?.AgeBiologicalYears,
                    AgeChronological = p.ageTracker?.AgeChronologicalYears,
                    Xenotype = ModsConfig.BiotechActive ? p.genes?.XenotypeLabelCap : null,
                    StatusLabel = p.Dead ? "verstorben" : p.IsCaravanMember() ? "mit einer Karawane unterwegs" : p.IsPrisoner ? "gefangen" : "in der Kolonie",
                };
                if (p.Name is NameTriple n) { kp.NameFirst = n.First; kp.NameNick = n.Nick; kp.NameLast = n.Last; }
                if (p.story != null)
                {
                    kp.Title = p.story.TitleCap;
                    kp.Childhood = Story(p.story.Childhood, p);
                    kp.Adulthood = Story(p.story.Adulthood, p);
                    kp.Traits = p.story.traits?.allTraits?.Select(t => Wiki(_pawnWiki, t.LabelCap, t.CurrentData?.untranslatedLabel ?? English(t.def))).ToList() ?? new List<string>();
                }
                if (p.skills != null)
                    foreach (SkillRecord r in p.skills.skills)
                        kp.Skills.Add(new KarteiSkill
                        {
                            Name = Wiki(_pawnWiki, r.def.LabelCap, r.def),
                            Level = r.TotallyDisabled ? 0 : r.Level,
                            Passion = r.passion == Passion.Major ? "Leidenschaft" : r.passion == Passion.Minor ? "Interesse" : "keine",
                            Disabled = r.TotallyDisabled,
                        });
                if (p.health?.hediffSet != null)
                    foreach (Hediff h in p.health.hediffSet.hediffs.Where(h => h.Visible))
                        kp.Health.Add(new KarteiCondition { Label = Wiki(_pawnWiki, h.LabelCap, h.def), Part = h.Part?.LabelCap });
                if (!p.Dead && p.needs?.mood != null) kp.Mood = (int)Math.Round(p.needs.mood.CurLevelPercentage * 100f);
                kp.Weapon = p.equipment?.Primary == null ? null : Wiki(_pawnWiki, p.equipment.Primary.LabelCap, p.equipment.Primary.def);
                if (p.apparel != null) kp.Apparel = p.apparel.WornApparel.Select(a => Wiki(_pawnWiki, a.LabelCap, a.def)).ToList();
                if (kp.Xenotype != null && p.genes?.Xenotype != null) Wiki(_pawnWiki, kp.Xenotype, p.genes.Xenotype);
                if (p.relations != null && !p.Dead)
                    foreach (Pawn other in p.relations.RelatedPawns.Where(o => o != null && o.Faction == Faction.OfPlayer && o.RaceProps?.Humanlike == true).Distinct())
                    {
                        PawnRelationDef rel = p.GetMostImportantRelation(other);
                        if (rel != null) kp.Relations.Add(new KarteiRelation { Label = rel.GetGenderSpecificLabelCap(other), OtherId = KarteiId(other) });
                    }
                if (p.records != null)
                {
                    kp.KillsHumanlike = (int)p.records.GetValue(RecordDefOf.KillsHumanlikes);
                    kp.KillsAnimals = (int)p.records.GetValue(RecordDefOf.KillsAnimals);
                    kp.DaysAsColonist = p.records.GetValue(RecordDefOf.TimeAsColonistOrColonyAnimal) / GenDate.TicksPerDay;
                }
                if (links.TryGetValue(p.ThingID, out string platformId))
                {
                    kp.ViewerLinked = true;
                    kp.LinkedUserId = KarteiValidation.UserIdFromPlatformId(platformId); // nur Ziffern (Server-Spec), auch bei Verstorbenen
                }
                return kp;
            }
            catch (Exception ex)
            {
                Log.Warning(LogPrefix + "Stream-Kartei: Akte übersprungen: " + ex.Message);
                return null;
            }
        }

        private static KarteiStory Story(BackstoryDef b, Pawn p) =>
            b == null ? null : new KarteiStory { Title = b.TitleCapFor(p.gender), Description = b.FullDescriptionFor(p).Resolve() };

        private static KarteiColony ColonyStats(KarteiSnapshot s)
        {
            var c = new KarteiColony
            {
                FactionName = Faction.OfPlayer?.Name,
                DaysPassed = GenDate.DaysPassed,
                Storyteller = Find.Storyteller?.def?.LabelCap,
                Difficulty = Find.Storyteller?.difficultyDef?.LabelCap,
                Colonists = s.Colonists.Count,
                Deceased = s.Deceased.Count,
                Mods = LoadedModManager.RunningModsListForReading.Where(m => !m.IsOfficialMod).Select(m => m.Name).ToList(),
            };
            Map home = Find.Maps?.Where(m => m.IsPlayerHome).OrderByDescending(m => m.mapPawns.FreeColonistsCount).FirstOrDefault();
            if (home != null)
            {
                c.ColonyName = home.Parent?.LabelCap;
                c.Biome = home.Biome?.LabelCap;
                c.DateLabel = GenDate.DateFullStringAt(Find.TickManager.TicksAbs, Find.WorldGrid.LongLatOf(home.Tile));
                c.WealthTotal = home.wealthWatcher.WealthTotal;
                c.WealthItems = home.wealthWatcher.WealthItems;
                c.WealthBuildings = home.wealthWatcher.WealthBuildings;
                c.WealthPawns = home.wealthWatcher.WealthPawns;
                c.Prisoners = home.mapPawns.PrisonersOfColonyCount;
                c.Animals = home.mapPawns.SpawnedColonyAnimals.Count;
                c.Supplies = Supplies(home);
            }
            Wiki(c.Wiki, c.Storyteller, Find.Storyteller?.def);
            Wiki(c.Wiki, c.Difficulty, Find.Storyteller?.difficultyDef);
            Wiki(c.Wiki, c.Biome, home?.Biome);
            AddAnimals(c);
            List<int> moods = s.Colonists.Where(p => p.Mood.HasValue).Select(p => p.Mood.Value).ToList();
            c.AverageMood = moods.Count > 0 ? (int?)Math.Round(moods.Average()) : null;
            if (Settings.karmaEnabled)
            {
                c.ColonyKarma = KarmaKeeper.ColonyValue;
                c.ColonyKarmaLabel = ColonyKarma.Word(c.ColonyKarma.Value);
            }
            return c;
        }

        /// <summary>
        /// Tiere der Kolonie (Spec kartei.md, „Tiere“): alle Tiere der Spielerfraktion auf Karten, in Karawanen und unterwegs,
        /// mit Eltern (Stammbaum, soweit in der Kolonie geboren) und Bindung. Verstorbene Tiere nur als Eltern eines lebenden.
        /// </summary>
        private static void AddAnimals(KarteiColony c)
        {
            try
            {
                var list = new List<KarteiAnimal>();
                var deadParents = new Dictionary<string, KarteiAnimalDeceased>();
                foreach (Pawn a in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction.Where(x => x?.RaceProps != null && x.RaceProps.Animal).Distinct())
                {
                    var ka = new KarteiAnimal
                    {
                        Id = AnimalId(a),
                        Name = AnimalName(a),
                        Species = a.def == null ? null : Wiki(c.Wiki, a.def.LabelCap, a.def),
                        GenderLabel = a.gender.GetLabel(animal: true).CapitalizeFirst(),
                        AgeBiological = a.ageTracker?.AgeBiologicalYears,
                        LifeStage = a.ageTracker?.CurLifeStage?.LabelCap,
                    };
                    if (a.training != null)
                        ka.Trainings = DefDatabase<TrainableDef>.AllDefsListForReading.Where(t => a.training.HasLearned(t)).Select(t => Wiki(c.Wiki, t.LabelCap, t)).ToList();
                    Pawn bond = a.relations?.GetFirstDirectRelationPawn(PawnRelationDefOf.Bond);
                    if (bond != null && bond.RaceProps?.Humanlike == true) ka.BondedWithId = KarteiId(bond); // Website zeigt sie nur, wenn die Figur in pawns.json steht
                    foreach (bool mother in new[] { true, false })
                    {
                        Pawn parent = mother ? a.GetMother() : a.GetFather();
                        if (parent == null || parent.RaceProps?.Animal != true) continue;
                        string id = AnimalId(parent);
                        if (mother) ka.MotherId = id; else ka.FatherId = id;
                        if (parent.Dead && parent.Faction == Faction.OfPlayer && !deadParents.ContainsKey(id))
                            deadParents[id] = new KarteiAnimalDeceased { Id = id, Name = AnimalName(parent), Species = parent.def?.LabelCap };
                    }
                    if (a.health?.hediffSet != null)
                        foreach (Hediff h in a.health.hediffSet.hediffs.Where(h => h.Visible))
                            ka.Health.Add(new KarteiCondition { Label = Wiki(c.Wiki, h.LabelCap, h.def), Part = h.Part?.LabelCap });
                    list.Add(ka);
                }
                c.ColonyAnimalsTruncated = KarteiAnimals.SortAndTrim(list);
                c.ColonyAnimals = list;
                var shown = new HashSet<string>(list.SelectMany(x => new[] { x.MotherId, x.FatherId }).Where(x => x != null));
                c.ColonyAnimalsDeceased = deadParents.Values.Where(d => shown.Contains(d.Id)).OrderBy(d => d.Species).ThenBy(d => d.Name).ToList();
            }
            catch (Exception ex)
            {
                Log.Warning(LogPrefix + "Stream-Kartei: Tiere nicht erfasst: " + ex.Message);
                c.ColonyAnimals = null;
            }
        }

        private static string AnimalId(Pawn a) => "a" + a.thingIDNumber.ToString(System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>Name nur, wenn das Tier einen bekommen hat; sonst <c>null</c> (die Website fasst unbenannte je Art zusammen).</summary>
        private static string AnimalName(Pawn a) => a.Name != null && !a.Name.Numerical ? a.Name.ToStringShort : null;

        /// <summary>
        /// Vorräte der Heimatkarte (Spec kartei.md, „Vorräte“): was in Lagerzonen und Regalen liegt, als Summe je Sorte.
        /// Reihenfolge der Prüfung: Silber, Mahlzeiten, Medizin, Drogen, Waffen, Kleidung, Nahrung, Rohstoffe.
        /// </summary>
        private static KarteiSupplies Supplies(Map home)
        {
            var sup = new KarteiSupplies();
            try
            {
                sup.Nutrition = home.resourceCounter?.TotalHumanEdibleNutrition;
                foreach (Thing t in home.listerThings.ThingsInGroup(ThingRequestGroup.HaulableEver))
                {
                    if (t?.def == null || t is Pawn || t is Corpse || !t.IsInAnyStorage()) continue;
                    ThingDef d = t.def;
                    string key; string label;
                    if (d == ThingDefOf.Silver) { key = "silver"; label = d.LabelCap; }
                    else if (d.ingestible != null && d.ingestible.IsMeal) { key = "meals"; label = "Mahlzeiten"; }
                    else if (d.IsWithinCategory(ThingCategoryDefOf.Medicine)) { key = "medicine"; label = ThingCategoryDefOf.Medicine.LabelCap; }
                    else if (d.IsWithinCategory(ThingCategoryDefOf.Drugs)) { key = "drugs"; label = ThingCategoryDefOf.Drugs.LabelCap; }
                    else if (d.IsWithinCategory(ThingCategoryDefOf.Weapons)) { key = "weapons"; label = ThingCategoryDefOf.Weapons.LabelCap; }
                    else if (d.IsWithinCategory(ThingCategoryDefOf.Apparel)) { key = "apparel"; label = ThingCategoryDefOf.Apparel.LabelCap; }
                    else if (d.IsWithinCategory(ThingCategoryDefOf.Foods)) { key = "food"; label = ThingCategoryDefOf.Foods.LabelCap; }
                    else if (d.IsWithinCategory(ThingCategoryDefOf.ResourcesRaw) || d.IsWithinCategory(ThingCategoryDefOf.Manufactured)) { key = "resources"; label = "Rohstoffe"; }
                    else continue;
                    sup.Add(key, label, t.stackCount, t.MarketValue * t.stackCount);
                }
            }
            catch (Exception ex)
            {
                Log.Warning(LogPrefix + "Stream-Kartei: Vorräte nicht gezählt: " + ex.Message);
                return null;
            }
            return sup;
        }

        /// <summary>Thing-ID des Pawns → Plattform-ID des Zuschauers („twitch:123“), aus der RICS-Zuordnung.</summary>
        /// <summary>Zuordnung aus RICS: thingId des Kolonisten → Plattform-ID („twitch:…“). Auch für den Gruß.</summary>
        internal static Dictionary<string, string> ViewerLinks()
        {
            var result = new Dictionary<string, string>();
            Type manager = AccessTools.TypeByName("CAP_ChatInteractive.GameComponent_PawnAssignmentManager");
            object comp = manager == null ? null : AccessTools.Method(typeof(Game), "GetComponent", Type.EmptyTypes)?.MakeGenericMethod(manager).Invoke(Current.Game, null);
            if (comp == null || !(AccessTools.Field(manager, "viewerPawnAssignments")?.GetValue(comp) is IDictionary map)) return result;
            foreach (DictionaryEntry e in map)
                if (e.Key is string id && e.Value is string thing && QueueRules.IsPlatformId(id)) result[thing] = id;
            return result;
        }
    }
}
