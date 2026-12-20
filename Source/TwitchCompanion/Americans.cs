// SPDX-License-Identifier: AGPL-3.0-or-later
// Twitch Companion for RimWorld – „Die Amerikaner kommen“ (Nutzer, 19. und 20.12.2026, #77): holen das Chemfuel der Kolonie, notfalls
// durch die Wand, und lassen ein Buch da, wenn es keines gibt. Takt, Gegenwehr und Abzug wie bei den anderen Kartentrupps (MapTroops.cs).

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
        /// <summary>defName des Buchs, das sie dalassen: ein Roman des Spiels.</summary>
        public const string GiftBook = "Novel";
        /// <summary>So lange sehen sie sich um, bevor sie ohne Chemfuel wieder gehen.</summary>
        private const int LookTicks = 600;
        /// <summary>Spätestens dann ziehen sie ab (16 Spielstunden; sie sind langsam).</summary>
        private const int FuelTicks = 40000;
        /// <summary>So viele Stapel prüft einer je Durchgang höchstens auf einen Weg durch die Wand.</summary>
        private const int MaxBreachTargets = 3;

        private static void CheckAmericans(Group g, List<Pawn> standing, List<Pawn> colonists, int now)
        {
            bool late = now - g.StartTick > FuelTicks;
            List<Thing> fuel = late ? new List<Thing>() : ColonyFuel(g.Map);
            if (fuel.Count > 0) g.FuelSeen = true;
            if (!g.FuelSeen)
            {
                if (now - g.StartTick < LookTicks)
                {
                    foreach (Pawn p in standing.Where(x => !x.InMentalState))
                        if (!Defend(g, p, colonists, now, false) && p.CurJobDef != JobDefOf.Wait) Order(p, WaitJob());
                }
                else LeaveBook(g, standing);
                return;
            }
            foreach (Pawn p in standing)
            {
                if (p.InMentalState) continue;
                if (p.carryTracker?.CarriedThing?.def == ThingDefOf.Chemfuel)
                {
                    if (g.Loaded.Add(p)) Note("Amerikaner trägt Chemfuel (" + p.carryTracker.CarriedThing.stackCount + ").");
                    continue;
                }
                if (Defend(g, p, colonists, now, false) || Busy(p)) continue;
                if (TakeFuel(g, p, fuel)) continue;
                bool othersBusy = standing.Any(x => x != p && !x.InMentalState && x.carryTracker?.CarriedThing == null && Busy(x));
                if (!othersBusy && Breach(g, p, fuel)) continue;
                // Einer bricht durch oder nimmt sich gerade vom selben Stapel, oder Diebe eines anderen Trupps haben ihn reserviert: hingehen und
                // warten (Spieltest, 20.12.2026). Sonst ist nichts mehr zu holen, und der Grundauftrag gilt.
                Thing reserved = fuel.Where(t => t.Spawned && !p.CanReserve(t)).OrderBy(t => t.Position.DistanceToSquared(p.Position)).FirstOrDefault();
                if (othersBusy && fuel.Count > 0) WaitAt(p, g.Spot);
                else if (reserved != null) WaitAt(p, reserved.Position);
                else if (p.CurJobDef == JobDefOf.Wait) p.jobs.EndCurrentJob(JobCondition.InterruptForced);
            }
        }

        /// <summary>
        /// Jeder bekommt seinen eigenen Grundauftrag: Teilen sie sich einen, bricht das Spiel beim Tod oder Abgang eines Einzelnen allen den Auftrag
        /// ab, und wer Chemfuel trägt, lässt es fallen (Spieltest, 20.12.2026).
        /// </summary>
        private static void StartAmericans(Group g)
        {
            foreach (Pawn p in g.Pawns) ReplaceLord(g, LeaveMap(g.Motive), new List<Pawn> { p });
        }

        private static Job WaitJob()
        {
            Job job = JobMaker.MakeJob(JobDefOf.Wait);
            job.expiryInterval = 2000;
            return job;
        }

        /// <summary>
        /// Mitgehen und dort warten, wo einer arbeitet. Nicht bei ihm selbst wie die Zwerge: Am Anfang steht er noch am Kartenrand, und wer dort
        /// ankommt, verlässt die Karte, bevor die nächste Prüfung kommt (Spieltest, 20.12.2026).
        /// </summary>
        private static void WaitAt(Pawn p, IntVec3 spot)
        {
            bool far = !p.Position.InHorDistOf(spot, WaitNear + 6f);
            if ((p.CurJobDef == JobDefOf.Goto && !p.CurJob.exitMapOnArrival) || (p.CurJobDef == JobDefOf.Wait && !far)) return;
            Job job = far && CellFinder.TryFindRandomReachableNearbyCell(spot, p.Map, WaitNear, TraverseParms.For(p, Danger.Deadly), c => c.Standable(p.Map) && p.CanReach(c, PathEndMode.OnCell, Danger.Deadly), null, out IntVec3 cell)
                ? JobMaker.MakeJob(JobDefOf.Goto, cell) : WaitJob();
            Order(p, job);
        }

        private static bool Busy(Pawn p) => p.CurJobDef == JobDefOf.Steal || p.CurJobDef == JobDefOf.Mine;

        /// <summary>Chemfuel der Kolonie: im Lager, im Heimatbereich oder sonst für sie freigegeben. Was in alten Ruinen liegt, zählt nicht.</summary>
        private static List<Thing> ColonyFuel(Map map) =>
            map.listerThings.ThingsOfDef(ThingDefOf.Chemfuel).Where(t => t.Spawned && !t.IsBurning() && !t.Position.Fogged(map)
                && (t.IsInAnyStorage() || map.areaManager.Home[t.Position] || !t.IsForbidden(Faction.OfPlayer))).ToList();

        private static int Load(Pawn p, Thing fuel) => Loot.Count(fuel.stackCount, p.GetStatValue(StatDefOf.CarryingCapacity), fuel.def.VolumePerUnit);

        /// <summary>Für diesen Träger die besten Stapel zuerst.</summary>
        private static List<Thing> BestFuel(Pawn p, List<Thing> fuel) =>
            FuelRun.Order(fuel.Where(t => t.Spawned && p.CanReserve(t)), t => t.stackCount, t => t.Position.DistanceToSquared(p.Position), (int)p.GetStatValue(StatDefOf.CarryingCapacity));

        private static bool TakeFuel(Group g, Pawn p, List<Thing> fuel)
        {
            Thing stack = BestFuel(p, fuel).FirstOrDefault(t => p.CanReach(t, PathEndMode.ClosestTouch, Danger.Deadly));
            if (stack == null || !Carry(p, stack, Load(p, stack))) return false;
            g.Spot = stack.Position;
            return true;
        }

        /// <summary>
        /// Kein freier Weg zum Chemfuel: Das erste Hindernis auf dem leichtesten Weg hindurch abtragen, Tür, Wand oder Fels (Nutzer, 20.12.2026:
        /// „Wände durchbrechen, um daran zu kommen, ist ok“). Mit „Mine“ arbeiten sich auch die Pioniere des Spiels durch Wände.
        /// </summary>
        private static bool Breach(Group g, Pawn p, List<Thing> fuel)
        {
            TraverseParms through = TraverseParms.For(p, Danger.Deadly, TraverseMode.PassAllDestroyableThings);
            foreach (Thing target in BestFuel(p, fuel).OrderBy(t => t.Position.DistanceToSquared(p.Position)).Take(MaxBreachTargets))
            {
                if (!g.Map.reachability.CanReach(p.Position, target, PathEndMode.Touch, through)) continue;
                using (PawnPath path = g.Map.pathFinder.FindPathNow(p.Position, target, through, null, PathEndMode.Touch))
                {
                    IntVec3 before = p.Position;
                    Thing wall = path.Found ? path.FirstBlockingBuilding(out before, p) : null;
                    if (wall == null || !p.CanReserve(wall) || (!g.Walls.Contains(wall) && g.Walls.Count >= FuelRun.MaxWalls)) continue;
                    if (g.Walls.Add(wall))
                    {
                        if (g.Walls.Count == 1) Messages.Message("Die Amerikaner wollen durch die Wand!", new LookTargets(wall), MessageTypeDefOf.ThreatSmall, false);
                        Note("Amerikaner brechen durch: " + wall.def.defName + ".");
                    }
                    Job job = JobMaker.MakeJob(JobDefOf.Mine, wall);
                    job.ignoreDesignations = true;
                    Order(p, job);
                    g.Spot = before;
                    return true;
                }
            }
            return false;
        }

        /// <summary>Kein Chemfuel in der Kolonie: Geschenk ablegen und friedlich gehen.</summary>
        private static void LeaveBook(Group g, List<Pawn> standing)
        {
            g.Done = true;
            foreach (Pawn p in standing)
            {
                Thing book = p.inventory?.innerContainer.FirstOrDefault(t => t.def.defName == GiftBook);
                if (book == null || !p.inventory.innerContainer.TryDrop(book, p.Position, g.Map, ThingPlaceMode.Near, out Thing gift)) continue;
                gift.SetForbidden(false, false);
                Note("Amerikaner lassen ein Buch da.");
                Find.LetterStack.ReceiveLetter("Geschenk der Amerikaner",
                    "Kein Öl weit und breit! Die Amerikaner ziehen enttäuscht wieder ab. Damit der Weg nicht umsonst war, lassen sie euch ein Buch über „" + FuelRun.BookTitle + "“ da.",
                    LetterDefOf.PositiveEvent, new LookTargets(gift));
                break;
            }
            ReplaceLord(g, new LordJob_ExitMapBest(LocomotionUrgency.Jog, true, false), standing);
            foreach (Pawn p in standing) p.jobs.EndCurrentJob(JobCondition.InterruptForced);
            Note("Amerikaner ziehen ohne Chemfuel ab.");
        }
    }
}
