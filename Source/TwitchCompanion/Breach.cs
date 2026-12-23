// SPDX-License-Identifier: AGPL-3.0-or-later
// Twitch Companion for RimWorld – Durchbruch durch Türen, Wände und Fels (Nutzer, 20. und 23.12.2026, #77, #81): zuerst nur für die
// Amerikaner, jetzt auch für Diebe, Tierschutz-Aktivisten und Entführer, auf dem Hin- und auf dem Rückweg.

using System.Collections.Generic;
using System.Linq;
using RimWorld;
using TwitchCompanion.RimWorld.Core;
using Verse;
using Verse.AI;

namespace TwitchCompanion.RimWorld
{
    internal static partial class RaidGoals
    {
        /// <summary>So viele Ziele prüft einer je Durchgang höchstens auf einen Weg durch die Wand.</summary>
        private const int MaxBreachTargets = 3;

        /// <summary>
        /// Hin und wieder hinaus, ohne etwas aufzubrechen. Nur das Ziel zu prüfen reicht nicht: Fällt die Tür hinter dem Dieb zu, scheitert der
        /// Rückweg, er lässt die Beute fallen und hebt sie gleich wieder auf (Nutzer, 23.12.2026, #81).
        /// </summary>
        private static bool FreeWay(Pawn p, Thing target) => p.CanReachMapEdge() && p.CanReach(target, PathEndMode.ClosestTouch, Danger.Deadly);

        private static bool MayBreach(Group g) => Breaching.May(g.Initial, g.Pawns.Count(p => p.Dead || p.Downed));

        /// <summary>Einer arbeitet schon an einem Hindernis; die übrigen fangen kein zweites an.</summary>
        private static bool Digging(List<Pawn> standing) => standing.Any(p => p.CurJobDef == JobDefOf.Mine);

        /// <summary>Eingesperrt: zuerst hinaus. Sonst zum nächsten der Ziele durchbrechen.</summary>
        private static bool BreachFor(Group g, Pawn p, IEnumerable<Thing> targets)
        {
            if (!p.CanReachMapEdge())
                return RCellFinder.TryFindBestExitSpot(p, out IntVec3 exit, TraverseMode.PassAllDestroyableThings) && BreachTo(g, p, exit, PathEndMode.OnCell);
            return targets.OrderBy(t => t.Position.DistanceToSquared(p.Position)).Take(MaxBreachTargets).ToList().Any(t => BreachTo(g, p, t, PathEndMode.Touch));
        }

        /// <summary>
        /// Das erste Hindernis auf dem leichtesten Weg abtragen, Tür, Wand oder Fels. Mit „Mine“ arbeiten sich auch die Pioniere des Spiels durch
        /// Wände; wie gut jemand zuschlägt, spielt dabei keine Rolle.
        /// </summary>
        private static bool BreachTo(Group g, Pawn p, LocalTargetInfo target, PathEndMode end)
        {
            if (p.WorkTagIsDisabled(WorkTags.Mining)) return false; // z. B. Raider mit passender Vorgeschichte: ein anderer macht es
            TraverseParms through = TraverseParms.For(p, Danger.Deadly, TraverseMode.PassAllDestroyableThings);
            if (!g.Map.reachability.CanReach(p.Position, target, end, through)) return false;
            using (PawnPath path = g.Map.pathFinder.FindPathNow(p.Position, target, through, null, end))
            {
                IntVec3 before = p.Position;
                Thing wall = path.Found ? path.FirstBlockingBuilding(out before, p) : null;
                if (wall == null || !p.CanReserve(wall) || (!g.Walls.Contains(wall) && g.Walls.Count >= FuelRun.MaxWalls)) return false;
                if (g.Walls.Add(wall))
                {
                    if (g.Walls.Count == 1)
                        Messages.Message(g.Motive == RaidMotive.StealFuel ? "Die Amerikaner wollen durch die Wand!" : "Achtung, sie brechen durch!",
                            new LookTargets(wall), MessageTypeDefOf.ThreatSmall, false);
                    Note((g.Motive == RaidMotive.StealFuel ? "Amerikaner brechen" : "Trupp (" + g.Motive + ") bricht") + " durch: " + wall.def.defName + ".");
                }
                Job job = JobMaker.MakeJob(JobDefOf.Mine, wall);
                job.ignoreDesignations = true;
                Order(p, job);
                g.Spot = before;
                return true;
            }
        }
    }
}