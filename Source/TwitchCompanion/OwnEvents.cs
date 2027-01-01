// SPDX-License-Identifier: AGPL-3.0-or-later
// Twitch Companion for RimWorld – eigene Ereignisse für die Abstimmung (Nutzer, 01.01.2027): Auslösen, Rudel und Komet. Razzia: Police.cs.

using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using TwitchCompanion.RimWorld.Core;
using UnityEngine;
using Verse;

namespace TwitchCompanion.RimWorld
{
    internal static class OwnEvents
    {
        private const string LogPrefix = "[Twitch Companion] ";
        private static readonly System.Random Rng = new System.Random();

        public static bool CanFire(string id, Map map)
        {
            try
            {
                switch (id)
                {
                    case OwnEvent.Police: return Police.CanCome(map);
                    case OwnEvent.Comet: return DefDatabase<ThingDef>.GetNamedSilentFail("TC_CometIncoming") != null && TryFindImpact(map, out _);
                    case OwnEvent.Pack: return PackParms(map, 0.5, out IncidentDef def) is IncidentParms parms && def.Worker.CanFireNow(parms);
                    default: return false;
                }
            }
            catch { return false; }
        }

        public static bool Fire(string id, Map map)
        {
            bool fired = id == OwnEvent.Police ? Police.Send(map) : id == OwnEvent.Comet ? DropComet(map) : id == OwnEvent.Pack && SendPack(map);
            if (!fired) Log.Message(LogPrefix + "Eigenes Ereignis " + id + " geht gerade nicht.");
            return fired;
        }

        // ── Mordlustiges Rudel ─────────────────────────────────────────

        private static IncidentParms PackParms(Map map, double roll, out IncidentDef def)
        {
            def = DefDatabase<IncidentDef>.GetNamedSilentFail("ManhunterPack");
            if (def?.Worker == null) return null;
            IncidentParms parms = StorytellerUtility.DefaultParmsNow(def.category, map);
            parms.forced = true;
            parms.points = PackRules.Points(parms.points, roll);
            return parms;
        }

        /// <summary>Das Ereignis des Spiels mit eigener Stärke; die Tiere ziehen früher ab (im Spiel nach 1 bis 2 Tagen).</summary>
        private static bool SendPack(Map map)
        {
            IncidentParms parms = PackParms(map, Rng.NextDouble(), out IncidentDef def);
            if (parms == null || !def.Worker.CanFireNow(parms)) return false;
            var before = new HashSet<Pawn>(map.mapPawns.AllPawnsSpawned);
            if (!def.Worker.TryExecute(parms)) return false;
            List<Pawn> pack = map.mapPawns.AllPawnsSpawned.Where(p => !before.Contains(p) && p.RaceProps.Animal && p.InAggroMentalState).ToList();
            int stay = PackRules.StayTicks(Rng.NextDouble());
            foreach (Pawn p in pack) p.mindState.exitMapAfterTick = Find.TickManager.TicksGame + stay;
            if (pack.Count > 0) Messages.Message(PackRules.StayText(stay), new LookTargets(pack), MessageTypeDefOf.NeutralEvent, false);
            Log.Message(LogPrefix + "Rudel: " + pack.Count + "× " + (pack.FirstOrDefault()?.def.defName ?? "?") + ", " + (int)parms.points + " Punkte, zieht nach " + stay + " Ticks ab.");
            return true;
        }

        // ── Flammender Komet ───────────────────────────────────────────

        private static bool DropComet(Map map)
        {
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail("TC_CometIncoming");
            if (def == null || !TryFindImpact(map, out IntVec3 cell)) return false;
            Skyfaller comet = SkyfallerMaker.SpawnSkyfaller(def, cell, map);
            Find.LetterStack.ReceiveLetter(CometRules.LetterTitle, CometRules.LetterText, LetterDefOf.ThreatSmall, new LookTargets(new TargetInfo(cell, map)));
            Log.Message(LogPrefix + "Komet unterwegs, Einschlag in " + comet.ticksToImpact + " Ticks.");
            return true;
        }

        /// <summary>Im Freien, weg von Gebäuden, Kolonisten und ihren Tieren, aber nah genug, dass das Feuer stört.</summary>
        private static bool TryFindImpact(Map map, out IntVec3 cell)
        {
            List<IntVec3> ours = map.listerBuildings.allBuildingsColonist.Select(b => b.Position)
                .Concat(map.mapPawns.FreeColonistsAndPrisonersSpawned.Select(p => p.Position)).Concat(map.mapPawns.SpawnedColonyAnimals.Select(p => p.Position)).ToList();
            cell = IntVec3.Invalid;
            for (int i = 0; i < 400; i++)
            {
                IntVec3 c = CellFinder.RandomCell(map);
                if (c.DistanceToEdge(map) < 10 || c.Fogged(map) || c.Roofed(map) || !c.Standable(map) || c.GetTerrain(map).IsWater) continue;
                float distance = ours.Count == 0 ? CometRules.MinDistance : Mathf.Sqrt(ours.Min(o => o.DistanceToSquared(c)));
                if (CometRules.GoodSpot(distance)) { cell = c; return true; }
                if (!cell.IsValid && CometRules.FarEnough(distance)) cell = c;
            }
            return cell.IsValid;
        }

        /// <summary>Nach dem Einschlag: Erz in der Mitte, ringsum Feuer. Auf blankem Boden brennt nichts, deshalb etwas Brennstoff.</summary>
        public static void AfterImpact(Map map, IntVec3 center)
        {
            ThingDef ore = DefDatabase<ThingDef>.GetNamedSilentFail(CometRules.Ore(Rng));
            int left = ore == null ? 0 : Rng.Next(CometRules.MinOre, CometRules.MaxOre + 1), placed = 0, fires = 0;
            foreach (IntVec3 c in GenRadial.RadialCellsAround(center, CometRules.FireRadius, true).Where(c => c.InBounds(map)).ToList())
            {
                float distance = c.DistanceTo(center);
                if (left > 0 && c.GetEdifice(map) == null && c.GetFirstPawn(map) == null && !c.GetTerrain(map).IsWater)
                {
                    GenSpawn.Spawn(ore, c, map);
                    left--; placed++;
                    continue;
                }
                if (Rng.NextDouble() >= CometRules.FireChance(distance)) continue;
                if (distance <= CometRules.FuelRadius) FilthMaker.TryMakeFilth(c, map, ThingDefOf.Filth_Fuel);
                if (FireUtility.TryStartFireIn(c, map, Rand.Range(0.4f, 1f), null)) fires++;
            }
            Log.Message(LogPrefix + "Komet eingeschlagen: " + placed + "× " + (ore?.defName ?? "kein Erz") + ", " + fires + " Feuer gelegt.");
        }
    }

    /// <summary>Der fallende Komet. Bis zum Einschlag glüht die Stelle am Boden; das Spiel speichert ihn mit.</summary>
    public class FlamingComet : Skyfaller
    {
        protected override void Tick()
        {
            if (Spawned)
            {
                if (ticksToImpact % 24 == 0) FleckMaker.ThrowFireGlow(Position.ToVector3Shifted(), Map, 1.6f);
                if (ticksToImpact < 200 && ticksToImpact % 2 == 0)
                {
                    FleckMaker.ThrowFireGlow(DrawPos, Map, 2.2f);
                    FleckMaker.ThrowSmoke(DrawPos, Map, 2f);
                }
            }
            base.Tick();
        }

        protected override void Impact()
        {
            Map map = Map;
            IntVec3 center = Position;
            base.Impact();
            OwnEvents.AfterImpact(map, center);
        }
    }
}