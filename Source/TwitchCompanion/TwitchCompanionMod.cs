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

        // Felder für die Testnachricht (nicht gespeichert)
        private string _testName = "testzuschauer";
        private string _testText = "!bal";
        private bool _testMod, _testVip, _testSub, _testPrivate;

        public TwitchCompanionMod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<CompanionSettings>();
        }

        public override string SettingsCategory() => "Twitch Companion";

        public override void DoSettingsWindowContents(Rect inRect)
        {
            string before = Settings.enabled + "|" + Settings.testMode + "|" + Settings.serverUrl;
            DrawSettings(inRect);
            // Geänderte Verbindungseinstellungen sofort wirksam machen, nicht erst mit der nächsten Zeile des Servers.
            if (before != Settings.enabled + "|" + Settings.testMode + "|" + Settings.serverUrl) Bridge.Link?.Reconnect();
        }

        private Vector2 _scroll;
        private float _viewHeight = 1600f;

        private void DrawSettings(Rect inRect)
        {
            var view = new Rect(0f, 0f, inRect.width - 20f, _viewHeight);
            Widgets.BeginScrollView(inRect, ref _scroll, view);
            // Eine Spalte: Sonst bricht Listing_Standard bei zu viel Inhalt in eine zweite Spalte rechts außerhalb des Fensters um,
            // CurHeight misst nur noch diese Spalte und das Fenster scrollt nicht mehr.
            var list = new Listing_Standard { maxOneColumn = true };
            list.Begin(view);

            list.CheckboxLabeled("Brücke aktiv", ref Settings.enabled,
                "RICS bekommt Befehle über den Server und antwortet über ihn. In RICS keinen Twitch-Token eintragen.");
            list.Label("Server-Adresse:");
            Settings.serverUrl = list.TextEntry(Settings.serverUrl);
            if (Bridge.ServerUrlOverridden) list.Label("  (gerade überschrieben durch die Befehlszeile: " + Bridge.ServerUrl + ")");
            list.CheckboxLabeled("Nur in der Twitch-Kategorie RimWorld", ref Settings.requireCategory,
                "Befehle, Käufe und Coins nur, solange der Server die Kategorie RimWorld meldet. Ausschalten nur, wenn der Server die Kategorie noch nicht liefern kann.");
            list.Gap();

            ServerLink link = Bridge.Link;
            list.Label("Status");
            list.Label("  Mod-Version: " + (Bridge.ModVersion ?? "unbekannt") + " (meldet sich beim Server als „" + ClientInfo.Name + "“)");
            list.Label("  RICS: " + (RicsApi.Available ? "gefunden" : "nicht nutzbar – " + RicsApi.Problem));
            if (Settings.testMode) list.Label("  Verbindung: Testmodus (ohne Server)");
            else if (link == null) list.Label("  Verbindung: nicht gestartet");
            else if (link.Connected) list.Label("  Verbindung: verbunden seit " + link.ConnectedSinceUtc?.ToLocalTime().ToString("HH:mm:ss"));
            else list.Label("  Verbindung: nicht verbunden" + (link.LastError != null ? " – " + link.LastError : string.Empty));
            if (link != null && !Settings.testMode)
            {
                ChannelInfo ch = link.Channel;
                string cat = ch != null ? "„" + (ch.Category ?? "unbekannt") + "“" + (ch.Live ? ", live" : ", nicht live") : (link.ChannelProblem ?? "unbekannt");
                list.Label("  Kategorie: " + cat + (link.GateOpen ? " → Befehle und Coins an" : " → Befehle und Coins aus"));
                list.Label("  Weitergeleitet: " + Bridge.Forwarded + ", wegen Kategorie verworfen: " + Bridge.BlockedByCategory
                    + ", !privat: " + Bridge.PrivateIgnored);
                list.Label("  Gesendet: " + link.SentCount + ", wartend: " + link.PendingSends + ", verworfen: " + link.DroppedSendCount);
                if (link.LastSendError != null) list.Label("  Letzter Sendefehler: " + link.LastSendError);
                if (Bridge.LastActivitySummary != null) list.Label("  Coins: " + Bridge.LastActivitySummary);
            }
            list.Label("  Brücke: " + (Bridge.IsActive ? "aktiv" : "aus"));
            if (!string.IsNullOrEmpty(Bridge.LastError)) list.Label("  Letzter Fehler: " + Bridge.LastError);
            list.GapLine();

            DrawEconomy(list);
            list.GapLine();
            DrawEvents(list);
            list.GapLine();

            list.CheckboxLabeled("Testmodus (ohne Server)", ref Settings.testMode,
                "Keine Serververbindung. Antworten von RICS gehen ins Log statt in den Chat. Testnachrichten können unten eingespeist werden.");
            if (Settings.testMode)
            {
                list.Label("Testnachricht einspeisen (läuft wie eine Chatnachricht durch RICS):");
                _testName = list.TextEntryLabeled("Login", _testName);
                _testText = list.TextEntryLabeled("Text", _testText);
                list.CheckboxLabeled("Moderator", ref _testMod);
                list.CheckboxLabeled("VIP", ref _testVip);
                list.CheckboxLabeled("Subscriber", ref _testSub);
                list.CheckboxLabeled("!privat", ref _testPrivate);
                bool inGame = Current.Game != null;
                if (!inGame) list.Label("Erst einen Spielstand laden.");
                if (list.ButtonText("Einspeisen") && inGame)
                {
                    string login = (_testName ?? string.Empty).Trim().ToLowerInvariant();
                    Bridge.EnqueueIncoming(new ChatLine
                    {
                        MessageId = Guid.NewGuid().ToString("N"),
                        UserId = "test-" + login,
                        Login = login,
                        DisplayName = _testName?.Trim(),
                        Text = _testText,
                        IsModerator = _testMod,
                        IsVip = _testVip,
                        IsSubscriber = _testSub,
                        IsPrivate = _testPrivate,
                    });
                    Messages.Message("Testnachricht eingespeist; Antwort im Log.", MessageTypeDefOf.NeutralEvent, false);
                }
            }

            _viewHeight = Math.Max(inRect.height, list.CurHeight + 40f);
            list.End();
            Widgets.EndScrollView();
        }

        private string _intervalBuffer, _voteSecondsBuffer, _optionsBuffer, _graceBuffer, _quietBuffer;
        private bool _showCatalog;
        private string _rabbitWindowBuffer, _rabbitCooldownBuffer, _halfLifeBuffer, _karteiBuffer, _dulliWindowBuffer, _dulliCooldownBuffer, _greetPriceBuffer, _dulliTestJoinersBuffer, _karteiMaxKbBuffer, _dulliBonusBuffer, _dulliLeaderBuffer, _cryPriceBuffer, _cryCooldownBuffer, _cryBoostBuffer;
        private string _lastCry;

        /// <summary>Ereignis-Abstimmung: Der Erzähler schlägt vor, der Chat wählt (Stufe 3, Feature-Issue #4).</summary>
        private void DrawEvents(Listing_Standard list)
        {
            list.Label("Ereignisse");
            list.CheckboxLabeled("Ereignis-Abstimmungen", ref Settings.eventVotes,
                "Der Erzähler schlägt Ereignisse aus der Liste der Mod vor, der Chat wählt, der Gewinner wird ausgelöst. "
                + "Abgestimmt wird über eine echte Twitch-Abstimmung, die der Server startet; im Testmodus über eine Test-Abstimmung im Spiel (Stimmen per Klick, sonst Zufall).");
            list.CheckboxLabeled("  Über Twitch abstimmen (Server)", ref Settings.eventTwitchPoll,
                "Aus: Test-Abstimmung im Spiel, auch mit Server. Der Server braucht den Scope channel:manage:polls und eine neue Anmeldung (/login).");
            list.TextFieldNumericLabeled("  Gnadenfrist ab Streambeginn (min)", ref Settings.eventGraceMinutes, ref _graceBuffer, 0, 600);
            list.TextFieldNumericLabeled("  Abstand (min)", ref Settings.eventIntervalMinutes, ref _intervalBuffer, 1, 240);
            list.TextFieldNumericLabeled("  Ruhe nach Ereignis des Spiel-Erzählers (min)", ref Settings.eventQuietMinutes, ref _quietBuffer, 0, 120);
            list.TextFieldNumericLabeled("  Dauer der Abstimmung (s)", ref Settings.eventVoteSeconds, ref _voteSecondsBuffer, VoteRound.MinSeconds, VoteRound.MaxSeconds);
            list.TextFieldNumericLabeled("  Optionen", ref Settings.eventOptions, ref _optionsBuffer, EventPlanner.MinOptions, EventPlanner.MaxOptions);
            list.Label("  Je Runde: ein gutes, ein schlechtes, „Nichts passiert“ oder „Wetterwechsel“, dann neutrale. Nichts Verheerendes, nichts extrem Gutes; Gewinner kommen im selben Stream nicht wieder"
                + " (bisher " + (Settings.eventsUsedThisStream?.Count ?? 0) + ").");
            if (list.ButtonText(_showCatalog ? "  Ereignisliste ausblenden" : "  Ereignisliste zeigen (" + EventCatalog.Default.Count + ")")) _showCatalog = !_showCatalog;
            if (_showCatalog)
            {
                if (Current.Game == null) list.Label("    Erst einen Spielstand laden.");
                else foreach (string line in EventVotes.CatalogStatus()) list.Label("    " + line);
            }
            if (EventVotes.Pending != null) list.Label("  Wartet: " + EventVotes.Pending.Label + " (Ruhe nach Ereignis des Spiel-Erzählers)");
            list.CheckboxLabeled("  Einblendung im Spiel", ref Settings.eventOverlay, "Fenster oben mit Optionen und Restzeit; im Test mit Knöpfen für Stimmen.");
            if (EventVotes.Current != null) list.Label("  Läuft: " + string.Join(" · ", EventVotes.Current.OptionTitles));
            if ((Prefs.DevMode || Settings.testMode) && Current.Game != null)
                foreach (CatalogEntry e in EventCatalog.Default.Where(x => x.IsOwn))
                    if (list.ButtonText("    Test: " + e.OwnLabel + " jetzt auslösen") && !EventVotes.Fire(new EventCandidate { DefName = e.DefName }))
                        Messages.Message(e.OwnLabel + " geht gerade nicht.", MessageTypeDefOf.RejectInput, false);
            list.GapLine();
            list.Label("Twitch-Raids");
            list.CheckboxLabeled("Eingehende Raids im Spiel", ref Settings.twitchRaids,
                "Der Server meldet einen Raid, die Mod öffnet das RICS-Beitrittsfenster; mit dabei ist nur, wer $joinraid schreibt. Der Anführer heißt wie der raidende Kanal. "
                + "Wer schon einen Kolonisten hat, heißt im Raid „Der böse …“ und ist Feind seines Kolonisten.");
            list.CheckboxLabeled("  Im Chat einladen", ref Settings.raidChat, "Der Bot schreibt, sobald das Beitrittsfenster offen ist, wie man mit $joinraid mitmacht.");
            list.Label("  Folgeraid nach einem Angriff: bis " + (int)RaidRules.PeacefulWithin.TotalMinutes + " min friedlich (Besuch), bis "
                + (int)RaidRules.HalfWithin.TotalMinutes + " min halbe Stärke, bis " + (int)RaidRules.VoteWithin.TotalMinutes + " min stimmt der Chat ab (ohne Ergebnis halbe Stärke).");
            if (Raids.LastAttackUtc.HasValue) list.Label("  Letzter Angriff: " + Raids.LastAttackUtc.Value.ToLocalTime().ToString("HH:mm"));
            if (Raids.LastRaid != null) list.Label("  Zuletzt: " + Raids.LastRaid);
            list.CheckboxLabeled("  Entführte Kolonisten: Lösegeld im Chat sammeln ($lösegeld)", ref Settings.ransomEnabled,
                "Twitch-Raids, Nackideis und Genies versuchen, Kolonisten zu entführen. Der Chat hat dann " + (int)Kidnapping.RansomWindow.TotalMinutes
                + " min Zeit, das Lösegeld in Pfennig zusammenzulegen; sonst bleibt der Kolonist bei den Entführern und alle bekommen ihr Geld zurück.");
            if (Current.Game != null) DrawKidnapped(list);
            if (RaidGoals.LastEvent != null) list.Label("  Zuletzt (Ziele, Lösegeld): " + RaidGoals.LastEvent);
            list.Label("  Stärke: so viele Kämpfer, wie ein normaler Raid gleicher Bedrohung hätte, mal " + Settings.raidStrengthFactor.ToString("0.0#")
                + " (mindestens einer; der raidende Kanal ist immer dabei, die übrigen werden ausgelost)");
            Settings.raidStrengthFactor = (float)Math.Round(list.Slider(Settings.raidStrengthFactor, 0.5f, 3f) * 4f) / 4f;
            if (RicsApi.Available && RaidMinimum.LoadWarning(Raids.RicsMinRaiders) is string minRaiders) list.Label("  ⚠ " + minRaiders);
            list.GapLine();
            list.Label("Karma");
            list.CheckboxLabeled("  Karma der Zuschauer und der Kolonie", ref Settings.karmaEnabled,
                "Zuschauer: RICS-Karma (0 bis 200). Kauf von Waren +2, Killerkaninchen −20, mitmachen −10, $joinraid bei einem feindlichen Raid −10. "
                + "Kolonie (−100 bis +100): Waren +1, neuer Kolonist +5, gewähltes gutes Ereignis +5, schlechtes −5, je Kaninchen −2, je Raider −4; klingt mit der Halbwertszeit ab.");
            list.Label("  Karma der Kolonie: " + (Current.Game != null ? KarmaKeeper.ColonyText : "erst einen Spielstand laden"));
            list.CheckboxLabeled("  Neuer Kolonist nach Karma des Käufers", ref Settings.pawnFates,
                "Unter 40: schlechte Eigenschaft und schwer krank; unter 70: schlechte Eigenschaft (nie Pyromane, nie faul); ab 160: gute Eigenschaft.");
            list.TextFieldNumericLabeled("  Halbwertszeit des Kolonie-Karmas (h)", ref Settings.colonyKarmaHalfLifeHours, ref _halfLifeBuffer, 0.1f, 48f);
            list.Label("  Ausgleichende Gerechtigkeit ab ±" + (int)Settings.justiceThreshold + ", bei ±100 mit " + (int)Math.Round(Settings.justiceMaxChance * 100) + " % je Abstimmung");
            Settings.justiceThreshold = (float)Math.Round(list.Slider(Settings.justiceThreshold, 10f, 90f) / 5f) * 5f;
            Settings.justiceMaxChance = (float)Math.Round(list.Slider(Settings.justiceMaxChance, 0.1f, 1f) * 20f) / 20f;
            list.CheckboxLabeled("  Tritt ohne Abstimmung ein (aus: steht zur Wahl)", ref Settings.justiceForced,
                "Aus: Das Besondere ersetzt eine Option der Abstimmung, der Chat kann es abwenden. An: Statt der Abstimmung passiert es einfach.");

            list.GapLine();
            list.Label("Stream-Kartei (Personalakten und Kolonie-Statistik)");
            list.CheckboxLabeled("  Vorschau-Datei regelmäßig schreiben", ref Settings.karteiPreview,
                "Schreibt den Stand höchstens alle … min und nur bei Änderung nach " + KarteiExport.PreviewFolder
                + " (kartei-rimworld-pawns.json, kartei-rimworld-colony.json), ohne Twitch-Daten.");
            list.TextFieldNumericLabeled("  Höchstens alle … min", ref Settings.karteiIntervalMinutes, ref _karteiBuffer, 1, 120);
            if (list.ButtonText(Current.Game != null ? "  Vorschau jetzt schreiben" : "  Vorschau: erst einen Spielstand laden") && Current.Game != null)
                KarteiExport.BuildAndWrite(force: true);
            if (KarteiExport.LastResult != null) list.Label("  Zuletzt: " + KarteiExport.LastResult);
            bool sendBefore = Settings.karteiSend;
            list.CheckboxLabeled("  An den Server senden (Website Stream-Kartei)", ref Settings.karteiSend,
                "Schickt den Stand höchstens alle … min und nur bei Änderung an den Server (" + ServerLink.KarteiPath + ", nur lokal), "
                + "nach einem Neustart des Servers sofort erneut. Der Server veröffentlicht ihn auf der Website Stream-Kartei ohne Twitch-IDs und blendet !privat-Zuschauer aus. "
                + "Braucht den Server ab main d3a4ccc mit eingerichteter Stream-Kartei. Nicht im Testmodus.");
            list.TextFieldNumericLabeled("  Größte Sendung (KB)", ref Settings.karteiMaxKb, ref _karteiMaxKbBuffer, KarteiValidation.MinMaxKb, KarteiValidation.MaxMaxKb);
            list.Label("  So groß darf ein Stand höchstens sein, Vorgabe " + KarteiValidation.DefaultMaxKb + " KB wie beim Server. Der Server schützt damit seinen Endpunkt vor "
                + "versehentlich riesigen Anfragen. Nur erhöhen, wenn der Server mehr annimmt, sonst lehnt er ab."
                + (KarteiExport.LastSizeKb > 0 ? " Zuletzt: " + KarteiExport.LastSizeKb + " KB." : ""));
            if (!sendBefore && Settings.karteiSend) KarteiExport.OnSendEnabled();
            if (KarteiExport.LastSend != null) list.Label("  Senden: " + KarteiExport.LastSend);

            list.GapLine();
            list.Label("Killerkaninchen ($Killerkaninchen, Mitmachen mit $joinraid)");
            list.CheckboxLabeled("  kaufbar", ref Settings.rabbitsEnabled);
            list.CheckboxLabeled("  Im Chat einladen", ref Settings.rabbitChat, "Der Bot schreibt beim Kauf, wer das Kaninchen schickt und wie man mit $joinraid mitmacht.");
            list.Label("  Preis: " + (int)Math.Round(Settings.rabbitPriceShare * 100) + " % eines neuen Kolonisten = " + (Rabbits.Price?.ToString() ?? "?") + " Pfennig");
            Settings.rabbitPriceShare = (float)Math.Round(list.Slider(Settings.rabbitPriceShare, 0.1f, 2f) * 20f) / 20f;
            list.TextFieldNumericLabeled("  Beitrittsfenster (s)", ref Settings.rabbitWindowSeconds, ref _rabbitWindowBuffer, 15, 600);
            list.TextFieldNumericLabeled("  Höchstens alle … min", ref Settings.rabbitCooldownMinutes, ref _rabbitCooldownBuffer, 0, 600);
            list.Label("  Stärke: so viele Kaninchen, wie die Bedrohung trägt, mal " + Settings.rabbitStrengthFactor.ToString("0.0#") + " (der Käufer ist immer dabei)");
            Settings.rabbitStrengthFactor = (float)Math.Round(list.Slider(Settings.rabbitStrengthFactor, 0.5f, 3f) * 4f) / 4f;
            if (Rabbits.LastAttack != null) list.Label("  Zuletzt: " + Rabbits.LastAttack);

            list.GapLine();
            list.Label("Dulli-Trupp ($Dullitrupp, Mitmachen mit $joinraid)");
            list.CheckboxLabeled("  kaufbar", ref Settings.dullisEnabled,
                "Zufällige Variante: Nackidei-Raid, Tattergreis-Attacke, Weihnachtsmarktbesucher (Spiel-Winter) bzw. Kegelclub, Genies (mit Biotech), im Dezember Weihnachtswichtel. Kaum oder gar nicht bewaffnet.");
            list.Label("  Preis: " + (int)Math.Round(Settings.dulliPriceShare * 100) + " % eines neuen Kolonisten = " + (Dullis.Price?.ToString() ?? "?") + " Pfennig");
            Settings.dulliPriceShare = (float)Math.Round(list.Slider(Settings.dulliPriceShare, 0.1f, 2f) * 20f) / 20f;
            list.TextFieldNumericLabeled("  Beitrittsfenster (s)", ref Settings.dulliWindowSeconds, ref _dulliWindowBuffer, 15, 600);
            list.TextFieldNumericLabeled("  Höchstens alle … min", ref Settings.dulliCooldownMinutes, ref _dulliCooldownBuffer, 0, 600);
            list.CheckboxLabeled("  Im Chat einladen", ref Settings.dulliChat, "Der Bot schreibt beim Kauf, wer kommt und wie man mitmacht, erinnert kurz vor Schluss und nennt danach, wer mit Beute entkam.");
            list.TextFieldNumericLabeled("  Belohnung mit Beute (Pfennig)", ref Settings.dulliBonus, ref _dulliBonusBuffer, 0, 100000);
            list.TextFieldNumericLabeled("  Belohnung für den Anführer (Pfennig)", ref Settings.dulliLeaderBonus, ref _dulliLeaderBuffer, 0, 100000);
            list.Label("  Stärke: so viele, wie die Bedrohung trägt (je Variante " + (int)DulliTroop.MinPower + " bis "
                + (int)DulliTroop.MaxPower + " je Dulli), mal " + Settings.dulliStrengthFactor.ToString("0.0#") + "; mindestens die Hälfte davon und " + DulliTroop.MinTroop + ", wenn es trägt");
            Settings.dulliStrengthFactor = (float)Math.Round(list.Slider(Settings.dulliStrengthFactor, 0.5f, 3f) * 4f) / 4f;
            if (Dullis.LastAttack != null) list.Label("  Zuletzt: " + Dullis.LastAttack);
            if (Current.Game != null && Dullis.Preview() is string preview) list.Label("  " + preview);
            if ((Prefs.DevMode || Settings.testMode) && Current.Game != null)
            {
                list.Label("  Test (nur Entwickler- oder Testmodus; ohne Pfennig, Karma und Abklingzeit):");
                list.TextFieldNumericLabeled("    Simulierte Mitmacher ($joinraid)", ref Settings.dulliTestJoiners, ref _dulliTestJoinersBuffer, 0, 30);
                foreach (DulliVariant v in Enum.GetValues(typeof(DulliVariant)))
                    if (list.ButtonText("    " + DulliTroop.Title(v).TrimEnd('!') + " jetzt schicken")) Dullis.TestSpawn(v);
            }

            list.GapLine();
            list.Label("Gruß aus dem Chat ($Gruß @Name)");
            list.CheckboxLabeled("  kaufbar", ref Settings.greetEnabled,
                "Grüßt den Kolonisten eines anderen Zuschauers: +" + (int)Greetings.MoodEffect + " Stimmung für einen Tag, jeder weitere Gruß verlängert um einen Tag. Name darf leicht falsch geschrieben sein.");
            list.TextFieldNumericLabeled("  Preis (Pfennig)", ref Settings.greetPrice, ref _greetPriceBuffer, 1, 100000);

            list.GapLine();
            list.Label("Kriegsschrei ($Grrr)");
            list.CheckboxLabeled("  kaufbar", ref Settings.warCryEnabled,
                "Die Figur des Zuschauers schreit hörbar, oder ein Angreifer mit seinem Namen. Tonhöhe und Lautstärke passen zu Geschlecht, Alter, Körperbau und Wesen. Danach ist sie kurz besser im Nahkampf, schneller und spürt weniger Schmerz. Kein Karma.");
            list.TextFieldNumericLabeled("  Preis (Pfennig)", ref Settings.warCryPrice, ref _cryPriceBuffer, 1, 100000);
            list.TextFieldNumericLabeled("  Je Zuschauer höchstens alle … min", ref Settings.warCryCooldownMinutes, ref _cryCooldownBuffer, 0, 600);
            list.TextFieldNumericLabeled("  Wirkung in Sekunden (0 = nur Geräusch)", ref Settings.warCryBoostSeconds, ref _cryBoostBuffer, 0, 600);
            list.Label("  Lautstärke: " + (int)Math.Round(Settings.warCryVolume * 100) + " %");
            Settings.warCryVolume = (float)Math.Round(list.Slider(Mathf.Clamp01(Settings.warCryVolume), 0f, 1f) * 20f) / 20f;
            if ((Prefs.DevMode || Settings.testMode) && Current.Game != null)
            {
                Pawn chosen = Find.Selector.SingleSelectedThing as Pawn;
                if (list.ButtonText(chosen != null ? "    Test: ausgewählte Figur schreien lassen" : "    Test: erst eine Figur auswählen") && chosen != null && chosen.Spawned)
                    _lastCry = WarCry.Test(chosen);
                if (_lastCry != null) list.Label("    Zuletzt: " + _lastCry);
            }

            list.GapLine();
            if (RicsApi.Available && !Raids.RicsRaidsEnabled) list.Label("  ⚠ In RICS sind Twitch-Raids aus: dort „Twitch-Raids“ einschalten, sonst passiert im Spiel nichts.");
            if (EventVotes.LastResult != null) list.Label("  Zuletzt: " + EventVotes.LastResult);
            bool inGame = Current.Game != null;
            if (list.ButtonText(!inGame ? "Abstimmung: erst einen Spielstand laden" : EventVotes.UseTwitch ? "Twitch-Abstimmung jetzt starten" : "Test-Abstimmung jetzt starten") && inGame && EventVotes.Current == null)
            {
                if (!EventVotes.Start(DateTime.UtcNow)) Messages.Message(EventVotes.LastResult ?? "Keine Abstimmung möglich.", MessageTypeDefOf.RejectInput, false);
            }
        }
    }

    public partial class TwitchCompanionMod
    {
        private string _factorBuffer;
        private string _cooldownBuffer;

        /// <summary>Entführte von Hand auslösen, falls der Chat-Befehl klemmt (Nutzer, 01.01.2027).</summary>
        private static void DrawKidnapped(Listing_Standard list)
        {
            foreach (var (pawn, name, status, collecting) in RaidGoals.KidnappedColonists())
            {
                list.Label("  Entführt: " + name + " – " + status);
                if (list.ButtonText("    " + name + " jetzt zurückholen"))
                    Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                        name + " kommt sofort am Kartenrand zurück." + (collecting ? " Was der Chat schon gezahlt hat, gilt als Lösegeld." : string.Empty),
                        () =>
                        {
                            if (!RaidGoals.ReleaseByHand(pawn)) Messages.Message(name + " konnte nicht zurückgeholt werden.", MessageTypeDefOf.RejectInput, false);
                        }));
                if (collecting && list.ButtonText("    Sammlung beenden, Pfennig zurückzahlen"))
                    Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                        "Alle bekommen ihre Pfennig zurück, " + name + " bleibt bei den Entführern.", () => RaidGoals.CancelRansom(pawn)));
            }
        }

        /// <summary>Wirtschaft: Zuschaustunde, Preis-Werkzeug, Lootbox-Chancen, Wettbonus (Feature-Issues #10, #11).</summary>
        private void DrawEconomy(Listing_Standard list)
        {
            list.Label("Wirtschaft");
            if (!RicsApi.Available) { list.Label("  RICS nicht verfügbar."); return; }
            int perHour = RicsEconomy.CoinsPerHour;
            list.Label("  1 Zuschaustunde = " + perHour + " " + (RicsEconomy.CurrencyName?.Trim() ?? "Coins")
                + " (RICS: " + RicsEconomy.BaseCoinReward + " alle 2 min für aktive Zuschauer, ohne Boni)");
            if (!RicsEconomy.CurrencyIsPfennig && list.ButtonText("Währung in RICS auf „Pfennig“ umstellen"))
            {
                try { RicsEconomy.SetCurrencyPfennig(); Messages.Message("Währung heißt jetzt Pfennig.", MessageTypeDefOf.PositiveEvent, false); }
                catch (Exception ex) { Log.Error("[Twitch Companion] Währung nicht geändert: " + ex); }
            }

            list.TextFieldNumericLabeled("  Item-Faktor auf den RICS-Standardpreis", ref Settings.priceFactor, ref _factorBuffer, 1f, 100f);
            var plan = new PricePlan { ItemFactor = Settings.priceFactor };
            list.Label("  Plan: Items = Standard × " + plan.ItemFactor.ToString("0.#") + ", Tiere mindestens " + Economy.HoursToCoins(plan.AnimalMinHours, perHour)
                + ", neuer Kolonist " + Economy.HoursToCoins(plan.NewPawnHours, perHour) + ", Spargel " + Economy.HoursToCoins(plan.AsparagusMinutes / 60f, perHour) + " je Stück.");
            if (list.ButtonText("Preise nach Zuschauzeit setzen …"))
            {
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                    "Alle Item-, Tier- und Kolonistenpreise in RICS werden nach dem Plan neu gesetzt und von RICS gespeichert. Eigene Preisänderungen in RICS gehen dabei verloren. Fortfahren?",
                    () =>
                    {
                        var result = RicsEconomy.ApplyPricePlan(plan);
                        Log.Message("[Twitch Companion] Preise gesetzt: " + result);
                        Messages.Message(result.Problem == null ? "Preise gesetzt: " + result : "Preise nicht gesetzt: " + result.Problem,
                            result.Problem == null ? MessageTypeDefOf.PositiveEvent : MessageTypeDefOf.RejectInput, false);
                    }, destructive: true));
            }

            list.CheckboxLabeled("Lootbox: über " + LootboxOdds.Threshold + " nur 1 zu 20", ref Settings.lootboxOdds,
                "Sonst " + LootboxOdds.LowMin + "–" + LootboxOdds.Threshold + "; mit 5 % bis " + RicsEconomy.LootboxMax
                + " (Höchstwert aus RICS). Im Mittel etwa " + LootboxOdds.Expected(RicsEconomy.LootboxMax).ToString("0") + " je Lootbox.");
            list.GapLine();
            list.Label("Ausmisten");
            list.CheckboxLabeled("Antworten nur im Spiel (nicht im Chat)", ref Settings.repliesInGame,
                "RICS-Antworten erscheinen als Einblendung in RimWorld und sind im Stream zu sehen; der Chat bleibt frei.");
            list.CheckboxLabeled("Lootbox beim ersten Befehl automatisch öffnen", ref Settings.autoLootbox,
                "Vor dem Befehl werden offene Lootboxen geöffnet; danach steht das Guthaben in der Antwort.");
            list.Label("  Erlaubte Befehle für Zuschauer (Moderatoren und Streamer: alle; „buy“ gilt auch für $-Käufe):");
            Settings.allowedCommands = list.TextEntry(Settings.allowedCommands);
            if (list.ButtonText("  Vorgabe wiederherstellen")) Settings.allowedCommands = CommandFilter.DefaultAllowed;
            list.TextFieldNumericLabeled("  Neuer Kolonist höchstens alle … min (alle zusammen)", ref Settings.pawnCooldownMinutes, ref _cooldownBuffer, 0, 600);
            list.Label("  Warteschlange: Neue stehen vorne, anstellen einmal je Stream, geleert " + (int)QueueRules.StreamGap.TotalMinutes
                + " min nach Streamende. Angestellt in diesem Stream: " + (Settings.queueJoinedThisStream?.Count ?? 0) + ".");
            if (list.ButtonTextLabeled("  Nach !leave", Settings.leaveMode == LeaveMode.StaysAsDulli ? "bleibt als „Dulli“" : "verlässt die Kolonie"))
                Settings.leaveMode = Settings.leaveMode == LeaveMode.StaysAsDulli ? LeaveMode.Departs : LeaveMode.StaysAsDulli;
            list.Label("  Spamschutz: über 5 Befehle je Minute oder über 10 je 10 min = Verwarnung, nach 3 bis Streamende ignoriert. Ignoriert: "
                + (Settings.spamStrikes?.Count(e => e.EndsWith("=3")) ?? 0) + ".");
            list.CheckboxLabeled("  Spam-Verwarnungen im Chat", ref Settings.spamWarningsInChat,
                "An: Verwarnungen schreibt der Bot in den Chat, auch wenn Antworten sonst nur im Spiel erscheinen – wer spammt, schaut oft nicht auf den Stream. Aus: wie alle anderen Antworten.");
            list.Label("  Laden: " + string.Join(", ", ShopSelection.Default.Select(e => e.CustomName + " (max. " + RicsEconomy.ShopLimit(e) + ")")));
            if (list.ButtonText("Laden auf diese Auswahl beschränken …"))
            {
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                    "Alle anderen Items in RICS werden abgeschaltet; die ausgewählten bekommen ihren Namen und eine Grenze je Kauf. Fortfahren?",
                    () =>
                    {
                        string r = RicsEconomy.ApplyShopSelection(ShopSelection.Default);
                        Log.Message("[Twitch Companion] Laden: " + r);
                        Messages.Message("Laden: " + r, r == RicsEconomy.EmptyStore ? MessageTypeDefOf.RejectInput : MessageTypeDefOf.PositiveEvent, false);
                    }, destructive: true));
            }
            list.CheckboxLabeled("Chat kurz und auf Deutsch", ref Settings.germanChat,
                "Kurze !bal-Antwort und deutsche Fassung der fest eingebauten RICS-Texte. Die übrigen RICS-Texte kommen aus der deutschen Sprachdatei dieser Mod, wenn RimWorld auf Deutsch läuft.");
            list.CheckboxLabeled("Wettbonus: 1000 gewonnene Kanalpunkte = 1 Zuschaustunde", ref Settings.betBonus,
                "Ganze Auszahlung zählt, Verlierer verlieren nichts. Twitch meldet nur die bis zu 10 Tipper mit dem höchsten Einsatz je Ausgang.");
        }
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
