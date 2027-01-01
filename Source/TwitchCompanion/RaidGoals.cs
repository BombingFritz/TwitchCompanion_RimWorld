// SPDX-License-Identifier: AGPL-3.0-or-later
// Twitch Companion for RimWorld – Ziele der Angreifer (Entführen, Tier stehlen) und Lösegeld über den Chat (Nutzer, 12.12.2026).
// Nur im Hauptthread. Die Überwachung liegt im Arbeitsspeicher; nach dem Laden eines Spielstands verhalten sich laufende Trupps wie im Spiel üblich.

using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using TwitchCompanion.RimWorld.Core;
using TwitchCompanion.RimWorld.Rics;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace TwitchCompanion.RimWorld
{
    internal static partial class RaidGoals
    {
        private const string LogPrefix = "[Twitch Companion] ";
        private static CompanionSettings Settings => TwitchCompanionMod.Settings;

        /// <summary>Ein überwachter Trupp.</summary>
        private sealed class Group
        {
            public Map Map;
            public Faction Faction;
            public Lord Lord;
            public List<Pawn> Pawns;
            public RaidMotive Motive;
            public KidnapSource Source;
            public string Kidnappers;
            public int Initial;
            public int VictimTarget;
            public bool Done;
            public Pawn TargetAnimal;
            /// <summary>Tierschutz: Das Tier gehört schon ihnen, ist aber noch auf der Karte.</summary>
            public bool AnimalTaken;
            /// <summary>Diebe: was jeder gerade trägt, fürs Protokoll.</summary>
            public readonly Dictionary<Pawn, string> Carrying = new Dictionary<Pawn, string>();
            /// <summary>Diebe: wie viele Stück jeder schon bei der Ankunft in der Tasche hatte (Wichtel: Schoki); mehr ist Beute.</summary>
            public readonly Dictionary<Pawn, int> PocketAtStart = new Dictionary<Pawn, int>();
            /// <summary>Dulli-Trupp: welche Figur welchem Zuschauer gehört, für die Belohnung (Nutzer, 24.12.2026).</summary>
            public Dictionary<Pawn, DulliMember> Members;
            public DulliVariant Variant;
            public readonly HashSet<Pawn> Escaped = new HashSet<Pawn>();
            public readonly List<DulliWinner> Winners = new List<DulliWinner>();
            /// <summary>Der Trupp holt gerade Opfer; schon verschleppt sind <see cref="Taken"/>.</summary>
            public bool Grabbing;
            public int Taken;
            // Wilderer, Raubzwerge und Amerikaner (MapTroops.cs)
            public int StartTick, NextTick;
            public readonly Dictionary<Pawn, int> Tries = new Dictionary<Pawn, int>();
            /// <summary>Wilderer: das Tier, das gerade alle jagen, seit wann, wie oft angesetzt; was sie aufgegeben haben; wie viele Jagden es schon gab.</summary>
            public Pawn Target;
            public int TargetTick, TargetTries, Hunts;
            public readonly HashSet<Pawn> Skipped = new HashSet<Pawn>();
            /// <summary>Wilderer: erlegte Tiere, die noch ihnen gehören; wer sie einsammelt; wer beim Abzug welches nimmt.</summary>
            public readonly List<Corpse> Bag = new List<Corpse>();
            public Pawn Carrier;
            public Dictionary<Pawn, Corpse> Load = new Dictionary<Pawn, Corpse>();
            /// <summary>Wilderer: Sammelpunkt kurz vor dem Kartenrand, seit wann sie dort auf den Aufbruch warten (0 = sie jagen noch), ob sie schon aufbrechen.</summary>
            public IntVec3 Rally = IntVec3.Invalid;
            public int WaitTick;
            public bool Leaving;
            /// <summary>Raubzwerge: das gemeinsame Vorkommen und ab wann sie einpacken (0 = noch nicht).</summary>
            public OreVein Vein;
            public int PackTick;
            /// <summary>Raubzwerge: das Feld, an dem jeder gerade arbeitet, und wie viele er noch abbaut.</summary>
            public readonly Dictionary<Pawn, Thing> RockOf = new Dictionary<Pawn, Thing>();
            public readonly Dictionary<Pawn, int> FieldsLeft = new Dictionary<Pawn, int>();
            /// <summary>Amerikaner: ob es je Chemfuel gab (sonst bleibt das Buch da), wer schon welches trägt, welche Hindernisse sie angingen.</summary>
            public bool FuelSeen;
            public readonly HashSet<Pawn> Loaded = new HashSet<Pawn>();
            public readonly HashSet<Thing> Walls = new HashSet<Thing>();
            /// <summary>Amerikaner: wo gerade einer arbeitet; dort warten die anderen.</summary>
            public IntVec3 Spot;
        }

        /// <summary>Ein Zuschauer im Dulli-Trupp; ohne <see cref="UserId"/> (Testknopf) gibt es keine Pfennig.</summary>
        public sealed class DulliMember
        {
            public string UserId, Name;
            public bool Leader;
        }

        /// <summary>Laufende Lösegeld-Sammlung.</summary>
        private sealed class Ransom
        {
            public Pawn Victim;
            public Faction Faction;
            public KidnapSource Source;
            public string OriginalNick;
            public RansomCollection Collection;
        }

        private static readonly List<Group> Groups = new List<Group>();
        private static readonly Dictionary<int, Group> ByPawn = new Dictionary<int, Group>();
        private static readonly List<Ransom> Ransoms = new List<Ransom>();
        private static readonly System.Random Rng = new System.Random();
        private static DateTime _nextCheckUtc;
        /// <summary>Spiel, zu dem Trupps und Sammlungen gehören.</summary>
        private static Game _game;

        public static string LastEvent { get; private set; }
        public static bool RansomOpen => Ransoms.Count > 0;

        // ── Anmelden ───────────────────────────────────────────────────

        /// <summary>Einen Trupp mit Ziel anmelden (Dulli-Trupp oder Twitch-Raid).</summary>
        public static void Track(Map map, Faction faction, Lord lord, List<Pawn> pawns, RaidMotive motive, KidnapSource source, string kidnappers,
            Dictionary<Pawn, DulliMember> members = null, DulliVariant variant = default)
        {
            if (map == null || pawns == null || pawns.Count == 0 || motive == RaidMotive.Assault) return;
            var g = new Group
            {
                Map = map, Faction = faction, Lord = lord, Pawns = pawns.ToList(), Motive = motive, Source = source, Kidnappers = kidnappers,
                Initial = pawns.Count, VictimTarget = Kidnapping.VictimTarget(pawns.Count), StartTick = Find.TickManager.TicksGame, Members = members, Variant = variant,
            };
            foreach (Pawn p in g.Pawns) g.PocketAtStart[p] = InPocket(p);
            if (motive == RaidMotive.StealAnimal)
            {
                g.TargetAnimal = PickAnimal(g, g.Pawns);
                if (g.TargetAnimal == null) { g.Motive = RaidMotive.Steal; ReplaceLord(g, StealUntilFound(faction)); }
                else { SeparateOrders(g); CheckAnimalThieves(g, g.Pawns, g.StartTick); } // sofort, sonst gingen sie gleich wieder
            }
            Groups.Add(g);
            foreach (Pawn p in g.Pawns) ByPawn[p.thingIDNumber] = g;
            if (IsMapTroop(g)) StartMapTroop(g);
        }

        /// <summary>Auftrag eines stehlenden Trupps, solange er keine Beute erreicht (z. B. hinter Türen): angreifen, sonst nichts mitnehmen.</summary>
        public static LordJob StealUntilFound(Faction faction) =>
            new LordJob_AssaultColony(faction, canKidnap: false, canTimeoutOrFlee: true, canSteal: false);

        // ── Takt ───────────────────────────────────────────────────────

        /// <summary>Aus <see cref="Bridge.MainThreadTick"/>; prüft höchstens einmal je Sekunde.</summary>
        public static void Tick()
        {
            ForgetOldGame();
            TickGroups();
            DateTime now = DateTime.UtcNow;
            if (now < _nextCheckUtc) return;
            _nextCheckUtc = now.AddSeconds(1);
            if (Current.Game == null) { Groups.Clear(); ByPawn.Clear(); return; }

            foreach (Group g in Groups.ToList())
            {
                // Auch fertige Trupps bleiben angemeldet, bis alle weg sind: P16 erkennt die Entführer erst, wenn sie die Karte verlassen.
                if (!g.Pawns.All(p => p.Dead || !p.Spawned || p.Downed)) continue;
                Groups.Remove(g);
                try { NoteLoads(g); GiveBack(g); Announce(g); }
                catch (Exception ex) { Log.Warning(LogPrefix + "Trupp " + g.Motive + " abmelden: " + ex); }
            }
            if (Groups.Count == 0 && ByPawn.Count > 0) ByPawn.Clear();

            foreach (Ransom r in Ransoms.ToList()) CheckRansom(r, now);
            CheckLateReturns();
        }

        /// <summary>
        /// Nach dem Laden eines Spielstands: Trupps und Sammlungen des vorigen Spiels vergessen, Beiträge zurückzahlen (die Pfennig liegen bei
        /// RICS, nicht im Spielstand). Sonst käme beim Bezahlen eine Figur aus dem alten Spiel in den geladenen Stand (Spieltest vom 19.12.2026).
        /// </summary>
        private static void ForgetOldGame()
        {
            if (ReferenceEquals(_game, Current.Game)) return;
            _game = Current.Game;
            Groups.Clear();
            ByPawn.Clear();
            if (Ransoms.Count == 0) return;
            int contributors = Ransoms.Sum(r => r.Collection.Contributors);
            foreach (Ransom r in Ransoms) Refund(r);
            Ransoms.Clear();
            Note("Spielstand geladen: Lösegeld-Sammlung entfällt, " + contributors + " Beiträge zurückgezahlt.");
        }

        /// <summary>In jedem Bild; nach Spielzeit geprüft, sonst hinge das Verhalten vom Tempo ab. Diebe seltener, weil sie den ganzen Bestand durchsehen.</summary>
        private static void TickGroups()
        {
            if (Groups.Count == 0 || Find.TickManager == null) return;
            int now = Find.TickManager.TicksGame;
            foreach (Group g in Groups.Where(x => now >= x.NextTick).ToList())
            {
                g.NextTick = now + (g.Motive == RaidMotive.Steal || g.Motive == RaidMotive.Kidnap ? StealCheckTicks : MapTroopCheckTicks);
                try
                {
                    NoteLoads(g);
                    if (g.Done) continue;
                    if (IsMapTroop(g)) CheckMapTroop(g, now);
                    else Check(g, now);
                }
                catch (Exception ex) { g.Done = true; Log.Warning(LogPrefix + "Trupp " + g.Motive + ": " + ex); }
            }
        }

        private static void Check(Group g, int now)
        {
            List<Pawn> standing = g.Pawns.Where(p => p.Spawned && !p.Dead && !p.Downed && p.Map == g.Map).ToList();
            if (standing.Count == 0) { g.Done = true; return; }
            switch (g.Motive)
            {
                case RaidMotive.Kidnap:
                    List<Pawn> downed = g.Map.mapPawns.FreeColonistsSpawned.Where(p => p.Downed && !p.Dead).ToList();
                    if (g.Grabbing) { SendKidnappers(g, standing, downed); break; }
                    if (!Kidnapping.ShouldGrab(downed.Count, g.VictimTarget, standing.Count, g.Initial)) break;
                    if (SendKidnappers(g, standing, downed) == 0) break; // Opfer nicht erreichbar: einer bricht durch, die übrigen kämpfen weiter
                    g.Grabbing = true;
                    // Die übrigen gehen mit und wehren sich. Nicht LordJob_Kidnap: Damit nimmt sich jeder selbst noch jemanden, der in der Nähe liegt,
                    // und zwei Genies verschleppten zwei statt einem (Spieltest, 23.12.2026).
                    ReplaceLord(g, new LordJob_ExitMapBest(LocomotionUrgency.Jog, true, true), standing.Where(p => p.CurJobDef != JobDefOf.Kidnap).ToList());
                    Note("Trupp wechselt zum Entführen (" + downed.Count + " am Boden).");
                    break;
                case RaidMotive.Steal:
                    SendThieves(g, standing, now);
                    break;
                case RaidMotive.StealAnimal:
                    CheckAnimalThieves(g, standing, now);
                    break;
            }
        }

        /// <summary>Neue Gruppe mit anderem Auftrag für die stehenden Angreifer.</summary>
        private static void ReplaceLord(Group g, LordJob job, List<Pawn> pawns = null)
        {
            pawns = (pawns ?? g.Pawns.Where(p => p.Spawned && !p.Dead).ToList()).ToList();
            if (pawns.Count == 0) return;
            foreach (Pawn p in pawns) LeaveLord(p);
            g.Lord = LordMaker.MakeNewLord(g.Faction, job, g.Map, pawns);
            foreach (Pawn p in pawns) MoveJobToLord(p);
        }

        /// <summary>
        /// Eine laufende Tätigkeit verweist noch auf die alte, gelöschte Gruppe. Wird dann gespeichert, warnt das Spiel und meldet beim Laden
        /// einen fehlenden Verweis (Spieltest vom 19.12.2026).
        /// </summary>
        private static void MoveJobToLord(Pawn pawn)
        {
            Job job = pawn.CurJob;
            if (job?.lord != null) job.lord = pawn.GetLord();
        }

        private static void LeaveLord(Pawn pawn)
        {
            Lord old = pawn.GetLord();
            if (old == null) return;
            old.RemovePawn(pawn);
            if (old.ownedPawns.Count == 0) old.lordManager?.RemoveLord(old);
        }

        /// <summary>Einen Angreifer mit eigenem Auftrag losschicken; danach verlässt er die Karte, auch wenn der Auftrag scheitert.</summary>
        private static void Send(Group g, Pawn pawn, Job job)
        {
            LeaveLord(pawn);
            // Mit „sich wehren“ bricht der Grundauftrag beim ersten Treffer den laufenden Auftrag ab, und was jemand auf dem Arm trägt, fällt zu
            // Boden (Stream vom 23.12.2026, Spieltest vom 26.12.2026). Träger laufen deshalb weiter; wer einsteckt, darf sich wehren.
            bool onArm = job.def == JobDefOf.Steal || job.def == JobDefOf.Kidnap || job.def == JobDefOf.HaulToCell;
            LordMaker.MakeNewLord(g.Faction, new LordJob_ExitMapBest(LocomotionUrgency.Jog, true, !onArm), g.Map, new List<Pawn> { pawn });
            pawn.jobs.StartJob(job, JobCondition.InterruptForced);
        }

        /// <summary>So viele Stücke prüft ein Dieb je Sekunde höchstens auf Erreichbarkeit.</summary>
        private const int MaxLootChecked = 40;
        /// <summary>So oft werden Diebe und Entführer geprüft (eine Sekunde bei einfachem Tempo).</summary>
        private const int StealCheckTicks = 60;

        private static bool CanCarry(Pawn p) => !p.InMentalState && p.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation);

        // ── Vorräte stehlen ────────────────────────────────────────────

        /// <summary>
        /// Jedem Dieb ohne Beute das Wertvollste geben, das er erreicht. <c>LordJob_Steal</c> des Spiels sucht nur 7 bzw. 12 Felder um den
        /// Dieb herum und nur ab 320 Silber; am Kartenrand liegt nichts, und alle zogen leer ab (Spieltest vom 19.12.2026). Ist nichts frei
        /// zugänglich, bricht einer durch (Nutzer, 23.12.2026, #81); wer noch nicht losgeschickt war, greift solange weiter an.
        /// </summary>
        private static void SendThieves(Group g, List<Pawn> standing, int now)
        {
            List<Pawn> idle = standing.Where(p => p.CurJobDef != JobDefOf.Steal && p.CurJobDef != JobDefOf.TakeInventory && !HasLoot(g, p) && CanCarry(p)).ToList();
            if (idle.Count == 0) return;
            bool late = now - g.StartTick > Breaching.GiveUpTicks;
            List<Thing> loot = late ? new List<Thing>() : FindLoot(g.Map, g.Faction);
            bool digging = Digging(standing), may = MayBreach(g);
            foreach (Pawn thief in idle)
            {
                if (thief.CurJobDef == JobDefOf.Mine) continue;
                List<Thing> best = loot.Take(MaxLootChecked).Where(t => thief.CanReserve(t)).ToList();
                Thing item = best.FirstOrDefault(t => FreeWay(thief, t));
                if (item != null && RCellFinder.TryFindBestExitSpot(thief, out IntVec3 exit))
                {
                    loot.Remove(item);
                    int pocket = PocketCount(thief, item);
                    Job job = pocket > 0 ? JobMaker.MakeJob(JobDefOf.TakeInventory, item) : JobMaker.MakeJob(JobDefOf.Steal, item, exit);
                    job.count = pocket > 0 ? pocket : Loot.Count(item.stackCount, thief.GetStatValue(StatDefOf.CarryingCapacity), item.def.VolumePerUnit);
                    Send(g, thief, job); // Eingestecktes trägt er mit dem Grundauftrag „Karte verlassen und sich wehren“ hinaus
                }
                else if (!digging && may && BreachFor(g, thief, best)) digging = true;
                else if (digging && !(thief.GetLord()?.LordJob is LordJob_AssaultColony)) WaitAt(thief, g.Spot); // sein Grundauftrag wäre „Karte verlassen“
            }
            if (loot.Count > 0) return; // noch etwas da: weiter versuchen
            List<Pawn> rest = idle.Where(p => p.CurJobDef != JobDefOf.Steal && !(p.GetLord()?.LordJob is LordJob_ExitMapBest)).ToList();
            if (rest.Count > 0) ReplaceLord(g, new LordJob_ExitMapBest(LocomotionUrgency.Jog, true, true), rest); // nichts (mehr) da
            foreach (Pawn p in idle.Where(p => p.CurJobDef == JobDefOf.Wait)) p.jobs.EndCurrentJob(JobCondition.InterruptForced);
            g.Done = late || !standing.Any(p => p.CurJobDef == JobDefOf.Steal || p.CurJobDef == JobDefOf.TakeInventory || p.carryTracker?.CarriedThing != null); // sonst könnte noch einer etwas verlieren
        }

        private static int InPocket(Pawn p) => p.inventory == null ? 0 : p.inventory.innerContainer.Sum(t => t.stackCount);

        /// <summary>Beute auf dem Arm oder in der Tasche.</summary>
        private static bool HasLoot(Group g, Pawn p) => p.carryTracker?.CarriedThing != null || (g.PocketAtStart.TryGetValue(p, out int had) && InPocket(p) > had);

        /// <summary>
        /// Wie viel davon ein Dieb einstecken kann, nach Gewicht; 0: nur auf dem Arm (Verpacktes wie Möbel, zu Schweres). Was er auf dem Arm
        /// trägt, lässt er fallen, sobald er sich wehrt (Nutzer, 24.12.2026, Stream vom 23.12.2026: drei von drei ohne Beute).
        /// </summary>
        private static int PocketCount(Pawn p, Thing item) =>
            item is MinifiedThing || item is Pawn || item is Corpse ? 0 : Math.Min(item.stackCount, MassUtility.CountToPickUpUntilOverEncumbered(p, item));

        /// <summary>
        /// Protokoll und Belohnung: aufgehoben, fallen gelassen, mitgenommen (Nutzer, 23.12.2026: Nehmen sie wirklich mit, was sie sollen?). Ohne
        /// Namen im Log, denn Angreifer heißen wie Zuschauer.
        /// </summary>
        private static void NoteLoads(Group g)
        {
            for (int i = 0; i < g.Pawns.Count; i++)
            {
                Pawn p = g.Pawns[i];
                if (g.Escaped.Contains(p)) continue;
                bool here = p.Spawned && !p.Dead, left = !p.Spawned && !p.Dead && !p.Downed && Find.WorldPawns.Contains(p);
                string now = null;
                if (here && p.carryTracker?.CarriedThing != null) now = p.carryTracker.CarriedThing.def.defName + " x" + p.carryTracker.CarriedThing.stackCount;
                else if ((here || left) && g.Motive != RaidMotive.StealFuel && g.PocketAtStart.TryGetValue(p, out int had) && InPocket(p) > had) now = "Tasche x" + (InPocket(p) - had);
                g.Carrying.TryGetValue(p, out string before);
                string who = "Dieb " + (i + 1) + " von " + g.Initial + " ";
                if (left)
                {
                    if (now == null) now = before; // vom Arm: ist mit ihm von der Karte
                    if (now == null) continue;
                    g.Escaped.Add(p);
                    if (g.Motive == RaidMotive.Steal) Note(who + "verlässt die Karte mit " + now + ".");
                    Reward(g, p);
                    continue;
                }
                if (now != null) g.Carrying[p] = now; else g.Carrying.Remove(p);
                if (g.Motive != RaidMotive.Steal || (now == null) == (before == null)) continue;
                Note(who + (now != null ? "hat " + now : p.Dead || p.Downed ? "ist gefallen und verliert " + before : "lässt fallen: " + before) + ".");
            }
        }

        // ── Belohnung (Nutzer, 24.12.2026) ─────────────────────────────

        /// <summary>Die Figur eines Zuschauers ist mit Beute von der Karte: Pfennig für ihn, für den Käufer als Anführer mehr.</summary>
        private static void Reward(Group g, Pawn p)
        {
            if (g.Members == null || !g.Members.TryGetValue(p, out DulliMember m)) return;
            int amount = m.Leader ? Settings.dulliLeaderBonus : Settings.dulliBonus;
            if (amount <= 0) return;
            bool paid = m.UserId != null && RicsEconomy.GiveCoins(m.UserId, m.Name, amount);
            if (paid) RicsEconomy.SaveViewers();
            // Wer inzwischen !privat eingeschaltet hat, bekommt seine Pfennig, aber sein Name steht nirgends.
            string name = m.UserId != null && Bridge.PrivateUserIds.Contains(m.UserId) ? "ein Schlaumeier" : m.Name;
            g.Winners.Add(new DulliWinner { Name = name, Leader = m.Leader, Pfennig = amount });
            Messages.Message("💰 " + name + (m.Leader ? " (Anführer)" : string.Empty) + " entkommt mit " + DulliChat.Prize(g.Variant) + ": +" + amount + " Pfennig!", MessageTypeDefOf.NeutralEvent, false);
            Note("Belohnung " + amount + " Pfennig" + (m.Leader ? " für den Anführer" : string.Empty) + (paid ? "." : " (Test, nicht ausgezahlt)."));
        }

        /// <summary>Der Trupp ist weg: Gewinner im Chat, in einer Zeile.</summary>
        private static void Announce(Group g)
        {
            string text = DulliChat.Winners(g.Variant, g.Winners);
            if (text != null && Settings.dulliChat && g.Members.Values.Any(m => m.UserId != null)) Bridge.SendToChat(text);
        }
        /// <summary>Was auf der Karte der Kolonie gehört: im Lager oder im Heimatbereich; gibt es dort nichts, alles Sichtbare.</summary>
        private static List<Thing> FindLoot(Map map, Faction thieves)
        {
            List<Thing> all = map.listerThings.ThingsInGroup(ThingRequestGroup.HaulableEverOrMinifiable)
                .Where(t => t.Spawned && t.def.stealable && !(t is Corpse) && !t.IsBurning() && !t.Position.Fogged(map)
                    && !map.reservationManager.IsReservedByAnyoneOf(t, thieves)).ToList();
            List<Thing> own = Loot.Order(all.Where(t => t.IsInAnyStorage() || map.areaManager.Home[t.Position]), StealAIUtility.GetValue);
            return own.Count > 0 ? own : Loot.Order(all, StealAIUtility.GetValue);
        }

        // ── Kolonisten verschleppen ────────────────────────────────────

        /// <summary>
        /// Die nächsten freien Angreifer zu den Opfern schicken; liefert, wie viele losgehen. <c>LordJob_Kidnap</c> des Spiels sucht nur 8 bzw.
        /// 18 Felder um den Angreifer herum; lag das Opfer weiter weg, zogen alle leer ab (Spieltest vom 19.12.2026).
        /// </summary>
        private static int SendKidnappers(Group g, List<Pawn> standing, List<Pawn> downed)
        {
            int needed = Kidnapping.GrabbersNeeded(g.VictimTarget, g.Taken, standing.Count(p => p.CurJobDef == JobDefOf.Kidnap), downed.Count);
            int sent = 0;
            foreach (Pawn victim in downed)
            {
                if (sent >= needed) break;
                Pawn grabber = standing.Where(p => p.CurJobDef != JobDefOf.Kidnap && CanCarry(p) && p.CanReserve(victim) && FreeWay(p, victim))
                    .OrderBy(p => p.Position.DistanceToSquared(victim.Position)).FirstOrDefault();
                if (grabber == null || !RCellFinder.TryFindBestExitSpot(grabber, out IntVec3 exit)) continue;
                Job job = JobMaker.MakeJob(JobDefOf.Kidnap, victim, exit);
                job.count = 1;
                Send(g, grabber, job);
                sent++;
            }
            // Opfer hinter Türen oder Wänden: Einer bricht durch, wenn es noch keiner tut (#81).
            if (sent == 0 && needed > 0 && MayBreach(g) && !Digging(standing))
                standing.Where(p => p.CurJobDef != JobDefOf.Kidnap && CanCarry(p)).OrderBy(p => p.Position.DistanceToSquared(downed[0].Position)).ToList().Any(p => BreachFor(g, p, downed));
            return sent;
        }

        // ── Tier stehlen ───────────────────────────────────────────────

        /// <summary>Das kleinste Tier, das sie erreichen; ein eingesperrtes nur, wenn es keine anderen gibt (#81).</summary>
        private static Pawn PickAnimal(Group g, List<Pawn> standing)
        {
            Pawn scout = standing.FirstOrDefault(p => p.Spawned && CanCarry(p));
            return Breaching.Animal(g.Map.mapPawns.SpawnedColonyAnimals.Where(a => !a.Dead && a.RaceProps.Animal), g.TargetAnimal,
                a => scout != null && FreeWay(scout, a), a => a.BodySize);
        }

        /// <summary>
        /// Einer holt das Tier und trägt es hinaus, die übrigen gehen mit. Tragen statt treiben: Weidetiere kommen nicht über Zäune, kein Tier
        /// öffnet eine fremde Tür. Es gehört ihnen erst, wenn einer es auf dem Arm hat; vorher galt es schon durch die Stallwand hindurch als
        /// geschnappt, blieb im Stall und gehörte der feindlichen Fraktion (Nutzer, 23.12.2026, #81).
        /// </summary>
        private static void CheckAnimalThieves(Group g, List<Pawn> standing, int now)
        {
            Pawn carrier = g.TargetAnimal == null ? null : standing.FirstOrDefault(p => p.carryTracker?.CarriedThing == g.TargetAnimal);
            if (carrier != null)
            {
                if (!g.AnimalTaken) TakeAnimal(g, g.TargetAnimal);
                foreach (Pawn p in standing.Where(p => p != carrier && p.CurJobDef == JobDefOf.Wait)) p.jobs.EndCurrentJob(JobCondition.InterruptForced); // alle gehen
                return;
            }
            if (g.AnimalTaken && (g.TargetAnimal == null || g.TargetAnimal.Dead || !g.TargetAnimal.Spawned)) { Leave(g, standing); return; } // weg oder tot
            if (now - g.StartTick > Breaching.GiveUpTicks) { GiveBack(g); Leave(g, standing); return; }
            if (!g.AnimalTaken) g.TargetAnimal = PickAnimal(g, standing);
            Pawn animal = g.TargetAnimal;
            if (animal == null) { Leave(g, standing); return; }

            Pawn busy = standing.FirstOrDefault(p => (p.CurJobDef == JobDefOf.Steal && p.CurJob.targetA.Thing == animal) || p.CurJobDef == JobDefOf.Mine);
            if (busy == null)
            {
                List<Pawn> near = standing.Where(CanCarry).OrderBy(p => p.Position.DistanceToSquared(animal.Position)).ToList();
                busy = near.FirstOrDefault(p => p.CanReserve(animal) && FreeWay(p, animal) && Carry(g, p, animal, 1));
                if (busy != null) g.Spot = animal.Position;
                else if (MayBreach(g)) busy = near.FirstOrDefault(p => BreachFor(g, p, new[] { animal }));
            }
            if (busy == null) return; // Grundauftrag: Karte verlassen; nach der nächsten Prüfung neuer Versuch
            foreach (Pawn p in standing.Where(p => p != busy && !p.InMentalState)) WaitAt(p, busy.CurJobDef == JobDefOf.Mine ? g.Spot : animal.Position);
        }

        private static void Leave(Group g, List<Pawn> standing)
        {
            g.Done = true;
            foreach (Pawn p in standing.Where(p => p.CurJobDef == JobDefOf.Wait || p.CurJobDef == JobDefOf.Mine)) p.jobs.EndCurrentJob(JobCondition.InterruptForced);
        }

        private static void TakeAnimal(Group g, Pawn animal)
        {
            g.AnimalTaken = true;
            string name = animal.LabelShortCap;
            animal.SetFaction(g.Faction, null);
            Find.LetterStack.ReceiveLetter("Tier „befreit“!", "Die Tierschutz-Aktivisten haben " + name + " geschnappt und tragen es davon. Haltet sie auf, bevor sie die Karte verlassen!",
                LetterDefOf.NegativeEvent, new LookTargets(animal));
            Note("Tier geschnappt (" + animal.def.defName + ").");
        }

        /// <summary>Ein zurückgelassenes Tier gehört wieder der Kolonie, ob verletzt oder gesund.</summary>
        private static void GiveBack(Group g)
        {
            Pawn animal = g.TargetAnimal;
            if (!g.AnimalTaken || animal == null || animal.Dead || !animal.Spawned || animal.Faction != g.Faction) return;
            LeaveLord(animal);
            animal.SetFaction(Faction.OfPlayer, null);
            Messages.Message("Die Tierschutz-Aktivisten sind weg, " + animal.LabelShortCap + " gehört wieder euch.", animal, MessageTypeDefOf.PositiveEvent, false);
            Note("Tier zurückgelassen, gehört wieder der Kolonie.");
        }

        // ── Entführung und Lösegeld ────────────────────────────────────

        public static string Apply(Harmony harmony)
        {
            var kidnap = AccessTools.Method(typeof(KidnappedPawnsTracker), nameof(KidnappedPawnsTracker.Kidnap));
            if (kidnap == null) return "P16 fehlt";
            harmony.Patch(kidnap, postfix: new HarmonyMethod(typeof(RaidGoals), nameof(KidnapPostfix)));
            return "P16";
        }

        /// <summary>P16: Ein Kolonist wurde von einem überwachten Trupp verschleppt → umbenennen und Lösegeld im Chat sammeln.</summary>
        private static void KidnapPostfix(Pawn pawn, Pawn kidnapper)
        {
            try
            {
                if (pawn == null || kidnapper == null || !ByPawn.TryGetValue(kidnapper.thingIDNumber, out Group g)) return;
                g.Taken++;
                if (!Settings.ransomEnabled) return;
                string nick = (pawn.Name as NameTriple)?.Nick ?? pawn.Name?.ToStringShort ?? "?";
                bool female = pawn.gender == Gender.Female;
                if (pawn.Name is NameTriple t) pawn.Name = new NameTriple(t.First, Kidnapping.KidnappedName(t.Nick, female), t.Last);
                else pawn.Name = new NameSingle(Kidnapping.KidnappedName(nick, female));
                int amount = Kidnapping.RansomFor(pawn.MarketValue);
                TendWounds(pawn);
                var r = new Ransom
                {
                    Victim = pawn, Faction = kidnapper.Faction, Source = g.Source, OriginalNick = nick,
                    Collection = new RansomCollection(amount, DateTime.UtcNow, Kidnapping.RansomWindow),
                };
                Ransoms.Add(r);
                Find.LetterStack.ReceiveLetter("Lösegeld für " + nick,
                    Kidnapping.RansomLetter(g.Source, nick, female, amount, g.Kidnappers),
                    LetterDefOf.ThreatBig, null, r.Faction);
                Note("Entführt, Lösegeld " + amount + " Pfennig (ohne Namen im Log).");
            }
            catch (Exception ex) { Log.Warning(LogPrefix + "P16: " + ex.Message); }
        }

        /// <summary>Entführter hat <c>!privat</c> eingeschaltet (#57): Auch die Rückkehr darf den alten Namen nicht zurückbringen.</summary>
        public static void RenameVictim(Pawn pawn, string nick)
        {
            foreach (Ransom r in Ransoms.Where(x => x.Victim == pawn)) r.OriginalNick = nick;
            CompanionGameComponent c = Component;
            if (c == null) return;
            foreach (LateReturn lr in c.LateReturns.Where(x => x.pawn == pawn)) lr.nick = nick;
        }

        /// <summary>
        /// Die Entführer verbinden ihr Opfer. Sonst verblutet es oft in der Gefangenschaft, bevor der Chat zahlen kann: Verschleppt wird nur,
        /// wer verletzt am Boden liegt (Spieltest vom 19.12.2026).
        /// </summary>
        private static void TendWounds(Pawn pawn)
        {
            foreach (Hediff h in pawn.health.hediffSet.hediffs.Where(x => x.TendableNow(ignoreTimer: true)).ToList())
                h.Tended(Kidnapping.TendQuality, Kidnapping.TendQuality);
        }

        /// <summary><c>!lösegeld 50</c> (Hauptthread). Antwort für die Einblendung.</summary>
        public static string Pay(ChatLine line)
        {
            ForgetOldGame();
            Ransom r = Ransoms.FirstOrDefault();
            if (r == null) return "Gerade wird kein Lösegeld gesammelt.";
            int? offered = Kidnapping.ParseAmount(line.Text);
            if (offered == null) return "Lösegeld für " + r.OriginalNick + ": noch " + r.Collection.Missing + " Pfennig. Beitrag mit $lösegeld <Betrag>.";
            int take = r.Collection.Needed(offered.Value);
            if (take <= 0) return "Das Lösegeld ist schon zusammen.";
            if (!RicsEconomy.TakeCoins(line, take)) return "Zu wenig Pfennig für " + take + ".";
            r.Collection.Add(line.UserId, line.Login, take);
            KarmaKeeper.Record(KarmaAction.ItemPurchase, line); // wie ein guter Kauf für die Kolonie
            if (r.Collection.Complete) { Release(r); return "Danke! Das Lösegeld ist zusammen, " + r.OriginalNick + " kommt zurück."; }
            return "Danke für " + take + " Pfennig! Für " + r.OriginalNick + " fehlen noch " + r.Collection.Missing + ".";
        }

        private static void CheckRansom(Ransom r, DateTime now)
        {
            bool gone = r.Victim == null || r.Victim.Dead || !KidnapUtility.IsKidnapped(r.Victim);
            if (!gone && !r.Collection.Expired(now)) return;
            Ransoms.Remove(r);
            Refund(r);
            // Nackideis geben mit 50 % ein paar Spieltage später doch zurück (Nutzer, 13.12.2026).
            if (!gone && r.Source == KidnapSource.Nackidei && Rng.NextDouble() < Kidnapping.LateReturnChance && Find.TickManager != null)
            {
                Component?.LateReturns.Add(new LateReturn
                {
                    pawn = r.Victim, faction = r.Faction, nick = r.OriginalNick, source = (int)r.Source,
                    dueTick = Find.TickManager.TicksGame + Rng.Next(Kidnapping.LateReturnMinDays * GenDate.TicksPerDay, (Kidnapping.LateReturnMaxDays + 1) * GenDate.TicksPerDay),
                });
            }
            Find.LetterStack.ReceiveLetter("Lösegeld nicht zusammengekommen",
                Kidnapping.FailedLetter(r.OriginalNick, r.Victim == null || r.Victim.Dead, gone), LetterDefOf.NegativeEvent);
            Note("Lösegeld nicht zusammengekommen, " + r.Collection.Contributors + " Beiträge zurückgezahlt.");
        }

        private static void Refund(Ransom r)
        {
            foreach (var (userId, login, coins) in r.Collection.Refunds())
                RicsEconomy.GiveCoins(userId, login, coins);
            RicsEconomy.SaveViewers();
        }

        /// <summary>Lösegeld bezahlt: Opfer kommt am Kartenrand zurück, mit altem Namen und vielleicht einer Folge.</summary>
        private static bool Release(Ransom r, bool byHand = false)
        {
            Ransoms.Remove(r);
            string effect = ReturnPawn(r.Victim, r.Faction, r.OriginalNick, r.Source);
            if (effect == null) { Refund(r); return false; }
            Find.LetterStack.ReceiveLetter(r.OriginalNick + " ist zurück!",
                Kidnapping.ReleasedLetter(r.OriginalNick, r.Collection.Amount, r.Collection.Paid, r.Collection.Contributors) + effect,
                LetterDefOf.PositiveEvent, new LookTargets(r.Victim));
            Note("Lösegeld " + (byHand ? "von Hand abgeschlossen" : "bezahlt") + ", Kolonist zurück.");
            return true;
        }

        // ── Von Hand, falls der Chat-Befehl klemmt (Nutzer, 01.01.2027) ──

        /// <summary>Entführte Kolonisten mit Stand der Sammlung, für die Einstellungen.</summary>
        public static List<(Pawn pawn, string name, string status, bool collecting)> KidnappedColonists()
        {
            var result = new List<(Pawn, string, string, bool)>();
            if (Find.FactionManager == null) return result;
            foreach (Pawn p in Find.FactionManager.AllFactionsListForReading.Where(f => f.kidnapped != null).SelectMany(f => f.kidnapped.KidnappedPawnsListForReading))
            {
                if (p == null || p.Dead) continue;
                Ransom r = Ransoms.FirstOrDefault(x => x.Victim == p);
                string name = r?.OriginalNick ?? Kidnapping.WithoutPrefix((p.Name as NameTriple)?.Nick ?? p.Name?.ToStringShort);
                result.Add((p, name, r == null ? "keine Sammlung" : Kidnapping.CollectionStatus(r.Collection, DateTime.UtcNow), r != null));
            }
            return result;
        }

        /// <summary>Kolonist sofort zurück. Beiträge einer laufenden Sammlung sind damit ausgegeben; ohne Sammlung gibt es keine Folge.</summary>
        public static bool ReleaseByHand(Pawn pawn)
        {
            ForgetOldGame();
            Ransom r = Ransoms.FirstOrDefault(x => x.Victim == pawn);
            if (r != null) return Release(r, byHand: true);
            Faction holder = Find.FactionManager.AllFactionsListForReading.FirstOrDefault(f => f.kidnapped != null && f.kidnapped.KidnappedPawnsListForReading.Contains(pawn));
            if (holder == null) return false;
            string nick = Kidnapping.WithoutPrefix((pawn.Name as NameTriple)?.Nick ?? pawn.Name?.ToStringShort);
            if (ReturnPawn(pawn, holder, nick, KidnapSource.Other, withEffect: false) == null) return false;
            Component?.LateReturns.RemoveAll(x => x.pawn == pawn);
            Find.LetterStack.ReceiveLetter(nick + " ist zurück!", nick + " ist wieder da, ganz ohne Lösegeld.", LetterDefOf.PositiveEvent, new LookTargets(pawn));
            Note("Entführter Kolonist von Hand zurückgeholt.");
            return true;
        }

        /// <summary>Sammlung abbrechen: Alle bekommen ihre Pfennig zurück, der Kolonist bleibt bei den Entführern.</summary>
        public static void CancelRansom(Pawn pawn)
        {
            Ransom r = Ransoms.FirstOrDefault(x => x.Victim == pawn);
            if (r == null) return;
            Ransoms.Remove(r);
            Refund(r);
            Note("Lösegeld-Sammlung von Hand beendet, " + r.Collection.Contributors + " Beiträge zurückgezahlt.");
        }

        /// <summary>Opfer am Kartenrand zurückbringen, Namen wiederherstellen; liefert den Text der Folge oder <c>null</c>, wenn es nicht geht.</summary>
        private static string ReturnPawn(Pawn pawn, Faction faction, string nick, KidnapSource source, bool withEffect = true)
        {
            Map map = Find.Maps?.Where(m => m.IsPlayerHome).OrderByDescending(m => m.mapPawns.FreeColonistsSpawnedCount).FirstOrDefault();
            if (pawn == null || pawn.Dead || map == null) return null;
            faction?.kidnapped?.RemoveKidnappedPawn(pawn);
            if (Find.WorldPawns.Contains(pawn)) Find.WorldPawns.RemovePawn(pawn);
            if (pawn.Faction != Faction.OfPlayer) pawn.SetFaction(Faction.OfPlayer, null);
            if (pawn.Name is NameTriple t) pawn.Name = new NameTriple(t.First, nick, t.Last);
            else pawn.Name = new NameSingle(nick);
            if (!CellFinder.TryFindRandomEdgeCellWith(c => c.Standable(map) && map.reachability.CanReachColony(c), map, CellFinder.EdgeRoadChance_Friendly, out IntVec3 cell))
                cell = CellFinder.RandomEdgeCell(map);
            GenSpawn.Spawn(pawn, cell, map);
            return withEffect ? AfterEffect(pawn, source) : string.Empty;
        }

        // ── Späte Rückgabe ──────────────────────────────────────────────

        private static CompanionGameComponent Component => Current.Game?.GetComponent<CompanionGameComponent>();

        private static void CheckLateReturns()
        {
            CompanionGameComponent c = Component;
            if (c == null || c.LateReturns.Count == 0 || Find.TickManager == null) return;
            int now = Find.TickManager.TicksGame;
            foreach (LateReturn lr in c.LateReturns.Where(x => x.dueTick <= now).ToList())
            {
                c.LateReturns.Remove(lr);
                if (lr.pawn == null || lr.pawn.Dead || !KidnapUtility.IsKidnapped(lr.pawn)) continue;
                bool female = lr.pawn.gender == Gender.Female;
                string effect = ReturnPawn(lr.pawn, lr.faction, lr.nick, (KidnapSource)lr.source);
                if (effect == null) continue;
                Find.LetterStack.ReceiveLetter(lr.nick + " ist doch zurück!", Kidnapping.LateReturnLetter(lr.nick, female) + effect,
                    LetterDefOf.PositiveEvent, new LookTargets(lr.pawn));
                Note("Entführter Kolonist ohne Lösegeld zurückgegeben.");
            }
        }

        private static string AfterEffect(Pawn pawn, KidnapSource source)
        {
            if (Rng.NextDouble() >= Kidnapping.AfterEffectChance) return string.Empty;
            var (defName, degree, isHediff) = Kidnapping.AfterEffect(source);
            if (isHediff)
            {
                HediffDef h = DefDatabase<HediffDef>.GetNamedSilentFail(defName);
                if (h == null) return string.Empty;
                pawn.health.AddHediff(h);
                return "\n\nDie Zeit dort hat Spuren hinterlassen: " + h.LabelCap + ".";
            }
            TraitDef def = DefDatabase<TraitDef>.GetNamedSilentFail(defName);
            if (def == null || pawn.story?.traits == null || pawn.story.traits.HasTrait(def) || pawn.story.traits.allTraits.Count >= 4) return string.Empty;
            var trait = new Trait(def, degree);
            pawn.story.traits.GainTrait(trait);
            return "\n\nDie Zeit dort hat Spuren hinterlassen: " + trait.LabelCap + ".";
        }

        private static void Note(string text)
        {
            LastEvent = DateTime.Now.ToString("HH:mm") + ": " + text;
            Log.Message(LogPrefix + text);
        }
    }
}

namespace TwitchCompanion.RimWorld
{
    /// <summary>Ein entführter Kolonist, den die Entführer später doch zurückgeben (im Spielstand gespeichert).</summary>
    public class LateReturn : IExposable
    {
        public Pawn pawn;
        public Faction faction;
        public string nick;
        public int source;
        public int dueTick;

        public void ExposeData()
        {
            Scribe_References.Look(ref pawn, "pawn", saveDestroyedThings: true);
            Scribe_References.Look(ref faction, "faction");
            Scribe_Values.Look(ref nick, "nick");
            Scribe_Values.Look(ref source, "source");
            Scribe_Values.Look(ref dueTick, "dueTick");
        }
    }
}
