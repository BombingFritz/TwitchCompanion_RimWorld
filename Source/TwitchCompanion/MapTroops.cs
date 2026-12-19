// SPDX-License-Identifier: AGPL-3.0-or-later
// Twitch Companion for RimWorld – Wilderer und Raubzwerge (Nutzer, 19.12.2026, #73): Trupps, die es auf die Karte abgesehen haben.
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
        /// <summary>Gefährlicheres Wild lassen Wilderer in Ruhe.</summary>
        private const float MaxPreyPower = 150f;
        /// <summary>Wild so nahe an Kolonisten (Felder) nur, wenn es anderes nicht gibt.</summary>
        private const float PreyAwayFromColony = 25f;
        private const float OreNearVein = 12f;
        /// <summary>Zusätzlicher Schaden am Fels je <see cref="MapTroopCheckTicks"/>; ein guter Bergmann schafft darin rund 20.</summary>
        private const int ExtraDigDamage = 80;

        private static bool IsMapTroop(Group g) => g.Motive == RaidMotive.Poach || g.Motive == RaidMotive.MineOre;

        /// <summary>Grundauftrag: Karte verlassen und sich dabei wehren. Alles andere gibt die Mod einzeln vor.</summary>
        public static LordJob LeaveMap() => new LordJob_ExitMapBest(LocomotionUrgency.Jog, false, true);

        private static void StartMapTroop(Group g)
        {
            g.StartTick = Find.TickManager.TicksGame;
            if (g.Motive == RaidMotive.MineOre) g.Veins = FindVeins(g.Map, Rng.Next(OreVeins.MinVeins, OreVeins.MaxVeins + 1));
            CheckMapTroop(g, g.StartTick); // sofort: Sie stehen am Kartenrand und gingen sonst gleich wieder
        }

        /// <summary>In jedem Bild; jeder Trupp kommt nach <see cref="MapTroopCheckTicks"/> Ticks Spielzeit wieder dran.</summary>
        private static void TickMapTroops()
        {
            if (Groups.Count == 0 || Find.TickManager == null) return;
            int now = Find.TickManager.TicksGame;
            foreach (Group g in Groups.Where(x => !x.Done && IsMapTroop(x) && now >= x.NextTick).ToList())
            {
                g.NextTick = now + MapTroopCheckTicks;
                try { CheckMapTroop(g, now); }
                catch (Exception ex) { g.Done = true; Log.Warning(LogPrefix + "Wilderer/Raubzwerge: " + ex); }
            }
        }

        private static void CheckMapTroop(Group g, int now)
        {
            bool dwarves = g.Motive == RaidMotive.MineOre;
            List<Pawn> standing = g.Pawns.Where(p => p.Spawned && !p.Dead && !p.Downed && p.Map == g.Map).ToList();
            // Wer mit Beute schon weg ist, ist kein Verlust.
            int fallen = g.Pawns.Count(p => p.Dead || p.Downed);
            if (standing.Count == 0) { g.Done = true; return; }
            if (TroopTemper.ShouldFlee(g.Initial, g.Initial - fallen, dwarves)) { PackUp(g, standing, dwarves); return; }
            bool late = now - g.StartTick > (dwarves ? MineTicks : PoachTicks);

            List<Pawn> colonists = g.Map.mapPawns.FreeColonistsSpawned.Where(c => !c.Dead && !c.Downed).ToList();
            foreach (Pawn p in standing)
            {
                if (p.InMentalState || p.CurJobDef == JobDefOf.Steal || p.carryTracker?.CarriedThing != null) continue;
                if (Defend(g, p, colonists, now, dwarves)) continue;
                if (dwarves) Dig(g, p, late);
                else Hunt(g, p, late);
            }
        }

        /// <summary>Verluste: Die Übrigen rennen davon; wer schon Beute trägt, behält sie.</summary>
        private static void PackUp(Group g, List<Pawn> standing, bool dwarves)
        {
            g.Done = true;
            List<Pawn> empty = standing.Where(p => p.CurJobDef != JobDefOf.Steal && p.carryTracker?.CarriedThing == null).ToList();
            if (empty.Count > 0)
            {
                ReplaceLord(g, new LordJob_ExitMapBest(LocomotionUrgency.Sprint, false, true), empty);
                foreach (Pawn p in empty) p.jobs.EndCurrentJob(JobCondition.InterruptForced);
            }
            Messages.Message(dwarves ? "Den Raubzwergen wird es zu ungemütlich, sie packen ein." : "Die Wilderer haben genug und ziehen ab.", MessageTypeDefOf.NeutralEvent, false);
            Note((dwarves ? "Raubzwerge" : "Wilderer") + " ziehen nach Verlusten ab.");
        }

        private static void Order(Pawn p, Job job) => p.jobs.StartJob(job, JobCondition.InterruptForced);

        // ── Gegenwehr ──────────────────────────────────────────────────

        /// <summary>
        /// Kolonisten nur bekämpfen, wenn sie zu nahe kommen oder selbst angreifen. Wahr, solange <paramref name="p"/> damit beschäftigt ist.
        /// Ob jemand angreift, steht bei ihm selbst; der eigene letzte Treffer könnte auch von einem Tier stammen.
        /// </summary>
        private static bool Defend(Group g, Pawn p, List<Pawn> colonists, int now, bool dwarves)
        {
            JobDef attack = dwarves ? JobDefOf.AttackMelee : JobDefOf.AttackStatic;
            Pawn current = p.CurJobDef == attack ? p.CurJob.targetA.Thing as Pawn : null;
            Pawn enemy = null;
            float best = float.MaxValue;
            foreach (Pawn c in colonists)
            {
                bool angry = c.mindState != null && TroopTemper.Angry(c.mindState.lastAttackTargetTick, now) && g.Pawns.Contains(c.mindState.lastAttackedTarget.Thing as Pawn);
                float range = dwarves ? TroopTemper.DwarfRange(angry) : TroopTemper.PoacherRange(angry, c == current);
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

        private static void Hunt(Group g, Pawn p, bool late)
        {
            if (g.Prey.TryGetValue(p, out Pawn prey) && prey != null)
            {
                if (prey.Dead)
                {
                    Corpse corpse = prey.Corpse;
                    if (corpse != null && corpse.Spawned && p.CanReserve(corpse) && p.CanReach(corpse, PathEndMode.ClosestTouch, Danger.Deadly) && Carry(p, corpse, 1))
                    {
                        Note("Wilderer nimmt seine Beute mit.");
                        return;
                    }
                }
                else if (prey.Spawned && !late)
                {
                    if (p.CurJobDef == JobDefOf.Hunt) return;
                    if (StartHunt(g, p, prey)) return;
                }
                g.Prey.Remove(p);
            }
            if (late || Tries(g, p) >= MaxHuntTries) return; // geht, wie es der Grundauftrag sagt

            List<Pawn> colonists = g.Map.mapPawns.FreeColonistsSpawned.ToList();
            Pawn next = Wildlife(g.Map).Where(a => !g.Prey.ContainsValue(a) && p.CanReserve(a))
                .OrderBy(a => colonists.Any(c => c.Position.InHorDistOf(a.Position, PreyAwayFromColony)) ? 1 : 0)
                .ThenBy(a => a.BodySize >= 1f ? 0 : a.BodySize >= 0.5f ? 1 : 2) // Hirsch vor Fuchs vor Ratte; Kleines ist kaum zu treffen
                .ThenBy(a => a.Position.DistanceToSquared(p.Position))
                .FirstOrDefault(a => p.CanReach(a, PathEndMode.Touch, Danger.Deadly));
            if (next != null) StartHunt(g, p, next);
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

        private static bool Carry(Pawn p, Thing thing, int count)
        {
            if (!CanCarry(p) || !RCellFinder.TryFindBestExitSpot(p, out IntVec3 exit)) return false;
            Job job = JobMaker.MakeJob(JobDefOf.Steal, thing, exit);
            job.count = count;
            Order(p, job);
            return true;
        }

        // ── Raubzwerge ─────────────────────────────────────────────────

        public static bool HasOre(Map map) => map != null && FindVeins(map, 1).Count > 0;

        private static float OreValue(ThingDef rock) =>
            rock?.building?.mineableThing == null ? 0f : rock.building.mineableThing.BaseMarketValue * Math.Max(1, rock.building.EffectiveMineableYield);

        /// <summary>Die wertvollsten Adern, an die man von außen herankommt. Verdeckte Felder zählen nur mit, wenn ein sichtbares dazugehört.</summary>
        private static List<OreVein> FindVeins(Map map, int count)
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
            return OreVeins.Best(open, ore => OreValue(defs[ore]), count);
        }

        private static void Dig(Group g, Pawn p, bool late)
        {
            if (!late)
            {
                if (p.CurJobDef == JobDefOf.Mine) { DigFaster(p); return; }
                Thing rock = NextRock(g, p);
                if (rock != null)
                {
                    Job job = JobMaker.MakeJob(JobDefOf.Mine, rock);
                    job.ignoreDesignations = true;
                    Order(p, job);
                    return;
                }
            }
            TakeOre(g, p);
        }

        /// <summary>
        /// Zwerge schürfen rund fünfmal so schnell wie gute Bergleute. Sonst schaffen sie in ihrer Zeit nur ein paar Felder statt ganzer Adern
        /// (Uran hat 4000 Trefferpunkte). Das letzte Stück lässt die Mod dem Spiel, damit die Ausbeute wie üblich anfällt.
        /// </summary>
        private static void DigFaster(Pawn p)
        {
            if (!(p.CurJob?.targetA.Thing is Mineable rock) || !rock.Spawned || p.pather.Moving || !p.Position.AdjacentTo8WayOrInside(rock.Position)) return;
            rock.HitPoints = Math.Max(Math.Min(rock.HitPoints, 40), rock.HitPoints - ExtraDigDamage);
        }

        /// <summary>Nächstes Feld: zuerst die eigene Ader, dann die mit den wenigsten Zwergen.</summary>
        private static Thing NextRock(Group g, Pawn p)
        {
            g.VeinOf.TryGetValue(p, out OreVein own);
            foreach (OreVein vein in g.Veins.OrderBy(v => v == own ? -1 : g.VeinOf.Count(x => x.Key != p && x.Value == v && x.Key.Spawned)))
            {
                Thing rock = vein.Cells.Select(c => new IntVec3(c.X, 0, c.Z)).Where(c => !c.Fogged(g.Map))
                    .Select(c => (Thing)c.GetFirstMineable(g.Map)).Where(t => t != null && t.def.defName == vein.Ore && p.CanReserve(t))
                    .OrderBy(t => t.Position.DistanceToSquared(p.Position)).FirstOrDefault(t => p.CanReach(t, PathEndMode.Touch, Danger.Deadly));
                if (rock == null) continue;
                g.VeinOf[p] = vein;
                return rock;
            }
            return null;
        }

        /// <summary>
        /// Zum Schluss nimmt jeder mit, was er tragen kann; der Rest bleibt für die Kolonie liegen. Nur frisch Geschürftes: Das Spiel sperrt
        /// es für die Kolonie, solange es nicht ihre Leute abgebaut haben.
        /// </summary>
        private static void TakeOre(Group g, Pawn p)
        {
            var ores = new HashSet<ThingDef>(g.Veins.Select(v => DefDatabase<ThingDef>.GetNamedSilentFail(v.Ore)?.building?.mineableThing).Where(d => d != null));
            float capacity = p.GetStatValue(StatDefOf.CarryingCapacity);
            Thing ore = ores.SelectMany(d => g.Map.listerThings.ThingsOfDef(d))
                .Where(t => t.Spawned && t.IsForbidden(Faction.OfPlayer) && !t.IsInAnyStorage() && p.CanReserve(t)
                    && g.Veins.Any(v => v.Cells.Any(c => t.Position.InHorDistOf(new IntVec3(c.X, 0, c.Z), OreNearVein))))
                .OrderByDescending(t => t.MarketValue * Loot.Count(t.stackCount, capacity, t.def.VolumePerUnit))
                .FirstOrDefault(t => p.CanReach(t, PathEndMode.ClosestTouch, Danger.Deadly));
            if (ore != null && Carry(p, ore, Loot.Count(ore.stackCount, capacity, ore.def.VolumePerUnit))) Note("Raubzwerg zieht mit Erz ab.");
            else if (p.CurJobDef == JobDefOf.Mine) p.jobs.EndCurrentJob(JobCondition.InterruptForced); // Feierabend ohne Beute
        }
    }
}
