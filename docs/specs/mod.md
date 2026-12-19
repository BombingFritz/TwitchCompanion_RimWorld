# Spec: Twitch Companion for RimWorld (Mod)

**Status:** Entwurf (19.11.2026), noch nicht vereinbart. Entscheidungen: [ADR 0001](../adr/0001-ergaenzung-zu-rics.md). Offene Fragen: [OFFEN.md](../OFFEN.md). Grundlage ist RICS (Nutzer, 19.11.2026: „lass uns auf RICS umschwenken“); geprüft am Quellcode von RICS (Branch `1.6`, Version 1.57, Stand in `ARCHITEKTUR.md`); RICS 1.56 startet beim Nutzer ohne Twitch-Token und lädt einen Spielstand ohne Fehler (20.11.2026).

## Ziel
Zuschauer spielen RimWorld über die Mod **RICS** ([CAP] Rimworld Interactive Chat Service, `ekudram/-cap-RimworldInteractiveChatServices`, AGPL-3.0) mit, ohne dass RICS selbst mit Twitch spricht. Alles, was Twitch betrifft, läuft über den Twitch Companion JS server; dessen Chatbot DerBdu antwortet für das Spiel.

Ziele des Nutzers, in der Reihenfolge der Stufen:
1. Der Chatbot übernimmt die Interaktion mit RICS (Befehle, Käufe, Antworten, Coins).
2. Ein Twitch-Raid kommt im Spiel als Gruppe mit den Namen der Raider an, nicht immer feindlich; der Zufall entscheidet und kann eine Abstimmung auslösen.
3. Der Chat beeinflusst Spielereignisse über Twitch-Abstimmungen, angezeigt im eigenen Abstimm-Widget SpargelPoll (Partner-Kanal).
4. Später: Spielereignisse lösen Wetten aus.

Dazu Balancing: Preisinflation (Version 0.1b).

## Abgrenzung
| RICS | diese Mod | Server |
|---|---|---|
| Befehle, Shop, Coins, Karma, Zuschauer-Kolonisten, feindlicher Twitch-Raid mit Beitrittsfenster | Anbindung von RICS an den Server, Preisinflation, Raid-Rollen, Abstimmungen über Spielereignisse | Twitch: Chat empfangen und senden, Raids, Abstimmungen starten, Kategorie, Absender, `!privat` |

Was die Mod vom Server braucht, ist als Serveranforderung angelegt (Server-Issues #74 mit Ergänzung, #79, #80, #81; Übersicht in `docs/ARCHITEKTUR.md`) und gilt erst, wenn der Server es vereinbart und gemergt hat (AGENTS.md, „Freigabe zur Integration“).

## Voraussetzungen
- RimWorld 1.6 oder 1.7, Harmony, RICS ab 1.54 (packageId `Captolamia.RICS`). Beide Spielversionen nutzen dieselbe DLL aus `1.6/Assemblies` (`LoadFolders.xml`).
- In RICS **kein** Twitch-Konto und kein Token eintragen, Twitch-Verbindung aus. YouTube und Kick bleiben unberührt (nicht genutzt).
- Server auf demselben PC (Nutzer, 19.11.2026), `http://localhost:3000`, einstellbar.

## Aufbau
- **Serververbindung** (Hintergrund-Thread): Ereignisströme des Servers (Server-Sent Events) offen halten, nach Abbruch nach 5 s neu verbinden, Aufträge per HTTP POST. Keine Spielobjekte in diesem Thread.
- **Hauptthread-Warteschlange**: eine `GameComponent` arbeitet eingegangene Ereignisse im Spieltakt ab, auch pausiert. Erst dort werden RICS-Funktionen aufgerufen.
- **Einstiegspunkte und Patches** in RICS, siehe unten.
- **Einstellungen** im Spiel: Server-Adresse, Brücke an/aus, Status (verbunden, Kategorie aktiv, letzte Fehlermeldung), Werte für Inflation, Raid und Abstimmungen.

## Stufe 1 (Version 0.1): Chat und Coins über den Server

**Serverstand:** angebunden an den Entwurf der Server-Spec `docs/specs/chat-bruecke.md` (Teil A = Server-Issue #74, Teil B = #79), mit dem Nutzer vereinbart, aber auf dem Server **noch nicht gemergt**. Anbindung auf ausdrücklichen Auftrag des Nutzers (20.11.2026); gilt als nicht kompatibler Entwurf, bis der Server-PR gemergt ist (AGENTS.md).

### Eingang
- **Kennung** (Issue #47, Server-Spec `verbraucher-kennung.md`): Jede Anfrage an den Server trägt `client=rimworld&client_version=<Version>`. Die Version kommt aus `CHANGELOG.md` (erste Überschrift `## [x.y.z]`, beim Bauen gelesen) und dem Git-Commit, gekürzt auf 7 Zeichen, z. B. `0.1.0+c983dd4`; die Einstellungen zeigen sie unter „Status“.
- Die Mod verbindet sich mit `GET /api/chat/stream?client=rimworld&client_version=…&prefixes=…` (Server-Sent Events). Angemeldet werden die RICS-Präfixe `Prefix` (Vorgabe `!`) und `BuyPrefix` (Vorgabe `$`), dazu immer `$`, weil RICS `$…` stets als Kauf wertet. Ändern sich die Präfixe in RICS, meldet sich die Mod binnen 5 s neu an.
- Nach Abbruch verbindet sie sich nach 5 s neu; ein neues `hello` heißt: Befehle neu angemeldet. Verpasstes liefert der Server nicht nach. Doppelte `chat`-Ereignisse (gleiche `messageId`) verwirft die Mod.
- Jede Nachricht wird im Hauptthread so an RICS gegeben, wie RICS es nach seinem eigenen Twitch-Empfang tut (`TwitchService.ProcessMessageOnMainThread`, RICS 1.56): `ChatMessageWrapper(Login bzw. Anzeigename, Text, "Twitch", Twitch-User-ID)` → `Viewers.UpdateViewerActivity` → Rollen setzen → `ChatMessageLogger.AddMessage` (Anzeige im RICS-Fenster „Live Chat“) → `ChatCommandProcessor.ProcessMessage`. RICS kennt Zuschauer an der Plattform-ID; das passt zu den IDs des Servers.
- Rollen: RICS liest sie nur aus einer TwitchLib-Nachricht (`Viewer.UpdateTwitchRoles`), die es hier nicht gibt. Die Mod setzt `IsBroadcaster`, `IsModerator`, `IsVip`, `IsSubscriber` aus den Abzeichen direkt am Zuschauer, bei jeder Nachricht (RICS speichert Rollen nicht).
- Broadcaster: Seine Nachrichten kommen vom Server. RICS erkennt den Kanalinhaber für Sperren (`IsChannelOwner`) nur am Kanalnamen in den RICS-Twitch-Einstellungen; ohne Kanalnamen gilt für ihn nur die Rolle Broadcaster.
- Eingänge, die länger als 60 s warten (z. B. Nachricht kam im Hauptmenü an), verwirft die Mod. Höchstens 500 Ereignisse warten.
- Flüstern wird nicht unterstützt.

### Ausgang
- RICS antwortet über `ChatCommandProcessor.SendMessageToUser` → `SendToPlatform` → `TwitchService.SendMessage` (nur, wenn `TwitchService.IsConnected`). P3 greift Antworten in `SendToPlatform` ab, P1 alle übrigen Sendungen von `TwitchService` (Raid-Ansagen, `!joinraid`, Willkommensgruß); P2 meldet `IsConnected` wahr, solange die Brücke aktiv ist.
- Nebenwirkungen von P2 (geprüft am Code von RICS 1.56): Anzeige „Connected“ im RICS-Menü, kein Hinweis „Twitch getrennt“, RICS versucht keine eigene Verbindung (`Connect` bricht ab). Text, den der Streamer ins RICS-Fenster „Live Chat“ tippt, geht über P1 und den Server als Bot-Nachricht in den Chat. Befehle aus diesem Fenster laufen dagegen über das Einstellungsfeld `TwitchSettings.IsConnected` und fallen ohne echte RICS-Verbindung auf eine leere YouTube-Kennung zurück; das Fenster taugt deshalb nicht für Befehlstests.
- Zeilen, die binnen 1 s kommen, verbindet die Mod mit „ · “ zu einer Nachricht bis 500 Zeichen und sendet sie mit `POST /api/chat/send {feature: 'rimworld', message}` (Absender laut Webkonsole „Chat-Absender“, Vorgabe Bot). Mindestens 1 s Abstand; bei 429 nach `retryAfterMs` erneut; bei Netzfehlern liegen lassen und nach Wiederverbindung senden; bei 400/403/415/503 verwerfen (Grund in den Einstellungen). Höchstens 50 wartende Nachrichten, älter als 90 s werden verworfen.

### Zuschauer und Coins
- RICS zahlt alle 2 echte Minuten (`CAPChatInteractive_GameComponent.TryAwardWallClockCoinReward`, nicht im Pausenmodus) an Zuschauer, deren `LastSeen` innerhalb `MinutesForActive` (Vorgabe 30) liegt; RICS prüft dabei weder Verbindung noch Kategorie.
- Plaudernde Zuschauer: Jede Minute holt die Mod `GET /api/chat/active` (Server-Issue #79) und setzt bei diesen Zuschauern nur `LastSeen` auf den Zeitpunkt ihrer letzten Nachricht und die Rollen; die Nachrichtenzählung von RICS bleibt unberührt. Unbekannte Zuschauer legt RICS dabei an (`Viewers.GetViewer`). Es zählen nur Nachrichten seit `categoryChangedAt`, damit Plaudern in „Just Chatting“ nach dem Wechsel keine Coins bringt.
- Nur in der Twitch-Kategorie RimWorld (Nutzer, 19.11.2026): Jede Minute `GET /api/twitch/channel`. Kategorie nicht RimWorld, unbekannt, Server ohne diese Fähigkeit oder Verbindung weg: keine Weiterleitung, keine Auffrischung, und P4 hält die Coin-Vergabe von RICS an. Kommt RimWorld zurück, zahlt RICS einmal nach. Die Prüfung lässt sich in den Einstellungen ausschalten (nur für einen Server ohne Teil B gedacht).
- Lurker bekommen keine Coins (Nutzer, 19.11.2026). RICS setzt beim Laden aller Zuschauer `LastSeen` auf „jetzt“, sodass sonst in den ersten 30 min nach dem Spielstart alle bekannten Zuschauer Coins bekämen. E2 setzt deshalb einmal je Spielstart `LastSeen` aller Zuschauer ohne Nachricht in dieser Sitzung knapp hinter das Fenster zurück.

### `!privat`
- Zuschauer mit `!privat` (Server-ADR 0022) nehmen nicht teil (Nutzer, 19.11.2026): RICS speichert Zuschauer, Coins und Kolonisten über den Stream hinaus. Nachrichten mit `private: true` gibt die Mod nicht an RICS weiter und antwortet höchstens einmal je Stream: „Mit !privat spielst du in RimWorld nicht mit.“ „Je Stream“: Die Liste wird geleert, wenn `/api/twitch/channel` von `live: false` auf `true` wechselt, und bei jedem Spielstart (nur im Arbeitsspeicher). Das Ereignis `privacy` protokolliert die Mod ohne Namen.
- Die Liste aktiver Chatter des Servers enthält keine `!privat`-Zuschauer.
- Später (Nutzer, 30.11.2026, #39): Der Hinweis soll geflüstert werden statt offen im Chat; blockiert durch Server-Issue #137. Bis dahin bleibt es wie oben, weil das am wenigsten Konflikte verursacht.
- Stream-Kartei: Figuren von `!privat`-Zuschauern blendet der Server über die Twitch-ID aus, **nicht** nach Name (Nutzer, 30.11.2026: Wer einen Pawn übernimmt, will angezeigt werden).
- Stream-Kartei, Beziehungen (#57): Beziehungen verweisen nur über Kennungen (`otherId`) auf andere Figuren. Die Mod entfernt Figuren der ihr bekannten `!privat`-Zuschauer und alle Beziehungen auf Figuren, die nicht im Stand stehen (`KarteiSnapshot.ApplyPrivacy`). Blendet der Server später eine Figur aus, zeigt die Website die Beziehung darauf nicht.
- **„Schlaumeier“** (Nutzer, 17. bis 19.12.2026, #57): Wer `!privat` einschaltet, nachdem er eine Figur übernommen oder gekauft hat, dessen Figur heißt „Schlaumeier“, „Schlaumeier 2“, … Das gilt auch für Verstorbene und Entführte („Der entführte Schlaumeier“; auch nach der Rückkehr).
  - **Nur der Name ändert sich.** Zuordnung in RICS, Pfennig, Karma und Warteschlange bleiben; der Server blendet die Figur auf der Kartei weiter über die Twitch-ID aus. Die Zuordnung zu lösen (`GameComponent_PawnAssignmentManager.UnassignPawn`) ist verworfen: RICS setzt dabei bei gekauften Kolonisten wieder den Zuschauernamen ein (er gilt dort als ursprünglicher Name), der Zuschauer verlöre seine Figur auch bei einem versehentlichen `!privat`, und ein älterer Spielstand brächte beides zurück.
  - **Auslöser:** Ereignis `privacy`, Kennzeichen an einer Chatzeile, die vollständige Liste `GET /api/privacy/optouts` nach jedem `hello` und nach jedem Laden eines Spielstands. Fehlt die Liste, versucht es die Mod jede Minute erneut; kennt der Server sie nicht (404), erst nach dem nächsten `hello`.
  - **Nummern** stehen je Figur im Spielstand (`CompanionGameComponent.SchlaumeierNicks`) und werden nicht neu vergeben. Doppelte Ereignisse ändern nichts. Einen Namen, den der Streamer danach selbst vergibt, lässt die Mod stehen.
  - **Ausschalten:** Der Name bleibt (wie beim Server, wo frühere Einträge anonym bleiben). RICS setzt den Zuschauernamen erst wieder ein, wenn der Zuschauer schreibt und sich sein Anzeigename geändert hat (`Viewer.UpdateDisplayName`) oder die Figur neu vergeben wird. Schaltet er `!privat` dann wieder ein, bekommt die Figur ihren früheren Schlaumeier-Namen zurück.
  - **Nicht verraten:** `$Gruß` findet einen Schlaumeier nur unter diesem Namen; in „Gruß von …“ steht „einem Schlaumeier“ (auch für Zuschauer ohne Figur); Meldung im Spiel und Log ohne den alten Namen.
  - **Grenzen:** Schon angekommene Briefe, das Spielprotokoll, Kunstwerke, die Zuschauerliste von RICS und Angreifer, die gerade den Namen tragen, ändert die Mod nicht.
- Den Eintrag eines Zuschauers in RICS (`viewers.json`) entfernt die Mod nicht.

### Einstiegspunkte und Patches (Stufe 1)
| Nr. | Ziel in RICS | Art | Zweck |
|---|---|---|---|
| E1 | `ChatCommandProcessor.ProcessMessage(ChatMessageWrapper)`, `Viewers.UpdateViewerActivity`, `Viewers.GetViewer`, `ChatMessageLogger.AddMessage` (danach Rollen am Zuschauer setzen) | Aufruf | Eingang |
| E2 | `Viewers.All`, `Viewer.LastSeen`, `Viewer.MessageCount`, `Viewers.GetViewerByPlatformId` | Aufruf | aktive Chatter auffrischen; nach dem Spielstart Lurker zurücksetzen |
| P1 | `TwitchService.SendMessage`, `TwitchService.SendWhisperAsync` | Prefix, überspringt | Ausgang über die Mod (Flüstern als öffentliche Antwort) |
| P2 | `TwitchService.IsConnected` (Getter) | Postfix | RICS hält sich für verbunden (Anzeige, Raid-Meldungen) |
| P3 | `ChatCommandProcessor.SendToPlatform` (privat) | Prefix, überspringt für `twitch` | Antworten auf Befehle direkt abgreifen; sichert P2 ab, falls der kleine Getter vom JIT eingebettet wird |
| P4 | `CAPChatInteractive_GameComponent.TryAwardWallClockCoinReward` (privat) | Prefix, überspringt | Coins nur in der Kategorie RimWorld und nur mit Serververbindung |
| P5 | `LootBoxCommandHandler` (alle Methoden mit `Rand.Range(…, LootBoxRandomCoinRange.max)`) | Transpiler | Lootbox-Pfennig nach eigenen Chancen (Abschnitt „Wirtschaft“) |
| P7 | `LootBoxComponent.WelcomeMessage` | Prefix, überspringt | keine Lootbox-Begrüßung: nie bei „Lootbox automatisch öffnen“, sonst nicht, wenn die Nachricht selbst `!openlootbox` ist |
| E4 | `LootBoxComponent.ProcessViewerMessage`, `LootBoxCommandHandler.OpenAllLootboxes` (privat), `StoreItem.Enabled`/`CustomName`/`HasQuantityLimit`/`QuantityLimit`/`LimitMode` | Aufruf | Lootbox automatisch öffnen, Laden auf Auswahl beschränken |
| P6 | `Commands.ViewerCommands.Bal.Execute` | Postfix | kurze deutsche Antwort auf `!bal` (Abschnitt „Chat auf Deutsch“) |
| P8 | `GameComponent_PawnAssignmentManager.AddToQueue` | Postfix, Feld `pawnQueue` | wer sich zuletzt anstellt, steht vorne (Abschnitt „Ausmisten“, Warteschlange) |
| P9 | `Dialog_PawnQueue.DoWindowContents` | Prefix, Felder `selectedUsername`, `selectedUserPlatformID` | im Fenster „Pawn Queue“ ist der Vorderste vorausgewählt; neu nur, wenn sich der Vorderste ändert |
| P10 | `Commands.ViewerCommands.Leave`: `PreparePawnForDeparture`, `SendDepartureLetter` (privat), `Execute` | Prefix, überspringt; Prefix/Postfix | `!leave` schickt den Kolonisten nicht mehr weg (RICS nimmt ihm sonst die Fraktion); Brief nur, wenn er geht; eigene Antwort; bei „verlässt die Kolonie“ verbannt die Mod ihn danach (`PawnBanishUtility.Banish`) |
| P11 | `GameComponent_PawnAssignmentManager.UnassignCore` (privat), Feld `viewerPawnAssignments` | Prefix/Postfix | freigegebener lebender Kolonist heißt „Dulli“, „Dulli 2“, … (statt des alten Spitznamens); bei „verlässt die Kolonie“ behält er den Namen des Zuschauers; löst der Streamer die Zuordnung in RICS selbst, bleibt ein „Schlaumeier“ dabei Schlaumeier (#57) |
| P12 | `Dialog_PawnQueue.AssignPawnDirectly` (privat) | Prefix, überspringt | nicht an jemanden vergeben, der schon einen Kolonisten hat; der fliegt aus der Warteschlange |
| P14 | `GameComponent_PawnAssignmentManager.RemoveFromQueue(string)` | Prefix, überspringt bei Plattform-ID | RICS übergibt beim Zuweisen und beim Entfernen im Fenster die Plattform-ID („twitch:…“) statt des Namens; `Viewers.GetViewer` legte dafür einen Scheinzuschauer mit Startguthaben an, den RICS später dem echten gutschrieb. Die Mod nimmt die ID direkt aus der Warteschlange |
| P15 | `Incidents.IncidentWorker_TwitchRaid.TryExecuteWorker` | Prefix (kann überspringen), Postfix | Stärke des Twitch-Raids: RICS schickt je Name einen Kämpfer (mindestens 45 Kampfkraft); die Mod kürzt `CurrentRaidUsernames` auf Bedrohungspunkte × Faktor / 45, mindestens einen, der raidende Kanal bleibt (Issue #31); bei halber Stärke Faktor × 0,5. Benennt Zuschauer mit eigenem Kolonisten in „Der böse …“ um. Friedlicher Folgeraid: überspringt RICS und schickt eine Besuchergruppe. Postfix: Beziehung „Feind“ (`TC_Nemesis`) zwischen „Der böse …“ und seinem Kolonisten |
| P16 | `KidnappedPawnsTracker.Kidnap` (Spiel, nicht RICS) | Postfix | Verschleppt ein überwachter Trupp (Twitch-Raid, Nackideis, Genies) einen Kolonisten: Name „Der/Die entführte …“, Wunden verbunden, Lösegeldbrief passend zum Trupp, Sammlung im Chat mit `!lösegeld` |
| P17 | `TwitchService.TryTriggerRimWorldRaid(string, int)` (privat) | Prefix, ändert nichts | Verwirft RICS gleich einen Twitch-Raid, weil weniger Mitmacher als „Minimum raiders to trigger raid“ (`TwitchRaidMinRaiders`) da sind, meldet die Mod das im Spiel (Stream vom 16.12.2026: 5 von 7, sonst passierte einfach nichts). Den doppelten Aufruf von RICS direkt nach einem Raid (Sperre 5 s, `_lastRaidTriggerTime`) und direkt nach einem verworfenen Raid (eigene Sperre 5 s) übergeht sie |
| P13 | `IncidentWorker.TryExecute` (RimWorld, nicht RICS) | Postfix | merkt Ereignisse, die nicht aus der Abstimmung kommen; danach 10 min Ruhe (Stufe 3) |
| E3 | `StoreInventory.AllStoreItems`, `StoreItem.CalculateBasePrice`, `StoreInventory.SaveStoreToJsonImmediate`, `RaceSettingsManager.RaceSettings`/`SaveSettings`, `GlobalSettings.CurrencyName`/`BaseCoinReward`/`LootBoxRandomCoinRange`, `Viewer.GiveCoins`, `Viewers.SaveViewers` | Aufruf | Preis-Werkzeug, Währung, Wettbonus |

Alle Stellen findet die Mod zur Laufzeit per Reflexion (keine Kompilier-Abhängigkeit von RICS). Fehlt eine Pflichtstelle nach einem RICS-Update, bleibt die Brücke aus und die Einstellungen nennen sie; fehlen nur `ChatMessageLogger.AddMessage` oder P4, gibt es eine Warnung im Log. Geprüft an RICS 1.56 (im Stream genutzt) und 1.57 (Release-Commit `430df7c` auf Branch `1.6`, 22.11.2026).

### Einstellungen
Brücke an/aus, Server-Adresse (Vorgabe `http://localhost:3000`; die Befehlszeile `-twitchcompanion-server=…` hat Vorrang, für Tests mit der Attrappe), „Nur in der Twitch-Kategorie RimWorld“ (Vorgabe an), Status (Verbindung, Kategorie, weitergeleitet, gesendet, Coins zuletzt aufgefrischt, letzter Fehler), Testmodus.

**Testmodus:** keine Serververbindung. In den Mod-Einstellungen lässt sich eine Testnachricht mit Login, Text und Rollen einspeisen; sie läuft wie eine Chatnachricht durch RICS. Antworten landen im Log (`[Twitch Companion] Chat ← …`). Die Kategorieprüfung und P4 gelten im Testmodus nicht.

**Im Hintergrund:** RimWorld arbeitet ohne die Option „Im Hintergrund weiterlaufen“ (`runInBackground`, Vorgabe aus) nichts ab, solange das Fenster nicht im Vordergrund ist; Befehle warten dann, ab 60 s Wartezeit verfallen sie. Für den Stream die Option einschalten oder RimWorld im Vordergrund lassen.

### Abnahme Stufe 1
- Ohne Server: Spiel startet ohne Fehler, Status „nicht verbunden“, RICS baut keine Twitch-Verbindung auf.
- Mit Attrappen-Server: `!bal` und `$beer` lösen in RICS das Erwartete aus; die Antwort geht als eine Nachricht an die Attrappe.
- Zwei Zuschauer schreiben ohne Befehl; nach dem Coin-Intervall von RICS haben beide Coins. Kategorie „Just Chatting“: keine Weiterleitung, keine neue Aktivität.
- Zuschauer mit `private: true`: keine Wirkung in RICS, einmal der Hinweis.
- Server neu gestartet: Die Mod verbindet sich von selbst wieder und meldet die Befehle erneut an.

## Wirtschaft (Feature-Issues #10, #11; Nutzer, 20.11.2026)
- **Währung „Pfennig“:** Knopf in den Mod-Einstellungen setzt `CurrencyName` in RICS.
- **Zuschaustunde:** Pfennig, die ein aktiver Zuschauer ohne Boni je Stunde bekommt: `BaseCoinReward` × 30 (RICS zahlt alle 2 min). Mit der RICS-Vorgabe 10 sind das 300. Wer schreibt, bekommt Pfennig; Lurker nichts; Subs, VIPs und Mods bekommen in RICS einen Zuschlag. Mehr Nachrichten bringen nicht mehr Pfennig.
- **Preis-Werkzeug** (Knopf mit Rückfrage; setzt immer vom RICS-Standardpreis aus, also wiederholbar; RICS speichert selbst, damit RICS-Editor und Preisliste die echten Preise zeigen):
  - Items: Standardpreis (≈ Marktwert) × Faktor, Vorgabe **×10** (Bier 12 → 120 ≈ 24 min).
  - Tiere: mindestens 1 Zuschaustunde (mit ×10 schon erfüllt, kleinste Tiere 30 → 300).
  - Spargel: 10 Zuschauminuten je Stück, falls ein Mod ihn bringt (Vanilla hat keinen).
  - Neuer Kolonist: 2 Zuschaustunden für Rasse und Xenotyp „Baseliner“; andere Xenotypen behalten ihr Verhältnis zum alten Rassenpreis. Mit Biotech zählt in RICS der Xenotyp-Preis.
  - Ereignisse, Wetter und Traits bleiben unverändert [UNGEKLÄRT, nach Blick auf die Preisliste entscheiden].
- **Lootbox (P5):** 95 % der Lootboxen bringen 25–150 Pfennig, 5 % (1 zu 20) 151 bis zum Höchstwert aus RICS (Vorgabe 750). Im Mittel etwa 106 Pfennig. Abschaltbar.
- **Wettbonus:** Nach einer aufgelösten Twitch-Wette bekommt jeder Gewinner je 1000 ausgezahlte Kanalpunkte (ganze Auszahlung, nicht Reingewinn) eine Zuschaustunde, gerundet; Verlierer verlieren nichts. Quelle: gemergter Lese-Endpunkt `GET /api/twitch/prediction/current` (Server-Spec `wetten-abstimmungen.md`, Schritt 1), jede Minute abgefragt; Privat-Liste über `GET /api/privacy/optouts`. Nur in der Kategorie RimWorld, nur wenn die Privat-Liste abrufbar ist, je Wette einmal (IDs in den Mod-Einstellungen), nur wenn die Wette vor höchstens 10 min endete (`endedAt`; der Server liefert sonst auch eine längst beendete letzte Wette). Grenze von Twitch: nur die bis zu 10 Tipper mit dem höchsten Einsatz je Ausgang. Eine Chatzeile „Wettbonus: @anna +600 Pfennig, …“.

## Ausmisten (Nutzer, 20.11.2026: 150 Chatter am Abend, der Chat darf nicht mit Befehlen zugespammt werden)
- **Antworten nur im Spiel:** RICS-Antworten erscheinen als Einblendung in RimWorld (oben links, im Stream sichtbar), nicht im Chat. Je Befehl eine Einblendung: „@anna: 🎁 Alle Lootboxen: 75 Pfennig! · Dosenbrot … · Guthaben: 35 Pfennig · Karma 🙂“. Gilt auch für Wettbonus und andere Meldungen. Kein Hinweis an `!privat`-Zuschauer (ihr Name würde sonst eingeblendet).
- **Erlaubte Befehle für Zuschauer** (Vorgabe): Käufe mit `$` bzw. `buy`, `pawn`, `joinqueue`, `leave`, `joinraid`. Alle anderen werden still verworfen. Gespeichert war bis 20.11.2026 eine längere Vorgabe mit `leavequeue`, `queuestatus`, `acceptpawn`; wer sie unverändert hatte, bekommt beim Laden die neue. Moderatoren und Streamer dürfen alles. Liste in den Mod-Einstellungen änderbar.
- **Lootbox automatisch:** Beim ersten Befehl des Tages vergibt die Mod die tägliche Lootbox und öffnet alle offenen, bevor der Befehl läuft. `!bal` und `!openlootbox` braucht es nicht mehr.
- **Guthaben** steht in der Einblendung nach jedem Kauf (auch bei zu wenig Geld), nach `!pawn` und nach geöffneter Lootbox.
- **Kleiner Laden** (Knopf mit Rückfrage): nur Dosenbrot (Beer, max. 3 je Kauf), Rausch (SmokeleafJoint, 2), Ei (EggChickenUnfertilized, 12), Kartoffeln (RawPotatoes, 30), Flausch (WoolAlpaca, 25), Holz (WoodLog, 50), Schoki (Chocolate, 5), Hausmittel (MedicineHerbal, 3); alles andere aus. Gekauft wird mit `$Name [Anzahl]`. Die Namen sind einteilig, damit RICS sie unabhängig von der Spielsprache findet: `StoreCommandHelper.GetStoreItemByName` vergleicht zuerst genau mit `CustomName` (RICS 1.56).
- **Neue Kolonisten:** immer zufällig (`!pawn` ohne Zusätze), benannt nach dem Zuschauer (RICS), höchstens einer je 30 min für den ganzen Stream (Vorgabe, einstellbar). Später per Abstimmung ein grober Lebenslauf (z. B. Kämpfer, Schütze, Bauer, Baumeister) [UNGEKLÄRT, ob RICS oder das Spiel solche Vorlagen hat].
- **Warteschlange zum Übernehmen** (Nutzer, 20.11.2026): nur `!joinqueue`, kostenlos.
  - Wer sich zuletzt anstellt, steht vorne (P8); ein freier Kolonist geht an den Vordersten. Das soll Taktik erlauben.
  - Anstellen nur einmal je Stream, auch nach Zuweisung, `!leave` oder Entfernen durch den Streamer. Die Mod merkt sich dafür die Twitch-IDs in den Einstellungen.
  - Stream-Ende: Der Server meldet `live` über `GET /api/twitch/channel`. Ist er länger als 30 min nicht live, gilt der Stream als beendet: Warteschlange des geladenen Spielstands leeren, Liste der Angestellten leeren. Geht er nach mehr als 30 min Pause wieder live, ebenso. Kürzere Unterbrechungen (Absturz) zählen zum selben Stream. Die 30 min sind ein Vorschlag von Claude.
  - Vergeben: Der Streamer öffnet in RimWorld das RICS-Fenster „Pawn Queue“ (Hinweis rechts „Zuschauer in der Warteschlange“ oder RICS-Menü), wählt links einen Kolonisten; der Vorderste ist schon eingetragen (P9). „Assign“ vergibt sofort, ohne `!acceptpawn`. „Send Offer“ (Angebot mit `!acceptpawn`) wird nicht genutzt.
  - Ohne geladenen Spielstand wird nicht geleert; mehrere Spielstände haben je eine eigene RICS-Warteschlange [nur der geladene wird geleert].
- **Ein Kolonist je Person** (Nutzer, 20.11.2026): RICS lässt `!pawn` und `!joinqueue` nur ohne lebenden Kolonisten zu. Wer per `!pawn` einen kauft, fliegt aus der Warteschlange; P12 verhindert das Zuweisen im Fenster an jemanden mit Kolonist. Wer sich angestellt, einen bekommen und ihn mit `!leave` freigegeben hat, kann sich im selben Stream nicht wieder anstellen.
- **`!leave`** (Nutzer, 20.11.2026): Einstellung „Nach !leave“. Vorgabe: Der Kolonist bleibt in der Kolonie und heißt „Dulli“, durchnummeriert („Dulli 2“, …), P10 und P11. Alternative: Er verlässt die Kolonie unter dem Namen des Zuschauers und zieht in die Spielwelt (wie verbannt). Später soll der Chat jeweils abstimmen; blockiert durch Server-Issue BombingFritz/Twitch-Companion-JS-server#81 (Abstimmung starten), Feature-Issue #4.
- **Spamschutz** (Nutzer, 20.11.2026): Mehr als 5 Befehle in einer Minute oder mehr als 10 in 10 Minuten geben eine Verwarnung, in der Vorgabe **im Chat** über den Bot, auch wenn Antworten sonst nur im Spiel erscheinen (Einstellung „Spam-Verwarnungen im Chat“, Nutzer 14.12.2026; aus: wie alle Antworten) („Bitte nicht spammen – Verwarnung 1 von 3. … Bitte höchstens 5 Befehle pro Minute und 10 in 10 Minuten.“); der auslösende Befehl wird verworfen, danach zählt es von vorn. Nach 3 Verwarnungen ignoriert der Bot den Zuschauer bis Streamende: keine Befehle, keine Pfennig fürs Plaudern. Gezählt werden alle Befehle (`!…`, `$…`), auch nicht erlaubte; Moderatoren und Streamer nicht. Verwarnungen (nur Twitch-IDs) stehen in den Einstellungen und werden mit der Warteschlange nach Streamende gelöscht. Jede der beiden Grenzen allein reicht („oder“, Nutzer bestätigt, 20.11.2026).
- **Ereignisse, Wetter, Anpassen des eigenen Kolonisten** sind nicht mehr kaufbar. Ereignisse soll später der „Erzähler“ vorschlagen und der Chat wählen (Stufe 3). Kolonisten anpassen (Traits, Kopfbedeckung) später auf einem anderen Weg als dem Chat.
- **Später:** Befehle per Flüstern an den Bot (Grenze von Twitch: Antworten per Flüstern an höchstens 40 verschiedene Empfänger am Tag).

## Chat auf Deutsch (Nutzer, 20.11.2026: kurz und deutsch, Ausführliches auf der Webseite #9)
- **Sprachdatei** `Languages/German (Deutsch)/Keyed/RICS_Chat.xml`: deutsche, kurze Fassung von 224 Chattexten von RICS 1.56 (allgemeine Befehle, Guthaben, Lootbox, Warteschlange, Item- und Kolonistenkauf, Moderation). Greift, wenn RimWorld auf Deutsch läuft. Fehlende Texte (z. B. `!mypawn`, Operationen, Traits, Wetter, Briefe im Spiel) bleiben vorerst englisch.
- **Fest eingebaute Texte** (Lootbox-Begrüßung, fehlende Berechtigung, Abklingzeit, Namensänderung) stehen in RICS im Code; die Mod schreibt sie beim Senden um (`ChatTranslator`).
- **`!bal`** (P6): „1× Lootbox offen · Guthaben: 100 Pfennig · Karma 🙂“ statt vier Zeilen.
- Schalter „Chat kurz und auf Deutsch“ (Vorgabe an) für P6 und die Umschreibung.
- Falls RICS selbst eine deutsche Übersetzung bekommt, meldet RimWorld doppelte Schlüssel; dann die Datei hier entfernen oder mit RICS abstimmen.

## Version 0.1b: Preisinflation
Wunsch des Nutzers (19.11.2026): Je mehr gekauft wird, desto teurer wird alles; ohne Käufe sinken die Preise wieder.
- Ein gemeinsamer **Preisfaktor** `F ≥ 1` gilt für alle Käufe in RICS.
- Jeder Kauf zählt mit seinem Grundpreis in den **Umsatz** `U`. `U` halbiert sich ohne Käufe alle `H` Minuten.
- `F = min(Fmax, 1 + U / R)`; Startwerte (Vorschlag, OFFEN.md): `H` = 20 min, `R` = 3000 Coins, `Fmax` = 4. Beispiel: Nach 3000 ausgegebenen Coins kostet alles das Doppelte, 20 min ohne Käufe später das 1,5-Fache.
- Umsetzung über einen Patch an der Stelle, an der RICS den Preis eines Kaufs bestimmt, damit Anzeige, Prüfung und Abbuchung denselben Preis nutzen; gespeicherte Preise in RICS bleiben Grundpreise. [UNGEKLÄRT] welche RICS-Methode das ist.
- Befehl für den aktuellen Faktor (Vorschlag `!preise`).

## Stufe 2 (Version 0.2): Raid mit Rollen
- RICS hat einen Twitch-Raid eingebaut: Beitrittsfenster (Vorgabe 240 s, `!joinraid`), Raider mit Zuschauernamen, Stärke nach Koloniewert, Raid über `IncidentWorker_RaidEnemy`, also immer feindlich. Ausgelöst wird er heute von der IRC-Raid-Meldung von RICS; ohne eigene Twitch-Verbindung kommt sie nicht.
- **Umgesetzt (20.11.2026, Server-PR #83):** Ereignis `raid` → RICS-Raid mit Beitrittsfenster (`TwitchService.StartRaidJoinCollection(Kanalname, Zuschauer)`), Anführer heißt wie der raidende Kanal; mit dabei ist nur, wer `!joinraid` schreibt. Das automatische Beitreten aller, die in den 10 min davor geplaudert hatten, ist seit 03.12.2026 entfernt (Nutzer, nach dem Stream vom 02.12.2026: Es setzte vor allem Stammzuschauer auf die Liste, auch solche mit eigenem Kolonisten, und sogar einen Bot). Nur in der Kategorie RimWorld und mit geladenem Spielstand; verpasste Raids liefert der Server nicht nach. Voraussetzung: In RICS „Twitch-Raids“ (`TwitchRaidsEnabled`, Vorgabe aus) einschalten, sonst meldet die Mod das und tut nichts. Schalter „Eingehende Raids im Spiel“.
- **Folgeraids** (Nutzer, 03.12.2026, nach dem Stream vom 02.12.2026 mit drei Raids binnen 29 min; ersetzt die Gegenteil-Regel vom 19.11.2026 unten): Maßgeblich ist der Abstand zum letzten **Angriff** durch einen Twitch-Raid (volle oder halbe Stärke; ein friedlicher Besuch zählt nicht), gemessen beim Eintreffen des neuen Raids. Unter 10 min: **friedlich**, eine Besuchergruppe einer zufälligen freundlichen Fraktion mit den Namen der Raider (höchstens 10), statt des RICS-Raids. Unter 20 min: Angriff mit **halber Stärke** (Kämpferzahl × 0,5). Unter 30 min: Der Chat **stimmt ab** „friedlich oder feindlich?“ (Twitch-Abstimmung über den Server, endet vor dem Beitrittsfenster, höchstens 120 s); kommt sie nicht zustande (andere Abstimmung läuft, Gleichstand, keine Stimmen, Fehler, Ergebnis zu spät), halbe Stärke. Ab 30 min normal. Kommt ein Raid, während das Beitrittsfenster noch offen ist, legt RICS beide zusammen; dann gilt die Art des ersten. Der Zeitpunkt des letzten Angriffs liegt nur im Arbeitsspeicher. Wer bei einem friedlichen Besuch `!joinraid` schreibt, verliert kein Karma.
- **Der böse …** (Nutzer, 03.12.2026): Macht ein Zuschauer mit, der schon einen Kolonisten hat, heißt sein Raider „Der böse <Name>“ und ist mit dem Kolonisten in der Beziehung „Feind“/„Feindin“ (eigene `PawnRelationDef` `TC_Nemesis`, gegenseitig, Meinung −60). Gilt nur für Twitch-Raids, nicht für Killerkaninchen; auch bei einem friedlichen Besuch. Ob er kämpft, entscheidet das Los wie bei allen (P15).
- **Rollen** (weiter geplant): Gewichte und Rollen unten folgen.
- **Stärke** (Issue #31, nach dem Stream vom 20.11.2026: 10 Raider bei Bedrohung 88 löschten die Kolonie aus): Es kämpfen so viele Raider, wie ein normaler Raid gleicher Bedrohung hätte (Bedrohungspunkte nach RICS-Zuschlag × Stärke-Faktor / 45, mindestens einer; Faktor einstellbar 0,5 bis 3, Vorgabe 1). Der raidende Kanal ist immer dabei, die übrigen Namen werden ausgelost; wer nicht kämpft, fällt vorerst weg (später ggf. als Gefolge ohne Kampfwert). Für Verbündete gilt das später entsprechend.
- **Warnung beim Laden** (Issue #30): Sind Raids in der Mod an, in RICS aber aus, meldet die Mod das beim Laden im Spiel und im Log. RICS speichert seine Einstellungen erst beim Schließen seines Fensters; im Testlauf vor dem Stream war das Einschalten offenbar nicht gespeichert worden (im Log keine Sicherung der RICS-Einstellungen), im Stream danach schon.
- **Mindestzahl der Mitmacher** (Stream vom 16.12.2026): RICS lässt einen Twitch-Raid ohne Meldung ausfallen, wenn weniger Namen auf der Liste stehen (raidender Kanal plus `!joinraid`) als „Minimum raiders to trigger raid“ (`TwitchRaidMinRaiders`, beim Nutzer 7). Seit es kein automatisches Beitreten mehr gibt, reicht das oft nicht (zweiter Raid: 5 von 7). Die Mod ändert die RICS-Einstellung nicht. Sie nennt die Mindestzahl beim Öffnen des Fensters im Spiel, meldet einen verworfenen Raid im Spiel (P17) und warnt im Log und in den Einstellungen, solange der Wert über 1 liegt. Empfehlung: in RICS auf 1 stellen, die Stärke begrenzt ohnehin P15.
- Der Server meldet eingehende Raids (Server-Issue #80). Die Mod lost die **Rolle** nach Gewichten (Nutzer, 19.11.2026: 50/15/10/10/15 für Angriff, Verbündete, Händler, Besuch, „Chat entscheidet“). Bei „Chat entscheidet“ lässt sie den Server eine Twitch-Abstimmung starten (Server-Issue #81, 90 s); ohne Ergebnis lost sie unter den übrigen Rollen.
- **Abstand** (Nutzer, 19.11.2026; **ersetzt** durch „Folgeraids“ oben, 03.12.2026): Binnen 20 min nach dem letzten Spiel-Raid kommt das Gegenteil: war er feindlich (auch nach Abstimmung), ist der neue verbündet, und umgekehrt; nach Händler oder Besuch normale Gewichtung. Läuft für den letzten noch eine Abstimmung, ohne die Rolle „Chat entscheidet“.
- **Angriff:** RICS-Ablauf über `TwitchService.StartRaidJoinCollection(raider, zuschauer)`. Andere Rollen: eigenes Beitrittsfenster nach demselben Muster und eigene Ereignisse (verbündete Kampfgruppe, Händlerkarawane, Besuchergruppe) mit Zuschauernamen. [UNGEKLÄRT] ob sich RICS-Teile dafür wiederverwenden lassen; im Spiel prüfen.
- Beitritt nur über den RICS-Befehl `!joinraid`. RICS kann auf seinem eigenen IRC-Weg alle eintragen, die im Fenster schreiben (`TwitchRaidsAutoAddChatDuringWindow`); über die Brücke passiert das nicht, und die Mod bildet es nicht nach (Nutzer, 03.12.2026).

## Stufe 3 (Version 0.3): Abstimmungen über Spielereignisse
Nutzer, 20.11.2026: Ereignisse sind nicht kaufbar; der „Erzähler“ schlägt vor, der Chat wählt. Zuerst wird der Spielteil gegen eine Test-Abstimmung gebaut; das Starten der Twitch-Abstimmung kommt nach dem Server-Vertrag dazu (Server-Issue #81).
- **Schalter** „Ereignis-Abstimmungen“ (Vorgabe aus). Läuft nur, wenn auch Befehle laufen (Brücke aktiv, Kategorie RimWorld), im Testmodus immer.
- **Zeitregeln** (Nutzer, 20.11.2026; einstellbar): **Gnadenfrist** 60 min ab Streambeginn (`live` vom Server; im Testmodus ab dem Einschalten), danach **Abstand** 30 min nach dem Auslösen der vorigen Runde. **Ruhe**: Hat der Spiel-Erzähler (oder sonst etwas außer der Abstimmung, z. B. eine Quest) ein Ereignis ausgelöst, startet 10 min lang keine Runde; endet eine Runde in dieser Zeit, wartet der Gewinner, bis die 10 min um sind (P13). Gezählt werden Ereignisse (`IncidentWorker.TryExecute`), nicht der normale Wetterwechsel. **Dauer** 120 s, **4 Optionen** (2 bis 5).
- **Vorschläge des Erzählers** (`EventPlanner`): Ereignisse aus der Liste der Mod (`EventCatalog`, `docs/ereignisse.md`), nichts Verheerendes und nichts extrem Gutes (Ausgleich später über ein Gesamt-Karma). Nur Ereignisse, die es im Spiel gibt und die gerade auf einer Heimatkarte auslösbar sind (`CanFireNow`, nicht `FiredTooRecently`). Je Runde ein gutes, ein schlechtes und eine **ruhige Option** („Nichts passiert“ oder „Wetterwechsel“ über `WeatherDecider.StartNextWeather`, also wie im Spiel), dann neutrale; gewichtet nach `IncidentDef.baseChance`; fehlt eine Sorte, wird aufgefüllt. **Gewinner kommen im selben Stream nicht wieder**, solange es von ihrer Sorte noch andere gibt; nach Streamende ist die Liste wieder frei. Der normale Erzähler des Spiels und der normale Wetterwechsel laufen weiter.
- **Auswertung** (`VoteRound`): meiste Stimmen gewinnt; Gleichstand oder keine Stimmen: Los unter den Besten. Ausgelöst wie bei RICS (`StorytellerUtility.DefaultParmsNow`, `forced`), auf einer zufälligen Heimatkarte; geht es nicht mehr, Hinweis im Spiel und die Runde entfällt. Hinweis „Der Chat hat gewählt: …“ im Spiel.
- **Einblendung** oben im Spiel (abschaltbar): Titel „Was schickt der Erzähler als Nächstes?“, Optionen mit Einordnung und Stimmen, Restzeit, Zusatzstimmen. **Test-Abstimmung:** Stimmen per Knopf (+1, +10), „Jetzt auswerten“, „Abbrechen“; Knopf „Test-Abstimmung jetzt starten“ in den Einstellungen.
- **Twitch-Abstimmung** (Server-Spec `chat-bruecke.md`, Teil C, Server-PR #83): Ohne Testmodus und mit „Über Twitch abstimmen“ (Vorgabe an) startet die Mod die Runde über `POST /api/twitch/poll/start` mit Titel (≤ 60 Zeichen), eindeutigen gekürzten Optionen (≤ 25), Dauer und Kanalpunkten je Zusatzstimme. Die Restzeit kommt aus `endsAt`. Das Ergebnis kommt als `poll_result`: Gewinner aus `winners`, bei Gleichstand Los; `TERMINATED` und andere Abbrüche lösen nichts aus. Ablehnungen: `poll_active` → neuer Versuch 30 s nach dem Ende der fremden Abstimmung (sonst nach 2 min); `too_fast` → nach `retryAfterMs`; nicht erreichbar oder Twitch-Fehler → nach 2 min; `missing_scope`, `not_eligible`, `not_logged_in`, `invalid`, älterer Server (404) → Hinweis im Spiel, nächste reguläre Runde. Keine Antwort binnen 60 s oder kein Ergebnis 7 min nach dem Ende → Runde entfällt. Die Einblendung zeigt dann Optionen und Restzeit ohne Stimmen; „Ergebnis ignorieren“ beendet die Runde nur im Spiel. Gewählt wird in der Twitch-Abstimmung (SpargelPoll zeigt sie).
- **Zusatzstimmen** mit Kanalpunkten (Nutzer, 19.11.2026): fest 3000 Kanalpunkte je Zusatzstimme, je Abstimmung mit Wahrscheinlichkeit 1/3; gilt für alle Abstimmungen der Mod, auch die Raid-Rolle [Deutung von Claude, Bestätigung offen].
- Weitere Abstimmungen auf demselben Weg, sobald #81 da ist: Lebenslauf neuer Kolonisten, Bleiben oder Gehen nach `!leave`, Raid-Rolle.

## Killer-Kaninchen (Nutzer, 22.11.2026)
Im ersten Stream ließ sich nur Gutes kaufen und abstimmen. Dazu kommt ein kaufbarer Angriff:
- **Kauf** mit `$Killerkaninchen` (nur dieser eine Befehl, Nutzer 22.11.2026; auch `!buy killerkaninchen`). Läuft an RICS vorbei: Die Mod zieht den Preis über `Viewer.TakeCoins` ab, Antwort mit Guthaben im Spiel.
- **Preis:** 40 % des Preises für einen neuen Kolonisten (RICS-Rasseneinstellungen, Mensch bzw. Baseliner), einstellbar. Bis zum Stream vom 16.12.2026 50 %; der Nutzer wollte die Kaninchen etwas billiger und den Dulli-Trupp etwas teurer, die Zahlen sind ein Vorschlag von Claude.
- **Beitritt wie beim Raid:** Nach dem Kauf ist ein Fenster offen (Vorgabe 45 s, vorher 90 s; Nutzer, 17.12.2026: nicht zu lange Zeit zur Vorbereitung, danach geht es sofort los); wer `!joinraid` schreibt, greift als weiteres Kaninchen mit an. Läuft gleichzeitig ein RICS-Raid-Fenster, startet kein Kaninchen-Angriff; während des Kaninchen-Fensters gehört `!joinraid` den Kaninchen.
- **Angriff:** Nach dem Fenster tauchen am Kartenrand Kaninchen auf, jedes mit dem Namen eines Teilnehmers, im Zustand „Mordlust“ (dauerhaft, wie das Ereignis „Tier dreht durch“). Brief „Killer-Kaninchen!“ mit allen Namen. Zählt wie ein Ereignis des Spiel-Erzählers: die Ereignis-Abstimmung hält danach 10 min Ruhe.
- **Begrenzung** wie beim Raid: so viele Kaninchen, wie die aktuelle Bedrohung der Kolonie (`StorytellerUtility.DefaultThreatPointsNow`) trägt, geteilt durch die Kampfkraft eines Kaninchens, mal Stärke-Faktor (Vorgabe 1, einstellbar 0,5 bis 3); mindestens eins. Der Käufer ist immer dabei, die übrigen werden ausgelost.
- **Abstand:** höchstens alle 20 min ein Kaninchen-Angriff, für alle zusammen; immer nur einer gleichzeitig.
- Fenster, Abstand und Stärke sind Vorschläge von Claude.
- **Schritt 2 (Gesamt-Karma, #24):** Kauf und Teilnahme sollen negatives Karma geben, ebenso die Teilnahme an einem feindlichen Raid; daraus die „ausgleichende Gerechtigkeit“.

## Dulli-Trupp (Nutzer, 12.12.2026)
Kleiner, kaufbarer negativer Angriff, gebaut wie das Killerkaninchen (Klasse `Dullis`, Logik `DulliTroop`). Im Regelwerk für Zuschauer steht nur „Angriff eines zufälligen Dulli-Trupps“; was genau kommt, erklärt erst der Brief im Spiel.
- **Kauf** mit `$Dullitrupp` (auch `!buy Dullitrupp`) an RICS vorbei. Preis: Anteil am Preis eines neuen Kolonisten, Vorgabe 75 % und damit teurer als das Killerkaninchen (Nutzer: „nicht billiger, sondern etwas teurer“; bis zum Stream vom 16.12.2026 60 %, der Abstand von 10 Prozentpunkten war dem Nutzer zu klein). Danach 45 s Beitrittsfenster (vorher 90 s), `!joinraid` macht mit; danach kommt der Trupp sofort. Höchstens einer je 20 min; nicht, solange ein Kaninchen-Angriff oder ein Twitch-Raid sein Fenster offen hat (und umgekehrt).
- **Größe:** so viele, wie die Bedrohung der Kolonie trägt, mal Stärke-Faktor, mindestens 3, wenn sie es trägt, sonst mindestens einer. Angenommene Kampfkraft je Dulli bewusst über der eines Dorfbewohners (35), weil viele Angreifer im Nahkampf auch unbewaffnet gefährlich sind (Nutzer, 12.12.2026): Wichtel und Tierschutz-Aktivisten 30, Tattergreise 45, Nackidei 55, Weihnachtsmarkt/Kegelclub 65, Genies 85. Bei Bedrohung 266 also 8, 5, 4, 4 bzw. 3. Eigene Grenzen haben Wilderer (75 je Kopf, immer 2 bis 3) und Raubzwerge (100 je Kopf, immer 3 bis 5), auch bei kleiner Bedrohung, weil sie es nicht auf die Kolonie abgesehen haben. Wichtel zählten bis zum Stream vom 16.12.2026 mit 55, obwohl sie seit dem 12.12. bewusst schwach sind; bei Bedrohung 118 kamen so nur 2 der 4 Gemeldeten. Vorschlag, im Spiel zu prüfen; die Einstellungen zeigen die Größen bei der aktuellen Bedrohung und haben im Entwickler- oder Testmodus je Variante einen Testknopf (ohne Pfennig, Karma und Abklingzeit) samt Regler für simulierte Mitmacher. Käufer immer dabei, Beitretende ausgelost; fehlen Namen, behalten Dullis ihren Spielnamen. Feindliche menschliche Fraktion, bevorzugt ein Stamm; keine Kinder. Xenotyp immer Baseliner (außer Genies): Im Test vom 12.12.2026 kamen sonst Impids mit Feueratem und Neandertaler.
- **Varianten** (zufällig, gleich wahrscheinlich):
  - **Nackidei-Raid:** ohne Kleidung und Waffen.
  - **Tattergreis-Attacke:** Alter 70 bis 89, alle mit Rückenproblemen (`BadBack`, langsamer), Hemd, Hose, Staubmantel, Hut, unbewaffnet.
  - **Weihnachtsmarktbesucher** (im Spiel Winter, auch Dauerwinter) bzw. **Kegelclub** (Frühling bis Herbst): nur mit Bierflaschen bewaffnet: das Bier des Spiels (`Beer`), das selbst eine Nahkampfwaffe ist (Hinweis des Nutzers, 12.12.2026; RICS führt es als ausrüstbar); Winterkleidung bzw. Hemd und Hose.
  - **Genies** (nur mit Biotech, Xenotyp `Genie`): Hemd (`Apparel_CollarShirt`) und Hose, nur Nahkampfwaffen (Messer oder Keule); einer hat ein Fachbuch dabei.
  - **Tierschutz-Aktivisten:** siehe „Ziele der Angreifer“.
  - **Wilderer** (Nutzer, 19.12.2026, #73; nur mit Wildtieren auf der Karte): Alter 22 bis 45, Schießen 14 bis 18, Präzisions-, Sturm- oder Repetiergewehr, Flakweste, Staubmantel, Cowboyhut.
  - **Raubzwerge** (Nutzer, 19.12.2026, #73; nur mit erreichbarem Erz): „besonders zäh und gut im Nahkampf“. Alter 22 bis 45, männlich mit Bart, kräftiger Körper, Merkmale Zäh und Raufbold, Nahkampf 14 bis 18, Bergbau 14 bis 19; mit Biotech dazu die Gene robust, starker Nahkampf, weniger Schmerz. Streitkolben (eine Spitzhacke als Waffe gibt es im Spiel nicht), Flakweste, Helm.
  - **Weihnachtswichtel** (nur im Dezember, echte Zeit): rot gefärbte Strickmütze, grünes Hemd, rote Hose, unbewaffnet. Jeder hat eine Schoki in der Tasche (Nutzer, 19.12.2026 wieder eingeführt; war vom 17. bis 19.12. weg, weil sie zu Unrecht als Grund fürs sofortige Abziehen galt). Klein, flink und schwach (Nutzer, 12.12.2026): schmaler Körper, Nahkampf 0 bis 2; mit Biotech dazu die Gene schneller Läufer, zart und schwacher Nahkampf.
- **Ankunft:** großer Brief wie bei einem Raid (pausiert nach den Spieleinstellungen; bei Wilderern und Raubzwergen der kleinere gelbe) mit Titel und Erklärung der Variante und den Namen; Angriff auf die Kolonie (ohne Entführen und Stehlen, Rückzug möglich). Danach hält die Ereignis-Abstimmung ihre Ruhezeit ein.
- **Karma:** Käufer −10, Mitmacher −5, Kolonie −1 je Dulli (kleiner als beim Kaninchen). Zählt nicht als Angriff für die Folgeraid-Regeln.

## Ziele der Angreifer, Entführung und Lösegeld (Nutzer, 12.12.2026)
- **Motive der Dulli-Trupps:** Nackideis und Genies wollen **entführen**; Tattergreise („Kaffee und Kuchen“), Weihnachtsmarkt, Kegelclub und Wichtel („Geschenke“) wollen **Vorräte stehlen** (siehe „Stehlen“; eine Vorliebe für Essen oder Bier steht nur im Brief); die **Tierschutz-Aktivisten** wollen **ein Tier stehlen**; **Wilderer** jagen Wild, **Raubzwerge** bauen Erz ab. Der Ankunftsbrief nennt das Ziel.
- **Wilderer und Raubzwerge** (#73; `MapTroops.cs`, Logik `Core/MapTroops.cs`): Grundauftrag ist „Karte verlassen“ (`LordJob_ExitMapBest`); alles andere gibt die Mod jedem Einzelnen als fertigen Auftrag des Spiels vor, geprüft alle 30 Ticks Spielzeit.
  - **Jagen** (`Hunt`): Jeder sucht sich ein eigenes Wildtier, lieber große und solche weit weg von Kolonisten; keine sehr gefährlichen und keine, die explodieren. Das erlegte Tier trägt er von der Karte (`Steal`). Höchstens 6 Versuche, nach 40.000 Ticks (rund 16 Spielstunden) ist Schluss.
  - **Wilderer und Kolonisten:** Sie schießen auf jeden in Sichtweite, der näher als 15 Felder kommt, und hören auf, wenn er weiter als 18 Felder weg ist oder am Boden liegt. Wer selbst auf sie schießt, wird bis 45 Felder bekämpft. Fällt die Hälfte aus, ziehen sie ab.
  - **Schürfen** (`Mine`): Die Bande arbeitet gemeinsam an einem Vorkommen, dem wertvollsten, das von außen erreichbar ist (Marktwert; es zählen höchstens so viele Felder, wie sie abbauen will; auch Stahl). Jeder baut ein oder zwei Felder ab (ausgelost), im normalen Tempo des Spiels. Wer fertig ist oder gerade kein Feld findet, wartet bei den anderen. Schürft keiner mehr, weil alle ihr Soll haben oder das Vorkommen erschöpft ist, steckt jeder einen Stapel ein (`TakeInventory`), und alle verlassen zusammen die Karte (Nutzer, 19.12.2026). Spätestens nach 30.000 Ticks (12 Spielstunden) packen sie ein. Der Rest bleibt liegen und ist wie üblich gesperrt. Erz der Kolonie rühren sie nicht an.
  - **Raubzwerge und Kolonisten:** Sie schlagen zu, wenn jemand auf 3 Felder herankommt, und gehen auf Angreifer bis 12 Felder los. Fällt ein Drittel aus (bei dreien einer), packen sie ein.
- **Tierschutz-Aktivisten** (neue Variante, nur wenn die Kolonie Tiere hat): groß (30 Kampfkraft je Kopf), schnell (Eigenschaft Jogger), unbewaffnet, Nahkampf 0, grünes T-Shirt. Sie laufen zum kleinsten Tier der Kolonie (`LordJob_DefendPoint` an seiner Position, folgt ihm); steht einer daneben, wechselt das Tier die Fraktion und alle rennen damit zum Kartenrand (`LordJob_ExitMapBest`). Brief „Tier „befreit“!“.
- **Stehlen:** Jeder Dieb bekommt das Wertvollste aus Lager und Heimatbereich, das er erreicht und das noch keiner holt (gibt es dort nichts: was sonst sichtbar auf der Karte liegt), so viel er tragen kann, und verlässt damit die Karte (Auftrag `Steal` des Spiels). Ist nichts erreichbar, greift der Trupp an, bis ein Weg frei ist; ist nichts mehr da, ziehen die übrigen ab. `LordJob_Steal` des Spiels taugt dafür nicht: Er sucht nur 7 bzw. 12 Felder um den Dieb herum (Spieltest vom 19.12.2026).
- **Entführen:** Twitch-Raids (immer, außer friedlichem Besuch) und Nackideis/Genies kämpfen, bis so viele Kolonisten am Boden liegen, wie sie verschleppen wollen (einer, ab 6 Angreifern zwei), oder bis einer am Boden liegt und sie die Hälfte ihrer Leute verloren haben. Dann gehen die nächsten freien Angreifer zu den Opfern, auch quer über die Karte, und tragen sie weg (Auftrag `Kidnap` des Spiels); fällt einer aus, übernimmt ein anderer. Die übrigen decken den Abzug (`LordJob_Kidnap`) und gehen dann. Ist kein Opfer erreichbar, kämpft der Trupp weiter.
- **Lösegeld** (Einstellung „Entführte Kolonisten: Lösegeld im Chat sammeln“, Vorgabe an): Verschleppt ein solcher Trupp einen Kolonisten (P16), verbinden die Entführer seine Wunden (sonst verblutet er oft, bevor der Chat zahlen kann), er heißt „Der entführte …“ bzw. „Die entführte …“, und ein Brief nennt das Lösegeld, im Ton des Trupps (Nackideis: „Wir hatten unseren Spaß mit …, aber man lebt ja nicht nur von Luft und Liebe …“, Genies: Forschungsprojekt, Twitch-Raid: nüchtern). Höhe nach Wert: 40 % des Marktwerts, auf 50 gerundet, 300 bis 1200 Pfennig. Der Chat legt mit `!lösegeld <Betrag>` zusammen (auch `!loesegeld`; immer erlaubt, an RICS vorbei; nie mehr als fehlt; `!lösegeld` ohne Zahl zeigt, was fehlt), **10 Minuten** lang. Jeder Beitrag zählt im Karma wie ein guter Kauf.
  - **Zusammen:** Der Kolonist kommt am Kartenrand zurück, mit seinem Namen; mit 35 % Wahrscheinlichkeit bleibt eine Folge: Nackideis → Nudist, Genies → Zu klug, Twitch-Raid → nervös.
  - **Nicht zusammen** (Frist um, oder der Kolonist ist nicht mehr bei den Entführern): Alle bekommen ihre Pfennig zurück; der Kolonist bleibt mit dem Namen „Der entführte …“ bei der Fraktion, wie im Spiel üblich (später vielleicht zu befreien).
  - **Nackideis** geben mit 50 % nach 2 bis 4 Spieltagen doch zurück, ohne Lösegeld (Nutzer, 13.12.2026): „Auch wir Nudisten haben Ansprüche. Er/Sie könnte sich wenigstens einmal in der Woche an allen Stellen waschen.“ Diese Rückgabe steht im Spielstand (`CompanionGameComponent`); die übliche Folge mit 35 % gilt auch hier.
- Überwachung und Sammlungen liegen nur im Arbeitsspeicher: Nach dem Laden eines Spielstands verhalten sich laufende Trupps wie im Spiel üblich, eine laufende Sammlung entfällt und die Beiträge werden zurückgezahlt. Der Entführte bleibt dann bei den Entführern. Nur die geplante Rückgabe durch die Nackideis steht im Spielstand.
- Im Spiel geprüft am 19.12.2026 (1.7.5041, Attrappe): Stehlen, Tierdiebstahl, Entführen, Lösegeld, Rückkehr, Rückzahlung, späte Rückgabe, Speichern und Laden (Einzelheiten in `ARCHITEKTUR.md`, „RimWorld-Stand“).

## Gruß aus dem Chat (Nutzer, 12.12.2026)
- **Kauf** mit `$Gruß @Name` (auch `$Gruss`, `!buy Gruß Name`) an RICS vorbei, Vorgabe 150 Pfennig (einstellbar). Bezahlt wird erst, wenn der Kolonist gefunden ist.
- **Ziel:** nur ein vorhandener Kolonist eines **anderen** Zuschauers (Zuordnung aus RICS), nicht der eigene, keine Kolonisten ohne Zuschauer. Gesucht wird über den Namen im Spiel und den Twitch-Namen: `@` und Satzzeichen werden übergangen, Groß/klein und Umlaute (ä = ae) egal; dann eindeutiger Anfang ab 3 Zeichen; dann Tippfehler (bis 4 Zeichen keiner, bis 8 einer, sonst zwei; vertauschte Buchstaben zählen als einer). Mehrere gleich gute Treffer: kein Kauf, die Antwort nennt die Kandidaten.
- **Wirkung:** Gedanke „Gruß von <Name>“ (`TC_ChatGreeting`), +3 Stimmung für einen Tag; jeder weitere Gruß an denselben Kolonisten verlängert um einen Tag, ohne Grenze, und nennt den letzten Absender.
- **Karma:** kaum: Zuschauer +1, Kolonie +0,5.
- **Soziale Meinung** (Nutzer, 13.12.2026): Hat der Absender selbst eine Figur, mögen sich beide ein wenig mehr: gegenseitig +1 Meinung für 7 Tage (`TC_GreetingSocial`), höchstens einmal je Spieltag und Paar; tägliche Grüße stapeln sich bis +7. Die eigene Figur findet die Mod über die Twitch-ID (wie die Ziele), erst ersatzweise über den Namen. Die Antwort sagt, ob die Meinung gestiegen ist oder erst am nächsten Spieltag wieder steigt; im Log steht das Ergebnis ohne Namen (Stream vom 16.12.2026: „hat einmal geklappt, einmal nicht“, ohne sichtbaren Grund).
- Einblendung im Spiel mit beiden Namen; im Log ohne Namen.

## Karma (Feature-Issue #24, Nutzer 22.11.2026)
Zwei Ebenen. Alle Zahlen sind Vorschläge von Claude und in den Einstellungen unter „Karma“ (Schwellen, Halbwertszeit, Chance) bzw. in `KarmaRules` festgelegt.

**Karma der Zuschauer** = das RICS-Karma (`Viewer.Karma`, 0 bis 200, Start 100; RICS lässt es von selbst langsam sinken und nutzt es als Faktor für Pfennig). Die Mod verändert es über `GiveKarma`/`TakeKarma`:
| Aktion | Zuschauer |
|---|---|
| Ware für die Kolonie gekauft (`$…`, bezahlt) | +2 |
| Killer-Kaninchen gekauft | −20 |
| beim Kaninchen-Angriff mitgemacht | −10 |
| `!joinraid` bei einem feindlichen Twitch-Raid (einmal je Raid; nicht bei einem friedlichen Besuch) | −10 |
| Dulli-Trupp gekauft / mitgemacht | −10 / −5 |
| Gruß an den Kolonisten eines anderen Zuschauers | +1 |

**Folgen für Einlösungen:** Kauft jemand einen neuen Kolonisten (`!pawn`), prägt sein Karma den Kolonisten: unter 40 eine schlechte Eigenschaft (Psychopath, Weichei, langsamer Lerner, depressiv, flatterhaft, aufreibend; **nie Pyromane und nie faul oder träge**, Nutzer 22.11.2026) und schwer krank (Pest, Malaria oder Grippe); unter 70 eine schlechte Eigenschaft; ab 160 eine gute (fleißig, zäh, schneller Lerner, Frohnatur, eiserner Wille). Brief „Karma“ im Spiel. Weitere Einlösungen später.

**Karma der Kolonie:** laufender Wert −100 bis +100, im Spielstand gespeichert (`CompanionGameComponent`), unabhängig davon, wer gerade zuschaut. Klingt mit einer Halbwertszeit (Vorgabe 3 h Echtzeit) gegen 0 ab.
| Aktion | Kolonie |
|---|---|
| Ware gekauft | +1 |
| neuer Kolonist | +5 |
| gewähltes gutes / schlechtes Ereignis | +5 / −5 |
| gewähltes verheerendes Ereignis / Segen | −15 / +15 |
| je angreifendes Killer-Kaninchen | −2 |
| je angreifender Dulli | −1 |
| Gruß | +0,5 |
| je Raider eines feindlichen Twitch-Raids (nach der Begrenzung) | −4 (doppelt so viel wie ein Kaninchen, Nutzer 22.11.2026) |

**Ausgleichende Gerechtigkeit:** Ab ±40 Kolonie-Karma steht in einer Ereignis-Abstimmung mit wachsender Chance (bei ±100: 60 %) eine besondere Option zur Wahl, statt „Nichts passiert“/„Wetterwechsel“ bzw. einer neutralen: bei gutem Karma etwas Verheerendes (`EventCatalog.Doom`: Rudel mordlustiger Tiere, Insektenbefall, Massenwahnsinn der Tiere, psychische Drohne, giftiger Niederschlag, vulkanischer Winter, Schiffsteile), bei schlechtem ein Segen (`EventCatalog.Blessing`: Anima-Baum, Gauranlen-Kapsel, Polux-Baum, Wanderer mit Himmelslaterne; nur mit dem jeweiligen DLC). Vorgabe: Es bleibt eine Wahl, der Chat kann es abwenden; dann bleibt das Karma hoch und die Chance besteht in der nächsten Runde wieder. Schalter „Tritt ohne Abstimmung ein“ (Nutzer, 22.11.2026; Vorgabe aus): Dann passiert das Besondere statt der Abstimmung. Die Einblendung der Abstimmung zeigt das Kolonie-Karma.

## Stufe 4 (später)
Spielereignisse (Raid beginnt, Kolonist stirbt) an den Server melden; der Server könnte daraus Wetten starten oder Effekte auslösen. Eigene Serveranforderung, wenn es so weit ist. Weiteres Balancing erst nach den ersten Streams.

## Bauen und Testen
- Projekt `Source/TwitchCompanion` (`net472`, `Krafs.Rimworld.Ref` 1.6.4871, `Lib.Harmony` nur als Referenz); RICS wird nicht gebraucht (Reflexion). Bauen mit `dotnet build -c Release` im Ordner `Source`; die DLL landet in `1.6/Assemblies/` (nicht im Repository).
- Unit-Tests in `Source/TwitchCompanion.Tests` (`net8.0`, xUnit) für alles in `Core/`, dazu `ServerLink` gegen eine Attrappe (`FakeServer`, `HttpListener` auf localhost): `dotnet test` im Ordner `Source`.
- Weitere Unit-Tests folgen mit Inflation, Losen der Rolle und Gegenteil-Regel.
- Attrappe für Spieltests: `tools/attrappe-server.mjs` (Node, Vorgabe Port 3999, nur lokal, verweigert Port 3000) nach dem Entwurf „Chat-Brücke“ (#74, #79); später auch #80, #81.
- Für Spieltests muss Steam laufen, sonst fehlen die Workshop-Mods (Harmony, RICS). Das Log schreibt RimWorld 1.7 auch mit eigenem Datenordner in den normalen Log-Ordner.
- Spieltest ohne Eingriff in die eigenen Daten: `RimWorldWin64.exe` (1.7: `RimWorld.exe`) `-savedatafolder=<Testordner> -quicktest -twitchcompanion-server=http://localhost:3999`.
- RimWorld 1.7 läuft auf .NET 10 statt Unity/Mono. Das Paket `Krafs.Rimworld.Ref` 1.7 gibt es nur für `net10.0`; gebaut wird deshalb weiter gegen 1.6, und nach einem Spiel-Update ist die fertige DLL gegen die neuen Spieldateien und Harmony zu prüfen (alle Typ- und Memberverweise auflösbar). Das Log liegt unter 1.7 im Unterordner `Logs/`.
- Das RICS-Fenster „Live Chat“ taugt ohne echte RICS-Twitch-Verbindung nicht für Befehlstests (siehe „Ausgang“).

## Status
Entwurf. Version 0.1 (Feature-Issue #2): Serveranbindung gegen den nicht gemergten Server-Vertrag umgesetzt, gegen die Attrappe getestet; Test gegen den echten Server und im Stream offen.
