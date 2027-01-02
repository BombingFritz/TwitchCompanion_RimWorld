// SPDX-License-Identifier: AGPL-3.0-or-later
// Twitch Companion for RimWorld – Mod-Einstieg, Einstellungen, Hauptthread-Takt.

using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using TwitchCompanion.RimWorld.Core;
using TwitchCompanion.RimWorld.Rics;
using UnityEngine;
using Verse;

namespace TwitchCompanion.RimWorld
{
    public class CompanionSettings : ModSettings
    {
        public const string DefaultServerUrl = "http://localhost:3000";

        public bool enabled = true;
        public bool testMode;
        public bool requireCategory = true;
        public string serverUrl = DefaultServerUrl;
        public bool lootboxOdds = true;
        public bool betBonus = true;
        public bool germanChat = true;
        public bool repliesInGame = true;
        /// <summary>Spam-Verwarnungen im Chat statt nur im Spiel (Nutzer, 14.12.2026; Vorgabe an).</summary>
        public bool spamWarningsInChat = true;
        /// <summary>Grenzen im vorhandenen Laden sind einmal auf mindestens einen halben Stapel angehoben (Nutzer, 24.12.2026).</summary>
        public bool shopLimitsRaised;
        public bool autoLootbox = true;
        public string allowedCommands = CommandFilter.DefaultAllowed;
        public int pawnCooldownMinutes = 30;
        public long lastPawnPurchaseTicks;

        public DateTime? LastPawnPurchaseUtc => lastPawnPurchaseTicks > 0 ? new DateTime(lastPawnPurchaseTicks, DateTimeKind.Utc) : (DateTime?)null;

        public void MarkPawnPurchase(DateTime utc)
        {
            lastPawnPurchaseTicks = utc.Ticks;
            Write();
        }

        /// <summary>Twitch-IDs (keine Namen) aller, die sich in diesem Stream angestellt haben; geleert nach dem Stream.</summary>
        public List<string> queueJoinedThisStream = new List<string>();
        /// <summary>Verwarnungen wegen Spam im laufenden Stream, „userId=Anzahl“ (keine Namen).</summary>
        public List<string> spamStrikes = new List<string>();
        /// <summary>Was mit einem Kolonisten nach <c>!leave</c> passiert; später per Abstimmung (blockiert durch Server-Issue #81).</summary>
        public LeaveMode leaveMode = LeaveMode.StaysAsDulli;

        // Ereignis-Abstimmung (Stufe 3, Feature-Issue #4); Startwerte Vorschlag von Claude, OFFEN.md #13.
        public bool eventVotes;
        public int eventGraceMinutes = 60;
        public int eventIntervalMinutes = 30;
        public int eventQuietMinutes = 10;
        public int eventVoteSeconds = 120;
        public int eventOptions = 4;
        public bool eventOverlay = true;
        /// <summary>Echte Twitch-Abstimmung über den Server (Server-PR #83); aus = Test-Abstimmung im Spiel.</summary>
        public bool eventTwitchPoll = true;
        /// <summary>Eingehende Twitch-Raids im Spiel (RICS-Raid mit Beitrittsfenster, Server-PR #83).</summary>
        public bool twitchRaids = true;
        /// <summary>Der Bot lädt im Chat zum Mitraiden ein (Nutzer, 27.12.2026).</summary>
        public bool raidChat = true;
        /// <summary>Wer in den letzten Minuten vor dem Raid geplaudert hat, tritt dem Raid automatisch bei.</summary>
        /// <summary>Stärke des Twitch-Raids: kämpfende Raider = Bedrohungspunkte × Faktor / 45 (Issue #31).</summary>
        public float raidStrengthFactor = 1f;

        // Killer-Kaninchen (Nutzer, 22.11.2026); Fenster, Abstand und Stärke Vorschlag von Claude.
        public bool rabbitsEnabled = true;
        /// <summary>Der Bot lädt im Chat zum Mitmachen ein (Nutzer, 27.12.2026).</summary>
        public bool rabbitChat = true;
        public float rabbitPriceShare = KillerRabbits.DefaultPriceShare;
        public int rabbitWindowSeconds = KillerRabbits.DefaultWindowSeconds;
        public int rabbitCooldownMinutes = 20;
        public float rabbitStrengthFactor = 1f;
        public long lastRabbitTicks;
        /// <summary>Gruß aus dem Chat (Nutzer, 12.12.2026).</summary>
        public bool greetEnabled = true;
        public int greetPrice = Greetings.DefaultPrice;
        /// <summary>Kriegsschrei (Nutzer, 17.12.2026; #68).</summary>
        public bool warCryEnabled = true;
        public int warCryPrice = WarCries.DefaultPrice, warCryCooldownMinutes = WarCries.DefaultCooldownMinutes, warCryBoostSeconds = WarCries.DefaultBoostSeconds;
        public float warCryVolume = WarCries.DefaultVolume;
        /// <summary>Dulli-Trupp (Nutzer, 12.12.2026).</summary>
        public bool dullisEnabled = true;
        public float dulliPriceShare = DulliTroop.DefaultPriceShare;
        public int dulliWindowSeconds = DulliChat.DefaultWindowSeconds;
        /// <summary>Der Bot lädt im Chat zum Mitmachen ein, erinnert einmal und nennt, wer mit Beute entkam (Nutzer, 24.12.2026).</summary>
        public bool dulliChat = true;
        public int dulliBonus = DulliChat.DefaultBonus, dulliLeaderBonus = DulliChat.DefaultLeaderBonus;
        public int dulliCooldownMinutes = 20;
        public float dulliStrengthFactor = 1f;
        public long lastDulliTicks;
        /// <summary>Testknöpfe: so viele simulierte Mitmacher (!joinraid) kommen dazu.</summary>
        public int dulliTestJoiners;
        /// <summary>Entführte Kolonisten: Lösegeld im Chat sammeln (Nutzer, 12.12.2026).</summary>
        public bool ransomEnabled = true;

        // Karma (Feature-Issue #24, Nutzer 22.11.2026); Zahlen Vorschlag von Claude.
        public bool karmaEnabled = true;
        public bool pawnFates = true;
        public float colonyKarmaHalfLifeHours = 3f;
        public float justiceThreshold = 40f;
        public float justiceMaxChance = 0.6f;
        /// <summary>Ausgleichende Gerechtigkeit: aus = steht zur Wahl (Vorgabe), an = tritt ohne Abstimmung ein (Nutzer, 22.11.2026).</summary>
        public bool justiceForced;

        // Stream-Kartei (Vorarbeit, docs/specs/kartei.md): Vorschau-Datei, Takt.
        public bool karteiPreview;
        public int karteiIntervalMinutes = 10;
        /// <summary>Größte Sendung an den Server in KB; Vorgabe wie der Server (Spec kartei.md, „Größe“).</summary>
        public int karteiMaxKb = KarteiValidation.DefaultMaxKb;
        /// <summary>Stand an den Server senden, der ihn auf der Website Stream-Kartei veröffentlicht (Server-Spec <c>stream-kartei.md</c>, Stufe 2).</summary>
        public bool karteiSend;

        public DateTime? LastRabbitUtc => lastRabbitTicks > 0 ? new DateTime(lastRabbitTicks, DateTimeKind.Utc) : (DateTime?)null;

        public void MarkRabbit(DateTime utc)
        {
            lastRabbitTicks = utc.Ticks;
            Write();
        }

        public DateTime? LastDulliUtc => lastDulliTicks > 0 ? new DateTime(lastDulliTicks, DateTimeKind.Utc) : (DateTime?)null;

        public void MarkDulli(DateTime utc)
        {
            lastDulliTicks = utc.Ticks;
            Write();
        }
        /// <summary>In diesem Stream schon gewonnene Ereignisse (DefNames, keine Personendaten).</summary>
        public List<string> eventsUsedThisStream = new List<string>();
        /// <summary>Beginn des laufenden Streams laut Mod (UTC-Ticks), 0 = unbekannt.</summary>
        public long streamStartedTicks;

        public DateTime? StreamStartedUtc => streamStartedTicks > 0 ? new DateTime(streamStartedTicks, DateTimeKind.Utc) : (DateTime?)null;

        public void MarkEventUsed(string defName)
        {
            eventsUsedThisStream ??= new List<string>();
            if (!eventsUsedThisStream.Contains(defName)) eventsUsedThisStream.Add(defName);
            Write();
        }
        /// <summary>Zuletzt gesehen, dass der Stream live ist (UTC-Ticks), 0 = unbekannt.</summary>
        public long lastLiveTicks;

        public DateTime? LastLiveUtc
        {
            get => lastLiveTicks > 0 ? new DateTime(lastLiveTicks, DateTimeKind.Utc) : (DateTime?)null;
            set => lastLiveTicks = value?.Ticks ?? 0;
        }

        public bool HasJoinedQueue(string userId) => !string.IsNullOrEmpty(userId) && queueJoinedThisStream != null && queueJoinedThisStream.Contains(userId);

        public void MarkJoinedQueue(string userId)
        {
            if (string.IsNullOrEmpty(userId) || HasJoinedQueue(userId)) return;
            queueJoinedThisStream ??= new List<string>();
            queueJoinedThisStream.Add(userId);
            Write();
        }
        public float priceFactor = 10f;
        /// <summary>IDs bereits belohnter Wetten (keine Personendaten), höchstens 50.</summary>
        public List<string> awardedPredictions = new List<string>();

        /// <summary>Wahr, wenn die Wette noch nicht belohnt war; merkt sie sich und speichert.</summary>
        public bool MarkPredictionAwarded(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            awardedPredictions ??= new List<string>();
            if (awardedPredictions.Contains(id)) return false;
            awardedPredictions.Add(id);
            while (awardedPredictions.Count > 50) awardedPredictions.RemoveAt(0);
            Write();
            return true;
        }

        public override void ExposeData()
        {
            Scribe_Values.Look(ref enabled, "enabled", true);
            Scribe_Values.Look(ref testMode, "testMode", false);
            Scribe_Values.Look(ref requireCategory, "requireCategory", true);
            Scribe_Values.Look(ref serverUrl, "serverUrl", DefaultServerUrl);
            Scribe_Values.Look(ref lootboxOdds, "lootboxOdds", true);
            Scribe_Values.Look(ref betBonus, "betBonus", true);
            Scribe_Values.Look(ref germanChat, "germanChat", true);
            Scribe_Values.Look(ref repliesInGame, "repliesInGame", true);
            Scribe_Values.Look(ref spamWarningsInChat, "spamWarningsInChat", true);
            Scribe_Values.Look(ref shopLimitsRaised, "shopLimitsRaised", false);
            Scribe_Values.Look(ref autoLootbox, "autoLootbox", true);
            Scribe_Values.Look(ref allowedCommands, "allowedCommands", CommandFilter.DefaultAllowed);
            Scribe_Values.Look(ref pawnCooldownMinutes, "pawnCooldownMinutes", 30);
            Scribe_Values.Look(ref lastPawnPurchaseTicks, "lastPawnPurchaseTicks", 0L);
            Scribe_Values.Look(ref priceFactor, "priceFactor", 10f);
            Scribe_Collections.Look(ref awardedPredictions, "awardedPredictions", LookMode.Value);
            Scribe_Collections.Look(ref queueJoinedThisStream, "queueJoinedThisStream", LookMode.Value);
            Scribe_Values.Look(ref lastLiveTicks, "lastLiveTicks", 0L);
            Scribe_Collections.Look(ref spamStrikes, "spamStrikes", LookMode.Value);
            Scribe_Values.Look(ref leaveMode, "leaveMode", LeaveMode.StaysAsDulli);
            Scribe_Values.Look(ref eventVotes, "eventVotes", false);
            Scribe_Values.Look(ref eventGraceMinutes, "eventGraceMinutes", 60);
            Scribe_Values.Look(ref eventIntervalMinutes, "eventIntervalMinutes2", 30); // neuer Schlüssel: Vorgabe 20 → 30
            Scribe_Values.Look(ref eventQuietMinutes, "eventQuietMinutes", 10);
            Scribe_Values.Look(ref eventVoteSeconds, "eventVoteSeconds", 120);
            Scribe_Values.Look(ref eventOptions, "eventOptions2", 4); // neuer Schlüssel: Vorgabe 3 → 4
            Scribe_Collections.Look(ref eventsUsedThisStream, "eventsUsedThisStream", LookMode.Value);
            Scribe_Values.Look(ref streamStartedTicks, "streamStartedTicks", 0L);
            Scribe_Values.Look(ref eventOverlay, "eventOverlay", true);
            Scribe_Values.Look(ref eventTwitchPoll, "eventTwitchPoll", true);
            Scribe_Values.Look(ref twitchRaids, "twitchRaids", true);
            Scribe_Values.Look(ref raidChat, "raidChat", true);
            Scribe_Values.Look(ref raidStrengthFactor, "raidStrengthFactor", 1f);
            Scribe_Values.Look(ref rabbitsEnabled, "rabbitsEnabled", true);
            Scribe_Values.Look(ref rabbitChat, "rabbitChat", true);
            // Neue Schlüssel nach dem Stream vom 16.12.2026 (Kaninchen 50 → 40 %, Fenster 90 → 45 s), damit die neuen Vorgaben greifen.
            Scribe_Values.Look(ref rabbitPriceShare, "rabbitPriceShare2", KillerRabbits.DefaultPriceShare);
            Scribe_Values.Look(ref rabbitWindowSeconds, "rabbitWindowSeconds2", KillerRabbits.DefaultWindowSeconds);
            Scribe_Values.Look(ref rabbitCooldownMinutes, "rabbitCooldownMinutes", 20);
            Scribe_Values.Look(ref rabbitStrengthFactor, "rabbitStrengthFactor", 1f);
            Scribe_Values.Look(ref lastRabbitTicks, "lastRabbitTicks", 0L);
            Scribe_Values.Look(ref greetEnabled, "greetEnabled", true);
            Scribe_Values.Look(ref greetPrice, "greetPrice", Greetings.DefaultPrice);
            Scribe_Values.Look(ref warCryEnabled, "warCryEnabled", true);
            Scribe_Values.Look(ref warCryPrice, "warCryPrice", WarCries.DefaultPrice);
            Scribe_Values.Look(ref warCryCooldownMinutes, "warCryCooldownMinutes", WarCries.DefaultCooldownMinutes);
            Scribe_Values.Look(ref warCryVolume, "warCryVolume", WarCries.DefaultVolume);
            Scribe_Values.Look(ref warCryBoostSeconds, "warCryBoostSeconds", WarCries.DefaultBoostSeconds);
            Scribe_Values.Look(ref dullisEnabled, "dullisEnabled", true);
            // Neue Schlüssel nach dem Stream vom 16.12.2026 (Dulli-Trupp 60 → 75 %, Fenster 90 → 45 s).
            Scribe_Values.Look(ref dulliPriceShare, "dulliPriceShare2", DulliTroop.DefaultPriceShare);
            Scribe_Values.Look(ref dulliWindowSeconds, "dulliWindowSeconds3", DulliChat.DefaultWindowSeconds); // 3: neue Vorgabe 60 s
            Scribe_Values.Look(ref dulliChat, "dulliChat", true);
            Scribe_Values.Look(ref dulliBonus, "dulliBonus", DulliChat.DefaultBonus);
            Scribe_Values.Look(ref dulliLeaderBonus, "dulliLeaderBonus", DulliChat.DefaultLeaderBonus);
            Scribe_Values.Look(ref dulliCooldownMinutes, "dulliCooldownMinutes", 20);
            Scribe_Values.Look(ref dulliStrengthFactor, "dulliStrengthFactor", 1f);
            Scribe_Values.Look(ref lastDulliTicks, "lastDulliTicks", 0L);
            Scribe_Values.Look(ref dulliTestJoiners, "dulliTestJoiners", 0);
            Scribe_Values.Look(ref ransomEnabled, "ransomEnabled", true);
            Scribe_Values.Look(ref karmaEnabled, "karmaEnabled", true);
            Scribe_Values.Look(ref pawnFates, "pawnFates", true);
            Scribe_Values.Look(ref colonyKarmaHalfLifeHours, "colonyKarmaHalfLifeHours", 3f);
            Scribe_Values.Look(ref justiceThreshold, "justiceThreshold", 40f);
            Scribe_Values.Look(ref justiceMaxChance, "justiceMaxChance", 0.6f);
            Scribe_Values.Look(ref justiceForced, "justiceForced", false);
            Scribe_Values.Look(ref karteiPreview, "karteiPreview", false);
            Scribe_Values.Look(ref karteiIntervalMinutes, "karteiIntervalMinutes", 10);
            Scribe_Values.Look(ref karteiSend, "karteiSend", false);
            Scribe_Values.Look(ref karteiMaxKb, "karteiMaxKb", KarteiValidation.DefaultMaxKb);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                queueJoinedThisStream ??= new List<string>();
                spamStrikes ??= new List<string>();
                eventsUsedThisStream ??= new List<string>();
                allowedCommands = CommandFilter.Migrate(allowedCommands);
            }
            if (Scribe.mode == LoadSaveMode.PostLoadInit && awardedPredictions == null) awardedPredictions = new List<string>();
        }
    }

    public partial class TwitchCompanionMod : Mod
    {
        public static CompanionSettings Settings { get; private set; }

        public TwitchCompanionMod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<CompanionSettings>();
        }

        public override string SettingsCategory() => "Twitch Companion";
    }

    [StaticConstructorOnStartup]
    internal static class Startup
    {
        static Startup()
        {
            CompanionGameComponent.Ready = true; // ohne Harmony scheitert schon dieser Aufruf, dann bleibt die Mod aus
            RicsApi.Resolve();
            if (!RicsApi.Available) return;
            try
            {
                var harmony = new Harmony("BombingFritz.TwitchCompanion.RimWorld");
                RicsPatches.Apply(harmony);
                IncidentWatch.Apply(harmony); // P13
                Log.Message("[Twitch Companion] Raid: " + Raids.Apply(harmony) + ", Entführung: " + RaidGoals.Apply(harmony) + ".");
                Bridge.Start();
            }
            catch (Exception ex)
            {
                Log.Error("[Twitch Companion] Start fehlgeschlagen: " + ex);
            }
        }
    }

    /// <summary>Hauptthread-Takt, läuft jedes Bild, auch pausiert.</summary>
    public class CompanionGameComponent : GameComponent
    {
        /// <summary>Laufendes Karma der Kolonie, im Spielstand gespeichert (Feature-Issue #24).</summary>
        public ColonyKarma ColonyKarma = new ColonyKarma();
        /// <summary>Entführte, die später doch zurückkommen (Nackideis, Nutzer 13.12.2026).</summary>
        public List<LateReturn> LateReturns = new List<LateReturn>();

        /// <summary>Vergebene „Schlaumeier“-Namen je Figur (ThingID), damit Nummern gleich bleiben und nie doppelt vorkommen (#57).</summary>
        public Dictionary<string, string> SchlaumeierNicks = new Dictionary<string, string>();

        public CompanionGameComponent(Game game) { }

        public override void ExposeData()
        {
            float value = ColonyKarma.Value;
            long ticks = ColonyKarma.LastUtc?.Ticks ?? 0L;
            Scribe_Values.Look(ref value, "colonyKarma", 0f);
            Scribe_Values.Look(ref ticks, "colonyKarmaTicks", 0L);
            if (Scribe.mode == LoadSaveMode.LoadingVars)
                ColonyKarma = new ColonyKarma { Value = value, LastUtc = ticks > 0 ? new DateTime(ticks, DateTimeKind.Utc) : (DateTime?)null };
            Scribe_Collections.Look(ref LateReturns, "lateReturns", LookMode.Deep);
            if (LateReturns == null) LateReturns = new List<LateReturn>();
            Scribe_Collections.Look(ref SchlaumeierNicks, "schlaumeierNicks", LookMode.Value, LookMode.Value);
            if (SchlaumeierNicks == null) SchlaumeierNicks = new Dictionary<string, string>();
            if (Scribe.mode == LoadSaveMode.PostLoadInit) LateReturns.RemoveAll(x => x == null || x.pawn == null); // Verweise erst jetzt aufgelöst
        }

        /// <summary>Wahr, sobald <see cref="Startup"/> lief. Ohne Harmony (z. B. RimWorld ohne Steam gestartet) bleibt es falsch.</summary>
        public static bool Ready;

        public override void GameComponentUpdate()
        {
            if (Ready) { Bridge.MainThreadTick(); return; }
            // Sonst käme in jedem Bild eine Ausnahme, bis das Log voll ist (Spieltest vom 19.12.2026).
            Log.ErrorOnce("[Twitch Companion] Harmony ist nicht geladen, die Mod bleibt aus. Harmony aktivieren; bei Workshop-Mods muss Steam laufen.", 0x7C0AF);
        }
    }
}
