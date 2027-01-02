// SPDX-License-Identifier: AGPL-3.0-or-later
// Twitch Companion for RimWorld – Einstellungsfenster mit Reitern (Spec mod.md, „Einstellungsfenster“).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using RimWorld;
using TwitchCompanion.RimWorld.Core;
using TwitchCompanion.RimWorld.Rics;
using UnityEngine;
using Verse;

namespace TwitchCompanion.RimWorld
{
    public partial class TwitchCompanionMod
    {
        private enum Tab { Overview, Raids, Votes, Purchases, Shop, Karma, Test }

        private const float TabHeight = 32f;

        private Tab _tab = Tab.Overview;
        private readonly Dictionary<Tab, Vector2> _scroll = new Dictionary<Tab, Vector2>();
        private readonly Dictionary<Tab, float> _height = new Dictionary<Tab, float>();
        /// <summary>Angefangene Eingaben der Zahlenfelder, je Einstellung.</summary>
        private readonly Dictionary<string, string> _buffers = new Dictionary<string, string>();
        private bool _showCatalog;
        private string _lastCry;

        // Felder für die Testnachricht (nicht gespeichert)
        private string _testName = "testzuschauer";
        private string _testText = "!bal";
        private bool _testMod, _testVip, _testSub, _testPrivate;

        /// <summary>Testknöpfe nur im Entwickler- oder Testmodus.</summary>
        private static bool TestTabVisible => Prefs.DevMode || Settings.testMode;

        public override void DoSettingsWindowContents(Rect inRect)
        {
            string before = Settings.enabled + "|" + Settings.testMode + "|" + Settings.serverUrl;
            DrawSettings(inRect);
            // Geänderte Verbindungseinstellungen sofort wirksam machen, nicht erst mit der nächsten Zeile des Servers.
            if (before != Settings.enabled + "|" + Settings.testMode + "|" + Settings.serverUrl) Bridge.Link?.Reconnect();
        }

        private void DrawSettings(Rect inRect)
        {
            if (_tab == Tab.Test && !TestTabVisible) _tab = Tab.Overview;

            var body = new Rect(inRect.x, inRect.y + TabHeight, inRect.width, inRect.height - TabHeight);
            Widgets.DrawMenuSection(body);
            var tabs = new List<TabRecord>
            {
                Record("Übersicht", Tab.Overview),
                Record("Raids", Tab.Raids),
                Record("Abstimmung", Tab.Votes),
                Record("Käufe", Tab.Purchases),
                Record("Laden & Chat", Tab.Shop),
                Record("Karma & Kartei", Tab.Karma),
            };
            if (TestTabVisible) tabs.Add(Record("Test", Tab.Test));
            TabDrawer.DrawTabs(body, tabs);

            Tab tab = _tab; // Ein Klick wirkt erst im nächsten Bild, sonst passte die gemerkte Höhe nicht.
            Rect inner = body.ContractedBy(12f);
            Vector2 scroll = _scroll.TryGetValue(tab, out Vector2 s) ? s : Vector2.zero;
            var view = new Rect(0f, 0f, inner.width - 20f, _height.TryGetValue(tab, out float h) ? h : 1600f);
            Widgets.BeginScrollView(inner, ref scroll, view);
            // Eine Spalte: Sonst bricht Listing_Standard bei zu viel Inhalt in eine zweite Spalte rechts außerhalb des Fensters um,
            // CurHeight misst nur noch diese Spalte und das Fenster scrollt nicht mehr.
            var list = new Listing_Standard { maxOneColumn = true };
            list.Begin(view);
            switch (tab)
            {
                case Tab.Raids: DrawRaids(list); break;
                case Tab.Votes: DrawVotes(list); break;
                case Tab.Purchases: DrawPurchases(list); break;
                case Tab.Shop: DrawShop(list); break;
                case Tab.Karma: DrawKarma(list); DrawKartei(list); break;
                case Tab.Test: DrawTest(list); break;
                default: DrawOverview(list); break;
            }
            _height[tab] = Math.Max(inner.height, list.CurHeight + 20f);
            list.End();
            Widgets.EndScrollView();
            _scroll[tab] = scroll;
        }

        private TabRecord Record(string label, Tab tab) => new TabRecord(label, () => _tab = tab, _tab == tab);

        // ---- Bausteine ----

        private static void Section(Listing_Standard list, string title, bool first = false)
        {
            if (!first) list.GapLine(18f);
            Text.Font = GameFont.Medium;
            list.Label(title);
            Text.Font = GameFont.Small;
            list.Gap(4f);
        }

        /// <summary>Erklärung oder Zustand, grau abgesetzt von den Einstellungen.</summary>
        private static void Hint(Listing_Standard list, string text) => Colored(list, text, new Color(0.7f, 0.7f, 0.7f));

        private static void Warn(Listing_Standard list, string text) => Colored(list, "⚠ " + text, Color.yellow);

        private static void Colored(Listing_Standard list, string text, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            list.Label(text);
            GUI.color = old;
        }

        private void Number(Listing_Standard list, string label, string key, ref int value, float min, float max, string tip = null)
        {
            if (NumberRow(list, label, key, value.ToString(CultureInfo.InvariantCulture), min, max, true, tip, out float entered)) value = (int)entered;
        }

        private void Number(Listing_Standard list, string label, string key, ref float value, float min, float max, string tip = null)
        {
            if (NumberRow(list, label, key, value.ToString("0.###"), min, max, false, tip, out float entered)) value = entered;
        }

        /// <summary>
        /// Zahlenfeld: Beschriftung links, schmales Feld rechts. Wahr bei einer neuen Zahl im erlaubten Bereich (<see cref="NumberInput"/>);
        /// bis dahin gilt der alte Wert und die Eingabe ist rot. Nach dem Verlassen zeigt das Feld wieder, was gilt.
        /// </summary>
        private bool NumberRow(Listing_Standard list, string label, string key, string current, float min, float max, bool whole, string tip, out float entered)
        {
            const float field = 90f;
            float width = list.ColumnWidth - field - 10f;
            Rect row = list.GetRect(Math.Max(24f, Text.CalcHeight(label, width)));
            Widgets.Label(new Rect(row.x, row.y, width, row.height), label);

            string control = "TwitchCompanion." + key;
            if (GUI.GetNameOfFocusedControl() != control) _buffers.Remove(key);
            string shown = _buffers.TryGetValue(key, out string buffer) ? buffer : current;
            Color old = GUI.color;
            if (!NumberInput.TryRead(shown, min, max, whole, out _)) GUI.color = new Color(1f, 0.45f, 0.45f);
            GUI.SetNextControlName(control);
            string text = Widgets.TextField(new Rect(row.xMax - field, row.y, field, 24f), shown);
            GUI.color = old;

            string range = "Erlaubt: " + min.ToString("0.##") + " bis " + max.ToString("0.##") + ".";
            TooltipHandler.TipRegion(row, tip == null ? range : tip + "\n" + range);
            list.Gap(4f);
            entered = 0f;
            if (text == shown) return false;
            _buffers[key] = text;
            return NumberInput.TryRead(text, min, max, whole, out entered);
        }

        /// <summary>Textfeld: Beschriftung links, Feld über die rechte Hälfte.</summary>
        private static string TextRow(Listing_Standard list, string label, string value)
        {
            Rect row = list.GetRect(24f);
            Widgets.Label(row.LeftHalf(), label);
            value = Widgets.TextField(row.RightHalf(), value);
            list.Gap(4f);
            return value;
        }

        /// <summary>Regler mit Beschriftung darüber; rastet auf 1/<paramref name="steps"/> ein.</summary>
        private static void Slide(Listing_Standard list, string label, ref float value, float min, float max, float steps)
        {
            list.Label(label);
            value = (float)Math.Round(list.Slider(Mathf.Clamp(value, min, max), min, max) * steps) / steps;
        }

        // ---- Übersicht ----

        private void DrawOverview(Listing_Standard list)
        {
            ServerLink link = Bridge.Link;
            DrawWarnings(list, link);

            Section(list, "Von Hand eingreifen", first: true);
            if (Current.Game == null) Hint(list, "Erst einen Spielstand laden.");
            else
            {
                DrawKidnapped(list);
                if (EventVotes.Current != null) list.Label("Abstimmung läuft: " + string.Join(" · ", EventVotes.Current.OptionTitles));
                else if (list.ButtonText(EventVotes.UseTwitch ? "Twitch-Abstimmung jetzt starten" : "Test-Abstimmung jetzt starten")
                    && !EventVotes.Start(DateTime.UtcNow))
                    Messages.Message(EventVotes.LastResult ?? "Keine Abstimmung möglich.", MessageTypeDefOf.RejectInput, false);
            }

            Section(list, "Status");
            if (Settings.testMode) list.Label("Verbindung: Testmodus (ohne Server)");
            else if (link == null) list.Label("Verbindung: nicht gestartet");
            else if (link.Connected) list.Label("Verbindung: verbunden seit " + link.ConnectedSinceUtc?.ToLocalTime().ToString("HH:mm:ss"));
            else list.Label("Verbindung: nicht verbunden" + (link.LastError != null ? " – " + link.LastError : string.Empty));
            if (link != null && !Settings.testMode)
            {
                ChannelInfo ch = link.Channel;
                string cat = ch != null ? "„" + (ch.Category ?? "unbekannt") + "“" + (ch.Live ? ", live" : ", nicht live") : (link.ChannelProblem ?? "unbekannt");
                list.Label("Kategorie: " + cat + (link.GateOpen ? " → Befehle und Coins an" : " → Befehle und Coins aus"));
                Hint(list, "Weitergeleitet: " + Bridge.Forwarded + ", wegen Kategorie verworfen: " + Bridge.BlockedByCategory
                    + ", !privat: " + Bridge.PrivateIgnored);
                Hint(list, "Gesendet: " + link.SentCount + ", wartend: " + link.PendingSends + ", verworfen: " + link.DroppedSendCount);
                if (Bridge.LastActivitySummary != null) Hint(list, "Coins: " + Bridge.LastActivitySummary);
            }
            Hint(list, "Brücke: " + (Bridge.IsActive ? "aktiv" : "aus") + ", RICS: " + (RicsApi.Available ? "gefunden" : "nicht nutzbar")
                + ", Mod-Version: " + (Bridge.ModVersion ?? "unbekannt") + " (beim Server „" + ClientInfo.Name + "“)");

            Section(list, "Verbindung");
            list.CheckboxLabeled("Brücke aktiv", ref Settings.enabled,
                "RICS bekommt Befehle über den Server und antwortet über ihn. In RICS keinen Twitch-Token eintragen.");
            list.CheckboxLabeled("Nur in der Twitch-Kategorie RimWorld", ref Settings.requireCategory,
                "Befehle, Käufe und Coins nur, solange der Server die Kategorie RimWorld meldet. Ausschalten nur, wenn der Server die Kategorie noch nicht liefern kann.");
            list.CheckboxLabeled("Testmodus (ohne Server)", ref Settings.testMode,
                "Keine Serververbindung. Antworten von RICS gehen ins Log statt in den Chat. Testnachrichten können im Reiter „Test“ eingespeist werden.");
            Settings.serverUrl = TextRow(list, "Server-Adresse", Settings.serverUrl);
            if (Bridge.ServerUrlOverridden) Hint(list, "Gerade überschrieben durch die Befehlszeile: " + Bridge.ServerUrl);
        }

        /// <summary>Alles, was im Stream stören würde, zuerst und an einer Stelle.</summary>
        private static void DrawWarnings(Listing_Standard list, ServerLink link)
        {
            var warnings = new List<string>();
            if (!RicsApi.Available) warnings.Add("RICS ist nicht nutzbar: " + RicsApi.Problem);
            if (!Settings.enabled) warnings.Add("Die Brücke ist aus: Befehle aus dem Chat kommen nicht an.");
            if (Settings.testMode) warnings.Add("Der Testmodus ist an: Die Mod hört nicht auf den Chat.");
            else if (Settings.enabled && link != null && !link.Connected) warnings.Add("Keine Verbindung zum Server.");
            if (RicsApi.Available && Settings.twitchRaids && !Raids.RicsRaidsEnabled) warnings.Add(RicsRaidsOff);
            if (RicsApi.Available && RaidMinimum.LoadWarning(Raids.RicsMinRaiders) is string minRaiders) warnings.Add(minRaiders);
            if (!Settings.testMode && link?.LastSendError != null) warnings.Add("Letzter Sendefehler: " + link.LastSendError);
            if (!string.IsNullOrEmpty(Bridge.LastError)) warnings.Add("Letzter Fehler: " + Bridge.LastError);
            if (warnings.Count == 0) return;
            foreach (string w in warnings) Warn(list, w);
            list.Gap();
        }

        private const string RicsRaidsOff = "In RICS sind Twitch-Raids aus: dort „Twitch-Raids“ einschalten, sonst passiert im Spiel nichts.";

        /// <summary>Entführte von Hand auslösen, falls der Chat-Befehl klemmt (Nutzer, 01.01.2027).</summary>
        private static void DrawKidnapped(Listing_Standard list)
        {
            bool any = false;
            foreach (var (pawn, name, status, collecting) in RaidGoals.KidnappedColonists())
            {
                any = true;
                list.Label("Entführt: " + name + " – " + status);
                if (list.ButtonText(name + " jetzt zurückholen"))
                    Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                        name + " kommt sofort am Kartenrand zurück." + (collecting ? " Was der Chat schon gezahlt hat, gilt als Lösegeld." : string.Empty),
                        () =>
                        {
                            if (!RaidGoals.ReleaseByHand(pawn)) Messages.Message(name + " konnte nicht zurückgeholt werden.", MessageTypeDefOf.RejectInput, false);
                        }));
                if (collecting && list.ButtonText("Sammlung für " + name + " beenden, Pfennig zurückzahlen"))
                    Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                        "Alle bekommen ihre Pfennig zurück, " + name + " bleibt bei den Entführern.", () => RaidGoals.CancelRansom(pawn)));
            }
            if (!any) Hint(list, "Gerade ist niemand entführt. Sonst stehen hier Knöpfe zum Zurückholen und zum Beenden der Lösegeld-Sammlung.");
        }

        // ---- Raids ----

        private static void DrawRaids(Listing_Standard list)
        {
            Section(list, "Twitch-Raids", first: true);
            if (RicsApi.Available && !Raids.RicsRaidsEnabled) Warn(list, RicsRaidsOff);
            if (RicsApi.Available && RaidMinimum.LoadWarning(Raids.RicsMinRaiders) is string minRaiders) Warn(list, minRaiders);
            list.CheckboxLabeled("Eingehende Raids im Spiel", ref Settings.twitchRaids,
                "Der Server meldet einen Raid, die Mod öffnet das RICS-Beitrittsfenster; mit dabei ist nur, wer $joinraid schreibt. Der Anführer heißt wie der raidende Kanal. "
                + "Wer schon einen Kolonisten hat, heißt im Raid „Der böse …“ und ist Feind seines Kolonisten.");
            list.CheckboxLabeled("Im Chat einladen", ref Settings.raidChat, "Der Bot schreibt, sobald das Beitrittsfenster offen ist, wie man mit $joinraid mitmacht.");
            Slide(list, "Stärke: " + Settings.raidStrengthFactor.ToString("0.0#") + " × normaler Raid", ref Settings.raidStrengthFactor, 0.5f, 3f, 4f);
            Hint(list, "So viele Kämpfer, wie ein normaler Raid gleicher Bedrohung hätte, mal diesem Wert. Mindestens einer; der raidende Kanal ist immer dabei, die übrigen werden ausgelost.");
            Hint(list, "Folgeraid nach einem Angriff: bis " + (int)RaidRules.PeacefulWithin.TotalMinutes + " min friedlich (Besuch), bis "
                + (int)RaidRules.HalfWithin.TotalMinutes + " min halbe Stärke, bis " + (int)RaidRules.VoteWithin.TotalMinutes + " min stimmt der Chat ab (ohne Ergebnis halbe Stärke).");
            if (Raids.LastAttackUtc.HasValue) Hint(list, "Letzter Angriff: " + Raids.LastAttackUtc.Value.ToLocalTime().ToString("HH:mm"));
            if (Raids.LastRaid != null) Hint(list, "Zuletzt: " + Raids.LastRaid);

            Section(list, "Entführung");
            list.CheckboxLabeled("Lösegeld im Chat sammeln ($lösegeld)", ref Settings.ransomEnabled,
                "Twitch-Raids, Nackideis und Genies versuchen, Kolonisten zu entführen. Der Chat hat dann " + (int)Kidnapping.RansomWindow.TotalMinutes
                + " min Zeit, das Lösegeld in Pfennig zusammenzulegen; sonst bleibt der Kolonist bei den Entführern und alle bekommen ihr Geld zurück.");
            Hint(list, "Klemmt der Befehl, lassen sich Entführte im Reiter „Übersicht“ von Hand zurückholen.");
            if (RaidGoals.LastEvent != null) Hint(list, "Zuletzt (Ziele, Lösegeld): " + RaidGoals.LastEvent);
        }

        // ---- Abstimmung ----

        /// <summary>Ereignis-Abstimmung: Der Erzähler schlägt vor, der Chat wählt (Stufe 3, Feature-Issue #4).</summary>
        private void DrawVotes(Listing_Standard list)
        {
            Section(list, "Ereignis-Abstimmung", first: true);
            list.CheckboxLabeled("Der Chat stimmt über Ereignisse ab", ref Settings.eventVotes,
                "Der Erzähler schlägt Ereignisse aus der Liste der Mod vor, der Chat wählt, der Gewinner wird ausgelöst. "
                + "Abgestimmt wird über eine echte Twitch-Abstimmung, die der Server startet; im Testmodus über eine Test-Abstimmung im Spiel (Stimmen per Klick, sonst Zufall).");
            list.CheckboxLabeled("Über Twitch abstimmen (Server)", ref Settings.eventTwitchPoll,
                "Aus: Test-Abstimmung im Spiel, auch mit Server. Der Server braucht den Scope channel:manage:polls und eine neue Anmeldung (/login).");
            list.CheckboxLabeled("Einblendung im Spiel", ref Settings.eventOverlay, "Fenster oben mit Optionen und Restzeit; im Test mit Knöpfen für Stimmen.");
            if (EventVotes.Current != null) list.Label("Läuft: " + string.Join(" · ", EventVotes.Current.OptionTitles));
            if (EventVotes.Pending != null) list.Label("Wartet: " + EventVotes.Pending.Label + " (Ruhe nach Ereignis des Spiel-Erzählers)");
            if (EventVotes.LastResult != null) Hint(list, "Zuletzt: " + EventVotes.LastResult);
            Hint(list, "Sofort starten: Reiter „Übersicht“.");

            Section(list, "Zeiten");
            Number(list, "Erste Abstimmung frühestens … min nach Streambeginn", nameof(Settings.eventGraceMinutes), ref Settings.eventGraceMinutes, 0, 600);
            Number(list, "Abstand zwischen Abstimmungen (min)", nameof(Settings.eventIntervalMinutes), ref Settings.eventIntervalMinutes, 1, 240);
            Number(list, "Ruhe nach Ereignis des Spiel-Erzählers (min)", nameof(Settings.eventQuietMinutes), ref Settings.eventQuietMinutes, 0, 120);
            Number(list, "Dauer der Abstimmung (s)", nameof(Settings.eventVoteSeconds), ref Settings.eventVoteSeconds, VoteRound.MinSeconds, VoteRound.MaxSeconds);

            Section(list, "Auswahl");
            Number(list, "Optionen je Abstimmung", nameof(Settings.eventOptions), ref Settings.eventOptions, EventPlanner.MinOptions, EventPlanner.MaxOptions);
            Hint(list, "Je Runde: ein gutes, ein schlechtes, „Nichts passiert“ oder „Wetterwechsel“, dann neutrale. Nichts Verheerendes, nichts extrem Gutes; Gewinner kommen im selben Stream nicht wieder"
                + " (bisher " + (Settings.eventsUsedThisStream?.Count ?? 0) + ").");
            if (list.ButtonText(_showCatalog ? "Ereignisliste ausblenden" : "Ereignisliste zeigen (" + EventCatalog.Default.Count + ")")) _showCatalog = !_showCatalog;
            if (!_showCatalog) return;
            if (Current.Game == null) Hint(list, "Erst einen Spielstand laden.");
            else foreach (string line in EventVotes.CatalogStatus()) list.Label("  " + line);
        }

        // ---- Käufe ----

        private void DrawPurchases(Listing_Standard list)
        {
            Section(list, "Killerkaninchen ($Killerkaninchen)", first: true);
            list.CheckboxLabeled("Kaufbar", ref Settings.rabbitsEnabled, "Mitmachen mit $joinraid.");
            list.CheckboxLabeled("Im Chat einladen", ref Settings.rabbitChat, "Der Bot schreibt beim Kauf, wer das Kaninchen schickt und wie man mit $joinraid mitmacht.");
            Slide(list, PriceText(Settings.rabbitPriceShare, Rabbits.Price?.ToString()), ref Settings.rabbitPriceShare, 0.1f, 2f, 20f);
            Slide(list, "Stärke: " + Settings.rabbitStrengthFactor.ToString("0.0#") + " × was die Bedrohung trägt (der Käufer ist immer dabei)",
                ref Settings.rabbitStrengthFactor, 0.5f, 3f, 4f);
            Number(list, "Zeit zum Mitmachen (s)", nameof(Settings.rabbitWindowSeconds), ref Settings.rabbitWindowSeconds, 15, 600);
            Number(list, "Höchstens alle … min", nameof(Settings.rabbitCooldownMinutes), ref Settings.rabbitCooldownMinutes, 0, 600);
            if (Rabbits.LastAttack != null) Hint(list, "Zuletzt: " + Rabbits.LastAttack);

            Section(list, "Dulli-Trupp ($Dullitrupp)");
            list.CheckboxLabeled("Kaufbar", ref Settings.dullisEnabled, "Mitmachen mit $joinraid. Zufällige Variante, je nach Jahreszeit und Erweiterungen: "
                + string.Join(", ", Enum.GetValues(typeof(DulliVariant)).Cast<DulliVariant>().Select(v => DulliTroop.Title(v).TrimEnd('!'))) + ".");
            list.CheckboxLabeled("Im Chat einladen", ref Settings.dulliChat, "Der Bot schreibt beim Kauf, wer kommt und wie man mitmacht, erinnert kurz vor Schluss und nennt danach, wer mit Beute entkam.");
            Slide(list, PriceText(Settings.dulliPriceShare, Dullis.Price?.ToString()), ref Settings.dulliPriceShare, 0.1f, 2f, 20f);
            Slide(list, "Stärke: " + Settings.dulliStrengthFactor.ToString("0.0#") + " × was die Bedrohung trägt", ref Settings.dulliStrengthFactor, 0.5f, 3f, 4f);
            Hint(list, "Je nach Variante zählt ein Dulli " + (int)DulliTroop.MinPower + " bis " + (int)DulliTroop.MaxPower
                + " Punkte. Es kommt mindestens die Hälfte und mindestens " + DulliTroop.MinTroop + ", wenn die Bedrohung es trägt.");
            if (Current.Game != null && Dullis.Preview() is string preview) Hint(list, preview);
            Number(list, "Zeit zum Mitmachen (s)", nameof(Settings.dulliWindowSeconds), ref Settings.dulliWindowSeconds, 15, 600);
            Number(list, "Höchstens alle … min", nameof(Settings.dulliCooldownMinutes), ref Settings.dulliCooldownMinutes, 0, 600);
            Number(list, "Belohnung mit Beute (Pfennig)", nameof(Settings.dulliBonus), ref Settings.dulliBonus, 0, 100000);
            Number(list, "Belohnung für den Anführer (Pfennig)", nameof(Settings.dulliLeaderBonus), ref Settings.dulliLeaderBonus, 0, 100000);
            if (Dullis.LastAttack != null) Hint(list, "Zuletzt: " + Dullis.LastAttack);

            Section(list, "Gruß ($Gruß @Name)");
            list.CheckboxLabeled("Kaufbar", ref Settings.greetEnabled,
                "Grüßt den Kolonisten eines anderen Zuschauers: +" + (int)Greetings.MoodEffect + " Stimmung für einen Tag, jeder weitere Gruß verlängert um einen Tag. Name darf leicht falsch geschrieben sein.");
            Number(list, "Preis (Pfennig)", nameof(Settings.greetPrice), ref Settings.greetPrice, 1, 100000);

            Section(list, "Kriegsschrei ($Grrr)");
            list.CheckboxLabeled("Kaufbar", ref Settings.warCryEnabled,
                "Die Figur des Zuschauers schreit hörbar, oder ein Angreifer mit seinem Namen. Tonhöhe und Lautstärke passen zu Geschlecht, Alter, Körperbau und Wesen. Danach ist sie kurz besser im Nahkampf, schneller und spürt weniger Schmerz. Kein Karma.");
            Slide(list, "Lautstärke: " + (int)Math.Round(Settings.warCryVolume * 100) + " %", ref Settings.warCryVolume, 0f, 1f, 20f);
            Number(list, "Preis (Pfennig)", nameof(Settings.warCryPrice), ref Settings.warCryPrice, 1, 100000);
            Number(list, "Je Zuschauer höchstens alle … min", nameof(Settings.warCryCooldownMinutes), ref Settings.warCryCooldownMinutes, 0, 600);
            Number(list, "Wirkung in Sekunden (0 = nur Geräusch)", nameof(Settings.warCryBoostSeconds), ref Settings.warCryBoostSeconds, 0, 600);
        }

        private static string PriceText(float share, string price)
            => "Preis: " + (int)Math.Round(share * 100) + " % eines neuen Kolonisten = " + (price ?? "?") + " Pfennig";

        // ---- Laden & Chat ----

        /// <summary>Wirtschaft: Zuschaustunde, Preis-Werkzeug, Lootbox-Chancen, Wettbonus (Feature-Issues #10, #11); Chat und neue Kolonisten.</summary>
        private void DrawShop(Listing_Standard list)
        {
            if (!RicsApi.Available) { Warn(list, "RICS ist nicht nutzbar: " + RicsApi.Problem); return; }

            Section(list, "Pfennig und Preise", first: true);
            int perHour = RicsEconomy.CoinsPerHour;
            list.Label("1 Zuschaustunde = " + perHour + " " + (RicsEconomy.CurrencyName?.Trim() ?? "Coins")
                + " (RICS: " + RicsEconomy.BaseCoinReward + " alle 2 min für aktive Zuschauer, ohne Boni)");
            if (!RicsEconomy.CurrencyIsPfennig && list.ButtonText("Währung in RICS auf „Pfennig“ umstellen"))
            {
                try { RicsEconomy.SetCurrencyPfennig(); Messages.Message("Währung heißt jetzt Pfennig.", MessageTypeDefOf.PositiveEvent, false); }
                catch (Exception ex) { Log.Error("[Twitch Companion] Währung nicht geändert: " + ex); }
            }
            list.CheckboxLabeled("Wettbonus: 1000 gewonnene Kanalpunkte = 1 Zuschaustunde", ref Settings.betBonus,
                "Ganze Auszahlung zählt, Verlierer verlieren nichts. Twitch meldet nur die bis zu 10 Tipper mit dem höchsten Einsatz je Ausgang.");
            list.CheckboxLabeled("Lootbox: über " + LootboxOdds.Threshold + " nur 1 zu 20", ref Settings.lootboxOdds,
                "Sonst " + LootboxOdds.LowMin + "–" + LootboxOdds.Threshold + "; mit 5 % bis " + RicsEconomy.LootboxMax
                + " (Höchstwert aus RICS). Im Mittel etwa " + LootboxOdds.Expected(RicsEconomy.LootboxMax).ToString("0") + " je Lootbox.");
            list.CheckboxLabeled("Lootbox beim ersten Befehl automatisch öffnen", ref Settings.autoLootbox,
                "Vor dem Befehl werden offene Lootboxen geöffnet; danach steht das Guthaben in der Antwort.");

            Section(list, "Laden");
            list.Label("Im Angebot: " + string.Join(", ", ShopSelection.Default.Select(e => e.CustomName + " (max. " + RicsEconomy.ShopLimit(e) + ")")));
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
            Number(list, "Item-Faktor auf den RICS-Standardpreis", nameof(Settings.priceFactor), ref Settings.priceFactor, 1f, 100f);
            var plan = new PricePlan { ItemFactor = Settings.priceFactor };
            Hint(list, "Plan: Items = Standard × " + plan.ItemFactor.ToString("0.#") + ", Tiere mindestens " + Economy.HoursToCoins(plan.AnimalMinHours, perHour)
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

            Section(list, "Neue Kolonisten");
            Number(list, "Neuer Kolonist höchstens alle … min (alle zusammen)", nameof(Settings.pawnCooldownMinutes), ref Settings.pawnCooldownMinutes, 0, 600);
            if (list.ButtonTextLabeled("Nach $leave", Settings.leaveMode == LeaveMode.StaysAsDulli ? "bleibt als „Dulli“" : "verlässt die Kolonie"))
                Settings.leaveMode = Settings.leaveMode == LeaveMode.StaysAsDulli ? LeaveMode.Departs : LeaveMode.StaysAsDulli;
            Hint(list, "Warteschlange: Neue stehen vorne, anstellen einmal je Stream, geleert " + (int)QueueRules.StreamGap.TotalMinutes
                + " min nach Streamende. Angestellt in diesem Stream: " + (Settings.queueJoinedThisStream?.Count ?? 0) + ".");

            Section(list, "Chat");
            list.CheckboxLabeled("Antworten nur im Spiel (nicht im Chat)", ref Settings.repliesInGame,
                "RICS-Antworten erscheinen als Einblendung in RimWorld und sind im Stream zu sehen; der Chat bleibt frei.");
            list.CheckboxLabeled("Antworten kurz und auf Deutsch", ref Settings.germanChat,
                "Kurze !bal-Antwort und deutsche Fassung der fest eingebauten RICS-Texte. Die übrigen RICS-Texte kommen aus der deutschen Sprachdatei dieser Mod, wenn RimWorld auf Deutsch läuft.");
            list.CheckboxLabeled("Spam-Verwarnungen im Chat", ref Settings.spamWarningsInChat,
                "An: Verwarnungen schreibt der Bot in den Chat, auch wenn Antworten sonst nur im Spiel erscheinen – wer spammt, schaut oft nicht auf den Stream. Aus: wie alle anderen Antworten.");
            Hint(list, "Spamschutz: über 5 Befehle je Minute oder über 10 je 10 min = Verwarnung, nach 3 bis Streamende ignoriert. Ignoriert: "
                + (Settings.spamStrikes?.Count(e => e.EndsWith("=3")) ?? 0) + ".");
            list.Label("Erlaubte Befehle für Zuschauer (Moderatoren und Streamer: alle; „buy“ gilt auch für $-Käufe):");
            Settings.allowedCommands = list.TextEntry(Settings.allowedCommands);
            if (list.ButtonText("Vorgabe wiederherstellen")) Settings.allowedCommands = CommandFilter.DefaultAllowed;
        }

        // ---- Karma & Kartei ----

        private void DrawKarma(Listing_Standard list)
        {
            Section(list, "Karma", first: true);
            list.CheckboxLabeled("Karma der Zuschauer und der Kolonie", ref Settings.karmaEnabled,
                "Zuschauer: RICS-Karma (0 bis 200). Kauf von Waren +2, Killerkaninchen −20, mitmachen −10, $joinraid bei einem feindlichen Raid −10. "
                + "Kolonie (−100 bis +100): Waren +1, neuer Kolonist +5, gewähltes gutes Ereignis +5, schlechtes −5, je Kaninchen −2, je Raider −4; klingt mit der Halbwertszeit ab.");
            list.CheckboxLabeled("Neuer Kolonist nach Karma des Käufers", ref Settings.pawnFates,
                "Unter 40: schlechte Eigenschaft und schwer krank; unter 70: schlechte Eigenschaft (nie Pyromane, nie faul); ab 160: gute Eigenschaft.");
            list.Label("Karma der Kolonie: " + (Current.Game != null ? KarmaKeeper.ColonyText : "erst einen Spielstand laden"));
            Number(list, "Halbwertszeit des Kolonie-Karmas (h)", nameof(Settings.colonyKarmaHalfLifeHours), ref Settings.colonyKarmaHalfLifeHours, 0.1f, 48f);

            Section(list, "Ausgleichende Gerechtigkeit");
            Slide(list, "Ab Kolonie-Karma ±" + (int)Settings.justiceThreshold, ref Settings.justiceThreshold, 10f, 90f, 0.2f);
            Slide(list, "Chance bei ±100: " + (int)Math.Round(Settings.justiceMaxChance * 100) + " % je Abstimmung", ref Settings.justiceMaxChance, 0.1f, 1f, 20f);
            list.CheckboxLabeled("Tritt ohne Abstimmung ein (aus: steht zur Wahl)", ref Settings.justiceForced,
                "Aus: Das Besondere ersetzt eine Option der Abstimmung, der Chat kann es abwenden. An: Statt der Abstimmung passiert es einfach.");
        }

        private void DrawKartei(Listing_Standard list)
        {
            Section(list, "Stream-Kartei (Personalakten und Kolonie-Statistik)");
            bool sendBefore = Settings.karteiSend;
            list.CheckboxLabeled("An den Server senden (Website Stream-Kartei)", ref Settings.karteiSend,
                "Schickt den Stand höchstens alle … min und nur bei Änderung an den Server (" + ServerLink.KarteiPath + ", nur lokal), "
                + "nach einem Neustart des Servers sofort erneut. Der Server veröffentlicht ihn auf der Website Stream-Kartei ohne Twitch-IDs und blendet !privat-Zuschauer aus. "
                + "Braucht den Server ab main d3a4ccc mit eingerichteter Stream-Kartei. Nicht im Testmodus.");
            if (!sendBefore && Settings.karteiSend) KarteiExport.OnSendEnabled();
            if (KarteiExport.LastSend != null) Hint(list, "Senden: " + KarteiExport.LastSend);
            Number(list, "Höchstens alle … min", nameof(Settings.karteiIntervalMinutes), ref Settings.karteiIntervalMinutes, 1, 120, "Gilt für das Senden und die Vorschau-Datei.");
            Number(list, "Größte Sendung (KB)", nameof(Settings.karteiMaxKb), ref Settings.karteiMaxKb, KarteiValidation.MinMaxKb, KarteiValidation.MaxMaxKb,
                "So groß darf ein Stand höchstens sein. Der Server schützt damit seinen Endpunkt vor versehentlich riesigen Anfragen.");
            Hint(list, "Vorgabe " + KarteiValidation.DefaultMaxKb + " KB wie beim Server. Nur erhöhen, wenn der Server mehr annimmt, sonst lehnt er ab."
                + (KarteiExport.LastSizeKb > 0 ? " Zuletzt: " + KarteiExport.LastSizeKb + " KB." : ""));
            list.CheckboxLabeled("Vorschau-Datei regelmäßig schreiben", ref Settings.karteiPreview,
                "Schreibt den Stand höchstens alle … min und nur bei Änderung nach " + KarteiExport.PreviewFolder
                + " (kartei-rimworld-pawns.json, kartei-rimworld-colony.json), ohne Twitch-Daten.");
            if (list.ButtonText(Current.Game != null ? "Vorschau jetzt schreiben" : "Vorschau: erst einen Spielstand laden") && Current.Game != null)
                KarteiExport.BuildAndWrite(force: true);
            if (KarteiExport.LastResult != null) Hint(list, "Zuletzt: " + KarteiExport.LastResult);
        }

        // ---- Test ----

        private void DrawTest(Listing_Standard list)
        {
            bool inGame = Current.Game != null;
            Hint(list, "Nur im Entwickler- oder Testmodus sichtbar. Die Knöpfe wirken sofort im laufenden Spiel: vorher speichern.");
            if (!inGame) Warn(list, "Erst einen Spielstand laden.");
            else
            {
                Section(list, "Eigene Ereignisse");
                foreach (CatalogEntry e in EventCatalog.Default.Where(x => x.IsOwn))
                    if (list.ButtonText("Jetzt auslösen: " + e.OwnLabel) && !EventVotes.Fire(new EventCandidate { DefName = e.DefName }))
                        Messages.Message(e.OwnLabel + " geht gerade nicht.", MessageTypeDefOf.RejectInput, false);

                Section(list, "Dulli-Trupp");
                Hint(list, "Ohne Pfennig, Karma und Abklingzeit.");
                Number(list, "Simulierte Mitmacher ($joinraid)", nameof(Settings.dulliTestJoiners), ref Settings.dulliTestJoiners, 0, 30);
                foreach (DulliVariant v in Enum.GetValues(typeof(DulliVariant)))
                    if (list.ButtonText("Jetzt schicken: " + DulliTroop.Title(v).TrimEnd('!'))) Dullis.TestSpawn(v);

                Section(list, "Kriegsschrei");
                Pawn chosen = Find.Selector.SingleSelectedThing as Pawn;
                if (list.ButtonText(chosen != null ? "Ausgewählte Figur schreien lassen" : "Erst eine Figur auswählen") && chosen != null && chosen.Spawned)
                    _lastCry = WarCry.Test(chosen);
                if (_lastCry != null) Hint(list, "Zuletzt: " + _lastCry);
            }

            Section(list, "Testnachricht einspeisen");
            if (!Settings.testMode) { Hint(list, "Geht nur im Testmodus (Reiter „Übersicht“)."); return; }
            Hint(list, "Läuft wie eine Chatnachricht durch RICS.");
            _testName = TextRow(list, "Login", _testName);
            _testText = TextRow(list, "Text", _testText);
            list.CheckboxLabeled("Moderator", ref _testMod);
            list.CheckboxLabeled("VIP", ref _testVip);
            list.CheckboxLabeled("Subscriber", ref _testSub);
            list.CheckboxLabeled("!privat", ref _testPrivate);
            if (!list.ButtonText("Einspeisen") || !inGame) return;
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
}
