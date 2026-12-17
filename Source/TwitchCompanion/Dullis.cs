// SPDX-License-Identifier: AGPL-3.0-or-later
// Twitch Companion for RimWorld – Dulli-Trupp (Nutzer, 12.12.2026): kaufbarer kleiner Angriff unbewaffneter oder kaum bewaffneter
// Leute in zufälliger Variante; Beitritt per !joinraid wie beim Killerkaninchen.

using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using TwitchCompanion.RimWorld.Core;
using TwitchCompanion.RimWorld.Rics;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace TwitchCompanion.RimWorld
{
    internal static class Dullis
    {
        private const string LogPrefix = "[Twitch Companion] ";
        private static readonly System.Random Rng = new System.Random();

        public static RabbitAttack Current { get; private set; }
        public static string LastAttack { get; private set; }

        private static CompanionSettings Settings => TwitchCompanionMod.Settings;

        public static int? Price
        {
            get
            {
                int? pawn = RicsEconomy.PawnPrice();
                return pawn.HasValue ? KillerRabbits.Price(pawn.Value, Settings.dulliPriceShare) : (int?)null;
            }
        }

        /// <summary>Kauf über <c>$Dullitrupp</c> (Hauptthread).</summary>
        public static string Buy(ChatLine line)
        {
            DateTime now = DateTime.UtcNow;
            if (!Settings.dullisEnabled) return "Dulli-Trupps gibt es gerade nicht.";
            if (Current != null) return "Es ist schon ein Dulli-Trupp unterwegs: mit !joinraid mitmachen.";
            if (Rabbits.Current != null) return "Gerade läuft ein Kaninchen-Angriff. Dullis bitte später.";
            if (Rabbits.RaidWindowActive) return "Gerade läuft ein Twitch-Raid. Dullis bitte später.";
            if (HomeMap == null) return "Gerade keine Kolonie geladen.";
            TimeSpan wait = KillerRabbits.Cooldown(Settings.LastDulliUtc, now, TimeSpan.FromMinutes(Math.Max(0, Settings.dulliCooldownMinutes)));
            if (wait > TimeSpan.Zero) return "Der nächste Dulli-Trupp ist in " + Math.Max(1, (int)Math.Ceiling(wait.TotalMinutes)) + " min möglich.";
            int? price = Price;
            if (price == null) return "Preis unbekannt (RICS-Rasseneinstellungen fehlen).";
            if (!RicsEconomy.TakeCoins(line, price.Value)) return "Zu wenig Pfennig: Ein Dulli-Trupp kostet " + price.Value + ".";

            Current = new RabbitAttack(line.UserId, line.NameForRics, now, TimeSpan.FromSeconds(Math.Max(15, Settings.dulliWindowSeconds)));
            Settings.MarkDulli(now);
            KarmaKeeper.Record(KarmaAction.DulliPurchase, line, 0); // Zuschauer −10; die Kolonie zählt beim Angriff je Dulli
            Messages.Message("🤪 " + line.NameForRics + " schickt einen zufälligen Dulli-Trupp! Wer mit !joinraid in den nächsten "
                + Math.Max(15, Settings.dulliWindowSeconds) + " s mitmacht, ist dabei.", MessageTypeDefOf.ThreatSmall, false);
            Log.Message(LogPrefix + "Dulli-Trupp gekauft (" + price.Value + " Pfennig), Beitrittsfenster offen.");
            return "Dulli-Trupp gekauft (" + price.Value + " Pfennig).";
        }

        public static string Join(ChatLine line)
        {
            RabbitAttack attack = Current;
            if (attack == null) return null;
            if (!attack.Join(line.UserId, line.NameForRics, DateTime.UtcNow)) return "Du bist schon dabei.";
            KarmaKeeper.Record(KarmaAction.DulliJoin, line);
            return "🤪 Dabei! (" + attack.Count + " Dullis gemeldet)";
        }

        public static bool WindowOpen => Current != null && Current.IsOpen(DateTime.UtcNow);

        /// <summary>Im Hauptthread, aus <see cref="Bridge.MainThreadTick"/>.</summary>
        public static void Tick()
        {
            RabbitAttack attack = Current;
            if (attack == null || attack.IsOpen(DateTime.UtcNow)) return;
            Current = null;
            try { Spawn(attack); }
            catch (Exception ex) { LastAttack = DateTime.Now.ToString("HH:mm") + ": Fehler: " + ex.Message; Log.Warning(LogPrefix + "Dulli-Trupp: " + ex); }
        }

        /// <summary>
        /// Testhilfe (Einstellungen, nur im Entwicklermodus oder Testmodus): eine Variante sofort schicken, ohne Pfennig, Karma und
        /// Abklingzeit. Wichtel und Genies gehen auch außerhalb des Dezembers bzw. ohne Genie-Xenotyp (dann Baseliner).
        /// </summary>
        public static void TestSpawn(DulliVariant variant)
        {
            var attack = new RabbitAttack(null, "Testdulli", DateTime.UtcNow, TimeSpan.FromSeconds(1));
            for (int i = 1; i <= Math.Max(0, Settings.dulliTestJoiners); i++) attack.Join(null, "Testmitmacher " + i, DateTime.UtcNow); // simulierte Mitmacher
            try { Spawn(attack, variant); }
            catch (Exception ex) { LastAttack = DateTime.Now.ToString("HH:mm") + ": Fehler: " + ex.Message; Log.Warning(LogPrefix + "Dulli-Test: " + ex); }
        }

        /// <summary>Für die Anzeige: Bedrohung jetzt und Truppgröße je Variante, wenn der Käufer allein ist.</summary>
        public static string Preview()
        {
            Map map = HomeMap;
            if (map == null) return null;
            float points = StorytellerUtility.DefaultThreatPointsNow(map);
            return "Bedrohung jetzt " + (int)points + ", Käufer allein: " + string.Join(", ", ((DulliVariant[])Enum.GetValues(typeof(DulliVariant)))
                .Select(v => DulliTroop.ShortName(v) + " " + DulliTroop.Size(points, Settings.dulliStrengthFactor, 1, v)));
        }

        private static void Spawn(RabbitAttack attack, DulliVariant? forced = null)
        {
            bool test = forced.HasValue;
            Map map = HomeMap;
            Faction faction = EnemyFaction();
            if (map == null || faction == null || !RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 entry, map, CellFinder.EdgeRoadChance_Hostile))
            {
                LastAttack = DateTime.Now.ToString("HH:mm") + ": Dulli-Trupp konnte nicht kommen (Karte, feindliche Fraktion oder Rand fehlt).";
                Log.Warning(LogPrefix + LastAttack);
                return;
            }
            bool winter = IsWinter(map);
            bool december = DateTime.Now.Month == 12;
            XenotypeDef genie = ModsConfig.BiotechActive ? DefDatabase<XenotypeDef>.GetNamedSilentFail("Genie") : null;
            bool hasAnimals = map.mapPawns.SpawnedColonyAnimals.Any(a => !a.Dead && a.RaceProps.Animal);
            DulliVariant variant = forced ?? DulliTroop.Pick(winter, december, genie != null, hasAnimals, Rng);

            float points = StorytellerUtility.DefaultThreatPointsNow(map);
            int size = DulliTroop.Size(points, Settings.dulliStrengthFactor, attack.Count, variant);
            List<string> names = attack.Attackers(size, Rng);
            var pawns = new List<Pawn>();
            for (int i = 0; i < size; i++)
            {
                try
                {
                    Pawn p = Generate(variant, faction, genie, map);
                    if (i < names.Count) p.Name = p.Name is NameTriple t ? (Name)new NameTriple(t.First, names[i], t.Last) : new NameSingle(names[i]);
                    Outfit(p, variant, i == 0);
                    GenSpawn.Spawn(p, CellFinder.RandomClosewalkCellNear(entry, map, 6), map);
                    pawns.Add(p);
                }
                catch (Exception ex) { Log.Warning(LogPrefix + "Dulli nicht erzeugt: " + ex.Message); }
            }
            if (pawns.Count == 0) return;
            if (!test) EventVotes.NoteExternalEvent(); // Abstimmungen halten danach die Ruhezeit ein
            // Ziel je Trupp (Nutzer, 12.12.2026): Entführen und Tierdiebstahl überwacht RaidGoals, Stehlen erledigt das Spiel selbst.
            RaidMotive motive = Kidnapping.MotiveOf(variant);
            LordJob job = motive == RaidMotive.Steal ? (LordJob)new LordJob_Steal()
                : new LordJob_AssaultColony(faction, canKidnap: motive == RaidMotive.Kidnap, canTimeoutOrFlee: true, canSteal: false);
            Lord lord = LordMaker.MakeNewLord(faction, job, map, pawns);
            RaidGoals.Track(map, faction, lord, pawns, motive, Kidnapping.SourceOf(variant), attack.BuyerName);
            if (!test) KarmaKeeper.Record(KarmaAction.DulliPurchase, null, pawns.Count);

            // Wie bei einem Raid: großer Brief (pausiert nach den Spieleinstellungen) und Erklärung, worum es sich handelt.
            Find.LetterStack.ReceiveLetter(DulliTroop.Title(variant),
                DulliTroop.Text(variant, attack.BuyerName) + "\n\nDabei: " + string.Join(", ", names) + (pawns.Count > names.Count ? " und " + (pawns.Count - names.Count) + " weitere" : string.Empty) + "."
                + (attack.Count > names.Count ? " (" + (attack.Count - names.Count) + " Gemeldete hatten keinen Platz.)" : string.Empty),
                LetterDefOf.ThreatBig, new LookTargets(pawns), faction);
            LastAttack = DateTime.Now.ToString("HH:mm") + ": " + (test ? "TEST " : string.Empty) + DulliTroop.Title(variant).TrimEnd('!') + ", " + pawns.Count + " Dullis (Bedrohung " + (int)points + ").";
            Log.Message(LogPrefix + "Dulli-Trupp: " + LastAttack);
        }

        private static Pawn Generate(DulliVariant variant, Faction faction, XenotypeDef genie, Map map)
        {
            PawnKindDef kind = PawnKindDefOf.Villager;
            float? age = variant == DulliVariant.Tattergreise ? Rng.Next(70, 90) : (float?)null;
            // Xenotyp fest: sonst würfelt das Spiel z. B. Impids (Feueratem) oder Neandertaler aus (Test des Nutzers, 12.12.2026).
            XenotypeDef xenotype = variant == DulliVariant.Genies && genie != null ? genie : Baseliner;
            var request = new PawnGenerationRequest(kind, faction, PawnGenerationContext.NonPlayer, forceGenerateNewPawn: true,
                fixedBiologicalAge: age, forcedXenotype: xenotype);
            request.AllowedDevelopmentalStages = DevelopmentalStage.Adult; // keine Kinder
            Pawn p = PawnGenerator.GeneratePawn(request);
            if (variant == DulliVariant.Wichtel) MakeElf(p);
            if (variant == DulliVariant.Tierschutz) MakeActivist(p);
            if (variant == DulliVariant.Tattergreise)
            {
                HediffDef badBack = DefDatabase<HediffDef>.GetNamedSilentFail("BadBack");
                BodyPartRecord spine = p.RaceProps.body.AllParts.FirstOrDefault(b => b.def.defName == "Spine");
                if (badBack != null && !p.health.hediffSet.HasHediff(badBack)) p.health.AddHediff(badBack, spine);
            }
            return p;
        }

        private static XenotypeDef Baseliner => ModsConfig.BiotechActive ? DefDatabase<XenotypeDef>.GetNamedSilentFail("Baseliner") : null;

        /// <summary>Wichtel: klein, flink und schwach (Nutzer, 12.12.2026): schmaler Körper, kaum Nahkampf; mit Biotech dazu Gene für schnell, zart, schwach.</summary>
        private static void MakeElf(Pawn p)
        {
            if (p.story != null && BodyTypeDefOf.Thin != null) p.story.bodyType = BodyTypeDefOf.Thin;
            SkillRecord melee = p.skills?.GetSkill(SkillDefOf.Melee);
            if (melee != null) { melee.Level = Rng.Next(0, 3); melee.passion = Passion.None; }
            if (p.genes == null) return;
            foreach (string gene in new[] { "MoveSpeed_Quick", "Delicate", "MeleeDamage_Weak" })
            {
                GeneDef def = DefDatabase<GeneDef>.GetNamedSilentFail(gene);
                if (def != null && !p.genes.HasActiveGene(def)) p.genes.AddGene(def, xenogene: true);
            }
        }

        /// <summary>Tierschutz-Aktivisten: schnell und ohne jede Nahkampferfahrung (Nutzer, 12.12.2026).</summary>
        private static void MakeActivist(Pawn p)
        {
            SkillRecord melee = p.skills?.GetSkill(SkillDefOf.Melee);
            if (melee != null) { melee.Level = 0; melee.passion = Passion.None; }
            TraitDef speed = DefDatabase<TraitDef>.GetNamedSilentFail("SpeedOffset"); // Grad 2: Jogger
            if (speed != null && p.story?.traits != null && !p.story.traits.HasTrait(speed)) p.story.traits.GainTrait(new Trait(speed, 2));
        }

        /// <summary>Ausrüstung je Variante: erst alles weg, dann nur, was dazugehört.</summary>
        private static void Outfit(Pawn p, DulliVariant variant, bool first)
        {
            p.equipment?.DestroyAllEquipment();
            p.inventory?.DestroyAll();
            p.apparel?.DestroyAll();
            switch (variant)
            {
                case DulliVariant.Nackidei:
                    break;
                case DulliVariant.Tattergreise:
                    Wear(p, "Apparel_CollarShirt"); Wear(p, "Apparel_Pants"); Wear(p, "Apparel_Duster"); Wear(p, Rng.Next(2) == 0 ? "Apparel_BowlerHat" : "Apparel_Flophat");
                    break;
                case DulliVariant.Weihnachtsmarkt:
                    Wear(p, "Apparel_BasicShirt"); Wear(p, "Apparel_Pants"); Wear(p, "Apparel_Parka"); Wear(p, "Apparel_Tuque");
                    Equip(p, "Beer"); // Bier ist im Spiel selbst eine Nahkampfwaffe
                    break;
                case DulliVariant.Kegelclub:
                    Wear(p, "Apparel_CollarShirt"); Wear(p, "Apparel_Pants");
                    Equip(p, "Beer"); // Bier ist im Spiel selbst eine Nahkampfwaffe
                    break;
                case DulliVariant.Genies:
                    Wear(p, "Apparel_CollarShirt"); Wear(p, "Apparel_Pants");
                    Equip(p, Rng.Next(2) == 0 ? "MeleeWeapon_Knife" : "MeleeWeapon_Club");
                    if (first) Carry(p, "TextBook");
                    break;
                case DulliVariant.Tierschutz:
                    Wear(p, "Apparel_BasicShirt", new Color(0.3f, 0.65f, 0.3f)); Wear(p, "Apparel_Pants");
                    break;
                case DulliVariant.Wichtel:
                    Wear(p, "Apparel_BasicShirt", new Color(0.15f, 0.55f, 0.2f)); Wear(p, "Apparel_Pants", new Color(0.75f, 0.1f, 0.1f));
                    Wear(p, "Apparel_Tuque", new Color(0.8f, 0.05f, 0.05f));
                    // Keine Schoki in der Tasche: Wer schon etwas trägt, gilt als erfolgreicher Dieb und zieht ab (Stream vom 16.12.2026).
                    break;
            }
        }

        private static void Wear(Pawn p, string defName, Color? color = null)
        {
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (def == null || p.apparel == null || !ApparelUtility.HasPartsToWear(p, def)) return;
            var apparel = (Apparel)ThingMaker.MakeThing(def, GenStuff.DefaultStuffFor(def));
            if (color.HasValue) apparel.SetColor(color.Value, reportFailure: false);
            p.apparel.Wear(apparel, dropReplacedApparel: false);
        }

        private static void Equip(Pawn p, string defName)
        {
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (def == null || p.equipment == null) return;
            p.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(def, GenStuff.DefaultStuffFor(def)));
        }

        private static void Carry(Pawn p, string defName)
        {
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (def == null || p.inventory == null) return;
            p.inventory.innerContainer.TryAdd(ThingMaker.MakeThing(def, GenStuff.DefaultStuffFor(def)));
        }

        /// <summary>Feindliche menschliche Fraktion; bevorzugt Stämme (passt zu den Wilden).</summary>
        private static Faction EnemyFaction()
        {
            List<Faction> enemies = Find.FactionManager.AllFactionsListForReading
                .Where(f => !f.IsPlayer && !f.Hidden && !f.defeated && !f.temporary && f.def.humanlikeFaction && f.HostileTo(Faction.OfPlayer)).ToList();
            return enemies.Where(f => f.def.techLevel <= TechLevel.Neolithic).RandomElementWithFallback() ?? enemies.RandomElementWithFallback();
        }

        private static bool IsWinter(Map map)
        {
            Season s = GenLocalDate.Season(map);
            return s == Season.Winter || s == Season.PermanentWinter;
        }

        private static Map HomeMap => Find.Maps?.Where(m => m.IsPlayerHome).InRandomOrder().FirstOrDefault();
    }
}
