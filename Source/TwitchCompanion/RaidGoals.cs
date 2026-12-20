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
    internal static partial class RaidGoals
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
            /// <summary>Tierschutz: Das Tier gehört schon ihnen, ist aber noch auf der Karte.</summary>
            public bool AnimalTaken;
            public IntVec3 GuardedAt;
            /// <summary>Der Trupp holt gerade Opfer; schon verschleppt sind <see cref="Taken"/>.</summary>
            public bool Grabbing;
            public int Taken;
            // Wilderer, Raubzwerge und Amerikaner (MapTroops.cs)
            public int StartTick, NextTick;
            public readonly Dictionary<Pawn, Pawn> Prey = new Dictionary<Pawn, Pawn>();
            public readonly Dictionary<Pawn, int> Tries = new Dictionary<Pawn, int>();
            /// <summary>Raubzwerge: das gemeinsame Vorkommen und ab wann sie einpacken (0 = noch nicht).</summary>
            public OreVein Vein;
            public int PackTick;
            /// <summary>Raubzwerge: das Feld, an dem jeder gerade arbeitet, und wie viele er noch abbaut.</summary>
            public readonly Dictionary<Pawn, Thing> RockOf = new Dictionary<Pawn, Thing>();
            public readonly Dictionary<Pawn, int> FieldsLeft = new Dictionary<Pawn, int>();
            /// <summary>Amerikaner: ob es je Chemfuel gab (sonst bleibt das Buch da), wer schon welches trägt, welche Hindernisse sie angingen.</summary>
            public bool FuelSeen;
            public readonly HashSet<Pawn> Loaded = new HashSet<Pawn>();
            public readonly HashSet<Thing> Walls = new HashSet<Thing>();
            /// <summary>Amerikaner: wo gerade einer arbeitet; dort warten die anderen.</summary>
            public IntVec3 Spot;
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
        /// <summary>Spiel, zu dem Trupps und Sammlungen gehören.</summary>
        private static Game _game;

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
                if (g.TargetAnimal == null) { g.Motive = RaidMotive.Steal; ReplaceLord(g, StealUntilFound(faction)); }
                else GuardAnimal(g);
            }
            Groups.Add(g);
            foreach (Pawn p in g.Pawns) ByPawn[p.thingIDNumber] = g;
            if (IsMapTroop(g)) StartMapTroop(g);
        }

        /// <summary>Auftrag eines stehlenden Trupps, solange er keine Beute erreicht (z. B. hinter Türen): angreifen, sonst nichts mitnehmen.</summary>
        public static LordJob StealUntilFound(Faction faction) =>
            new LordJob_AssaultColony(faction, canKidnap: false, canTimeoutOrFlee: true, canSteal: false);

        // ── Takt ───────────────────────────────────────────────────────

        /// <summary>Aus <see cref="Bridge.MainThreadTick"/>; prüft höchstens einmal je Sekunde.</summary>
        public static void Tick()
        {
            ForgetOldGame();
            TickMapTroops();
            TickAnimalGrab();
            DateTime now = DateTime.UtcNow;
            if (now < _nextCheckUtc) return;
            _nextCheckUtc = now.AddSeconds(1);
            if (Current.Game == null) { Groups.Clear(); ByPawn.Clear(); return; }

            foreach (Group g in Groups.ToList())
            {
                try { Check(g); }
                catch (Exception ex) { g.Done = true; Log.Warning(LogPrefix + "Ziel eines Trupps: " + ex.Message); }
                // Auch fertige Trupps bleiben angemeldet, bis alle weg sind: P16 erkennt die Entführer erst, wenn sie die Karte verlassen.
                if (g.Pawns.All(p => p.Dead || !p.Spawned || p.Downed)) Groups.Remove(g);
            }
            if (Groups.Count == 0 && ByPawn.Count > 0) ByPawn.Clear();

            foreach (Ransom r in Ransoms.ToList()) CheckRansom(r, now);
            CheckLateReturns();
        }

        /// <summary>
        /// Nach dem Laden eines Spielstands: Trupps und Sammlungen des vorigen Spiels vergessen, Beiträge zurückzahlen (die Pfennig liegen bei
        /// RICS, nicht im Spielstand). Sonst käme beim Bezahlen eine Figur aus dem alten Spiel in den geladenen Stand (Spieltest vom 19.12.2026).
        /// </summary>
        private static void ForgetOldGame()
        {
            if (ReferenceEquals(_game, Current.Game)) return;
            _game = Current.Game;
            Groups.Clear();
            ByPawn.Clear();
            if (Ransoms.Count == 0) return;
            int contributors = Ransoms.Sum(r => r.Collection.Contributors);
            foreach (Ransom r in Ransoms) Refund(r);
            Ransoms.Clear();
            Note("Spielstand geladen: Lösegeld-Sammlung entfällt, " + contributors + " Beiträge zurückgezahlt.");
        }

        private static void Check(Group g)
        {
            if (g.Done || IsMapTroop(g)) return;
            List<Pawn> standing = g.Pawns.Where(p => p.Spawned && !p.Dead && !p.Downed && p.Map == g.Map).ToList();
            if (g.AnimalTaken) { CheckTakenAnimal(g, standing); return; }
            if (standing.Count == 0) { g.Done = true; return; }
            switch (g.Motive)
            {
                case RaidMotive.Kidnap:
                    List<Pawn> downed = g.Map.mapPawns.FreeColonistsSpawned.Where(p => p.Downed && !p.Dead).ToList();
                    if (g.Grabbing) { SendKidnappers(g, standing, downed); break; }
                    if (!Kidnapping.ShouldGrab(downed.Count, g.VictimTarget, standing.Count, g.Initial)) break;
                    if (SendKidnappers(g, standing, downed) == 0) break; // Opfer nicht erreichbar (z. B. hinter Türen): weiter kämpfen
                    g.Grabbing = true;
                    ReplaceLord(g, new LordJob_Kidnap(), standing.Where(p => p.CurJobDef != JobDefOf.Kidnap).ToList()); // die übrigen decken den Abzug
                    Note("Trupp wechselt zum Entführen (" + downed.Count + " am Boden).");
                    break;
                case RaidMotive.Steal:
                    SendThieves(g, standing);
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
                    if (!animal.Position.InHorDistOf(g.GuardedAt, 4f)) GuardAnimal(g);
                    break;
            }
        }

        /// <summary>Neue Gruppe mit anderem Auftrag für die stehenden Angreifer.</summary>
        private static void ReplaceLord(Group g, LordJob job, List<Pawn> pawns = null)
        {
            pawns = (pawns ?? g.Pawns.Where(p => p.Spawned && !p.Dead).ToList()).ToList();
            if (pawns.Count == 0) return;
            foreach (Pawn p in pawns) LeaveLord(p);
            g.Lord = LordMaker.MakeNewLord(g.Faction, job, g.Map, pawns);
            foreach (Pawn p in pawns) MoveJobToLord(p);
        }

        /// <summary>
        /// Eine laufende Tätigkeit verweist noch auf die alte, gelöschte Gruppe. Wird dann gespeichert, warnt das Spiel und meldet beim Laden
        /// einen fehlenden Verweis (Spieltest vom 19.12.2026).
        /// </summary>
        private static void MoveJobToLord(Pawn pawn)
        {
            Job job = pawn.CurJob;
            if (job?.lord != null) job.lord = pawn.GetLord();
        }

        private static void LeaveLord(Pawn pawn)
        {
            Lord old = pawn.GetLord();
            if (old == null) return;
            old.RemovePawn(pawn);
            if (old.ownedPawns.Count == 0) old.lordManager?.RemoveLord(old);
        }

        /// <summary>Einen Angreifer mit eigenem Auftrag losschicken; danach verlässt er die Karte, auch wenn der Auftrag scheitert.</summary>
        private static void Send(Group g, Pawn pawn, Job job)
        {
            LeaveLord(pawn);
            LordMaker.MakeNewLord(g.Faction, new LordJob_ExitMapBest(LocomotionUrgency.Jog, false, true), g.Map, new List<Pawn> { pawn });
            pawn.jobs.StartJob(job, JobCondition.InterruptForced);
        }

        /// <summary>So viele Stücke prüft ein Dieb je Sekunde höchstens auf Erreichbarkeit.</summary>
        private const int MaxLootChecked = 40;

        private static bool CanCarry(Pawn p) => !p.InMentalState && p.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation);

        // ── Vorräte stehlen ────────────────────────────────────────────

        /// <summary>
        /// Jedem Dieb ohne Beute das Wertvollste geben, das er erreicht. <c>LordJob_Steal</c> des Spiels sucht nur 7 bzw. 12 Felder um den
        /// Dieb herum und nur ab 320 Silber; am Kartenrand liegt nichts, und alle zogen leer ab (Spieltest vom 19.12.2026).
        /// </summary>
        private static void SendThieves(Group g, List<Pawn> standing)
        {
            List<Pawn> idle = standing.Where(p => p.CurJobDef != JobDefOf.Steal && p.carryTracker?.CarriedThing == null && CanCarry(p)).ToList();
            if (idle.Count == 0) return;
            List<Thing> loot = FindLoot(g.Map, g.Faction);
            foreach (Pawn thief in idle)
            {
                Thing item = loot.Take(MaxLootChecked).FirstOrDefault(t => thief.CanReserve(t) && thief.CanReach(t, PathEndMode.ClosestTouch, Danger.Deadly));
                if (item == null || !RCellFinder.TryFindBestExitSpot(thief, out IntVec3 exit)) continue;
                loot.Remove(item);
                Job job = JobMaker.MakeJob(JobDefOf.Steal, item, exit);
                job.count = Loot.Count(item.stackCount, thief.GetStatValue(StatDefOf.CarryingCapacity), item.def.VolumePerUnit);
                Send(g, thief, job);
            }
            if (loot.Count > 0) return; // noch etwas da, nur nicht erreichbar: weiter angreifen, nächste Sekunde wieder versuchen
            List<Pawn> rest = idle.Where(p => p.CurJobDef != JobDefOf.Steal).ToList();
            if (rest.Count > 0) ReplaceLord(g, new LordJob_ExitMapBest(LocomotionUrgency.Jog, false, true), rest); // nichts (mehr) da
            g.Done = true;
        }

        /// <summary>Was auf der Karte der Kolonie gehört: im Lager oder im Heimatbereich; gibt es dort nichts, alles Sichtbare.</summary>
        private static List<Thing> FindLoot(Map map, Faction thieves)
        {
            List<Thing> all = map.listerThings.ThingsInGroup(ThingRequestGroup.HaulableEverOrMinifiable)
                .Where(t => t.Spawned && t.def.stealable && !(t is Corpse) && !t.IsBurning() && !t.Position.Fogged(map)
                    && !map.reservationManager.IsReservedByAnyoneOf(t, thieves)).ToList();
            List<Thing> own = Loot.Order(all.Where(t => t.IsInAnyStorage() || map.areaManager.Home[t.Position]), StealAIUtility.GetValue);
            return own.Count > 0 ? own : Loot.Order(all, StealAIUtility.GetValue);
        }

        // ── Kolonisten verschleppen ────────────────────────────────────

        /// <summary>
        /// Die nächsten freien Angreifer zu den Opfern schicken; liefert, wie viele losgehen. <c>LordJob_Kidnap</c> des Spiels sucht nur 8 bzw.
        /// 18 Felder um den Angreifer herum; lag das Opfer weiter weg, zogen alle leer ab (Spieltest vom 19.12.2026).
        /// </summary>
        private static int SendKidnappers(Group g, List<Pawn> standing, List<Pawn> downed)
        {
            int needed = Kidnapping.GrabbersNeeded(g.VictimTarget, g.Taken, standing.Count(p => p.CurJobDef == JobDefOf.Kidnap), downed.Count);
            int sent = 0;
            foreach (Pawn victim in downed)
            {
                if (sent >= needed) break;
                Pawn grabber = standing.Where(p => p.CurJobDef != JobDefOf.Kidnap && CanCarry(p) && p.CanReserve(victim) && p.CanReach(victim, PathEndMode.ClosestTouch, Danger.Deadly))
                    .OrderBy(p => p.Position.DistanceToSquared(victim.Position)).FirstOrDefault();
                if (grabber == null || !RCellFinder.TryFindBestExitSpot(grabber, out IntVec3 exit)) continue;
                Job job = JobMaker.MakeJob(JobDefOf.Kidnap, victim, exit);
                job.count = 1;
                Send(g, grabber, job);
                sent++;
            }
            return sent;
        }

        // ── Tier stehlen ───────────────────────────────────────────────

        private static Pawn PickAnimal(Map map) =>
            map?.mapPawns.SpawnedColonyAnimals.Where(a => !a.Dead && !a.Downed && a.RaceProps.Animal).OrderBy(a => a.BodySize).ThenBy(_ => Rng.Next()).FirstOrDefault();

        private static void GuardAnimal(Group g)
        {
            g.GuardedAt = g.TargetAnimal.Position;
            ReplaceLord(g, new LordJob_DefendPoint(g.GuardedAt, 1.5f, 2f, false, false));
        }

        /// <summary>
        /// In jedem Bild: Steht einer neben dem Tier, gehört es ihnen. Bei einer Prüfung je Sekunde schlugen die „Tierschützer“ vorher selbst
        /// darauf ein, denn für das Spiel ist es ein Gegner (Nutzer, 20.12.2026).
        /// </summary>
        private static void TickAnimalGrab()
        {
            foreach (Group g in Groups.Where(x => x.Motive == RaidMotive.StealAnimal && !x.Done && !x.AnimalTaken).ToList())
            {
                Pawn animal = g.TargetAnimal;
                if (animal == null || animal.Dead || !animal.Spawned || animal.Map != g.Map || animal.Faction != Faction.OfPlayer) continue; // Check sucht ein neues
                List<Pawn> standing = g.Pawns.Where(p => p.Spawned && !p.Dead && !p.Downed && p.Map == g.Map).ToList();
                if (!standing.Any(p => p.Position.InHorDistOf(animal.Position, 2.5f))) continue;
                try { TakeAnimal(g, animal, standing); }
                catch (Exception ex) { g.Done = true; Log.Warning(LogPrefix + "Tier mitnehmen: " + ex); }
            }
        }

        private static void TakeAnimal(Group g, Pawn animal, List<Pawn> standing)
        {
            string name = animal.LabelShortCap;
            animal.SetFaction(g.Faction, null);
            standing.Add(animal);
            ReplaceLord(g, new LordJob_ExitMapBest(LocomotionUrgency.Sprint, false, true), standing);
            g.AnimalTaken = true;
            foreach (Pawn p in standing.Where(x => x.CurJobDef == JobDefOf.AttackMelee && x.CurJob.targetA.Thing == animal).ToList())
                p.jobs.EndCurrentJob(JobCondition.InterruptForced); // sonst prügeln sie weiter
            CheckTakenAnimal(g, standing.Where(p => p != animal).ToList());
            Find.LetterStack.ReceiveLetter("Tier „befreit“!", "Die Tierschutz-Aktivisten haben " + name + " geschnappt und rennen davon. Haltet sie auf, bevor sie die Karte verlassen!",
                LetterDefOf.NegativeEvent, new LookTargets(animal));
            Note("Tier geschnappt.");
        }

        /// <summary>
        /// Liegt das Tier am Boden, trägt es einer hinaus; sonst bliebe es verletzt und mit fremder Fraktion liegen (Nutzer, 20.12.2026). Ist
        /// keiner mehr da, der es holen könnte, gehört es wieder der Kolonie.
        /// </summary>
        private static void CheckTakenAnimal(Group g, List<Pawn> standing)
        {
            Pawn animal = g.TargetAnimal;
            if (standing.Any(p => p.CurJobDef == JobDefOf.Kidnap)) return; // einer holt oder trägt es
            if (animal == null || animal.Dead || !animal.Spawned) { g.Done = true; return; }
            bool allFell = g.Pawns.All(p => p.Dead || p.Downed);
            if (standing.Count == 0 && (animal.Downed || allFell))
            {
                g.Done = true;
                animal.SetFaction(Faction.OfPlayer, null);
                Messages.Message("Die Tierschutz-Aktivisten sind weg, " + animal.LabelShortCap + " gehört wieder euch.", animal, MessageTypeDefOf.PositiveEvent, false);
                Note("Tier zurückgelassen, gehört wieder der Kolonie.");
                return;
            }
            if (!animal.Downed) return;
            Pawn carrier = standing.Where(p => CanCarry(p) && p.CanReserve(animal) && p.CanReach(animal, PathEndMode.ClosestTouch, Danger.Deadly))
                .OrderBy(p => p.Position.DistanceToSquared(animal.Position)).FirstOrDefault();
            if (carrier == null || !RCellFinder.TryFindBestExitSpot(carrier, out IntVec3 exit)) return;
            LeaveLord(animal);
            Job job = JobMaker.MakeJob(JobDefOf.Kidnap, animal, exit);
            job.count = 1;
            Send(g, carrier, job);
            Note("Tier liegt am Boden, einer trägt es hinaus.");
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
                if (pawn == null || kidnapper == null || !ByPawn.TryGetValue(kidnapper.thingIDNumber, out Group g)) return;
                g.Taken++;
                if (!Settings.ransomEnabled) return;
                string nick = (pawn.Name as NameTriple)?.Nick ?? pawn.Name?.ToStringShort ?? "?";
                bool female = pawn.gender == Gender.Female;
                if (pawn.Name is NameTriple t) pawn.Name = new NameTriple(t.First, Kidnapping.KidnappedName(t.Nick, female), t.Last);
                else pawn.Name = new NameSingle(Kidnapping.KidnappedName(nick, female));
                int amount = Kidnapping.RansomFor(pawn.MarketValue);
                TendWounds(pawn);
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

        /// <summary>Entführter hat <c>!privat</c> eingeschaltet (#57): Auch die Rückkehr darf den alten Namen nicht zurückbringen.</summary>
        public static void RenameVictim(Pawn pawn, string nick)
        {
            foreach (Ransom r in Ransoms.Where(x => x.Victim == pawn)) r.OriginalNick = nick;
            CompanionGameComponent c = Component;
            if (c == null) return;
            foreach (LateReturn lr in c.LateReturns.Where(x => x.pawn == pawn)) lr.nick = nick;
        }

        /// <summary>
        /// Die Entführer verbinden ihr Opfer. Sonst verblutet es oft in der Gefangenschaft, bevor der Chat zahlen kann: Verschleppt wird nur,
        /// wer verletzt am Boden liegt (Spieltest vom 19.12.2026).
        /// </summary>
        private static void TendWounds(Pawn pawn)
        {
            foreach (Hediff h in pawn.health.hediffSet.hediffs.Where(x => x.TendableNow(ignoreTimer: true)).ToList())
                h.Tended(Kidnapping.TendQuality, Kidnapping.TendQuality);
        }

        /// <summary><c>!lösegeld 50</c> (Hauptthread). Antwort für die Einblendung.</summary>
        public static string Pay(ChatLine line)
        {
            ForgetOldGame();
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
                Kidnapping.FailedLetter(r.OriginalNick, r.Victim == null || r.Victim.Dead, gone), LetterDefOf.NegativeEvent);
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
