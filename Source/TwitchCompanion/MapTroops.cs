// SPDX-License-Identifier: AGPL-3.0-or-later
// Twitch Companion for RimWorld – Wilderer und Raubzwerge (Nutzer, 19.12.2026, #73): Trupps, die es auf die Karte abgesehen haben.
// Takt, Gegenwehr und Abzug gelten auch für die Amerikaner (#77, Americans.cs).
// Die Mod gibt jedem Einzelnen fertige Aufträge des Spiels (Hunt, Mine, Steal, AttackStatic, AttackMelee). Dazwischen gilt „Karte
// verlassen“; geprüft wird deshalb nach Spielzeit, sonst liefen sie bei dreifacher Geschwindigkeit zwischen zwei Aufträgen davon.

using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using TwitchCompanion.RimWorld.Core;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace TwitchCompanion.RimWorld
{
    internal static partial class RaidGoals
    {
        private const int MapTroopCheckTicks = 30;
        /// <summary>Spätestens dann ziehen sie ab: Wilderer nach rund 16, Raubzwerge nach 12 Spielstunden.</summary>
        private const int PoachTicks = 40000, MineTicks = 30000;
        private const int MaxHuntTries = 6;
        /// <summary>Fertige Wilderer warten höchstens so lange auf die anderen (4 Spielstunden).</summary>
        private const int MaxWaitTicks = 10000;
        /// <summary>Sammelpunkt der Wilderer: so weit vom Kartenrand (Felder), sonst gingen sie zwischen zwei Prüfungen vom Feld.</summary>
        private const int RallyInset = 8;
        /// <summary>So nahe am Sammelpunkt (Felder) gilt Beute als abgelegt.</summary>
        private const float RallyNear = 6f;
        /// <summary>Gefährlicheres Wild lassen Wilderer in Ruhe.</summary>
        private const float MaxPreyPower = 150f;
        /// <summary>Wild so nahe an Kolonisten (Felder) nur, wenn es anderes nicht gibt.</summary>
        private const float PreyAwayFromColony = 25f;
        private const float OreNearVein = 6f;
        /// <summary>So nahe bei den anderen warten fertige Zwerge (Felder).</summary>
        private const int WaitNear = 4;
        /// <summary>So lange packen sie höchstens ein; dann gehen alle, auch wenn einer nichts bekommt.</summary>
        private const int PackTicks = 1500;
        private const int MaxPackTries = 3;

        public static bool IsMapTroop(RaidMotive motive) => motive == RaidMotive.Poach || motive == RaidMotive.MineOre || motive == RaidMotive.StealFuel;
        private static bool IsMapTroop(Group g) => IsMapTroop(g.Motive);

        /// <summary>
        /// Grundauftrag: Karte verlassen und sich dabei wehren. Alles andere gibt die Mod einzeln vor. Wer Beute aus der Kolonie holt, gräbt sich notfalls auch hinaus,
        /// falls die Kolonie das Loch hinter ihnen zumauert.
        /// </summary>
        public static LordJob LeaveMap(RaidMotive motive, LocomotionUrgency urgency = LocomotionUrgency.Jog) =>
            new LordJob_ExitMapBest(urgency, motive != RaidMotive.Poach && motive != RaidMotive.MineOre, true);

        private static void StartMapTroop(Group g)
        {
            if (g.Motive == RaidMotive.MineOre)
            {
                foreach (Pawn p in g.Pawns) g.FieldsLeft[p] = OreVeins.Fields(Rng);
                g.Vein = BestVein(g.Map, g.FieldsLeft.Values.Sum());
            }
            else SeparateOrders(g);
            CheckMapTroop(g, g.StartTick); // sofort: Sie stehen am Kartenrand und gingen sonst gleich wieder
        }

        /// <summary>
        /// Wilderer und Amerikaner tragen ihre Beute auf dem Arm, deshalb bekommt jeder seinen eigenen Grundauftrag: Teilen sie sich einen, bricht
        /// das Spiel beim Tod oder Abgang eines Einzelnen allen den Auftrag ab, und die Beute fällt zu Boden (Spieltest, 20.12.2026).
        /// </summary>
        private static void SeparateOrders(Group g)
        {
            foreach (Pawn p in g.Pawns) ReplaceLord(g, LeaveMap(g.Motive), new List<Pawn> { p });
        }

        private static void CheckMapTroop(Group g, int now)
        {
            bool dwarves = g.Motive == RaidMotive.MineOre;
            List<Pawn> standing = g.Pawns.Where(p => p.Spawned && !p.Dead && !p.Downed && p.Map == g.Map).ToList();
            // Wer mit Beute schon weg ist, ist kein Verlust.
            int fallen = g.Pawns.Count(p => p.Dead || p.Downed);
            if (standing.Count == 0) { g.Done = true; return; }
            if (TroopTemper.ShouldFlee(g.Initial, g.Initial - fallen, g.Motive)) { PackUp(g, standing); return; }
            List<Pawn> colonists = g.Map.mapPawns.FreeColonistsSpawned.Where(c => !c.Dead && !c.Downed).ToList();
            if (dwarves) { CheckDwarves(g, standing, colonists, now); return; }
            if (g.Motive == RaidMotive.StealFuel) { CheckAmericans(g, standing, colonists, now); return; }
            CheckPoachers(g, standing, colonists, now);
        }

        /// <summary>Verluste: Die Übrigen rennen davon; wer schon Beute trägt, behält sie.</summary>
        private static void PackUp(Group g, List<Pawn> standing)
        {
            g.Done = true;
            // Wilderer am Sammelpunkt oder auf dem Weg dorthin: mit der Beute gleich ganz hinaus.
            if (g.Motive == RaidMotive.Poach)
                foreach (Pawn p in standing.Where(p => !p.InMentalState && p.CurJobDef != JobDefOf.Steal))
                    if (g.Prey.TryGetValue(p, out Pawn prey) && prey != null && prey.Dead && prey.Corpse is Corpse c && (c.Spawned || p.carryTracker?.CarriedThing == c)) Carry(g, p, c, 1);
            // Amerikaner, die erst auf dem Weg zum Chemfuel sind, drehen um.
            List<Pawn> empty = standing.Where(p => (p.CurJobDef != JobDefOf.Steal || g.Motive == RaidMotive.StealFuel) && p.carryTracker?.CarriedThing == null).ToList();
            if (empty.Count > 0)
            {
                ReplaceLord(g, LeaveMap(g.Motive, LocomotionUrgency.Sprint), empty);
                foreach (Pawn p in empty) p.jobs.EndCurrentJob(JobCondition.InterruptForced);
            }
            (string name, string text) = g.Motive == RaidMotive.MineOre ? ("Raubzwerge", "Den Raubzwergen wird es zu ungemütlich, sie packen ein.")
                : g.Motive == RaidMotive.StealFuel ? ("Amerikaner", "Einer ist gefallen: Die Amerikaner treten den Rückzug an.")
                : ("Wilderer", "Die Wilderer haben genug und ziehen ab.");
            Messages.Message(text, MessageTypeDefOf.NeutralEvent, false);
            Note(name + " ziehen nach Verlusten ab.");
        }

        private static void Order(Pawn p, Job job) => p.jobs.StartJob(job, JobCondition.InterruptForced);

        // ── Gegenwehr ──────────────────────────────────────────────────

        /// <summary>
        /// Kolonisten nur bekämpfen, wenn sie zu nahe kommen oder selbst angreifen. Wahr, solange <paramref name="p"/> damit beschäftigt ist.
        /// Ob jemand angreift, steht bei ihm selbst; der eigene letzte Treffer könnte auch von einem Tier stammen.
        /// </summary>
        private static bool Defend(Group g, Pawn p, List<Pawn> colonists, int now, bool dwarves, List<Pawn> comrades = null)
        {
            JobDef attack = dwarves ? JobDefOf.AttackMelee : JobDefOf.AttackStatic;
            Pawn current = p.CurJobDef == attack ? p.CurJob.targetA.Thing as Pawn : null;
            Pawn enemy = null;
            float best = float.MaxValue;
            foreach (Pawn c in colonists)
            {
                bool angry = c.mindState != null && TroopTemper.Angry(c.mindState.lastAttackTargetTick, now) && g.Pawns.Contains(c.mindState.lastAttackedTarget.Thing as Pawn);
                float range = dwarves ? TroopTemper.DwarfRange(angry) : g.Motive == RaidMotive.StealFuel && !g.FuelSeen ? TroopTemper.PeacefulRange(angry) : TroopTemper.PoacherRange(angry, c == current);
                if (comrades != null)
                {
                    float chased = comrades.Where(x => x != p).Select(x => x.Position.DistanceTo(c.Position)).DefaultIfEmpty(float.MaxValue).Min();
                    range = Math.Max(range, TroopTemper.CoverRange(chased, p.equipment?.PrimaryEq?.PrimaryVerb?.verbProps.range ?? 0f));
                }
                float dist = p.Position.DistanceTo(c.Position);
                if (dist > range || dist >= best) continue;
                if (dwarves ? !p.CanReach(c, PathEndMode.Touch, Danger.Deadly) : !GenSight.LineOfSight(p.Position, c.Position, g.Map)) continue;
                enemy = c;
                best = dist;
            }
            if (enemy == null)
            {
                if (current != null) p.jobs.EndCurrentJob(JobCondition.InterruptForced); // zurückgewichen: in Ruhe lassen
                return false;
            }
            if (enemy == current) return true;
            Job job = JobMaker.MakeJob(attack, enemy);
            job.expiryInterval = 300;
            if (!dwarves) job.endIfCantShootTargetFromCurPos = true;
            Order(p, job);
            return true;
        }

        // ── Wilderer ───────────────────────────────────────────────────

        public static bool HasWildlife(Map map) => map != null && Wildlife(map).Any();

        private static IEnumerable<Pawn> Wildlife(Map map) =>
            map.mapPawns.AllPawnsSpawned.Where(a => a.RaceProps.Animal && a.Faction == null && !a.Dead && !a.InAggroMentalState && !a.Position.Fogged(map)
                && a.kindDef.combatPower <= MaxPreyPower && !(a.RaceProps.DeathActionWorker?.DangerousInMelee ?? false)); // nichts, was explodiert

        /// <summary>
        /// Sie ziehen gemeinsam ab (Nutzer, 31.12.2026; im Stream fiel der Letzte mit Beute auf dem Arm): Wer Beute hat, legt sie kurz vor dem
        /// Kartenrand ab, wartet dort und gibt den anderen Feuerschutz. Jagt keiner mehr, nehmen alle ihre Beute und gehen.
        /// </summary>
        private static void CheckPoachers(Group g, List<Pawn> standing, List<Pawn> colonists, int now)
        {
            bool late = now - g.StartTick > PoachTicks;
            bool gather = !g.Leaving && !late && standing.Count > 1 && (g.WaitTick == 0 || now - g.WaitTick <= MaxWaitTicks);
            bool busy = false;
            var waiting = new List<Pawn>();
            foreach (Pawn p in standing)
            {
                if (p.InMentalState || p.CurJobDef == JobDefOf.Steal) continue;
                if (p.CurJobDef == JobDefOf.HaulToCell || p.carryTracker?.CarriedThing != null) { busy = true; continue; }
                bool ready = gather && AtRally(g, p);
                if (ready) waiting.Add(p);
                if (Defend(g, p, colonists, now, false, ready ? standing : null)) { busy = true; continue; }
                if (ready) Linger(p);
                else if (Hunt(g, p, late, gather)) busy = true;
            }
            if (waiting.Count == 0) return;
            if (g.WaitTick == 0) g.WaitTick = now;
            if (busy) return;
            g.Leaving = true;
            Note("Wilderer brechen gemeinsam auf, " + waiting.Count + " mit Beute.");
            foreach (Pawn p in waiting) Hunt(g, p, late, false);
        }

        /// <summary>Hat <paramref name="p"/> seine Beute schon am Sammelpunkt abgelegt?</summary>
        private static bool AtRally(Group g, Pawn p) =>
            g.Rally.IsValid && g.Prey.TryGetValue(p, out Pawn prey) && prey != null && prey.Dead && prey.Corpse is Corpse c && c.Spawned && c.Map == g.Map
            && c.Position.InHorDistOf(g.Rally, RallyNear) && p.Position.InHorDistOf(g.Rally, RallyNear + 4f);

        /// <summary>Ohne eigenen Auftrag ginge er allein vom Feld.</summary>
        private static void Linger(Pawn p)
        {
            if (p.CurJobDef == JobDefOf.Wait) return;
            Job job = JobMaker.MakeJob(JobDefOf.Wait);
            job.expiryInterval = 2000;
            Order(p, job);
        }

        /// <summary>Beute zum Sammelpunkt tragen; der Erste legt ihn fest. Falsch, wenn sich kein Platz findet: Dann geht er wie bisher allein.</summary>
        private static bool BringToRally(Group g, Pawn p, Corpse corpse)
        {
            if (!CanCarry(p)) return false;
            TraverseParms way = TraverseParms.For(p, Danger.Deadly);
            if (!g.Rally.IsValid)
            {
                if (!RCellFinder.TryFindBestExitSpot(p, out IntVec3 exit)
                    || !CellFinder.TryFindRandomReachableNearbyCell(exit, g.Map, RallyInset * 2, way, c => FreeCell(c, g.Map), null, out IntVec3 rally)) return false;
                g.Rally = rally;
            }
            if (!CellFinder.TryFindRandomReachableNearbyCell(g.Rally, g.Map, 3, way, c => FreeCell(c, g.Map) && p.CanReserve(c), null, out IntVec3 cell)
                || !p.CanReach(cell, PathEndMode.OnCell, Danger.Deadly)) return false;
            Job job = JobMaker.MakeJob(JobDefOf.HaulToCell, corpse, cell);
            job.count = 1;
            job.haulMode = HaulMode.ToCellNonStorage;
            Send(g, p, job);
            return true;
        }

        private static bool FreeCell(IntVec3 c, Map map) =>
            c.InBounds(map) && c.Standable(map) && !c.Fogged(map) && c.DistanceToEdge(map) >= RallyInset && c.GetFirstItem(map) == null;

        /// <summary>Wahr, solange <paramref name="p"/> jagt oder Beute holt. <paramref name="gather"/>: Beute zum Sammelpunkt statt gleich hinaus.</summary>
        private static bool Hunt(Group g, Pawn p, bool late, bool gather)
        {
            if (g.Prey.TryGetValue(p, out Pawn prey) && prey != null)
            {
                if (prey.Dead)
                {
                    Corpse corpse = prey.Corpse;
                    if (corpse != null && corpse.Spawned && p.CanReserve(corpse) && p.CanReach(corpse, PathEndMode.ClosestTouch, Danger.Deadly))
                    {
                        if (gather && BringToRally(g, p, corpse)) { Note("Wilderer bringt seine Beute zum Sammelpunkt."); return true; }
                        if (Carry(g, p, corpse, 1)) { Note("Wilderer nimmt seine Beute mit."); return true; }
                    }
                }
                else if (prey.Spawned && !late)
                {
                    if (p.CurJobDef == JobDefOf.Hunt) return true;
                    if (StartHunt(g, p, prey)) return true;
                }
                g.Prey.Remove(p);
            }
            if (late || Tries(g, p) >= MaxHuntTries) return false; // geht, wie es der Grundauftrag sagt

            List<Pawn> colonists = g.Map.mapPawns.FreeColonistsSpawned.ToList();
            Pawn next = Wildlife(g.Map).Where(a => !g.Prey.ContainsValue(a) && p.CanReserve(a))
                .OrderBy(a => colonists.Any(c => c.Position.InHorDistOf(a.Position, PreyAwayFromColony)) ? 1 : 0)
                .ThenBy(a => a.BodySize >= 1f ? 0 : a.BodySize >= 0.5f ? 1 : 2) // Hirsch vor Fuchs vor Ratte; Kleines ist kaum zu treffen
                .ThenBy(a => a.Position.DistanceToSquared(p.Position))
                .FirstOrDefault(a => p.CanReach(a, PathEndMode.Touch, Danger.Deadly));
            return next != null && StartHunt(g, p, next);
        }

        private static int Tries(Group g, Pawn p) => g.Tries.TryGetValue(p, out int n) ? n : 0;

        private static bool StartHunt(Group g, Pawn p, Pawn prey)
        {
            if (Tries(g, p) >= MaxHuntTries) return false;
            g.Tries[p] = Tries(g, p) + 1;
            g.Prey[p] = prey;
            Job job = JobMaker.MakeJob(JobDefOf.Hunt, prey);
            job.ignoreDesignations = true; // sonst verlangt das Spiel eine Jagdmarkierung des Spielers
            Order(p, job);
            return true;
        }

        private static bool Carry(Group g, Pawn p, Thing thing, int count)
        {
            if (!CanCarry(p) || !RCellFinder.TryFindBestExitSpot(p, out IntVec3 exit)) return false;
            Job job = JobMaker.MakeJob(JobDefOf.Steal, thing, exit);
            job.count = count;
            Send(g, p, job);
            return true;
        }

        // ── Raubzwerge ─────────────────────────────────────────────────

        public static bool HasOre(Map map) => map != null && BestVein(map, 1) != null;

        private static float OreValue(ThingDef rock) =>
            rock?.building?.mineableThing == null ? 0f : rock.building.mineableThing.BaseMarketValue * Math.Max(1, rock.building.EffectiveMineableYield);

        /// <summary>
        /// Das wertvollste Vorkommen, an das man von außen herankommt; <paramref name="fields"/>: so viele Felder will die Bande abbauen.
        /// Verdeckte Felder zählen nur mit, wenn ein sichtbares dazugehört.
        /// </summary>
        private static OreVein BestVein(Map map, int fields)
        {
            var defs = new Dictionary<string, ThingDef>();
            var cells = new List<OreCell>();
            foreach (Thing t in map.listerThings.AllThings)
            {
                if (!(t is Mineable) || t.def.building == null || !t.def.building.isResourceRock || t.def.building.mineableThing == null) continue;
                defs[t.def.defName] = t.def;
                cells.Add(new OreCell(t.Position.x, t.Position.z, t.def.defName));
            }
            TraverseParms outside = TraverseParms.For(TraverseMode.NoPassClosedDoors);
            List<OreVein> open = OreVeins.Group(cells).Where(v => v.Cells.Any(c =>
            {
                var cell = new IntVec3(c.X, 0, c.Z);
                return !cell.Fogged(map) && GenAdj.CardinalDirections.Select(d => cell + d)
                    .Any(n => n.InBounds(map) && n.Standable(map) && !n.Fogged(map) && map.reachability.CanReachMapEdge(n, outside));
            })).ToList();
            return OreVeins.Best(open, ore => OreValue(defs[ore]), fields);
        }

        /// <summary>
        /// Die Bande arbeitet gemeinsam an einem Vorkommen und zieht gemeinsam ab (Nutzer, 19.12.2026): Wer fertig ist oder gerade kein Feld
        /// findet, wartet bei den anderen. Schürft keiner mehr – jeder hat sein Soll oder das Vorkommen ist erschöpft –, steckt jeder Erz ein,
        /// und alle gehen los.
        /// </summary>
        private static void CheckDwarves(Group g, List<Pawn> standing, List<Pawn> colonists, int now)
        {
            bool late = now - g.StartTick > MineTicks;
            bool busy = false;
            var idle = new List<Pawn>();
            foreach (Pawn p in standing)
            {
                if (p.InMentalState) continue;
                if (g.RockOf.TryGetValue(p, out Thing rock) && !rock.Spawned) // abgebaut
                {
                    g.RockOf.Remove(p);
                    g.FieldsLeft[p]--;
                }
                if (Defend(g, p, colonists, now, true) || (g.PackTick == 0 && !late && Dig(g, p))) busy = true;
                else idle.Add(p);
            }
            if (g.PackTick == 0)
            {
                if (busy && !late)
                {
                    foreach (Pawn p in idle) WaitForOthers(p, standing);
                    return;
                }
                g.PackTick = now;
            }
            if (now - g.PackTick <= PackTicks)
            {
                foreach (Pawn p in idle)
                    if (PackOre(g, p)) busy = true;
                    else WaitForOthers(p, standing);
                if (busy) return;
            }
            g.Done = true; // ab hier gilt der Grundauftrag: Karte verlassen und sich dabei wehren
            foreach (Pawn p in idle) p.jobs.EndCurrentJob(JobCondition.InterruptForced);
            Note("Raubzwerge ziehen gemeinsam ab, " + idle.Count(p => CarriesOre(g, p)) + " von " + standing.Count + " mit Erz.");
        }

        /// <summary>Wahr, solange <paramref name="p"/> schürft. Nach einer Störung geht es am selben Feld weiter.</summary>
        private static bool Dig(Group g, Pawn p)
        {
            if (g.Vein == null || !g.FieldsLeft.TryGetValue(p, out int left) || left <= 0) return false;
            if (p.CurJobDef == JobDefOf.Mine) return true;
            if (!g.RockOf.TryGetValue(p, out Thing rock) || !CanMine(p, rock))
                rock = g.Vein.Cells.Select(c => new IntVec3(c.X, 0, c.Z)).Where(c => !c.Fogged(g.Map))
                    .Select(c => (Thing)c.GetFirstMineable(g.Map)).Where(t => t != null && t.def.defName == g.Vein.Ore)
                    .OrderBy(t => t.Position.DistanceToSquared(p.Position)).FirstOrDefault(t => CanMine(p, t));
            if (rock == null) { g.RockOf.Remove(p); return false; }
            g.RockOf[p] = rock;
            Job job = JobMaker.MakeJob(JobDefOf.Mine, rock);
            job.ignoreDesignations = true;
            Order(p, job);
            return true;
        }

        private static bool CanMine(Pawn p, Thing rock) => rock.Spawned && p.CanReserve(rock) && p.CanReach(rock, PathEndMode.Touch, Danger.Deadly);

        /// <summary>Ohne eigenen Auftrag ginge er gleich allein vom Feld („Karte verlassen“).</summary>
        private static void WaitForOthers(Pawn p, List<Pawn> standing)
        {
            Pawn other = standing.Where(x => x != p && !x.InMentalState).OrderBy(x => x.CurJobDef == JobDefOf.Mine ? 0 : 1)
                .ThenBy(x => x.Position.DistanceToSquared(p.Position)).FirstOrDefault();
            bool far = other != null && !p.Position.InHorDistOf(other.Position, WaitNear + 4f);
            // Zwischen zwei Prüfungen schickt ihn der Grundauftrag schon zum Kartenrand; dieser Weg zählt nicht (Spieltest, 19.12.2026).
            if ((p.CurJobDef == JobDefOf.Goto && !p.CurJob.exitMapOnArrival) || (p.CurJobDef == JobDefOf.Wait && !far)) return;
            Job job = far && CellFinder.TryFindRandomReachableNearbyCell(other.Position, p.Map, WaitNear, TraverseParms.For(p, Danger.Deadly), c => c.Standable(p.Map), null, out IntVec3 cell)
                ? JobMaker.MakeJob(JobDefOf.Goto, cell) : JobMaker.MakeJob(JobDefOf.Wait);
            job.expiryInterval = 2000;
            Order(p, job);
        }

        private static ThingDef OreOf(Group g) => g.Vein == null ? null : DefDatabase<ThingDef>.GetNamedSilentFail(g.Vein.Ore)?.building?.mineableThing;

        private static bool CarriesOre(Group g, Pawn p) => p.inventory.innerContainer.Any(t => t.def == OreOf(g));

        /// <summary>
        /// Wahr, solange <paramref name="p"/> noch Erz einsteckt: einen Stapel, so viel er tragen kann; der Rest bleibt für die Kolonie liegen.
        /// Nur frisch Geschürftes: Das Spiel sperrt es für die Kolonie, solange es nicht ihre Leute abgebaut haben.
        /// </summary>
        private static bool PackOre(Group g, Pawn p)
        {
            if (p.CurJobDef == JobDefOf.TakeInventory) return true;
            ThingDef def = OreOf(g);
            if (def == null || CarriesOre(g, p) || Tries(g, p) >= MaxPackTries) return false;
            float capacity = p.GetStatValue(StatDefOf.CarryingCapacity);
            Thing ore = g.Map.listerThings.ThingsOfDef(def)
                .Where(t => t.Spawned && t.IsForbidden(Faction.OfPlayer) && !t.IsInAnyStorage() && p.CanReserve(t)
                    && g.Vein.Cells.Any(c => t.Position.InHorDistOf(new IntVec3(c.X, 0, c.Z), OreNearVein)))
                .OrderByDescending(t => Loot.Count(t.stackCount, capacity, t.def.VolumePerUnit)).ThenBy(t => t.Position.DistanceToSquared(p.Position))
                .FirstOrDefault(t => p.CanReach(t, PathEndMode.ClosestTouch, Danger.Deadly));
            if (ore == null) return false;
            g.Tries[p] = Tries(g, p) + 1;
            Job job = JobMaker.MakeJob(JobDefOf.TakeInventory, ore);
            job.count = Loot.Count(ore.stackCount, capacity, ore.def.VolumePerUnit);
            Order(p, job);
            return true;
        }
    }
}
