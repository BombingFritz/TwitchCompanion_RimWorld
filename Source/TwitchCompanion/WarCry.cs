// SPDX-License-Identifier: AGPL-3.0-or-later
// Twitch Companion for RimWorld – Kriegsschrei (Nutzer, 17.12.2026; #68): $Grrr lässt die Figur des Käufers hörbar schreien.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using TwitchCompanion.RimWorld.Core;
using TwitchCompanion.RimWorld.Rics;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace TwitchCompanion.RimWorld
{
    internal static class WarCry
    {
        private const string LogPrefix = "[Twitch Companion] ";
        private const float OldAge = 60f;
        private static readonly CryCooldown Cooldown = new CryCooldown();
        private static CompanionSettings Settings => TwitchCompanionMod.Settings;

        /// <summary>Kauf über <c>$Grrr</c> (Hauptthread). Bezahlt wird erst, wenn eine Figur schreien kann.</summary>
        public static string Buy(ChatLine line)
        {
            if (!Settings.warCryEnabled) return "Kriegsschreie gibt es gerade nicht.";
            Map map = Current.Game == null ? null : Find.CurrentMap;
            if (map == null || WorldRendererUtility.WorldSelected) return "Gerade ist keine Karte im Bild, nichts bezahlt.";
            if (SoundOf(CryVoice.Low) == null || SoundOf(CryVoice.High) == null) return "Kriegsschrei nicht möglich (Mod-Dateien unvollständig).";

            DateTime now = DateTime.UtcNow;
            string viewer = line.UserId ?? line.Login;
            TimeSpan perViewer = TimeSpan.FromMinutes(Math.Max(0, Settings.warCryCooldownMinutes));
            TimeSpan wait = Cooldown.Remaining(viewer, now, perViewer, TimeSpan.FromSeconds(WarCries.GapSeconds));
            if (wait > TimeSpan.Zero) return "Heiser! Der nächste Kriegsschrei geht in " + WarCries.Wait(wait) + ".";

            Pawn pawn = FindPawn(line, map, out bool elsewhere);
            if (pawn == null)
                return elsewhere ? "Deine Figur ist gerade nicht auf der Karte im Bild, nichts bezahlt."
                    : "Zum Schreien brauchst du eine Figur auf der Karte, nichts bezahlt.";
            if (!pawn.health.capacities.CanBeAwake) return "Deine Figur ist bewusstlos, nichts bezahlt.";

            int price = Math.Max(1, Settings.warCryPrice);
            if (!RicsEconomy.TakeCoins(line, price)) return "Zu wenig Pfennig: Ein Kriegsschrei kostet " + price + ".";
            Cooldown.Mark(viewer, now, perViewer);
            string voice = Shout(pawn);
            Log.Message(LogPrefix + "Kriegsschrei (" + price + " Pfennig), " + voice + "."); // ohne Namen (LIZENZ.md)
            return "Kriegsschrei! (" + price + " Pfennig)";
        }

        /// <summary>Testknopf: die ausgewählte Figur schreit, ohne Pfennig und Wartezeit. Liefert Tonhöhe und Lautstärke.</summary>
        public static string Test(Pawn pawn) =>
            SoundOf(WarCries.Voice(TraitsOf(pawn))) == null ? "Ton fehlt (Mod-Dateien unvollständig)" : Shout(pawn);

        private static SoundDef SoundOf(CryVoice voice) => DefDatabase<SoundDef>.GetNamedSilentFail(voice == CryVoice.High ? "TC_WarCryHigh" : "TC_WarCryLow");

        /// <summary>
        /// Zuerst ein Angreifer oder Gast mit dem Namen des Käufers (Killerkaninchen, Dulli-Trupp, Twitch-Raid), denn der ist nur kurz da;
        /// sonst sein Kolonist, über die Twitch-ID gefunden und ersatzweise über den Namen in RICS.
        /// </summary>
        private static Pawn FindPawn(ChatLine line, Map map, out bool elsewhere)
        {
            elsewhere = false;
            string name = line.NameForRics;
            Pawn visitor = map.mapPawns.AllPawnsSpawned.FirstOrDefault(p => !p.Dead && p.Faction != Faction.OfPlayer && IsNamed(p, name));
            if (visitor != null) return visitor;

            string ownId = "twitch:" + (line.UserId ?? string.Empty);
            string thingId = KarteiExport.ViewerLinks().FirstOrDefault(e => string.Equals(e.Value, ownId, StringComparison.OrdinalIgnoreCase)).Key;
            Pawn own = thingId == null ? null : PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists.FirstOrDefault(p => p.ThingID == thingId);
            own = own ?? KarmaKeeper.AssignedPawn(name);
            if (own == null || own.Dead) return null;
            if (own.Spawned && own.Map == map) return own;
            elsewhere = true;
            return null;
        }

        private static bool IsNamed(Pawn p, string name)
        {
            string nick = (p.Name as NameTriple)?.Nick ?? (p.Name as NameSingle)?.Name;
            return nick != null && (string.Equals(nick, name, StringComparison.OrdinalIgnoreCase)
                || string.Equals(nick, RaidRules.EvilName(name), StringComparison.OrdinalIgnoreCase));
        }

        private static string Shout(Pawn pawn)
        {
            CryTraits traits = TraitsOf(pawn);
            float pitch = WarCries.Pitch(traits, Rand.Range(-1f, 1f), WarCries.Person(pawn.thingIDNumber));
            float volume = WarCries.Volume(traits, Rand.Range(-1f, 1f));
            SoundInfo info = SoundInfo.InMap(new TargetInfo(pawn.Position, pawn.Map));
            info.pitchFactor = pitch;
            info.volumeFactor = volume * Mathf.Clamp01(Settings.warCryVolume);
            CryVoice voice = WarCries.Voice(traits);
            SoundOf(voice).PlayOneShot(info);
            MoteMaker.ThrowText(pawn.DrawPos + new Vector3(0f, 0f, 0.7f), pawn.Map, WarCries.Bubble(volume), new Color(1f, 0.6f, 0.2f), 3.5f);
            string boost = Embolden(pawn, traits);
            return (traits.Animal ? "Tier" : traits.Female ? "Frau" : "Mann") + ", " + (voice == CryVoice.High ? "hohe" : "tiefe") + " Stimme, Tonhöhe " + pitch.ToString("0.00", CultureInfo.InvariantCulture)
                + ", Lautstärke " + volume.ToString("0.00", CultureInfo.InvariantCulture) + ", " + boost;
        }

        /// <summary>
        /// Der Schrei macht die Figur kurz besser im Nahkampf, schneller und unempfindlicher (Nutzer, 31.12.2026). Werte in
        /// <c>TC_WarCry</c>. Ein neuer Schrei beginnt die Zeit von vorn und verstärkt nichts.
        /// </summary>
        private static string Embolden(Pawn pawn, CryTraits traits)
        {
            int ticks = Math.Max(0, Settings.warCryBoostSeconds) * GenTicks.TicksPerRealSecond;
            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail("TC_WarCry");
            if (ticks == 0 || def == null) return "ohne Wirkung";
            Hediff fury = pawn.health.hediffSet.GetFirstHediffOfDef(def) ?? pawn.health.AddHediff(def);
            if (fury == null) return "ohne Wirkung";
            fury.Severity = WarCries.Boost(traits);
            fury.TryGetComp<HediffComp_Disappears>()?.SetDuration(ticks);
            return "Wirkung ×" + fury.Severity.ToString("0.0", CultureInfo.InvariantCulture) + " für " + Settings.warCryBoostSeconds + " s";
        }

        private static CryTraits TraitsOf(Pawn p)
        {
            BodyTypeDef body = p.story?.bodyType;
            bool Has(string trait) => p.story?.traits?.allTraits.Any(t => t.def.defName == trait) == true;
            return new CryTraits
            {
                Animal = p.RaceProps.Animal,
                Female = p.gender == Gender.Female,
                Age = !p.DevelopmentalStage.Adult() ? CryAge.Child : p.ageTracker.AgeBiologicalYearsFloat >= OldAge ? CryAge.Old : CryAge.Adult,
                Build = body == BodyTypeDefOf.Fat || body == BodyTypeDefOf.Hulk ? CryBuild.Big : body == BodyTypeDefOf.Thin ? CryBuild.Thin : CryBuild.Normal,
                Meek = Has("Wimp"),
                Fierce = Has("Psychopath") || Has("Bloodlust") || Has("Brawler"),
            };
        }
    }
}