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
        /// <summary>So oft nimmt ein Wilderer beim Abzug seine Beute wieder auf.</summary>
        private const int MaxCarryTries = 6;
        /// <summary>Nach Verlusten holen sie nur noch Beute, die so nahe liegt (Felder).</summary>
        private const float GrabOnTheRun = 25f;
        /// <summary>Nach der Jagd warten sie am Sammelpunkt höchstens so lange aufeinander (4 Spielstunden).</summary>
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
            // Wilderer: mit dem, was sie tragen oder was in der Nähe liegt, gleich ganz hinaus.
            if (g.Motive == RaidMotive.Poach)
            {
                foreach (Pawn p in standing) LetGo(p);
                UpdateBag(g, standing);
                ShareLoot(g, standing, GrabOnTheRun);
                foreach (Pawn p in standing.Where(p => !p.InMentalState && p.CurJobDef != JobDefOf.Steal)) TakeLoot(g, p);
            }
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
            if (current?.Faction != Faction.OfPlayer) current = null; // er schießt auf Wild, nicht auf die Kolonie (Spieltest, 01.01.2027)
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
                // Zurückgewichen: in Ruhe lassen. Bei der Jagd ausdrücklich warten; am Kartenrand ginge er mit dem Grundauftrag sofort allein weg.
                if (current != null && comrades != null) Linger(p);
                else if (current != null) p.jobs.EndCurrentJob(JobCondition.InterruptForced);
                return false;
            }
            if (enemy == current) return true;
            Job job = JobMaker.MakeJob(attack, enemy);
            job.expiryInterval = 300;
            if (!dwarves) job.endIfCantShootTargetFromCurPos = true;
            if (comrades != null) OrderAndStay(p, job); else Order(p, job);
            return true;
        }

        // ── Wilderer ───────────────────────────────────────────────────

        public static bool HasWildlife(Map map) => map != null && Wildlife(map).Any();

        private static IEnumerable<Pawn> Wildlife(Map map) =>
            map.mapPawns.AllPawnsSpawned.Where(a => a.RaceProps.Animal && a.Faction == null && !a.Dead && !a.InAggroMentalState && !a.Position.Fogged(map)
                && a.kindDef.combatPower <= MaxPreyPower && !(a.RaceProps.DeathActionWorker?.DangerousInMelee ?? false)); // nichts, was explodiert

        /// <summary>
        /// Sie jagen zusammen ein Tier nach dem anderen. Höchstens einer trägt das Erlegte zum Sammelpunkt kurz vor dem Kartenrand, die übrigen
        /// jagen weiter und geben ihm Feuerschutz (Nutzer, 31.12.2026 und 01.01.2027). Hat jeder ein Tier oder gibt es kein Wild mehr, treffen sich
        /// alle dort, nehmen die Beute und gehen.
        /// </summary>
        private static void CheckPoachers(Group g, List<Pawn> standing, List<Pawn> colonists, int now)
        {
            UpdateBag(g, standing);
            if (g.Leaving) { LeaveWithLoot(g, standing, colonists, now); return; }
            if (now - g.StartTick > PoachTicks || (g.WaitTick > 0 && now - g.WaitTick > MaxWaitTicks)) { BreakUp(g, standing); return; }

            bool busy = false;
            var free = new List<Pawn>();
            foreach (Pawn p in standing)
            {
                if (p.InMentalState) continue;
                if (IsCarrying(p)) { busy = true; continue; }
                if (Defend(g, p, colonists, now, false, standing)) busy = true;
                else free.Add(p);
            }

            bool alone = standing.Count == 1;
            if (!alone && !standing.Any(IsCarrying) && SendCarrier(g, free)) busy = true;

            Pawn attacker = Attacker(g, standing);
            if (attacker != null && g.Target != attacker) SetTarget(g, attacker, now);
            else if (g.Target == null && free.Count > 0 && PoacherHunt.KeepHunting(g.Bag.Count, standing.Count, g.Hunts)) PickTarget(g, free, now);
            if (g.Target != null)
            {
                g.WaitTick = 0;
                if (free.Count > 0) HuntTogether(g, free, standing, now);
                return;
            }
            if (alone || g.Bag.Count == 0 || !g.Rally.IsValid)
            {
                if (!busy) { BreakUp(g, standing); return; }
                foreach (Pawn p in free) Linger(p);
                return;
            }
            if (g.WaitTick == 0) g.WaitTick = now;
            foreach (Pawn p in free) if (!GoToRally(g, p)) busy = true;
            if (!busy) BreakUp(g, standing);
        }

        private static bool IsCarrying(Pawn p) => p.CurJobDef == JobDefOf.HaulToCell || p.CurJobDef == JobDefOf.Steal || p.carryTracker?.CarriedThing != null;

        /// <summary>Was ihnen noch gehört. Holt sich die Kolonie ein Tier, ist es für sie verloren.</summary>
        private static void UpdateBag(Group g, List<Pawn> standing)
        {
            Pawn prey = g.Target;
            if (prey != null)
            {
                if (prey.Dead)
                {
                    if (prey.Corpse is Corpse c && !g.Bag.Contains(c)) g.Bag.Add(c); // ob es ihnen noch gehört, klärt die Zeile unten
                    g.Target = null;
                }
                else if (!prey.Spawned || prey.Map != g.Map || prey.Faction != null) g.Target = null;
            }
            g.Bag.RemoveAll(c => c == null || c.Destroyed
                || (c.Spawned ? c.Map != g.Map || c.IsInAnyStorage() : !standing.Any(p => p.carryTracker?.CarriedThing == c)));
            if (g.Carrier != null && (!standing.Contains(g.Carrier) || g.Carrier.InMentalState)) g.Carrier = null;
        }

        private static bool AtRally(Group g, Thing thing) => g.Rally.IsValid && thing.Position.InHorDistOf(g.Rally, RallyNear);

        /// <summary>Einen losschicken, der das nächste erlegte Tier zum Sammelpunkt trägt. Er fehlt dann in <paramref name="free"/>.</summary>
        private static bool SendCarrier(Group g, List<Pawn> free)
        {
            foreach (Corpse corpse in g.Bag.Where(c => c.Spawned && !AtRally(g, c)).ToList())
            {
                List<Pawn> able = free.Where(p => CanCarry(p) && p.CanReserve(corpse) && p.CanReach(corpse, PathEndMode.ClosestTouch, Danger.Deadly)).ToList();
                Pawn carrier = PoacherHunt.Carrier(able, g.Carrier, p => p.Position.DistanceToSquared(corpse.Position));
                if (carrier == null || !BringToRally(g, carrier, corpse)) continue;
                g.Carrier = carrier;
                free.Remove(carrier);
                Note("Wilderer bringt Beute zum Sammelpunkt, die anderen jagen weiter.");
                return true;
            }
            return false;
        }

        // ── Gemeinsame Jagd ──

        private static void SetTarget(Group g, Pawn prey, int now)
        {
            g.Target = prey;
            g.TargetTick = now;
            g.TargetTries = 0;
            g.Hunts++;
        }

        private static void PickTarget(Group g, List<Pawn> hunters, int now)
        {
            Pawn first = hunters[0];
            List<Pawn> colonists = g.Map.mapPawns.FreeColonistsSpawned.ToList();
            Pawn next = Wildlife(g.Map).Where(a => !g.Skipped.Contains(a) && first.CanReserve(a))
                .OrderBy(a => colonists.Any(c => c.Position.InHorDistOf(a.Position, PreyAwayFromColony)) ? 1 : 0)
                .ThenBy(a => a.BodySize >= 1f ? 0 : a.BodySize >= 0.5f ? 1 : 2) // Hirsch vor Fuchs vor Ratte; Kleines ist kaum zu treffen
                .ThenBy(a => a.Position.DistanceToSquared(first.Position))
                .FirstOrDefault(a => first.CanReach(a, PathEndMode.Touch, Danger.Deadly));
            if (next != null) SetTarget(g, next, now);
        }

        /// <summary>Ein tollwütiges Tier dicht an einem von ihnen, zum Beispiel die Herde des angeschossenen.</summary>
        private static Pawn Attacker(Group g, List<Pawn> standing)
        {
            if (g.Target != null && g.Target.InAggroMentalState) return null;
            return g.Map.mapPawns.AllPawnsSpawned.Where(a => a.RaceProps.Animal && a.Faction == null && !a.Dead && !a.Downed && a.InAggroMentalState
                    && !g.Skipped.Contains(a) && standing.Any(p => p.Position.InHorDistOf(a.Position, PoacherHunt.AttackerNear)))
                .OrderBy(a => standing.Min(p => p.Position.DistanceToSquared(a.Position))).FirstOrDefault();
        }

        /// <summary>Einer jagt mit dem Auftrag des Spiels (<c>Hunt</c>, er reserviert das Tier), die übrigen schießen mit.</summary>
        private static void HuntTogether(Group g, List<Pawn> hunters, List<Pawn> standing, int now)
        {
            Pawn prey = g.Target;
            Pawn lead = hunters.FirstOrDefault(p => p.CurJobDef == JobDefOf.Hunt && p.CurJob.targetA.Thing == prey);
            if (lead == null || now - g.TargetTick > PoacherHunt.MaxTicksPerPrey)
            {
                if (now - g.TargetTick <= PoacherHunt.MaxTicksPerPrey && g.TargetTries < PoacherHunt.MaxTries)
                    lead = hunters.Where(p => p.CanReserve(prey) && p.CanReach(prey, PathEndMode.Touch, Danger.Deadly))
                        .OrderBy(p => p.Position.DistanceToSquared(prey.Position)).FirstOrDefault();
                else lead = null;
                if (lead == null) // entkommen oder unerreichbar: bei der nächsten Prüfung ein anderes
                {
                    g.Skipped.Add(prey);
                    g.Target = null;
                    foreach (Pawn p in hunters) { if (p.CurJobDef == JobDefOf.Hunt) p.jobs.EndCurrentJob(JobCondition.InterruptForced); Linger(p); }
                    return;
                }
                g.TargetTries++;
                Job job = JobMaker.MakeJob(JobDefOf.Hunt, prey);
                job.ignoreDesignations = true; // sonst verlangt das Spiel eine Jagdmarkierung des Spielers
                OrderAndStay(lead, job);
            }
            foreach (Pawn p in hunters) if (p != lead && p.Spawned) Assist(p, prey, standing);
        }

        /// <summary>Mitschießen, aber nicht durch einen Kameraden hindurch; außer Schussweite näher heran.</summary>
        private static void Assist(Pawn p, Pawn prey, List<Pawn> standing)
        {
            Verb verb = p.equipment?.PrimaryEq?.PrimaryVerb;
            if (verb == null) { Linger(p); return; }
            if (verb.CanHitTarget(prey))
            {
                if (standing.Any(x => x != p && PoacherHunt.InLane(p.Position.x, p.Position.z, prey.Position.x, prey.Position.z, x.Position.x, x.Position.z))) { Linger(p); return; }
                if (p.CurJobDef == JobDefOf.AttackStatic && p.CurJob.targetA.Thing == prey) return;
                Job shoot = JobMaker.MakeJob(JobDefOf.AttackStatic, prey);
                shoot.expiryInterval = 300;
                shoot.endIfCantShootTargetFromCurPos = true;
                OrderAndStay(p, shoot);
                return;
            }
            float range = verb.verbProps.range * 0.9f;
            if (p.CurJobDef == JobDefOf.Goto && !p.CurJob.exitMapOnArrival && p.CurJob.targetA.Cell.InHorDistOf(prey.Position, range)) return;
            var request = new CastPositionRequest { caster = p, target = prey, verb = verb, maxRangeFromTarget = range, wantCoverFromTarget = false };
            if (CastPositionFinder.TryFindCastPosition(request, out IntVec3 cell) && cell != p.Position) GoTo(p, cell);
            else Linger(p);
        }

        private static void GoTo(Pawn p, IntVec3 cell)
        {
            Job job = JobMaker.MakeJob(JobDefOf.Goto, cell);
            job.locomotionUrgency = LocomotionUrgency.Jog;
            job.expiryInterval = 2000;
            OrderAndStay(p, job);
        }

        /// <summary>Ohne eigenen Auftrag ginge er allein vom Feld.</summary>
        private static void Linger(Pawn p)
        {
            if (p.CurJobDef == JobDefOf.Wait) return;
            Order(p, WaitHere());
        }

        private static Job WaitHere()
        {
            Job job = JobMaker.MakeJob(JobDefOf.Wait);
            job.expiryInterval = 2000;
            return job;
        }

        /// <summary>
        /// Auftrag geben und dahinter „hier warten“ einreihen. Endet der Auftrag zwischen zwei Prüfungen, etwa weil das Tier tot ist, gälte sonst
        /// der Grundauftrag, und wer am Kartenrand steht, ist sofort allein weg (Spieltest, 01.01.2027). <see cref="LetGo"/> hebt es auf.
        /// </summary>
        private static void OrderAndStay(Pawn p, Job job)
        {
            LetGo(p);
            Order(p, job);
            p.jobs.jobQueue.EnqueueLast(WaitHere());
        }

        private static void LetGo(Pawn p) => p.jobs.ClearQueuedJobs();

        // ── Sammelpunkt und Abzug ──

        /// <summary>Wahr, sobald <paramref name="p"/> dort ist (oder nicht hinkommt).</summary>
        private static bool GoToRally(Group g, Pawn p)
        {
            if (p.Position.InHorDistOf(g.Rally, RallyNear + 2f)) { Linger(p); return true; }
            if (p.CurJobDef == JobDefOf.Goto && !p.CurJob.exitMapOnArrival && p.CurJob.targetA.Cell.InHorDistOf(g.Rally, RallyNear)) return false;
            if (!CellFinder.TryFindRandomReachableNearbyCell(g.Rally, g.Map, 3, TraverseParms.For(p, Danger.Deadly), c => c.Standable(g.Map) && c.DistanceToEdge(g.Map) >= RallyInset - 3, null, out IntVec3 cell))
            {
                Linger(p);
                return true;
            }
            GoTo(p, cell);
            return false;
        }

        /// <summary>Beute zum Sammelpunkt tragen; der Erste legt ihn fest. Falsch, wenn sich kein Platz findet.</summary>
        private static bool BringToRally(Group g, Pawn p, Corpse corpse)
        {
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

        /// <summary>Jagd vorbei: Jeder bekommt höchstens ein Tier, alle gehen los.</summary>
        private static void BreakUp(Group g, List<Pawn> standing)
        {
            g.Leaving = true;
            g.Target = null;
            ShareLoot(g, standing, float.MaxValue);
            Note("Wilderer brechen gemeinsam auf, " + g.Load.Count + " von " + standing.Count + " mit Beute.");
            foreach (Pawn p in standing) LetGo(p);
            foreach (Pawn p in standing) if (!p.InMentalState && !TakeLoot(g, p)) p.jobs.EndCurrentJob(JobCondition.InterruptForced); // Grundauftrag: Karte verlassen
        }

        private static void ShareLoot(Group g, List<Pawn> standing, float maxDistance)
        {
            g.Load = standing.Where(p => g.Bag.Contains(p.carryTracker?.CarriedThing as Corpse)).ToDictionary(p => p, p => (Corpse)p.carryTracker.CarriedThing);
            List<Corpse> lying = g.Bag.Where(c => c.Spawned).ToList();
            List<Pawn> empty = standing.Where(p => !g.Load.ContainsKey(p) && !p.InMentalState && CanCarry(p)).ToList();
            lying.RemoveAll(c => !empty.Any(p => p.CanReach(c, PathEndMode.ClosestTouch, Danger.Deadly) && p.Position.InHorDistOf(c.Position, maxDistance)));
            foreach (KeyValuePair<Pawn, Corpse> x in PoacherHunt.Share(empty, lying, (p, c) => p.Position.DistanceToSquared(c.Position))) g.Load[x.Key] = x.Value;
        }

        /// <summary>Mit dem zugeteilten Tier die Karte verlassen. Falsch, wenn es keines (mehr) gibt.</summary>
        private static bool TakeLoot(Group g, Pawn p)
        {
            if (!g.Load.TryGetValue(p, out Corpse c) || c == null || c.Destroyed || !g.Bag.Contains(c) || (c.Spawned && !p.CanReserve(c))) return false;
            if (!Carry(g, p, c, 1)) return false;
            Note("Wilderer nimmt seine Beute mit.");
            return true;
        }

        /// <summary>Auf dem Weg hinaus: wehren, und nach einer Störung die Beute wieder aufnehmen.</summary>
        private static void LeaveWithLoot(Group g, List<Pawn> standing, List<Pawn> colonists, int now)
        {
            foreach (Pawn p in standing)
            {
                if (p.InMentalState || p.CurJobDef == JobDefOf.Steal || p.carryTracker?.CarriedThing != null || Defend(g, p, colonists, now, false)) continue;
                if (!g.Load.ContainsKey(p) || Tries(g, p) >= MaxCarryTries) continue;
                g.Tries[p] = Tries(g, p) + 1;
                TakeLoot(g, p);
            }
        }

        private static int Tries(Group g, Pawn p) => g.Tries.TryGetValue(p, out int n) ? n : 0;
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
