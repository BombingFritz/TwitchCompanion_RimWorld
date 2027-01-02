# Twitch Companion for RimWorld

RimWorld-Mod, die die Mod **RICS** ([CAP] Rimworld Interactive Chat Service) an den [Twitch Companion JS server](https://github.com/BombingFritz/Twitch-Companion-JS-server) anbindet: Zuschauer spielen über den Chat mit, der Chatbot antwortet für das Spiel, Twitch-Raids kommen mit wechselnden Rollen im Spiel an, Abstimmungen über Spielereignisse laufen als Twitch-Abstimmung. Dazu eine Preisinflation gegen Itemfluten.

**Stand:** Version 0.2.0 (siehe [CHANGELOG](CHANGELOG.md)): Befehle, Käufe, Antworten und Coins laufen über den Server, Ereignis-Abstimmungen als Twitch-Abstimmung, eingehende Twitch-Raids (Folgeraids friedlich, halb so stark oder per Abstimmung), Karma, kaufbare Angriffe (Killerkaninchen, Dulli-Trupps, darunter Wilderer, Raubzwerge und Amerikaner), Gruß an Kolonisten anderer Zuschauer, Entführungen mit Lösegeld aus dem Chat und die Personalakten der Kolonie auf der Website [Stream-Kartei](https://bombingfritz.github.io/StreamKartei/rimworld/). Alle genutzten Server-Verträge sind gemergt (`docs/ARCHITEKTUR.md`, Abschnitt „Serverstand und Integration“). Siehe [Spec](docs/specs/mod.md), [ADR 0001](docs/adr/0001-ergaenzung-zu-rics.md), [Offene Punkte](docs/OFFEN.md).

## Voraussetzungen
- RimWorld 1.6 oder 1.7, Harmony
- [RICS](https://github.com/ekudram/-cap-RimworldInteractiveChatServices/releases) 1.56 bis 1.59 (zuletzt mit 1.59 geprüft), **ohne** eingetragenen Twitch-Token; in RICS „Twitch-Raids“ an
- Twitch Companion JS server auf demselben PC: ab `main` `cc6da34` (Chat-Brücke, Abstimmung, Raids, Scope `channel:manage:polls`), für die Stream-Kartei ab `d3a4ccc` mit eingerichtetem und eingeschaltetem Modul „Stream-Kartei“

## Installieren
**Fertiger Mod-Ordner (empfohlen):**
- Feste Version: unter [Releases](https://github.com/BombingFritz/TwitchCompanion_RimWorld/releases) das Zip `TwitchCompanion_RimWorld-vX.Y.Z.zip` am jeweiligen Release.
- Neuester Stand von `main` (Testversion): unter [Actions](https://github.com/BombingFritz/TwitchCompanion_RimWorld/actions/workflows/mod-paket.yml) den obersten erfolgreichen Lauf öffnen und unten bei „Artifacts“ `TwitchCompanion_RimWorld-main-<commit>` herunterladen (dafür bei GitHub angemeldet sein; 30 Tage verfügbar).
- Entpacken und den Ordner `TwitchCompanion_RimWorld` in den Ordner `Mods` von RimWorld legen. RimWorld muss dafür beendet sein, sonst ist die DLL gesperrt. Eine ältere Fassung vorher aus dem Mods-Ordner nehmen, nicht daneben liegen lassen.
- Gebaut wird das Zip vom Workflow `.github/workflows/mod-paket.yml` bei jedem Push auf `main` (mit Unit-Tests) und beim Veröffentlichen eines Releases.

Weiter mit Schritt 3 unten.

## Selbst bauen (Entwicklung)
1. .NET SDK 8 installieren (das SDK, nicht nur die Runtime), im Ordner `Source` `dotnet build TwitchCompanion -c Release` ausführen. Beim ersten Mal lädt das die RimWorld-Referenzen und Harmony aus NuGet. Die DLL landet in `1.6/Assemblies/`.
2. `About/`, `1.6/`, `Defs/`, `Languages/`, `LoadFolders.xml` und `LICENSE` in den Ordner `Mods/TwitchCompanion_RimWorld` von RimWorld kopieren (oder den Repository-Ordner dorthin verlinken). RimWorld muss dafür beendet sein, sonst ist die DLL gesperrt. Eine ältere Fassung vorher aus dem Mods-Ordner nehmen, nicht daneben liegen lassen.
3. In RimWorld nach Harmony und RICS laden. In RICS keinen Twitch-Token eintragen.
4. Mod-Einstellungen „Twitch Companion“: Brücke aktiv, Server-Adresse `http://localhost:3000`, „Nur in der Twitch-Kategorie RimWorld“ an (Reiter „Übersicht“). Der Status dort zeigt Verbindung, Kategorie und Zähler.
5. Stream-Kartei (optional): in den Mod-Einstellungen, Reiter „Karma & Kartei“, „An den Server senden (Website Stream-Kartei)“ einschalten. Unter „Senden:“ steht die letzte Antwort des Servers. Ein Stand darf höchstens 256 KB groß sein, so viel nimmt der Server an (Schutz vor versehentlich riesigen Anfragen); die Grenze ist unter „Größte Sendung (KB)“ einstellbar, falls der Server mehr erlaubt. Mehr dazu in der [Spec](docs/specs/kartei.md), Abschnitt „Größe und Grenze“. Ohne Zuschauerdaten vorab ansehen: „Vorschau jetzt schreiben“ (Datei im RimWorld-Konfigurationsordner unter `TwitchCompanion/`).
6. Für den Stream in den RimWorld-Optionen „Im Hintergrund weiterlaufen“ einschalten, sonst bleiben Befehle liegen, solange RimWorld nicht im Vordergrund ist.

Ohne Server: Testmodus in den Mod-Einstellungen („Übersicht“), Testnachrichten im Reiter „Test“ einspeisen; Antworten stehen im Log.

## Testen
- Unit- und Verbindungstests: `dotnet test` im Ordner `Source` (Attrappe auf localhost, nie gegen den echten Server).
- Einstieg für neue Sitzungen: [docs/UEBERGABE.md](docs/UEBERGABE.md).
- Spieltest: Anleitung, automatischer Test (`tools/spieltest/trupp-test.ps1`) und häufige Fehler in [docs/SPIELTEST.md](docs/SPIELTEST.md).
- Attrappe von Hand: `node tools/attrappe-server.mjs 3999`, RimWorld mit `-twitchcompanion-server=http://localhost:3999` starten (am besten mit eigenem `-savedatafolder=…`, damit RICS-Zuschauerdaten getrennt bleiben). Nachrichten einspeisen mit `POST http://localhost:3999/attrappe/chat {"login":"anna","text":"!bal"}`, gesendete Antworten unter `GET /attrappe/sent`; weitere Steuerung im Dateikopf.

## Schnittstelle zum Server
Regeln und Endpunkte für Verbraucher stehen in der Server-Doku [VERBRAUCHER.md](https://github.com/BombingFritz/Twitch-Companion-JS-server/blob/main/docs/VERBRAUCHER.md), verbindlich sind die Specs dort unter `docs/specs/`. Welche Specs und welchen Serverstand die Mod nutzt, steht in [docs/ARCHITEKTUR.md](docs/ARCHITEKTUR.md), Abschnitt „Serverstand und Integration“. Die Mod meldet sich an jeder Anfrage als `client=rimworld` mit ihrer Version (`client_version`, aus `CHANGELOG.md` und Git-Commit).

## Daten und Netzwerk
Siehe [docs/LIZENZ.md](docs/LIZENZ.md), Abschnitt „Daten und Verbindungen“. Kurz: nur Verbindung zum Server auf diesem PC, kein Twitch-Token; Zuschauerdaten speichert RICS in seinen eigenen Dateien. Mit der Stream-Kartei veröffentlicht der Server den Stand der Kolonie (ohne Twitch-IDs und Logins) im öffentlichen Repository `StreamKartei`.

## Wegbereiter und Inspiration
Ohne diese beiden Mods gäbe es dieses Projekt nicht. Danke an ihre Autoren:
- **[Twitch Toolkit](https://github.com/hodlhodl1132/TwitchToolkit)** von hodlhodl1132: hat den Weg bereitet, dass Zuschauer über den Chat in RimWorld mitspielen.
- **[RICS](https://github.com/ekudram/-cap-RimworldInteractiveChatServices)** ([CAP] Rimworld Interactive Chat Service) von Captolamia: Inspiration und bis heute technische Grundlage dieser Mod.

Geplant ist, RICS schrittweise durch eigenen Code zu ersetzen ([Issue #82](https://github.com/BombingFritz/TwitchCompanion_RimWorld/issues/82), [ADR 0002](docs/adr/0002-rics-ersetzen.md)). Der Verweis auf beide Mods bleibt.

## Lizenz
GNU AGPL-3.0, siehe [LICENSE](LICENSE) und [docs/LIZENZ.md](docs/LIZENZ.md).
