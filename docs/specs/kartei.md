# Spec: Stream-Kartei für RimWorld

**Status:** umgesetzt. Feature-Issue #36, Server-Issue BombingFritz/Twitch-Companion-JS-server#98. Vertrag: Server-Spec [`stream-kartei.md`](https://github.com/BombingFritz/Twitch-Companion-JS-server/blob/d3a4ccc/docs/specs/stream-kartei.md), Abschnitt „Stufe 2: RimWorld“, vereinbart mit Server-PR #138, umgesetzt mit #139 (Server-`main` @ `d3a4ccc`). Grundlage des Vertrags ist der Formatvorschlag dieses Dokuments. Die Website ist `BombingFritz/StreamKartei`.

## Ziel
Wie für UBOAT soll es für RimWorld eine eigene Seite der Stream-Kartei geben (Nutzer, 24.11.2026):
- **Personalakten** der Kolonisten, ausführlich, dazu die **Verstorbenen** (Nutzer, 24.11.2026: „Verstorbene“, auf der Seite eingeleitet mit „Wir gedenken: …“).
- **Statistik der ganzen Kolonie** als **eigene Unterseite** (Nutzer, 24.11.2026).
- Aktualisierung regelmäßig, aber nicht zu oft, damit Spiel und Server nicht leiden.

## Aufbau
```
RimWorld-Mod ──baut alle 10 min (nur bei Änderung, nach hello sofort)──> Stand (JSON)
      │
      └─POST lokal /api/kartei/rimworld──> Server ──GitHub-API──> StreamKartei, Zweig „data“:
                                                          rimworld/pawns.json, rimworld/colony.json, Eintrag in index.json
```
- Der Server liest den RimWorld-Spielstand nicht selbst (anders als bei UBOAT): Spielstände sind groß, und die Mod hat die Daten im Spiel ohnehin, samt deutscher Bezeichnungen und der Zuordnung zu Zuschauern.
- Die Mod baut den Stand im Hauptthread des Spiels, höchstens alle 10 min (`karteiIntervalMinutes`), und gibt ihn nur weiter, wenn sich der Inhalt geändert hat (Fingerabdruck ohne Zeitstempel). Der Server hält zusätzlich seinen Mindestabstand von 10 min zwischen Veröffentlichungen.

## Datenschutz
- Twitch-Logins und -Namen erscheinen nicht auf der Website (Server-Spec, Entscheidung vom 21.11.2026).
- Die Mod schickt dem Server je verknüpfter Figur die Twitch-ID (`linkedUserId`), **nur lokal**: Damit kann der Server Figuren von `!privat`-Zuschauern ausblenden, auch wenn jemand `!privat` erst später einschaltet. Der Server entfernt das Feld vor dem Veröffentlichen. Die Vorschau-Datei der Mod enthält es nie.
- Die Mod filtert selbst, soweit sie `!privat` in diesem Lauf gesehen hat; maßgeblich ist der Filter des Servers mit seiner vollständigen Liste.
- **Kein Ausblenden nach Name** (Nutzer, 30.11.2026): Wer einen Pawn übernimmt, will offensichtlich angezeigt werden; der Server blendet nicht zusätzlich nach dem Namen aus (anders als bei UBOAT).
- **Name der Figur** (Nutzer, 24.11.2026): Der Spitzname ist der Hauptname, den das Spiel überall zeigt, und passt zu den Zuschauern; er wird benutzt (`name`). Bei Figuren von Zuschauern ist er bei RICS gleich dem Twitch-Namen. Twitch-Logins als eigenes Feld oder Zuordnungen gehen trotzdem nicht auf die Seite.
- Nicht enthalten: Raider, Killerkaninchen und andere Figuren außerhalb der Kolonie; Karma einzelner Zuschauer; Dateiname oder Ordner des Spielstands.

## Format
Alle Zeitpunkte ISO, Zahlen ohne Einheit. Texte kommen aus dem Spiel (in der Spielsprache, beim Nutzer Deutsch) und sind für die Website nicht vertrauenswürdig. Unbekannte Felder ignorieren; `schemaVersion` steigt nur bei nicht rückwärtskompatiblen Änderungen. Ein Wert, den das Spiel nicht hergibt, ist `null` bzw. eine leere Liste.

### `rimworld/pawns.json` – Personalakten
```json
{
  "schemaVersion": 1, "game": "rimworld", "gameVersion": "1.6.4871 rev591", "generatedAt": "…",
  "colonists": [ {
    "name": "Kiwi", "nameFirst": "Karla", "nameNick": "Kiwi", "nameLast": "Weber",
    "title": "Gärtnerin", "genderLabel": "Weiblich", "ageBiological": 31, "ageChronological": 95, "xenotype": "Baseliner",
    "statusLabel": "in der Kolonie", "mood": 64,
    "childhood": { "title": "Bauernkind", "description": "…" }, "adulthood": null,
    "traits": ["Fleißig"],
    "skills": [ { "name": "Pflanzen", "level": 9, "passion": "Leidenschaft", "disabled": false } ],
    "health": [ { "label": "Narbe", "part": "Linker Arm" } ],
    "weapon": "Revolver", "apparel": ["Hemd"],
    "relations": [ { "label": "Schwester", "other": "Rolf" } ],
    "killsHumanlike": 2, "killsAnimals": 5, "daysAsColonist": 12.3,
    "viewerLinked": true, "diedLabel": null
  } ],
  "deceased": [ { "name": "Rolf", "statusLabel": "verstorben", "diedLabel": null, "…": "…" } ]
}
```
- `colonists`: freie Kolonisten auf Karten, in Karawanen und unterwegs; sortiert nach Name.
- `deceased`: Verstorbene der Spielerfraktion, die das Spiel noch kennt. Auf der Seite unter „Wir gedenken: …“ (Nutzer, 24.11.2026). `diedLabel` (Spieldatum des Todes) [UNGEKLÄRT: Quelle im Spiel noch zu klären, vorerst `null`].
- `title`: Titel aus dem Lebenslauf; `childhood`/`adulthood`: Abschnitte des Lebenslaufs mit Beschreibung.
- `skills.passion`: „keine“, „Interesse“, „Leidenschaft“; `disabled`: Fertigkeit ist für die Figur gesperrt.
- `health`: nur sichtbare Einträge (Verletzungen, Krankheiten, Implantate), mit Körperteil.
- `mood`: Stimmung in Prozent; `null` bei Verstorbenen.
- `relations`: nur zu anderen Menschen der Kolonie, wichtigste Beziehung je Person.
- `viewerLinked`: Die Figur gehört einem Zuschauer, ohne zu sagen, welchem.
- An den Server zusätzlich `linkedUserId` (Twitch-ID, nur Ziffern, nur lokal, siehe oben), bei Kolonisten und Verstorbenen. Figuren ohne Twitch-ID aus Ziffern (andere Plattform, unbekannt) bekommen keins.

### `rimworld/colony.json` – Statistik der Kolonie (Unterseite)
```json
{
  "schemaVersion": 1, "game": "rimworld", "gameVersion": "…", "generatedAt": "…",
  "colonyName": "Spargelhof", "factionName": "Neue Siedler", "dateLabel": "7. Aprimay 5501", "daysPassed": 37,
  "storyteller": "Cassandra", "difficulty": "Raue Welt", "biome": "Gemäßigter Wald",
  "wealth": { "total": 13166, "items": 6000, "buildings": 5000, "pawns": 2166 },
  "colonists": 6, "prisoners": 0, "animals": 3, "deceased": 1, "averageMood": 64,
  "colonyKarma": { "value": 13, "label": "ausgeglichen" },
  "mods": ["RICS", "Twitch Companion"]
}
```
- Werte der Heimatkarte mit den meisten Kolonisten; `colonyKarma` aus dem Karma-System der Mod (Spec `mod.md`, Abschnitt „Karma“), `null`, wenn es aus ist.
- `mods`: aktive Mods ohne die offiziellen Inhalte (wie `mods` bei UBOAT).
- Später denkbar [nicht umgesetzt]: Verlauf über die Zeit (Wohlstand, Kolonisten), Zahl der überstandenen Raids, gewählte Ereignisse.

### Beispieldaten (Dummys)
Erfundene Daten im Format liegen unter `docs/kartei-beispiel/` (Personalakten, Statistik, Körper an den Server). Die Mod erzeugt sie selbst, ein Test hält sie aktuell.

### Größe
Bei 10 bis 20 Kolonisten etwa 30 bis 60 KB für `pawns.json`, unter 2 KB für `colony.json`.

## In der Mod
- `Core/Kartei.cs`: Datenmodell, JSON (`KarteiJson.Pawns`, `KarteiJson.Colony`, `KarteiJson.ServerBody`), Fingerabdruck, Takt, Prüfung vor dem Senden (`KarteiValidation`), Antwort (`KarteiReply`), wann gesendet wird (`KarteiSendGate`). Unit-Tests `KarteiTests`.
- `KarteiExport.cs`: baut den Stand aus dem Spiel (Kolonisten, Verstorbene, Kolonie, Zuordnung zu Zuschauern aus RICS), schreibt die Vorschau und sendet.
- `ServerLink.SendKartei`: `POST /api/kartei/rimworld` im Hintergrund, Antwort über die Warteschlange in den Hauptthread.
- Einstellungen „Stream-Kartei“: Vorschau-Datei regelmäßig schreiben (Vorgabe aus), „An den Server senden“ (Vorgabe aus, nicht im Testmodus), Takt in Minuten, Knopf „Vorschau jetzt schreiben“, Anzeige der letzten Antwort. Die Vorschau liegt im RimWorld-Konfigurationsordner unter `TwitchCompanion/kartei-rimworld-pawns.json` und `…-colony.json`, ohne Twitch-IDs.

## Senden an den Server
Nach der Server-Spec (Stufe 2, `d3a4ccc`):
- `POST /api/kartei/rimworld`, JSON, nur lokal, ohne Token und ohne `Origin`; Körper `{pawns, colony}` wie `docs/kartei-beispiel/an-den-server.json`.
- **Leere Kolonie** (Nutzer, 11.12.2026): Ohne Kolonisten und ohne Verstorbene, etwa während eine neue Kolonie angelegt wird, sendet die Mod nichts; die Website behält den letzten Stand. Im Stream vom 02.12.2026 stand sonst eine Dreiviertelstunde lang eine leere Kolonie auf der Seite.
- **Vor dem Senden** prüft die Mod die Pflichtfelder (`schemaVersion` 1 und `game` „rimworld“ in beiden Teilen, `pawns.colonists` und `pawns.deceased` als Listen, jeder Eintrag mit nicht leerem `name`, `linkedUserId` nur als Text aus Ziffern) und die Grenze von 256 KB. Passt etwas nicht, geht nichts raus; die Einstellungen zeigen den Grund.
- **Antworten:** `200 {ok:true, status:"scheduled", nextPublishAt}` (die Einstellungen zeigen die Uhrzeit) und `200 {ok:true, status:"unchanged"}`. Ablehnungen: `invalid` (400, 413, 415, mit `error`), **jeder 403** als „verboten“ (auch ohne `reason`, fremde Herkunft), `disabled` und `not_configured` (503), `error` (500). 404 ohne `reason`: älterer Server ohne den Endpunkt. Unbekannte Zusatzfelder werden ignoriert.
- **Erneut senden:** Liegt es am Weg (nicht erreichbar, `disabled`, `not_configured`, 404 ohne `reason`, jeder 5xx), geht derselbe Stand beim nächsten Takt erneut raus. Liegt es am Inhalt (`invalid`, `forbidden`), erst nach einer Änderung. Beim Einschalten von „An den Server senden“ und nach einem neuen `hello` der Chat-Brücke (der Server hält den Stand nur im Arbeitsspeicher) baut und sendet die Mod sofort, auch unverändert (auch wenn die Vorschau denselben Stand schon geschrieben hat); gleich nach einem Serverneustart antwortet der Server darauf einmal `scheduled` und veröffentlicht nur bei Änderung.
- Ob und wann der Server bei GitHub veröffentlicht hat, steht nicht in der Antwort, sondern im Serverlog und in `kartei show`.
- Test-Attrappe `tools/attrappe-server.mjs`: prüft dieselben Pflichtfelder, 413, 415, antwortet `scheduled`/`unchanged`; `POST /attrappe/kartei {mode}` stellt `disabled`, `not_configured`, `missing` (404) oder `error` (500) ein. Maßgeblich ist der echte Server.

## Offen
- [UNGEKLÄRT] Todesdatum der Verstorbenen.
- Website: `BombingFritz/StreamKartei` (eigenes Repository, RimWorld-Seite seit dessen PR #16), https://bombingfritz.github.io/StreamKartei/rimworld/. Die Kachel auf der Startseite erscheint erst mit dem ersten veröffentlichten RimWorld-Stand (Eintrag in `index.json`).
- Reale Abnahme: Teil 1 off stream am 02.12.2026 bestanden (Server-Issue #98). Offen: Serverneustart mit `hello`, `!privat` mit einem Zuschauer-Pawn, Beobachtung im Stream.
