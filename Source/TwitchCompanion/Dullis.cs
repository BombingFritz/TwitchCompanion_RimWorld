// SPDX-License-Identifier: AGPL-3.0-or-later
// Twitch Companion for RimWorld – Dulli-Trupp (Nutzer, 12.12.2026): kaufbarer kleiner Angriff unbewaffneter oder kaum bewaffneter
// Leute in zufälliger Variante; Beitritt per !joinraid wie beim Killerkaninchen.

using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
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
        // Schon beim Kauf ausgelost, damit die Einladung den Trupp nennt (Nutzer, 24.12.2026).
        private static DulliVariant _variant;
        private static Map _map;
        private static bool _reminded;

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
            Map home = HomeMap;
            if (home == null) return "Gerade keine Kolonie geladen.";
            TimeSpan wait = KillerRabbits.Cooldown(Settings.LastDulliUtc, now, TimeSpan.FromMinutes(Math.Max(0, Settings.dulliCooldownMinutes)));
            if (wait > TimeSpan.Zero) return "Der nächste Dulli-Trupp ist in " + Math.Max(1, (int)Math.Ceiling(wait.TotalMinutes)) + " min möglich.";
            int? price = Price;
            if (price == null) return "Preis unbekannt (RICS-Rasseneinstellungen fehlen).";
            if (!RicsEconomy.TakeCoins(line, price.Value)) return "Zu wenig Pfennig: Ein Dulli-Trupp kostet " + price.Value + ".";

            Current = new RabbitAttack(line.UserId, line.NameForRics, now, TimeSpan.FromSeconds(WindowSeconds));
            _map = home;
            _variant = PickVariant(home);
            _reminded = false;
            Settings.MarkDulli(now);
            KarmaKeeper.Record(KarmaAction.DulliPurchase, line, 0); // Zuschauer −10; die Kolonie zählt beim Angriff je Dulli
            string invite = DulliChat.Invite(_variant, line.NameForRics, WindowSeconds, Settings.dulliBonus, Settings.dulliLeaderBonus);
            Messages.Message(invite, MessageTypeDefOf.ThreatSmall, false);
            if (Settings.dulliChat) Bridge.SendToChat(invite);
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

        private static int WindowSeconds => Math.Max(15, Settings.dulliWindowSeconds);

        public static bool WindowOpen => Current != null && Current.IsOpen(DateTime.UtcNow);

        /// <summary>Im Hauptthread, aus <see cref="Bridge.MainThreadTick"/>.</summary>
        public static void Tick()
        {
            RabbitAttack attack = Current;
            if (attack == null) return;
            DateTime now = DateTime.UtcNow;
            if (DulliChat.RemindNow(attack.OpenUntilUtc, now, WindowSeconds, _reminded))
            {
                _reminded = true;
                if (Settings.dulliChat) Bridge.SendToChat(DulliChat.Reminder(_variant, (int)Math.Ceiling((attack.OpenUntilUtc - now).TotalSeconds), attack.Count));
            }
            if (attack.IsOpen(now)) return;
            Current = null;
            try { Spawn(attack, _variant, test: false); }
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
            try { Spawn(attack, variant, test: true); }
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

        private static DulliVariant PickVariant(Map map) =>
            DulliTroop.Pick(IsWinter(map), DateTime.Now.Month == 12, GenieXenotype != null, map.mapPawns.SpawnedColonyAnimals.Any(a => !a.Dead && a.RaceProps.Animal), Rng,
                RaidGoals.HasWildlife(map), RaidGoals.HasOre(map));

        private static XenotypeDef GenieXenotype => ModsConfig.BiotechActive ? DefDatabase<XenotypeDef>.GetNamedSilentFail("Genie") : null;

        private static void Spawn(RabbitAttack attack, DulliVariant variant, bool test)
        {
            Map map = !test && _map != null && Find.Maps.Contains(_map) ? _map : HomeMap; // nach dem Laden eines anderen Spielstands gibt es sie nicht mehr
            Faction faction = EnemyFaction();
            if (map == null || faction == null || !RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 entry, map, CellFinder.EdgeRoadChance_Hostile))
            {
                LastAttack = DateTime.Now.ToString("HH:mm") + ": Dulli-Trupp konnte nicht kommen (Karte, feindliche Fraktion oder Rand fehlt).";
                Log.Warning(LogPrefix + LastAttack);
                return;
            }
            XenotypeDef genie = GenieXenotype;

            float points = StorytellerUtility.DefaultThreatPointsNow(map);
            int size = DulliTroop.Size(points, Settings.dulliStrengthFactor, attack.Count, variant);
            List<string> names = attack.Attackers(size, Rng);
            var pawns = new List<Pawn>();
            var members = new Dictionary<Pawn, RaidGoals.DulliMember>();
            for (int i = 0; i < size; i++)
            {
                try
                {
                    Pawn p = Generate(variant, faction, genie, map);
                    if (i < names.Count) p.Name = p.Name is NameTriple t ? (Name)new NameTriple(t.First, names[i], t.Last) : new NameSingle(names[i]);
                    Outfit(p, variant, i == 0, points);
                    GenSpawn.Spawn(p, CellFinder.RandomClosewalkCellNear(entry, map, 6), map);
                    pawns.Add(p);
                    if (i < names.Count) members[p] = new RaidGoals.DulliMember { Name = names[i], UserId = attack.UserIdOf(names[i]), Leader = i == 0 }; // der Käufer steht vorn
                }
                catch (Exception ex) { Log.Warning(LogPrefix + "Dulli nicht erzeugt: " + ex.Message); }
            }
            if (pawns.Count == 0) return;
            if (!test) EventVotes.NoteExternalEvent(); // Abstimmungen halten danach die Ruhezeit ein
            // Ziel je Trupp (Nutzer, 12.12.2026): RaidGoals sucht Opfer, Tiere und Beute und schickt die Angreifer dorthin.
            RaidMotive motive = Kidnapping.MotiveOf(variant);
            bool mapTroop = RaidGoals.IsMapTroop(motive);
            LordJob job = mapTroop ? RaidGoals.LeaveMap(motive) : motive == RaidMotive.Steal ? RaidGoals.StealUntilFound(faction)
                : new LordJob_AssaultColony(faction, canKidnap: motive == RaidMotive.Kidnap, canTimeoutOrFlee: true, canSteal: false);
            Lord lord = LordMaker.MakeNewLord(faction, job, map, pawns);
            RaidGoals.Track(map, faction, lord, pawns, motive, Kidnapping.SourceOf(variant), attack.BuyerName, members, variant);
            if (!test) KarmaKeeper.Record(KarmaAction.DulliPurchase, null, pawns.Count);

            // Wie bei einem Raid: großer Brief (pausiert nach den Spieleinstellungen) und Erklärung, worum es sich handelt.
            Find.LetterStack.ReceiveLetter(DulliTroop.Title(variant),
                DulliTroop.Text(variant, attack.BuyerName) + "\n\nDabei: " + string.Join(", ", names) + (pawns.Count > names.Count ? " und " + (pawns.Count - names.Count) + " weitere" : string.Empty) + "."
                + (attack.Count > names.Count ? " (" + DulliTroop.NoRoom(attack.Count - names.Count) + ")" : string.Empty),
                mapTroop ? LetterDefOf.ThreatSmall : LetterDefOf.ThreatBig, new LookTargets(pawns), faction);
            LastAttack = DateTime.Now.ToString("HH:mm") + ": " + (test ? "TEST " : string.Empty) + DulliTroop.Title(variant).TrimEnd('!') + ", " + pawns.Count + " Dullis (Bedrohung " + (int)points + ").";
            Log.Message(LogPrefix + "Dulli-Trupp: " + LastAttack);
        }

        private static Pawn Generate(DulliVariant variant, Faction faction, XenotypeDef genie, Map map)
        {
            PawnKindDef kind = PawnKindDefOf.Villager;
            // Wilderer, Zwerge und Amerikaner im besten Alter: Sonst kommt auch einmal ein dementer Greis mit Gewehr, der nur herumirrt (Spieltest, 19.12.2026).
            bool mapTroop = RaidGoals.IsMapTroop(Kidnapping.MotiveOf(variant));
            float? age = variant == DulliVariant.Tattergreise ? Rng.Next(70, 90) : mapTroop ? Rng.Next(22, 46) : (float?)null;
            // Xenotyp fest: sonst würfelt das Spiel z. B. Impids (Feueratem) oder Neandertaler aus (Test des Nutzers, 12.12.2026).
            XenotypeDef xenotype = variant == DulliVariant.Genies && genie != null ? genie : Baseliner;
            var request = new PawnGenerationRequest(kind, faction, PawnGenerationContext.NonPlayer, forceGenerateNewPawn: true,
                fixedBiologicalAge: age, forcedXenotype: xenotype);
            request.AllowedDevelopmentalStages = DevelopmentalStage.Adult; // keine Kinder
            // Wände und Türen tragen alle Trupps mit „Mine“ ab (#81).
            request.ValidatorPreGear = x => !x.WorkTagIsDisabled(WorkTags.Mining);
            // Manche Vorgeschichten schließen Gewalt oder Bergbau aus; dann meldet das Spiel beim Schießen bzw. Schürfen einen Fehler.
            bool beer = variant == DulliVariant.Weihnachtsmarkt || variant == DulliVariant.Kegelclub;
            if (mapTroop || beer) request.MustBeCapableOfViolence = true;
            if (variant == DulliVariant.Wilderer) request.ValidatorPreGear = x => !x.WorkTagIsDisabled(WorkTags.Shooting);
            if (variant == DulliVariant.Raubzwerge)
                request.FixedGender = Gender.Male; // Bart
            if (variant == DulliVariant.Amerikaner) request.ValidatorPreGear = x => !x.WorkTagIsDisabled(WorkTags.Shooting) && !x.WorkTagIsDisabled(WorkTags.Mining);
            Pawn p = PawnGenerator.GeneratePawn(request);
            SkillRecord mining = p.skills?.GetSkill(SkillDefOf.Mining);
            if (mining != null && mining.Level < Breaching.MinMining) mining.Level = Breaching.MinMining;
            if (beer) MakeHigh(p);
            if (variant == DulliVariant.Wichtel) MakeElf(p);
            if (variant == DulliVariant.Tierschutz) MakeActivist(p);
            if (variant == DulliVariant.Wilderer) SetSkill(p, SkillDefOf.Shooting, Rng.Next(14, 19));
            if (variant == DulliVariant.Raubzwerge) MakeDwarf(p);
            if (variant == DulliVariant.Amerikaner) MakeAmerican(p);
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

        /// <summary>
        /// Weihnachtsmarkt und Kegelclub: kräftig, ordentliche Nahkämpfer und im Drogenrausch (Nutzer, 24.12.2026; im Stream zu schwach). Go-Juice
        /// ist die Kampfdroge des Spiels: kaum Schmerz, deutlich schneller.
        /// </summary>
        private static void MakeHigh(Pawn p)
        {
            if (p.story != null) p.story.bodyType = BodyTypeDefOf.Hulk;
            SetSkill(p, SkillDefOf.Melee, Rng.Next(10, 14));
            HediffDef high = DefDatabase<HediffDef>.GetNamedSilentFail("GoJuiceHigh");
            if (high == null || p.health.hediffSet.HasHediff(high)) return;
            Hediff h = p.health.AddHediff(high);
            h.Severity = 1f;
        }

        private static void SetSkill(Pawn p, SkillDef def, int level)
        {
            SkillRecord skill = p.skills?.GetSkill(def);
            if (skill != null) skill.Level = level;
        }

        /// <summary>
        /// Raubzwerge: besonders zäh und gut im Nahkampf (Nutzer, 19.12.2026), dazu geübte Bergleute. Zähigkeit über die Eigenschaft „Zäh“ und
        /// mit Biotech über Gene (robust, starker Nahkampf, weniger Schmerz).
        /// </summary>
        private static void MakeDwarf(Pawn p)
        {
            if (p.story != null)
            {
                p.story.bodyType = Rng.Next(2) == 0 ? BodyTypeDefOf.Fat : BodyTypeDefOf.Hulk;
                if (p.story.traits != null)
                {
                    foreach (Trait t in p.story.traits.allTraits.ToList()) p.story.traits.RemoveTrait(t); // z. B. „Weichei“ passt nicht
                    foreach (string name in new[] { "Tough", "Brawler" })
                    {
                        TraitDef def = DefDatabase<TraitDef>.GetNamedSilentFail(name);
                        if (def != null) p.story.traits.GainTrait(new Trait(def));
                    }
                }
            }
            SetSkill(p, SkillDefOf.Melee, Rng.Next(14, 19));
            SetSkill(p, SkillDefOf.Mining, Rng.Next(14, 20));
            BeardDef beard = DefDatabase<BeardDef>.AllDefsListForReading.Where(b => b != BeardDefOf.NoBeard && !b.defName.StartsWith("BeardFurskin")).RandomElementWithFallback();
            if (p.style != null && beard != null) p.style.beardDef = beard;
            if (p.genes == null) return;
            foreach (string gene in new[] { "Robust", "MeleeDamage_Strong", "Pain_Reduced" })
            {
                GeneDef def = DefDatabase<GeneDef>.GetNamedSilentFail(gene);
                if (def != null && !p.genes.HasActiveGene(def)) p.genes.AddGene(def, xenogene: true);
            }
        }

        /// <summary>
        /// Amerikaner: extrem übergewichtig und langsam (Nutzer, 19.12.2026, #77). Langsam über den eigenen Zustand <c>TC_Overweight</c>, damit es
        /// auch ohne Biotech wirkt. Geübt im Bergbau, sonst bräuchten sie für eine Wand Stunden; mit dem Gewehr nur ordentlich.
        /// </summary>
        private static void MakeAmerican(Pawn p)
        {
            if (p.story != null) p.story.bodyType = BodyTypeDefOf.Fat;
            HediffDef weight = DefDatabase<HediffDef>.GetNamedSilentFail("TC_Overweight");
            if (weight != null && !p.health.hediffSet.HasHediff(weight)) p.health.AddHediff(weight);
            SetSkill(p, SkillDefOf.Shooting, Rng.Next(8, 13));
            SetSkill(p, SkillDefOf.Mining, Rng.Next(8, 13));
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
        private static void Outfit(Pawn p, DulliVariant variant, bool first, float threatPoints)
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
                case DulliVariant.Wilderer:
                    Wear(p, "Apparel_CollarShirt"); Wear(p, "Apparel_Pants"); Wear(p, "Apparel_FlakVest");
                    Wear(p, "Apparel_Duster", new Color(0.33f, 0.38f, 0.22f)); Wear(p, "Apparel_CowboyHat", new Color(0.3f, 0.25f, 0.18f));
                    Equip(p, new[] { "Gun_SniperRifle", "Gun_AssaultRifle", "Gun_BoltActionRifle" }[Rng.Next(3)]);
                    break;
                case DulliVariant.Raubzwerge:
                    Wear(p, "Apparel_BasicShirt", new Color(0.45f, 0.2f, 0.12f)); Wear(p, "Apparel_Pants", new Color(0.3f, 0.24f, 0.18f));
                    Wear(p, "Apparel_FlakVest"); Wear(p, "Apparel_SimpleHelmet");
                    Equip(p, "MeleeWeapon_Mace"); // eine Spitzhacke als Waffe gibt es im Spiel nicht
                    break;
                case DulliVariant.Amerikaner:
                    Wear(p, "Apparel_CollarShirt", new Color(0.85f, 0.85f, 0.85f)); // keine Hose: Die Flakhose trägt man im Spiel direkt auf der Haut
                    foreach (string flak in new[] { "Apparel_FlakVest", "Apparel_FlakPants", "Apparel_FlakJacket", "Apparel_AdvancedHelmet" })
                        Wear(p, flak, quality: QualityCategory.Excellent);
                    Equip(p, FuelRun.Weapon(threatPoints), QualityCategory.Excellent);
                    if (first) CarryFreedomBook(p);
                    break;
                case DulliVariant.Wichtel:
                    Wear(p, "Apparel_BasicShirt", new Color(0.15f, 0.55f, 0.2f)); Wear(p, "Apparel_Pants", new Color(0.75f, 0.1f, 0.1f));
                    Wear(p, "Apparel_Tuque", new Color(0.8f, 0.05f, 0.05f));
                    Carry(p, "Chocolate"); // in der Tasche, nicht in den Händen: stört das Stehlen nicht (RaidGoals.SendThieves)
                    break;
            }
        }

        private static void Wear(Pawn p, string defName, Color? color = null, QualityCategory? quality = null)
        {
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (def == null || p.apparel == null || !ApparelUtility.HasPartsToWear(p, def)) return;
            var apparel = (Apparel)ThingMaker.MakeThing(def, GenStuff.DefaultStuffFor(def));
            if (color.HasValue) apparel.SetColor(color.Value, reportFailure: false);
            if (quality.HasValue) apparel.TryGetComp<CompQuality>()?.SetQuality(quality.Value, null);
            p.apparel.Wear(apparel, dropReplacedApparel: false);
        }

        private static void Equip(Pawn p, string defName, QualityCategory? quality = null)
        {
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (def == null || p.equipment == null) return;
            var weapon = (ThingWithComps)ThingMaker.MakeThing(def, GenStuff.DefaultStuffFor(def));
            if (quality.HasValue) weapon.TryGetComp<CompQuality>()?.SetQuality(quality.Value, null);
            p.equipment.AddEquipment(weapon);
        }

        /// <summary>
        /// Das Geschenk der Amerikaner: ein schlechter Roman mit eigenem Titel (Nutzer, 19.12.2026). Titel und Text würfelt das Spiel beim
        /// Festlegen der Qualität aus und hält sie privat; fehlen die Felder in einer anderen Spielversion, bleibt es beim ausgewürfelten Buch.
        /// </summary>
        private static void CarryFreedomBook(Pawn p)
        {
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(RaidGoals.GiftBook);
            if (def == null || p.inventory == null || !(ThingMaker.MakeThing(def, GenStuff.DefaultStuffFor(def)) is Book book)) return;
            book.TryGetComp<CompQuality>()?.SetQuality(QualityCategory.Poor, null);
            AccessTools.Field(typeof(Book), "title")?.SetValue(book, FuelRun.BookTitle);
            AccessTools.Field(typeof(Book), "descriptionFlavor")?.SetValue(book, FuelRun.BookText);
            // Den angezeigten Text aus Titel, Inhalt und Wirkung setzt das Spiel nur beim Erzeugen zusammen; leer stürzt die Anzeige ab (Spieltest, 20.12.2026).
            object text = AccessTools.Method(typeof(Book), "GenerateFullDescription")?.Invoke(book, null);
            if (text is string) AccessTools.Field(typeof(Book), "description")?.SetValue(book, text);
            p.inventory.innerContainer.TryAdd(book);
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
