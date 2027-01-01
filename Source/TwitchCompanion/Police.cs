// SPDX-License-Identifier: AGPL-3.0-or-later
// Twitch Companion for RimWorld – Polizei-Razzia (Nutzer, 01.01.2027): Einsatzwagen mit Blaulicht, Beamte beschlagnahmen Drogen.

using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using TwitchCompanion.RimWorld.Core;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace TwitchCompanion.RimWorld
{
    internal static class Police
    {
        private const string LogPrefix = "[Twitch Companion] ";
        private static readonly System.Random Rng = new System.Random();

        private static FactionDef Def => DefDatabase<FactionDef>.GetNamedSilentFail("TC_Police");
        private static ThingDef CarDef => DefDatabase<ThingDef>.GetNamedSilentFail("TC_PoliceCar");

        /// <summary>Immer nur ein Einsatz auf der Karte, auch nicht neben Beamten vom letzten.</summary>
        public static bool CanCome(Map map) => Def != null && CarDef != null
            && !map.listerThings.ThingsOfDef(CarDef).Any(t => t.Faction != null)
            && !map.mapPawns.AllPawnsSpawned.Any(p => p.Faction?.def == Def)
            && TryFindParking(map, out _, out _);

        public static bool Send(Map map)
        {
            if (!CanCome(map) || !TryFindParking(map, out IntVec3 cell, out Rot4 facing)) return false;
            var car = (PoliceCar)ThingMaker.MakeThing(CarDef);
            car.SetFactionDirect(Faction());
            foreach (Thing plant in GenAdj.OccupiedRect(cell, facing, CarDef.size).SelectMany(c => c.GetThingList(map)).Where(t => t is Plant).Distinct().ToList()) plant.Destroy();
            GenSpawn.Spawn(car, cell, map, facing);
            int officers = PoliceRules.Officers(map.mapPawns.FreeColonistsSpawnedCount);
            car.Begin(officers);
            Find.LetterStack.ReceiveLetter(PoliceRules.LetterTitle, PoliceRules.LetterText(officers), LetterDefOf.ThreatSmall, new LookTargets(car), car.Faction);
            return true;
        }

        /// <summary>Versteckte, neutrale Fraktion. Das Spiel macht sie von selbst zum Feind, sobald die Kolonie jemanden von ihr verletzt.</summary>
        private static Faction Faction()
        {
            Faction f = Find.FactionManager.FirstFactionOfDef(Def);
            if (f == null)
            {
                f = FactionGenerator.NewGeneratedFaction(new FactionGeneratorParms(Def, default(IdeoGenerationParms), true));
                Find.FactionManager.Add(f);
            }
            f.factionHostileOnHarmByPlayer = true;
            f.SetRelationDirect(global::RimWorld.Faction.OfPlayer, FactionRelationKind.Neutral, false); // letztes Mal gab es vielleicht Streit
            return f;
        }

        /// <summary>Halteplatz ein Stück vom Kartenrand mit freier Gasse dorthin; der Wagen rollt geradeaus herein.</summary>
        private static bool TryFindParking(Map map, out IntVec3 cell, out Rot4 facing)
        {
            cell = IntVec3.Invalid;
            facing = Rot4.North;
            for (int i = 0; i < 120; i++)
            {
                if (!CellFinder.TryFindRandomEdgeCellWith(c => c.Standable(map) && !c.Fogged(map) && map.reachability.CanReachColony(c), map, CellFinder.EdgeRoadChance_Neutral, out IntVec3 edge)) return false;
                facing = edge.z == 0 ? Rot4.North : edge.x == 0 ? Rot4.East : edge.z == map.Size.z - 1 ? Rot4.South : Rot4.West;
                IntVec3 inward = facing.FacingCell, side = facing.RighthandCell;
                int depth = Rng.Next(8, 12);
                bool free = true;
                for (int d = 0; free && d <= depth + 3; d++)
                    for (int s = -1; free && s <= 2; s++)
                    {
                        IntVec3 c = edge + inward * d + side * s;
                        free = c.InBounds(map) && c.GetEdifice(map) == null && c.Walkable(map) && !c.GetTerrain(map).IsWater && !c.Roofed(map)
                            && (d < depth - 2 || c.GetFirstHaulable(map) == null); // Bäume stören nicht: Unter dem Wagen verschwinden sie
                    }
                if (!free) continue;
                cell = edge + inward * depth;
                return true;
            }
            return false;
        }

        public static Pawn MakeOfficer(Faction faction, int index)
        {
            var request = new PawnGenerationRequest(PawnKindDefOf.Villager, faction, PawnGenerationContext.NonPlayer, forceGenerateNewPawn: true,
                fixedBiologicalAge: Rng.Next(24, 50), forcedXenotype: Dullis.Baseliner) { AllowedDevelopmentalStages = DevelopmentalStage.Adult, MustBeCapableOfViolence = true };
            Pawn p = PawnGenerator.GeneratePawn(request);
            p.equipment?.DestroyAllEquipment();
            p.inventory?.DestroyAll();
            p.apparel?.DestroyAll();
            var navy = new Color(0.13f, 0.18f, 0.33f);
            Dullis.Wear(p, "Apparel_CollarShirt", new Color(0.45f, 0.58f, 0.78f));
            Dullis.Wear(p, "Apparel_Pants", navy);
            Dullis.Wear(p, "Apparel_FlakVest");
            Dullis.Wear(p, "Apparel_SimpleHelmet", navy);
            Dullis.Equip(p, PoliceRules.Weapon(index));
            Dullis.SetSkill(p, SkillDefOf.Shooting, Rng.Next(7, 12));
            Dullis.SetSkill(p, SkillDefOf.Melee, Rng.Next(7, 12));
            return p;
        }

        /// <summary>Was sie suchen: sichtbare Genuss- und harte Drogen ohne Alkohol.</summary>
        public static List<Thing> Drugs(Map map) => map.listerThings.ThingsInGroup(ThingRequestGroup.Drug)
            .Where(t => t.Spawned && IsSeized(t.def) && !t.Position.Fogged(map) && !t.IsBurning()).ToList();

        public static bool IsSeized(ThingDef def) => def.ingestible != null && PoliceRules.Seizes(def.ingestible.drugCategory.ToString(),
            def.ingestible.outcomeDoers != null && def.ingestible.outcomeDoers.OfType<IngestionOutcomeDoer_GiveHediff>().Any(o => o.hediffDef?.defName == "AlcoholHigh"));

        public static void Note(string text) => Log.Message(LogPrefix + "Razzia: " + text);
    }

    [StaticConstructorOnStartup]
    internal static class PoliceLights
    {
        public static readonly Material Bright = MaterialPool.MatFrom("TwitchCompanion/Lichtschein", ShaderDatabase.MoteGlow, new Color(0.3f, 0.5f, 1f, 1f));
        public static readonly Material Soft = MaterialPool.MatFrom("TwitchCompanion/Lichtschein", ShaderDatabase.MoteGlow, new Color(0.15f, 0.3f, 1f, 0.4f));
    }

    /// <summary>
    /// Der Einsatzwagen. Er führt den ganzen Einsatz und wird mitgespeichert, damit eine Razzia das Laden eines Spielstands übersteht. Das Spiel
    /// kennt keine fahrenden Fahrzeuge: Der Wagen steht von Anfang an am Halteplatz und wird beim Kommen und Gehen nur versetzt gezeichnet.
    /// </summary>
    public class PoliceCar : Building
    {
        private enum Phase { Arriving, Searching, Returning, Leaving, Fighting, Abandoned }

        private Phase _phase;
        private int _phaseTick, _officerCount, _cap;
        private bool _lookAround, _boarded;
        private List<Pawn> _officers = new List<Pawn>();
        private Dictionary<string, int> _seized = new Dictionary<string, int>();

        private int InPhase => Find.TickManager.TicksGame - _phaseTick;

        public void Begin(int officers)
        {
            _officerCount = officers;
            Enter(Phase.Arriving);
        }

        private void Enter(Phase phase)
        {
            _phase = phase;
            _phaseTick = Find.TickManager.TicksGame;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref _phase, "tcPhase", Phase.Arriving);
            Scribe_Values.Look(ref _phaseTick, "tcPhaseTick");
            Scribe_Values.Look(ref _officerCount, "tcOfficerCount");
            Scribe_Values.Look(ref _cap, "tcCap");
            Scribe_Values.Look(ref _lookAround, "tcLookAround");
            Scribe_Values.Look(ref _boarded, "tcBoarded");
            Scribe_Collections.Look(ref _officers, "tcOfficers", LookMode.Reference);
            Scribe_Collections.Look(ref _seized, "tcSeized", LookMode.Value, LookMode.Value);
            if (Scribe.mode != LoadSaveMode.PostLoadInit) return;
            _officers = (_officers ?? new List<Pawn>()).Where(p => p != null).ToList();
            _seized = _seized ?? new Dictionary<string, int>();
        }

        // ── Ablauf ─────────────────────────────────────────────────────

        protected override void Tick()
        {
            base.Tick();
            if (!Spawned || _phase == Phase.Abandoned) return;
            if (_phase == Phase.Arriving) { if (InPhase >= PoliceRules.DriveTicks) GetOut(); return; }
            if (_phase == Phase.Leaving) { if (InPhase >= PoliceRules.DriveTicks) Destroy(); return; }
            if (!this.IsHashIntervalTick(30)) return;
            List<Pawn> standing = _officers.Where(p => p.Spawned && !p.Dead && !p.Downed && p.Map == Map).ToList();
            if (_phase != Phase.Fighting && Faction != null && Faction.HostileTo(global::RimWorld.Faction.OfPlayer)) StartFight(standing);
            switch (_phase)
            {
                case Phase.Searching: Search(standing); break;
                case Phase.Returning: Return(standing); break;
                case Phase.Fighting: if (standing.Count == 0) Abandon(); break;
            }
        }

        private void GetOut()
        {
            for (int i = 0; i < _officerCount; i++)
            {
                try
                {
                    Pawn p = Police.MakeOfficer(Faction, i);
                    GenSpawn.Spawn(p, CellFinder.RandomClosewalkCellNear(Position, Map, 4), Map);
                    _officers.Add(p);
                }
                catch (Exception ex) { Log.Warning("[Twitch Companion] Polizist nicht erzeugt: " + ex.Message); }
            }
            if (_officers.Count == 0) { Enter(Phase.Leaving); return; }
            LordMaker.MakeNewLord(Faction, new LordJob_DefendPoint(Position), Map, _officers);
            int stock = Police.Drugs(Map).Sum(t => t.stackCount);
            _cap = PoliceRules.Cap(stock);
            _lookAround = _cap == 0;
            Enter(Phase.Searching);
            Police.Note(_officers.Count + " Beamte, " + stock + " Stück Drogen auf der Karte, höchstens " + _cap + " werden mitgenommen.");
            if (_lookAround) foreach (Pawn p in _officers) LookAround(p);
        }

        /// <summary>Keine Drogen da: Jeder sieht sich einmal in der Kolonie um, dann fahren sie enttäuscht.</summary>
        private void LookAround(Pawn p)
        {
            IntVec3 spot = Map.areaManager.Home.ActiveCells.InRandomOrder().Take(40)
                .FirstOrDefault(c => c.Standable(Map) && p.CanReach(c, PathEndMode.OnCell, Danger.Deadly));
            if (spot.IsValid && spot != default(IntVec3)) Order(p, JobMaker.MakeJob(JobDefOf.Goto, spot));
        }

        private static void Order(Pawn p, Job job)
        {
            job.locomotionUrgency = LocomotionUrgency.Jog;
            p.jobs.StartJob(job, JobCondition.InterruptForced);
        }

        private static int InPocket(Pawn p) => p.inventory == null ? 0 : p.inventory.innerContainer.Where(t => Police.IsSeized(t.def)).Sum(t => t.stackCount);

        private void Search(List<Pawn> standing)
        {
            if (standing.Count == 0) { Abandon(); return; }
            bool late = InPhase > (_lookAround ? PoliceRules.LookAroundTicks : PoliceRules.SearchTicks);
            if (_lookAround) { if (late || !standing.Any(p => p.CurJobDef == JobDefOf.Goto)) Enter(Phase.Returning); return; }
            int left = _cap - _officers.Where(p => !p.Dead).Sum(InPocket) - standing.Where(p => p.CurJobDef == JobDefOf.TakeInventory).Sum(p => p.CurJob.count);
            List<Thing> drugs = late || left <= 0 ? new List<Thing>() : Police.Drugs(Map);
            foreach (Pawn p in standing.Where(p => p.CurJobDef != JobDefOf.TakeInventory && !p.InMentalState))
            {
                if (left <= 0) break;
                Thing drug = drugs.OrderBy(t => t.Position.DistanceToSquared(p.Position)).FirstOrDefault(t => p.CanReserve(t) && p.CanReach(t, PathEndMode.ClosestTouch, Danger.Deadly));
                if (drug == null) continue;
                int count = Math.Min(Math.Min(left, PoliceRules.Share(_cap, standing.Count)), Math.Min(drug.stackCount, MassUtility.CountToPickUpUntilOverEncumbered(p, drug)));
                if (count <= 0) continue;
                Job job = JobMaker.MakeJob(JobDefOf.TakeInventory, drug);
                job.count = count;
                Order(p, job);
                drugs.Remove(drug);
                left -= count;
            }
            if (late || !standing.Any(p => p.CurJobDef == JobDefOf.TakeInventory)) Enter(Phase.Returning);
        }

        private void Return(List<Pawn> standing)
        {
            foreach (Pawn p in standing.ToList())
            {
                if (this.OccupiedRect().ExpandedBy(2).Contains(p.Position)) { Board(p); standing.Remove(p); continue; }
                if (p.InMentalState || p.CurJobDef == JobDefOf.Goto) continue;
                IntVec3 door = GenAdj.CellsAdjacent8Way(this).Where(c => c.InBounds(Map) && c.Standable(Map) && p.CanReach(c, PathEndMode.OnCell, Danger.Deadly))
                    .OrderBy(c => c.DistanceToSquared(p.Position)).FirstOrDefault();
                if (door.IsValid && door != default(IntVec3)) Order(p, JobMaker.MakeJob(JobDefOf.Goto, door));
            }
            if (standing.Count > 0 && InPhase <= PoliceRules.ReturnTicks) return;
            if (standing.Count > 0) ReleaseOnFoot(standing); // Wagen nicht erreichbar: zu Fuß vom Kartenrand
            if (!_boarded) { Abandon(); return; } // kein Fahrer
            string result = PoliceRules.Result(_seized);
            Messages.Message(result, this, _seized.Count > 0 ? MessageTypeDefOf.NegativeEvent : MessageTypeDefOf.NeutralEvent, false);
            Police.Note("Abfahrt, " + _seized.Values.Sum() + " Stück beschlagnahmt, " + _officers.Count(p => p.Dead || p.Downed) + " Beamte bleiben liegen.");
            Enter(Phase.Leaving);
        }

        private void Board(Pawn p)
        {
            foreach (Thing t in p.inventory.innerContainer.Where(t => Police.IsSeized(t.def)))
            {
                _seized.TryGetValue(t.def.label, out int had);
                _seized[t.def.label] = had + t.stackCount;
            }
            _officers.Remove(p);
            _boarded = true;
            p.ExitMap(false, Rotation.Opposite);
        }

        private void ReleaseOnFoot(List<Pawn> pawns)
        {
            NewLord(pawns, new LordJob_ExitMapBest(LocomotionUrgency.Jog, true, true));
            foreach (Pawn p in pawns) { _officers.Remove(p); p.jobs.EndCurrentJob(JobCondition.InterruptForced); }
        }

        private void NewLord(List<Pawn> pawns, LordJob job)
        {
            foreach (Pawn p in pawns) p.GetLord()?.RemovePawn(p);
            LordMaker.MakeNewLord(Faction, job, Map, pawns);
            foreach (Pawn p in pawns) if (p.CurJob?.lord != null) p.CurJob.lord = p.GetLord();
        }

        // ── Widerstand ─────────────────────────────────────────────────

        private void StartFight(List<Pawn> standing)
        {
            Enter(Phase.Fighting);
            Police.Note("angegriffen, " + standing.Count + " Beamte wehren sich.");
            if (standing.Count == 0) return;
            NewLord(standing, new LordJob_AssaultColony(Faction, canKidnap: false, canTimeoutOrFlee: true, canSteal: false));
            foreach (Pawn p in standing) p.jobs.EndCurrentJob(JobCondition.InterruptForced);
            Find.LetterStack.ReceiveLetter(PoliceRules.FightTitle, PoliceRules.FightText, LetterDefOf.ThreatBig, new LookTargets(standing), Faction);
        }

        /// <summary>Kein Fahrer mehr: Der Wagen gehört niemandem, die Kolonie darf ihn zerlegen.</summary>
        private void Abandon()
        {
            Enter(Phase.Abandoned);
            SetFaction(null);
            Messages.Message("Der Einsatzwagen steht verlassen herum. Zerlegen bringt Stahl und Komponenten.", this, MessageTypeDefOf.NeutralEvent, false);
            Police.Note("Wagen ohne Fahrer, bleibt stehen.");
        }

        public override void PostApplyDamage(DamageInfo dinfo, float totalDamageDealt)
        {
            base.PostApplyDamage(dinfo, totalDamageDealt);
            Faction player = global::RimWorld.Faction.OfPlayer;
            if (Faction != null && dinfo.Instigator?.Faction == player && !Faction.HostileTo(player)) Faction.SetRelationDirect(player, FactionRelationKind.Hostile, false);
        }

        /// <summary>Wagen zerstört: Die Beamten kommen ohne ihn zurecht, im Streit kämpfen sie weiter, sonst gehen sie zu Fuß.</summary>
        public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
        {
            if (Spawned && _phase != Phase.Leaving && _phase != Phase.Abandoned)
            {
                List<Pawn> standing = _officers.Where(p => p.Spawned && !p.Dead && !p.Downed && p.Map == Map).ToList();
                if (standing.Count > 0 && Faction.HostileTo(global::RimWorld.Faction.OfPlayer)) { if (_phase != Phase.Fighting) StartFight(standing); }
                else if (standing.Count > 0) ReleaseOnFoot(standing);
            }
            base.Destroy(mode);
        }

        // ── Bild ───────────────────────────────────────────────────────

        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            float away = _phase == Phase.Arriving ? 1f - PoliceRules.Driven(InPhase) : _phase == Phase.Leaving ? 1f - PoliceRules.Driven(PoliceRules.DriveTicks - InPhase) : 0f;
            if (away > 0f) drawLoc -= Rotation.FacingCell.ToVector3() * (away * (Position.DistanceToEdge(Map) + 4f));
            base.DrawAt(drawLoc, flip);
            int light = _phase == Phase.Abandoned ? 0 : PoliceRules.Light(Time.realtimeSinceStartup);
            if (light == 0) return;
            Vector3 lamp = drawLoc + new Vector3(0.21f * light, 0f, 0f).RotatedBy(Rotation.AsAngle);
            lamp.y = AltitudeLayer.MoteOverhead.AltitudeFor();
            Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(lamp, Quaternion.identity, new Vector3(1.3f, 1f, 1.3f)), PoliceLights.Bright, 0);
            Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(lamp, Quaternion.identity, new Vector3(8f, 1f, 8f)), PoliceLights.Soft, 0);
        }
    }
}