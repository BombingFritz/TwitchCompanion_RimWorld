// SPDX-License-Identifier: AGPL-3.0-or-later
// Twitch Companion for RimWorld – eingehender Twitch-Raid im Spiel (Stufe 2, Feature-Issue #3; Server-Spec chat-bruecke.md, Teil D).
// RICS-Raid mit Beitrittsfenster (!joinraid). Folgeraids kurz nach einem Angriff kommen friedlich, halb so stark oder nach Abstimmung;
// Zuschauer mit eigenem Kolonisten heißen im Raid „Der böse …“ und sind Feind ihres Kolonisten (Nutzer, 03.12.2026).

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using TwitchCompanion.RimWorld.Core;
using Verse;
using Verse.AI.Group;

namespace TwitchCompanion.RimWorld
{
    internal static class Raids
    {
        private const string LogPrefix = "[Twitch Companion] ";
        /// <summary>Höchstens so viele Besucher bei einem friedlichen Raid (wie RICS ohne „nur Raider“).</summary>
        private const int MaxVisitors = 10;

        public static string LastRaid { get; private set; }

        /// <summary>Letzter Angriff durch einen Twitch-Raid (voll oder halb), Echtzeit; nur im Arbeitsspeicher.</summary>
        public static DateTime? LastAttackUtc { get; private set; }
        /// <summary>Art des Raids im offenen Beitrittsfenster; <c>null</c>, wenn keiner offen ist.</summary>
        public static RaidMode? PendingMode { get; private set; }

        private static string _voteRoundId, _votePollId;
        private static Dictionary<string, string> _evil = new Dictionary<string, string>();
        private static HashSet<int> _before;
        private static string _raider;
        /// <summary>Zuletzt gemeldeter verworfener Raid (P17), gegen die doppelte Meldung.</summary>
        private static DateTime? _lastDropUtc;

        private static CompanionSettings Settings => TwitchCompanionMod.Settings;

        /// <summary>Im Hauptthread. Nur in der Kategorie RimWorld und mit geladenem Spielstand; sonst verfällt der Raid (Server liefert nicht nach).</summary>
        public static void OnRaid(RaidInfo raid)
        {
            if (raid == null) return;
            string who = raid.NameForGame;
            if (!Settings.twitchRaids) { Note("Raid von " + who + " (" + raid.Viewers + "): im Spiel ausgeschaltet."); return; }
            if (!Bridge.IsActive || !(Bridge.Link?.GateOpen ?? false)) { Note("Raid von " + who + ": nicht in der Kategorie RimWorld, nichts im Spiel."); return; }
            if (Current.Game == null || Find.CurrentMap == null) { Note("Raid von " + who + ": kein Spielstand geladen."); return; }

            object service = TwitchService;
            if (service == null) { Note("Raid von " + who + ": RICS-TwitchService nicht gefunden."); return; }
            if (!RicsRaidsEnabled)
            {
                Note("Raid von " + who + ": In RICS sind Twitch-Raids ausgeschaltet – nichts im Spiel.");
                Messages.Message("Twitch-Raid von " + who + ": In den RICS-Einstellungen sind Twitch-Raids aus.", MessageTypeDefOf.RejectInput, false);
                return;
            }
            try
            {
                // Ist schon ein Fenster offen, legt RICS den Raid mit dem laufenden zusammen; dessen Art gilt weiter.
                bool merged = AccessTools.Property(service.GetType(), "IsRaidJoinWindowActive")?.GetValue(service) is bool open && open && PendingMode.HasValue;
                AccessTools.Method(service.GetType(), "StartRaidJoinCollection", new[] { typeof(string), typeof(int) })
                    .Invoke(service, new object[] { who, Math.Max(1, raid.Viewers) });
                if (merged) { Note("Raid von " + who + " (" + raid.Viewers + "): mit dem offenen Raid zusammengelegt (" + RaidRules.Label(PendingMode.Value) + ")."); return; }

                RaidMode mode = RaidRules.ModeFor(LastAttackUtc, DateTime.UtcNow);
                PendingMode = mode;
                _evil = new Dictionary<string, string>();
                string since = LastAttackUtc.HasValue ? ", " + (int)(DateTime.UtcNow - LastAttackUtc.Value).TotalMinutes + " min nach dem letzten Angriff" : string.Empty;
                string minimum = RaidMinimum.WindowHint(RicsMinRaiders);
                Note("Raid von " + who + " mit " + raid.Viewers + " Zuschauern: Beitrittsfenster offen (!joinraid), kommt " + RaidRules.Label(mode) + since + "."
                    + (minimum != null ? " " + minimum : string.Empty));
                if (mode != RaidMode.Hostile || minimum != null)
                    Messages.Message("Twitch-Raid von " + who + ": kommt " + RaidRules.Label(mode) + since + "." + (minimum != null ? " " + minimum : string.Empty),
                        MessageTypeDefOf.NeutralEvent, false);
                if (Settings.raidChat) Bridge.SendToChat(RaidRules.Invite(mode, JoinWindowSeconds)); // die Einladung von RICS steht nur im Spiel
                if (mode == RaidMode.Vote) StartVote(who);
            }
            catch (Exception ex)
            {
                PendingMode = null;
                Log.Error(LogPrefix + "Raid von " + who + " nicht gestartet: " + (ex.InnerException ?? ex));
            }
        }

        // ── Abstimmung friedlich/feindlich ────────────────────────────────

        private static void StartVote(string who)
        {
            if (Bridge.Link == null || Settings.testMode) { Note("Abstimmung über den Raid nicht möglich (keine Serververbindung): halbe Stärke."); return; }
            _voteRoundId = Guid.NewGuid().ToString("N");
            _votePollId = null;
            int seconds = RaidRules.VoteSeconds(JoinWindowSeconds);
            Bridge.Link.StartPoll(_voteRoundId, RaidRules.BuildVoteBody(ServerLink.Client, who, seconds));
        }

        /// <summary>Antwort auf den Start der Abstimmung (Hauptthread). Fremde Runden ignorieren.</summary>
        public static void OnPollStart(PollStartEvent ev)
        {
            if (_voteRoundId == null || ev?.RoundId != _voteRoundId) return;
            if (ev.Result != null && ev.Result.Ok) { _votePollId = ev.Result.PollId; Note("Abstimmung über den Raid läuft."); return; }
            _voteRoundId = null;
            Note("Abstimmung über den Raid nicht gestartet (" + (ev.Result?.Reason ?? "?") + "): halbe Stärke.");
        }

        public static void OnPollResult(PollResultEvent ev)
        {
            if (_votePollId == null || ev?.Result?.PollId != _votePollId) return;
            _voteRoundId = _votePollId = null;
            if (PendingMode != RaidMode.Vote) { Note("Ergebnis der Raid-Abstimmung kam nach dem Raid, ohne Wirkung."); return; }
            PendingMode = RaidRules.FromVote(ev.Result);
            Note("Raid-Abstimmung: " + RaidRules.Label(PendingMode.Value) + ".");
            Messages.Message("Der Chat hat entschieden: Der Raid kommt " + RaidRules.Label(PendingMode.Value) + ".", MessageTypeDefOf.NeutralEvent, false);
        }

        // ── P15: Stärke, friedlicher Besuch, „Der böse …“ ─────────────────

        private static readonly System.Random Rng = new System.Random();

        public static string Apply(Harmony harmony)
        {
            MethodInfo worker = AccessTools.Method(AccessTools.TypeByName("CAP_ChatInteractive.Incidents.IncidentWorker_TwitchRaid"), "TryExecuteWorker");
            if (worker == null) return "P15 fehlt";
            harmony.Patch(worker, prefix: new HarmonyMethod(typeof(Raids), nameof(WorkerPrefix)), postfix: new HarmonyMethod(typeof(Raids), nameof(WorkerPostfix)));
            // P17: Meldung, wenn RICS den Raid wegen zu weniger Mitmacher verwirft (Stream vom 16.12.2026, sonst passierte einfach nichts).
            MethodInfo trigger = AccessTools.Method(AccessTools.TypeByName("CAP_ChatInteractive.TwitchService"), "TryTriggerRimWorldRaid", new[] { typeof(string), typeof(int) });
            if (trigger == null) return "P15, P17 fehlt";
            harmony.Patch(trigger, prefix: new HarmonyMethod(typeof(Raids), nameof(TriggerPrefix)));
            return "P15, P17";
        }

        /// <summary>
        /// P17, vor <c>TwitchService.TryTriggerRimWorldRaid(raiderName, viewerCount)</c>: Verwirft RICS gleich den Raid, weil weniger
        /// Mitmacher als „Minimum raiders to trigger raid“ da sind, sagt die Mod es im Spiel. Ändert nichts an RICS. Den doppelten Aufruf
        /// von RICS direkt nach einem Raid (Sperre 5 s) übergeht sie.
        /// </summary>
        private static void TriggerPrefix(object __instance, string raiderName, int viewerCount)
        {
            try
            {
                int min = RicsMinRaiders;
                if (!RaidMinimum.Drops(viewerCount, min) || Current.Game == null || Find.AnyPlayerHomeMap == null) return;
                object last = AccessTools.Field(__instance.GetType(), "_lastRaidTriggerTime")?.GetValue(__instance);
                if (last is DateTime t && (DateTime.Now - t).TotalSeconds < 5) return;
                DateTime now = DateTime.UtcNow;
                if (RaidMinimum.IsRepeat(_lastDropUtc, now)) return;
                _lastDropUtc = now;
                PendingMode = null;
                _voteRoundId = _votePollId = null;
                string text = RaidMinimum.Dropped(raiderName, viewerCount, min);
                Note(text);
                Messages.Message(text, MessageTypeDefOf.RejectInput, false);
            }
            catch (Exception ex) { Log.Warning(LogPrefix + "P17: " + ex.Message); }
        }

        /// <summary>Vor dem Erzeugen der Raider: Namen markieren, friedlich als Besuch statt Angriff, sonst Liste nach Bedrohung (und Art) kürzen.</summary>
        private static bool WorkerPrefix(IncidentParms parms, ref bool __result)
        {
            try
            {
                if (!(AccessTools.Property(AccessTools.TypeByName("CAP_ChatInteractive.Incidents.IncidentWorker_TwitchRaid"), "CurrentRaidUsernames")?.GetValue(null) is List<string> names)) return true;
                RaidMode mode = RaidRules.Effective(PendingMode ?? RaidMode.Hostile);
                PendingMode = null;
                _voteRoundId = _votePollId = null;

                List<string> marked = RaidRules.MarkEvil(names, HasColonist, out Dictionary<string, string> evil);
                names.Clear();
                names.AddRange(marked);
                _evil = evil;
                _raider = names.FirstOrDefault();
                _before = parms?.target is Map m0 && parms.faction != null ? new HashSet<int>(m0.mapPawns.SpawnedPawnsInFaction(parms.faction).Select(p => p.thingIDNumber)) : null;

                if (mode == RaidMode.Peaceful)
                {
                    Map map = parms?.target as Map ?? Find.AnyPlayerHomeMap;
                    List<Pawn> visitors = SpawnVisitors(map, names.Take(MaxVisitors).ToList());
                    if (visitors != null)
                    {
                        AddEnemyRelations(visitors);
                        names.Clear();
                        __result = true;
                        return false;
                    }
                    Note("Friedlicher Besuch nicht möglich (keine freundliche Fraktion oder kein Zugang): halbe Stärke.");
                    mode = RaidMode.Half;
                }

                LastAttackUtc = DateTime.UtcNow;
                int before = names.Count(n => !string.IsNullOrWhiteSpace(n));
                float factor = Settings.raidStrengthFactor * RaidRules.StrengthFactor(mode);
                int max = RaidJoiners.MaxFighters(parms?.points ?? 0f, factor, before);
                KarmaKeeper.Record(KarmaAction.RaidJoin, null, Math.Min(before, max)); // feindlicher Raid: Kolonie −2 je Raider
                if (before > max)
                {
                    List<string> kept = RaidJoiners.Trim(names, max, Rng);
                    names.Clear();
                    names.AddRange(kept);
                }
                Note("Raid (" + RaidRules.Label(mode) + "): " + Math.Min(before, max) + " von " + before + " Raidern kämpfen (Bedrohung " + (int)(parms?.points ?? 0f)
                    + ", Faktor " + factor.ToString("0.0#") + ")" + (evil.Count > 0 ? ", " + evil.Count + " böse Zwillinge dabei" : string.Empty) + ".");
            }
            catch (Exception ex) { Log.Warning(LogPrefix + "P15: " + ex.Message); }
            return true;
        }

        /// <summary>Nach dem Erzeugen der Raider: „Der böse …“ wird Feind seines Kolonisten.</summary>
        private static void WorkerPostfix(IncidentParms parms, bool __result)
        {
            try
            {
                Map map = parms?.target as Map ?? Find.AnyPlayerHomeMap;
                // Twitch-Raids wollen auch entführen (Nutzer, 12.12.2026): neue Raider anmelden; friedliche Besuche nicht (die Fraktion ist dann eine andere).
                if (__result && _before != null && map != null && parms.faction != null && parms.faction.HostileTo(Faction.OfPlayer))
                {
                    List<Pawn> raiders = map.mapPawns.SpawnedPawnsInFaction(parms.faction).Where(p => !_before.Contains(p.thingIDNumber) && !p.Dead).ToList();
                    if (raiders.Count > 0) RaidGoals.Track(map, parms.faction, raiders[0].GetLord(), raiders, RaidMotive.Kidnap, KidnapSource.TwitchRaid, _raider);
                }
                _before = null;
                if (_evil.Count == 0) return;
                if (map == null) return;
                AddEnemyRelations(map.mapPawns.AllPawnsSpawned.Where(p => p.Faction != null && p.Faction.HostileTo(Faction.OfPlayer)).ToList());
            }
            catch (Exception ex) { Log.Warning(LogPrefix + "P15 (Feinde): " + ex.Message); }
        }

        private static void AddEnemyRelations(IEnumerable<Pawn> pawns)
        {
            PawnRelationDef enemy = DefDatabase<PawnRelationDef>.GetNamedSilentFail("TC_Nemesis");
            if (enemy == null || _evil.Count == 0) return;
            foreach (Pawn p in pawns)
            {
                string nick = (p?.Name as NameTriple)?.Nick ?? (p?.Name as NameSingle)?.Name;
                if (nick == null || !_evil.TryGetValue(nick, out string original)) continue;
                Pawn colonist = KarmaKeeper.AssignedPawn(original);
                if (colonist == null || colonist.Dead || colonist.relations == null || p.relations == null) continue;
                if (!colonist.relations.DirectRelationExists(enemy, p)) colonist.relations.AddDirectRelation(enemy, p);
            }
            _evil = new Dictionary<string, string>();
        }

        private static bool HasColonist(string name)
        {
            Pawn p = KarmaKeeper.AssignedPawn(name);
            return p != null && !p.Dead && p.Faction == Faction.OfPlayer;
        }

        /// <summary>Besuchergruppe einer freundlichen Fraktion mit den Namen der Raider; <c>null</c>, wenn es nicht geht.</summary>
        private static List<Pawn> SpawnVisitors(Map map, List<string> names)
        {
            if (map == null || names.Count == 0) return null;
            Faction faction = Find.FactionManager.AllFactionsListForReading
                .Where(f => !f.IsPlayer && !f.Hidden && !f.defeated && !f.temporary && f.def.humanlikeFaction && !f.HostileTo(Faction.OfPlayer))
                .RandomElementWithFallback();
            if (faction == null) return null;
            if (!RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 entry, map, CellFinder.EdgeRoadChance_Friendly)) return null;
            if (!RCellFinder.TryFindRandomSpotJustOutsideColony(entry, map, out IntVec3 chill)) chill = entry;

            PawnKindDef kind = faction.def.basicMemberKind ?? PawnKindDefOf.Villager;
            var pawns = new List<Pawn>();
            foreach (string name in names)
            {
                Pawn pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, faction, PawnGenerationContext.NonPlayer, forceGenerateNewPawn: true));
                pawn.Name = pawn.Name is NameTriple t ? (Name)new NameTriple(t.First, name, t.Last) : new NameSingle(name);
                GenSpawn.Spawn(pawn, CellFinder.RandomClosewalkCellNear(entry, map, 5), map);
                pawns.Add(pawn);
            }
            LordMaker.MakeNewLord(faction, new LordJob_VisitColony(faction, chill), map, pawns);
            Find.LetterStack.ReceiveLetter("Besuch statt Raid",
                "Kurz nach dem letzten Angriff kommen die Raider friedlich: " + string.Join(", ", names) + " besuchen die Kolonie als Gäste von " + faction.Name + ".",
                LetterDefOf.PositiveEvent, new LookTargets(pawns));
            Note("Raid kommt friedlich: " + pawns.Count + " Besucher (" + faction.Name + ").");
            return pawns;
        }

        /// <summary>Einmal nach dem Laden: Warnung, wenn Raids an sind, RICS sie aber ausgeschaltet hat (Issue #30).</summary>
        public static void CheckSettingsOnLoad()
        {
            if (!Settings.twitchRaids) return;
            if (!RicsRaidsEnabled)
            {
                Log.Warning(LogPrefix + "In RICS sind Twitch-Raids ausgeschaltet: Eingehende Raids kommen nicht im Spiel an. In RICS einschalten und das RICS-Fenster schließen, damit RICS die Einstellung speichert.");
                Messages.Message("Twitch Companion: In RICS sind Twitch-Raids aus – Raids kommen nicht im Spiel an.", MessageTypeDefOf.CautionInput, false);
                return;
            }
            // Mindestzahl der Mitmacher (Stream vom 16.12.2026): nur Log und Einstellungen, keine Einblendung bei jedem Laden.
            string minimum = RaidMinimum.LoadWarning(RicsMinRaiders);
            if (minimum != null) Log.Warning(LogPrefix + minimum);
        }

        /// <summary>RICS-Einstellung „Minimum raiders to trigger raid“ (<c>GlobalSettings.TwitchRaidMinRaiders</c>); 0, wenn unbekannt.</summary>
        public static int RicsMinRaiders
        {
            get
            {
                object settings = Rics.RicsApi.GetGlobalSettings();
                object v = settings == null ? null : AccessTools.Field(settings.GetType(), "TwitchRaidMinRaiders")?.GetValue(settings);
                return v is int i ? i : 0;
            }
        }

        private static object TwitchService
        {
            get
            {
                Type mod = AccessTools.TypeByName("CAP_ChatInteractive.CAPChatInteractiveMod");
                object instance = mod == null ? null : AccessTools.Property(mod, "Instance")?.GetValue(null);
                return instance == null ? null : AccessTools.Property(mod, "TwitchService")?.GetValue(instance);
            }
        }

        /// <summary>RICS-Schalter „Twitch-Raids“ (<c>GlobalSettings.TwitchRaidsEnabled</c>, Vorgabe aus); ohne ihn startet RICS den Raid nach dem Fenster nicht.</summary>
        public static bool RicsRaidsEnabled
        {
            get
            {
                object settings = Rics.RicsApi.GetGlobalSettings();
                if (settings == null) return false;
                object v = AccessTools.Field(settings.GetType(), "TwitchRaidsEnabled")?.GetValue(settings);
                return v is bool b && b;
            }
        }

        /// <summary>Beitrittsfenster von RICS in Sekunden (<c>GlobalSettings.TwitchRaidJoinWindowSeconds</c>, Vorgabe 240).</summary>
        private static int JoinWindowSeconds
        {
            get
            {
                object settings = Rics.RicsApi.GetGlobalSettings();
                object v = settings == null ? null : AccessTools.Field(settings.GetType(), "TwitchRaidJoinWindowSeconds")?.GetValue(settings);
                return v is int i && i > 0 ? i : 240;
            }
        }

        private static void Note(string text)
        {
            LastRaid = DateTime.Now.ToString("HH:mm") + ": " + text;
            Log.Message(LogPrefix + text);
        }
    }
}
