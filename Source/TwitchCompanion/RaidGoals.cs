// SPDX-License-Identifier: AGPL-3.0-or-later
// Twitch Companion for RimWorld – Ziele der Angreifer (Entführen, Tier stehlen) und Lösegeld über den Chat (Nutzer, 12.12.2026).
// Nur im Hauptthread. Die Überwachung liegt im Arbeitsspeicher; nach dem Laden eines Spielstands verhalten sich laufende Trupps wie im Spiel üblich.

using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using TwitchCompanion.RimWorld.Core;
using TwitchCompanion.RimWorld.Rics;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace TwitchCompanion.RimWorld
{
    internal static class RaidGoals
    {
        private const string LogPrefix = "[Twitch Companion] ";
        private static CompanionSettings Settings => TwitchCompanionMod.Settings;

        /// <summary>Ein überwachter Trupp.</summary>
        private sealed class Group
        {
            public Map Map;
            public Faction Faction;
            public Lord Lord;
            public List<Pawn> Pawns;
            public RaidMotive Motive;
            public KidnapSource Source;
            public string Kidnappers;
            public int Initial;
            public int VictimTarget;
            public bool Done;
            public Pawn TargetAnimal;
            public IntVec3 GuardedAt;
        }

        /// <summary>Laufende Lösegeld-Sammlung.</summary>
        private sealed class Ransom
        {
            public Pawn Victim;
            public Faction Faction;
            public KidnapSource Source;
            public string OriginalNick;
            public RansomCollection Collection;
        }

        private static readonly List<Group> Groups = new List<Group>();
        private static readonly Dictionary<int, Group> ByPawn = new Dictionary<int, Group>();
        private static readonly List<Ransom> Ransoms = new List<Ransom>();
        private static readonly System.Random Rng = new System.Random();
        private static DateTime _nextCheckUtc;

        public static string LastEvent { get; private set; }
        public static bool RansomOpen => Ransoms.Count > 0;

        // ── Anmelden ───────────────────────────────────────────────────

        /// <summary>Einen Trupp mit Ziel anmelden (Dulli-Trupp oder Twitch-Raid).</summary>
        public static void Track(Map map, Faction faction, Lord lord, List<Pawn> pawns, RaidMotive motive, KidnapSource source, string kidnappers)
        {
            if (map == null || pawns == null || pawns.Count == 0 || motive == RaidMotive.Assault) return;
            var g = new Group
            {
                Map = map, Faction = faction, Lord = lord, Pawns = pawns.ToList(), Motive = motive, Source = source, Kidnappers = kidnappers,
                Initial = pawns.Count, VictimTarget = Kidnapping.VictimTarget(pawns.Count),
            };
            if (motive == RaidMotive.StealAnimal)
            {
                g.TargetAnimal = PickAnimal(map);
                if (g.TargetAnimal == null) { g.Motive = RaidMotive.Steal; ReplaceLord(g, new LordJob_Steal()); }
                else GuardAnimal(g);
            }
            Groups.Add(g);
            foreach (Pawn p in g.Pawns) ByPawn[p.thingIDNumber] = g;
        }

        // ── Takt ───────────────────────────────────────────────────────

        /// <summary>Aus <see cref="Bridge.MainThreadTick"/>; prüft höchstens einmal je Sekunde.</summary>
        public static void Tick()
        {
            DateTime now = DateTime.UtcNow;
            if (now < _nextCheckUtc) return;
            _nextCheckUtc = now.AddSeconds(1);
            if (Current.Game == null) { Groups.Clear(); ByPawn.Clear(); return; }

            foreach (Group g in Groups.ToList())
            {
                try { Check(g); }
                catch (Exception ex) { g.Done = true; Log.Warning(LogPrefix + "Ziel eines Trupps: " + ex.Message); }
                if (g.Done || g.Pawns.All(p => p.Dead || !p.Spawned)) Groups.Remove(g);
            }
            if (Groups.Count == 0 && ByPawn.Count > 0) ByPawn.Clear();

            foreach (Ransom r in Ransoms.ToList()) CheckRansom(r, now);
            CheckLateReturns();
        }

        private static void Check(Group g)
        {
            if (g.Done) return;
            List<Pawn> standing = g.Pawns.Where(p => p.Spawned && !p.Dead && !p.Downed && p.Map == g.Map).ToList();
            if (standing.Count == 0) { g.Done = true; return; }
            switch (g.Motive)
            {
                case RaidMotive.Kidnap:
                    int downed = g.Map.mapPawns.FreeColonistsSpawned.Count(p => p.Downed && !p.Dead);
                    if (Kidnapping.ShouldGrab(downed, g.VictimTarget, standing.Count, g.Initial))
                    {
                        ReplaceLord(g, new LordJob_Kidnap(), standing);
                        g.Done = true;
                        Note("Trupp wechselt zum Entführen (" + downed + " am Boden).");
                    }
                    break;
                case RaidMotive.StealAnimal:
                    Pawn animal = g.TargetAnimal;
                    if (animal == null || animal.Dead || !animal.Spawned || animal.Map != g.Map || animal.Faction != Faction.OfPlayer)
                    {
                        g.TargetAnimal = PickAnimal(g.Map);
                        if (g.TargetAnimal == null) { ReplaceLord(g, new LordJob_ExitMapBest(LocomotionUrgency.Jog, false, true), standing); g.Done = true; return; }
                        GuardAnimal(g);
                        return;
                    }
                    if (standing.Any(p => p.Position.InHorDistOf(animal.Position, 2.5f)))
                    {
                        TakeAnimal(g, animal, standing);
                        return;
                    }
                    if (!animal.Position.InHorDistOf(g.GuardedAt, 4f)) GuardAnimal(g);
                    break;
            }
        }

        /// <summary>Neue Gruppe mit anderem Auftrag für die stehenden Angreifer.</summary>
        private static void ReplaceLord(Group g, LordJob job, List<Pawn> pawns = null)
        {
            pawns = (pawns ?? g.Pawns.Where(p => p.Spawned && !p.Dead).ToList()).ToList();
            if (pawns.Count == 0) return;
            foreach (Pawn p in pawns) p.GetLord()?.RemovePawn(p);
            if (g.Lord != null && g.Lord.ownedPawns.Count == 0) g.Lord.lordManager?.RemoveLord(g.Lord);
            g.Lord = LordMaker.MakeNewLord(g.Faction, job, g.Map, pawns);
        }

        // ── Tier stehlen ───────────────────────────────────────────────

        private static Pawn PickAnimal(Map map) =>
            map?.mapPawns.SpawnedColonyAnimals.Where(a => !a.Dead && !a.Downed && a.RaceProps.Animal).OrderBy(a => a.BodySize).ThenBy(_ => Rng.Next()).FirstOrDefault();

        private static void GuardAnimal(Group g)
        {
            g.GuardedAt = g.TargetAnimal.Position;
            ReplaceLord(g, new LordJob_DefendPoint(g.GuardedAt, 1.5f, 2f, false, false));
        }

        private static void TakeAnimal(Group g, Pawn animal, List<Pawn> standing)
        {
            string name = animal.LabelShortCap;
            animal.SetFaction(g.Faction, null);
            standing.Add(animal);
            ReplaceLord(g, new LordJob_ExitMapBest(LocomotionUrgency.Sprint, false, true), standing);
            g.Done = true;
            Find.LetterStack.ReceiveLetter("Tier „befreit“!", "Die Tierschutz-Aktivisten haben " + name + " geschnappt und rennen davon. Haltet sie auf, bevor sie die Karte verlassen!",
                LetterDefOf.NegativeEvent, new LookTargets(animal));
            Note("Tier geschnappt.");
        }

        // ── Entführung und Lösegeld ────────────────────────────────────

        public static string Apply(Harmony harmony)
        {
            var kidnap = AccessTools.Method(typeof(KidnappedPawnsTracker), nameof(KidnappedPawnsTracker.Kidnap));
            if (kidnap == null) return "P16 fehlt";
            harmony.Patch(kidnap, postfix: new HarmonyMethod(typeof(RaidGoals), nameof(KidnapPostfix)));
            return "P16";
        }

        /// <summary>P16: Ein Kolonist wurde von einem überwachten Trupp verschleppt → umbenennen und Lösegeld im Chat sammeln.</summary>
        private static void KidnapPostfix(Pawn pawn, Pawn kidnapper)
        {
            try
            {
                if (pawn == null || kidnapper == null || !Settings.ransomEnabled || !ByPawn.TryGetValue(kidnapper.thingIDNumber, out Group g)) return;
                string nick = (pawn.Name as NameTriple)?.Nick ?? pawn.Name?.ToStringShort ?? "?";
                bool female = pawn.gender == Gender.Female;
                if (pawn.Name is NameTriple t) pawn.Name = new NameTriple(t.First, Kidnapping.KidnappedName(t.Nick, female), t.Last);
                else pawn.Name = new NameSingle(Kidnapping.KidnappedName(nick, female));
                int amount = Kidnapping.RansomFor(pawn.MarketValue);
                var r = new Ransom
                {
                    Victim = pawn, Faction = kidnapper.Faction, Source = g.Source, OriginalNick = nick,
                    Collection = new RansomCollection(amount, DateTime.UtcNow, Kidnapping.RansomWindow),
                };
                Ransoms.Add(r);
                Find.LetterStack.ReceiveLetter("Lösegeld für " + nick,
                    Kidnapping.RansomLetter(g.Source, nick, female, amount, g.Kidnappers),
                    LetterDefOf.ThreatBig, null, r.Faction);
                Note("Entführt, Lösegeld " + amount + " Pfennig (ohne Namen im Log).");
            }
            catch (Exception ex) { Log.Warning(LogPrefix + "P16: " + ex.Message); }
        }

        /// <summary><c>!lösegeld 50</c> (Hauptthread). Antwort für die Einblendung.</summary>
        public static string Pay(ChatLine line)
        {
            Ransom r = Ransoms.FirstOrDefault();
            if (r == null) return "Gerade wird kein Lösegeld gesammelt.";
            int? offered = Kidnapping.ParseAmount(line.Text);
            if (offered == null) return "Lösegeld für " + r.OriginalNick + ": noch " + r.Collection.Missing + " Pfennig. Beitrag mit !lösegeld <Betrag>.";
            int take = r.Collection.Needed(offered.Value);
            if (take <= 0) return "Das Lösegeld ist schon zusammen.";
            if (!RicsEconomy.TakeCoins(line, take)) return "Zu wenig Pfennig für " + take + ".";
            r.Collection.Add(line.UserId, line.Login, take);
            KarmaKeeper.Record(KarmaAction.ItemPurchase, line); // wie ein guter Kauf für die Kolonie
            if (r.Collection.Complete) { Release(r); return "Danke! Das Lösegeld ist zusammen, " + r.OriginalNick + " kommt zurück."; }
            return "Danke für " + take + " Pfennig! Für " + r.OriginalNick + " fehlen noch " + r.Collection.Missing + ".";
        }

        private static void CheckRansom(Ransom r, DateTime now)
        {
            bool gone = r.Victim == null || r.Victim.Dead || !KidnapUtility.IsKidnapped(r.Victim);
            if (!gone && !r.Collection.Expired(now)) return;
            Ransoms.Remove(r);
            Refund(r);
            // Nackideis geben mit 50 % ein paar Spieltage später doch zurück (Nutzer, 13.12.2026).
            if (!gone && r.Source == KidnapSource.Nackidei && Rng.NextDouble() < Kidnapping.LateReturnChance && Find.TickManager != null)
            {
                Component?.LateReturns.Add(new LateReturn
                {
                    pawn = r.Victim, faction = r.Faction, nick = r.OriginalNick, source = (int)r.Source,
                    dueTick = Find.TickManager.TicksGame + Rng.Next(Kidnapping.LateReturnMinDays * GenDate.TicksPerDay, (Kidnapping.LateReturnMaxDays + 1) * GenDate.TicksPerDay),
                });
            }
            Find.LetterStack.ReceiveLetter("Lösegeld nicht zusammengekommen",
                (gone ? r.OriginalNick + " ist nicht mehr bei den Entführern." : "Die Frist ist um: " + r.OriginalNick + " bleibt bei den Entführern.")
                + " Wer etwas gegeben hat, bekommt es zurück.", LetterDefOf.NegativeEvent);
            Note("Lösegeld nicht zusammengekommen, " + r.Collection.Contributors + " Beiträge zurückgezahlt.");
        }

        private static void Refund(Ransom r)
        {
            foreach (var (userId, login, coins) in r.Collection.Refunds())
                RicsEconomy.GiveCoins(userId, login, coins);
            RicsEconomy.SaveViewers();
        }

        /// <summary>Lösegeld bezahlt: Opfer kommt am Kartenrand zurück, mit altem Namen und vielleicht einer Folge.</summary>
        private static void Release(Ransom r)
        {
            Ransoms.Remove(r);
            string effect = ReturnPawn(r.Victim, r.Faction, r.OriginalNick, r.Source);
            if (effect == null) { Refund(r); return; }
            Find.LetterStack.ReceiveLetter(r.OriginalNick + " ist zurück!",
                "Der Chat hat " + r.Collection.Amount + " Pfennig Lösegeld zusammengelegt (" + r.Collection.Contributors + " Spender). " + r.OriginalNick + " ist wieder da." + effect,
                LetterDefOf.PositiveEvent, new LookTargets(r.Victim));
            Note("Lösegeld bezahlt, Kolonist zurück.");
        }

        /// <summary>Opfer am Kartenrand zurückbringen, Namen wiederherstellen; liefert den Text der Folge oder <c>null</c>, wenn es nicht geht.</summary>
        private static string ReturnPawn(Pawn pawn, Faction faction, string nick, KidnapSource source)
        {
            Map map = Find.Maps?.Where(m => m.IsPlayerHome).OrderByDescending(m => m.mapPawns.FreeColonistsSpawnedCount).FirstOrDefault();
            if (pawn == null || pawn.Dead || map == null) return null;
            faction?.kidnapped?.RemoveKidnappedPawn(pawn);
            if (Find.WorldPawns.Contains(pawn)) Find.WorldPawns.RemovePawn(pawn);
            if (pawn.Faction != Faction.OfPlayer) pawn.SetFaction(Faction.OfPlayer, null);
            if (pawn.Name is NameTriple t) pawn.Name = new NameTriple(t.First, nick, t.Last);
            else pawn.Name = new NameSingle(nick);
            if (!CellFinder.TryFindRandomEdgeCellWith(c => c.Standable(map) && map.reachability.CanReachColony(c), map, CellFinder.EdgeRoadChance_Friendly, out IntVec3 cell))
                cell = CellFinder.RandomEdgeCell(map);
            GenSpawn.Spawn(pawn, cell, map);
            return AfterEffect(pawn, source);
        }

        // ── Späte Rückgabe ──────────────────────────────────────────────

        private static CompanionGameComponent Component => Current.Game?.GetComponent<CompanionGameComponent>();

        private static void CheckLateReturns()
        {
            CompanionGameComponent c = Component;
            if (c == null || c.LateReturns.Count == 0 || Find.TickManager == null) return;
            int now = Find.TickManager.TicksGame;
            foreach (LateReturn lr in c.LateReturns.Where(x => x.dueTick <= now).ToList())
            {
                c.LateReturns.Remove(lr);
                if (lr.pawn == null || lr.pawn.Dead || !KidnapUtility.IsKidnapped(lr.pawn)) continue;
                bool female = lr.pawn.gender == Gender.Female;
                string effect = ReturnPawn(lr.pawn, lr.faction, lr.nick, (KidnapSource)lr.source);
                if (effect == null) continue;
                Find.LetterStack.ReceiveLetter(lr.nick + " ist doch zurück!", Kidnapping.LateReturnLetter(lr.nick, female) + effect,
                    LetterDefOf.PositiveEvent, new LookTargets(lr.pawn));
                Note("Entführter Kolonist ohne Lösegeld zurückgegeben.");
            }
        }

        private static string AfterEffect(Pawn pawn, KidnapSource source)
        {
            if (Rng.NextDouble() >= Kidnapping.AfterEffectChance) return string.Empty;
            var (defName, degree, isHediff) = Kidnapping.AfterEffect(source);
            if (isHediff)
            {
                HediffDef h = DefDatabase<HediffDef>.GetNamedSilentFail(defName);
                if (h == null) return string.Empty;
                pawn.health.AddHediff(h);
                return "\n\nDie Zeit dort hat Spuren hinterlassen: " + h.LabelCap + ".";
            }
            TraitDef def = DefDatabase<TraitDef>.GetNamedSilentFail(defName);
            if (def == null || pawn.story?.traits == null || pawn.story.traits.HasTrait(def) || pawn.story.traits.allTraits.Count >= 4) return string.Empty;
            var trait = new Trait(def, degree);
            pawn.story.traits.GainTrait(trait);
            return "\n\nDie Zeit dort hat Spuren hinterlassen: " + trait.LabelCap + ".";
        }

        private static void Note(string text)
        {
            LastEvent = DateTime.Now.ToString("HH:mm") + ": " + text;
            Log.Message(LogPrefix + text);
        }
    }
}

namespace TwitchCompanion.RimWorld
{
    /// <summary>Ein entführter Kolonist, den die Entführer später doch zurückgeben (im Spielstand gespeichert).</summary>
    public class LateReturn : IExposable
    {
        public Pawn pawn;
        public Faction faction;
        public string nick;
        public int source;
        public int dueTick;

        public void ExposeData()
        {
            Scribe_References.Look(ref pawn, "pawn", saveDestroyedThings: true);
            Scribe_References.Look(ref faction, "faction");
            Scribe_Values.Look(ref nick, "nick");
            Scribe_Values.Look(ref source, "source");
            Scribe_Values.Look(ref dueTick, "dueTick");
        }
    }
}
