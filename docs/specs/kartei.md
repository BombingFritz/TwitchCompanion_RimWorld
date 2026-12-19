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
- Die Mod filtert selbst mit der Privat-Liste, die sie nach dem Verbinden und nach dem Laden vom Server holt, und den Ereignissen danach; maßgeblich ist der Filter des Servers mit seiner vollständigen Liste.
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
    "id": "p8812", "name": "Kiwi", "nameFirst": "Karla", "nameNick": "Kiwi", "nameLast": "Weber",
    "title": "Gärtnerin", "genderLabel": "Weiblich", "ageBiological": 31, "ageChronological": 95, "xenotype": "Baseliner",
    "statusLabel": "in der Kolonie", "mood": 64,
    "childhood": { "title": "Bauernkind", "description": "…" }, "adulthood": null,
    "traits": ["Fleißig"],
    "skills": [ { "name": "Pflanzen", "level": 9, "passion": "Leidenschaft", "disabled": false } ],
    "health": [ { "label": "Narbe", "part": "Linker Arm" } ],
    "weapon": "Revolver", "apparel": ["Hemd"],
    "relations": [ { "label": "Schwester", "otherId": "p9031" } ],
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
- `id`: neutrale Kennung der Figur („p“ + `thingIDNumber` des Spiels), gleichbleibend im Spielstand, ohne Bezug zum Zuschauer (seit #57).
- `relations`: nur zu anderen Figuren aus `colonists` und `deceased`, wichtigste Beziehung je Person. `otherId` verweist auf deren `id`; die Website setzt den Namen ein und zeigt die Beziehung nicht, wenn die Figur fehlt (etwa wegen `!privat`). Bis #57 stand hier der Name als `other`; die Mod sendet `other` nicht mehr.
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

### Größe und Grenze
Bei 10 bis 20 Kolonisten etwa 30 bis 60 KB für `pawns.json`, unter 2 KB für `colony.json` (vor der Erweiterung unten). Gemessen am 17.12.2026: 11 Kolonisten und 3 Verstorbene, kompakt etwa 2,3 KB je Figur, Körper an den Server rund 33 KB. Mit Geflecht, Wiki-Wörterbuch und Tieren grob 3,5 KB je Figur, dazu bis etwa 60 KB für die Tierliste (höchstens 300 Tiere).

**Grenze: 256 KB je Sendung** (Server-Spec, Endpunkt `POST /api/kartei/rimworld`, „Größe“).
- **Grund:** Der Server schützt damit seinen lokalen Endpunkt vor versehentlich riesigen Anfragen. GitHub selbst wäre nicht die Grenze. Ein größerer Körper bekäme `413`.
- **Was passiert:** Die Mod prüft vorher selbst (`KarteiValidation.Check`). Ist der Stand zu groß, sendet sie nichts; die Einstellungen zeigen „nicht gesendet, größer als … KB (… KB)“, und die Website bleibt auf dem letzten Stand. Die Größe der letzten Sendung steht in den Einstellungen unter „Größte Sendung (KB)“.
- **Wann es eng wird:** rechnerisch ab etwa 60 bis 70 Figuren (Kolonisten und Verstorbene zusammen). Verstorbene fallen nie aus der Liste, eine lange Kolonie kann also dorthin wachsen.
- **Einstellbar** (Nutzer, 17.12.2026): Mod-Einstellung „Größte Sendung (KB)“ (`karteiMaxKb`, Vorgabe 256, 64 bis 8192). Nur erhöhen, wenn der Server mehr annimmt, sonst lehnt er mit 413 ab. Höhere, auf dem Server einstellbare Grenze angefragt: BombingFritz/Twitch-Companion-JS-server#217 (Vorschlag 1 MB), Feature-Issue #66.
- Später denkbar [nicht umgesetzt]: statt nichts zu senden stufenweise kürzen (zuerst Lebensläufe und Geflecht der Verstorbenen, dann Details der Tiere).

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

## Erweiterung: Geflecht, Vorräte, Tiere, Wiki (Vorschlag)
**Status:** Vorschlag vom 17.12.2026, noch nicht umgesetzt. Wünsche des Nutzers vom 17.12.2026 für die Website: Unterseiten für das soziale Geflecht der Kolonie (wer ist mit wem befreundet, verfeindet, verwandt, verliebt, verheiratet), die Vorräte und die Tiere (mit Stammbaum, soweit das Spiel ihn kennt), dazu Links ins englische RimWorld-Wiki. Datenschutzteil aus #57.

**Server:** Keine Änderung nötig. Alle Felder sind neu und rückwärtskompatibel (`schemaVersion` bleibt 1). Der Server reicht unbekannte Felder unverändert durch und blendet weiter nur ganze Einträge von `!privat`-Figuren aus (Server-Spec `stream-kartei.md`, Abschnitt „Veröffentlichen“).

**Schon erledigt, ohne neue Felder:** Der Killcount steht als „Bodycount“ auf der Website (Rangliste nach `killsHumanlike` bzw. `killsAnimals`, `StreamKartei` PR #25). Eine Liste mit Namen der Getöteten führt das Spiel nicht; sie ist nicht Teil dieses Vorschlags. Befehl für den Streamer: #58.

### Kennungen statt Namen (#57)
- Jede Figur in `colonists` und `deceased` bekommt `id`: neutrale Kennung aus der `thingIDNumber` des Spiels, z. B. `"p8812"`. Sie bleibt im Spielstand gleich und sagt nichts über Zuschauer.
- **Auf der Seite stehen weiter überall die Namen.** Die Kennung ist nur die Zuordnung in den Daten, Besucher sehen sie nie.
- **Verweise auf Figuren laufen nur über Kennungen.** Die Website setzt den Namen aus `colonists`/`deceased` ein. Fehlt die Figur dort, weil der Server sie wegen `!privat` ausgeblendet hat, zeigt die Website die Verbindung nicht. So steht ein ausgeblendeter Name nirgends.
- `relations[]` bekommt `otherId`. `other` (Name) entfällt für Figuren der Kolonie. Reihenfolge: zuerst liest die Website `otherId` (und fällt auf `other` zurück), dann sendet die Mod `other` nicht mehr.
- Sofort, unabhängig vom Rest: Die Mod lässt Beziehungen zu den ihr bekannten `!privat`-Figuren weg. Wer `!privat` nach der Übernahme einschaltet, dessen Pawn heißt „Schlaumeier“ (Nutzer, 17.12.2026, #57; Spec `mod.md`, „`!privat`“). Auf der Kartei bleibt er ausgeblendet, solange `!privat` an ist; danach erscheint er unter dem Namen, den er im Spiel trägt.

### Soziales Geflecht (`pawns.json`, Unterseite)
Je Figur eine Liste `social` mit allen anderen Figuren aus `colonists` und `deceased`, zu denen es eine Beziehung oder eine nennenswerte Meinung gibt:
```json
"id": "p8812",
"social": [
  { "otherId": "p9031", "opinion": 45,
    "relations": [ { "def": "Spouse", "label": "Ehemann" } ] },
  { "otherId": "p9102", "opinion": -32, "relations": [] }
],
"familyOutside": [ { "ref": "x1", "name": "Hilde", "def": "Parent", "label": "Mutter", "dead": true } ]
```
- `opinion`: Meinung dieser Figur über die andere (`OpinionOf`), ganze Zahl von −100 bis 100. Gerichtet: A über B kann anders sein als B über A. `null` bei Verstorbenen (keine Meinung mehr).
- `relations`: alle direkten und abgeleiteten Beziehungen zur anderen Figur, nicht nur die wichtigste. `def` ist der Name im Spiel (`PawnRelationDef.defName`: `Spouse`, `Fiance`, `Lover`, `ExLover`, `ExSpouse`, `Parent`, `Child`, `Sibling`, `HalfSibling`, `Grandparent`, `Cousin`, …), `label` die deutsche Bezeichnung aus Sicht dieser Figur.
- **Befreundet und verfeindet** sind im Spiel keine Beziehungen, sondern Meinungen über einer Grenze. Die Mod schickt die Grenzen mit: `"socialThresholds": { "friend": 20, "rival": -20 }` oben in `pawns.json` (`Pawn_RelationsTracker.FriendOpinionThreshold`/`RivalOpinionThreshold`). Die Website leitet daraus „Freund“ und „Rivale“ ab wie der Reiter „Sozial“ im Spiel.
- Aufgenommen wird eine andere Figur, wenn es eine Beziehung gibt oder die Meinung mindestens so weit von 0 entfernt ist wie die halbe Grenze (also ab ±10). Sonst würde die Liste bei 20 Kolonisten unnötig lang.
- Die Mod rechnet das Geflecht erst, nachdem sie die Figuren bekannter `!privat`-Zuschauer entfernt hat, und filtert danach noch einmal (`KarteiSnapshot.ApplyPrivacy`). Relativ zu den Grenzen: `KarteiSocialRules.Include`.
- `familyOutside`: Verwandte außerhalb der Kolonie (Eltern, Geschwister, Kinder, …) **mit Namen** (Nutzer, 17.12.2026). `ref` ist eine Kennung, die in diesem Stand dieselbe Person bezeichnet. So kann die Website im Stammbaum zeigen, dass zwei Kolonisten dieselbe Mutter haben. `dead`: verstorben oder nicht. `name` ist `null`, wenn die Figur einem Zuschauer zugeordnet ist, den die Mod als `!privat` kennt (wie bei den Einträgen selbst).

### Vorräte (`colony.json`, Unterseite)
Summen je Sorte reichen (Nutzer, 17.12.2026):
```json
"supplies": {
  "nutrition": 312.5,
  "groups": [
    { "key": "food", "label": "Nahrung", "count": 523, "value": 1640 },
    { "key": "meals", "label": "Mahlzeiten", "count": 41, "value": 820 },
    { "key": "medicine", "label": "Medizin", "count": 34, "value": 1020 },
    { "key": "drugs", "label": "Drogen", "count": 12, "value": 300 },
    { "key": "weapons", "label": "Waffen", "count": 9, "value": 2100 },
    { "key": "apparel", "label": "Kleidung", "count": 27, "value": 1450 },
    { "key": "resources", "label": "Rohstoffe", "count": 4120, "value": 5300 },
    { "key": "silver", "label": "Silber", "count": 830, "value": 830 }
  ]
}
```
- Gezählt wird, was auf der Heimatkarte (wie die übrigen Werte) in Lagerzonen und Regalen liegt (`IsInAnyStorage`), nicht was Kolonisten tragen oder was herumliegt.
- Zuordnung über die Kategorien des Spiels (`ThingCategoryDefOf`): `Foods` ohne Mahlzeiten → `food`, Mahlzeiten → `meals`, `Medicine`, `Drugs`, `Weapons`, `Apparel`, `ResourcesRaw` und `Manufactured` → `resources`, Silber eigens. Was in keine Gruppe passt, fehlt. `label` deutsch aus dem Spiel, `key` fest für die Website.
- `count`: Stückzahl, `value`: Marktwert in Silber (gerundet). `nutrition`: Nährwert aller essbaren Vorräte für Menschen (`ResourceCounter.TotalHumanEdibleNutrition`); 1,6 entspricht etwa einem Tagesbedarf eines Erwachsenen [im Spiel zu prüfen, Website nennt die Tage nur als ungefähr].

### Tiere (`colony.json`, Unterseite)
Die Zahl `animals` bleibt. Neu die Liste `colonyAnimals`, Tiere der Spielerfraktion auf allen Karten und in Karawanen, sortiert nach Art und Name:
```json
"colonyAnimals": [
  { "id": "a4410", "name": "Flocke", "species": "Husky", "genderLabel": "Weiblich",
    "ageBiological": 4, "lifeStage": "Erwachsen", "trainings": ["Gehorsam", "Freilauf"],
    "bondedWithId": "p8812", "motherId": "a3977", "fatherId": null,
    "health": [ { "label": "Narbe", "part": "Linkes Vorderbein" } ] }
],
"colonyAnimalsDeceased": [ { "id": "a3977", "name": "Bello", "species": "Husky" } ]
```
- **Stammbaum:** Das Spiel speichert bei Tieren die Eltern (`PawnRelationDefOf.Parent`), wenn sie in der Kolonie geboren oder geschlüpft sind. Bei gekauften, gezähmten oder geschenkten Tieren sind die Eltern unbekannt (`null`). `motherId`/`fatherId` verweisen auf `colonyAnimals` oder `colonyAnimalsDeceased`; steht die Kennung in keiner der Listen (verkauft, weggelaufen, nie bekannt), zeigt die Website „nicht mehr in der Kolonie“.
- `colonyAnimalsDeceased`: verstorbene Tiere der Kolonie, die das Spiel noch kennt und die Eltern eines lebenden Tieres sind, nur Kennung, Name, Art. [im Spiel zu prüfen, ob tote Eltern über die Beziehung erreichbar bleiben]
- `bondedWithId`: Bindung an eine Figur (`PawnRelationDefOf.Bond`), Kennung aus `pawns.json`. Fehlt die Figur dort, zeigt die Website keine Bindung.
- `name`: `null` bei Tieren ohne Namen (oft Hühner, Ratten). Die Website fasst unbenannte Tiere je Art zusammen.
- Höchstens 300 Einträge; bei mehr Tieren die benannten und die mit Bindung zuerst, `colonyAnimalsTruncated: true`.

### Wiki-Links
Die Website verlinkt Begriffe ins englische RimWorld-Wiki (`rimworldwiki.com`). Dafür braucht sie den englischen Namen; das Spiel läuft auf Deutsch.
```json
"wiki": { "Revolver": "Revolver", "Pest": "Plague", "Fleißig": "Industrious", "Husky": "Husky" }
```
- Ein Wörterbuch deutsch → englisch oben in `pawns.json` und in `colony.json`, jeweils nur für die Begriffe, die in der Datei vorkommen: Waffen, Kleidung, Merkmale, Gesundheit, Xenotyp, Tierarten, Biom, Erzähler, Schwierigkeit, Fertigkeiten.
- **Quelle des englischen Namens:** Die deutsche Übersetzung ersetzt beim Laden die englischen Texte der Defs. Das Spiel merkt sich den ersetzten Text in `DefInjectionPackage.DefInjection.replacedString` (Schlüssel z. B. `Gun_Revolver.label`), erreichbar über `LanguageDatabase.activeLanguage`. Merkmalsstufen und Krankheitsstufen haben eigene Felder `untranslatedLabel` (`TraitDegreeData`, `HediffStage`). Geprüft: Die Felder gibt es in der Referenz-DLL 1.6.4871. [im Spiel zu prüfen: ob sie im deutschen Spiel gefüllt sind]. Bei englischer Spielsprache ist der Name selbst der englische.
- Begriffe ohne englischen Namen fehlen im Wörterbuch; die Website verlinkt sie nicht.
- **Link der Website:** `https://rimworldwiki.com/index.php?title=Special:Search&go=Go&search=<englisch>`. Gibt es eine Seite mit genau dem Namen, springt das Wiki direkt dorthin, sonst zeigt es Suchergebnisse. So braucht weder Mod noch Website eine Liste der Wiki-Seiten. Die Website lädt nichts vom Wiki, sie setzt nur Links (`rel="noopener noreferrer"`).
- Website-Issue: `BombingFritz/StreamKartei#19`.

### Größe
Grobe Schätzung bei 20 Kolonisten: `social` etwa 20 × 15 × 80 Byte = 24 KB, `wiki` etwa 8 KB. `pawns.json` dann etwa 60 bis 100 KB. `colony.json` mit 100 Tieren etwa 25 KB. Beides bleibt unter der Grenze von 256 KB für den ganzen Körper; die Prüfung vor dem Senden (`KarteiValidation`) gilt weiter. Grenze, Grund und Einstellung: Abschnitt „Größe und Grenze“ oben.

### Reihenfolge der Umsetzung
1. Mod: `id`, `otherId`, Beziehungen zu bekannten `!privat`-Figuren weglassen (#57). Website: `otherId` lesen. **Umgesetzt** (Mod: Branch `kartei-kennungen`; Website: `StreamKartei`, Branch `claude/kind-euler-exkfx7`). Die Website muss vor der Mod live sein.
2. Mod: `social`, `socialThresholds`, `familyOutside`. Website: Unterseite Geflecht. **Umgesetzt** (Mod: Branch `kartei-geflecht`; Website: `StreamKartei`, Unterseite `rimworld/geflecht/`). Alte Website ignoriert die neuen Felder.
3. Mod: `supplies`. Website: Unterseite Vorräte. **Umgesetzt** (Mod: PR #64, Schritte 3 bis 5 zusammen; Website: `StreamKartei`, Unterseite `rimworld/vorraete/`). Ohne Heimatkarte ist `supplies` `null`; Sorten ohne Bestand fehlen in `groups`. Leichen, Steinbrocken und alles ohne passende Kategorie zählen nicht.
4. Mod: `colonyAnimals`. Website: Unterseite Tiere. **Umgesetzt** (Mod: PR #64, Schritte 3 bis 5 zusammen; Website: `StreamKartei`, Unterseite `rimworld/tiere/`). Ohne erfasste Tiere (Fehler) fehlen die drei Felder ganz; die Zahl `animals` bleibt. Unbenannte Tiere haben `name: null`. Sortierung und Kürzen: `KarteiAnimals.SortAndTrim`.
5. Mod: `wiki`, nach Prüfung im Spiel. Website: Links. **Umgesetzt, im Spiel noch ungeprüft** (Mod: PR #64, Schritte 3 bis 5 zusammen; Website: `StreamKartei`). Schlüssel ist der angezeigte Text, wie er im Feld steht (bei Waffen mit Qualität, z. B. „Revolver (gut)“, bei Kleidung mit Stoff), Wert der englische Name des Defs mit großem Anfangsbuchstaben (ohne Qualität und Stoff). Erfasst: Waffen, Kleidung, Merkmale (`TraitDegreeData.untranslatedLabel`, sonst Def), Gesundheit, Xenotyp, Fertigkeiten; in `colony.json` Erzähler, Schwierigkeit, Biom, Tierarten, Training, Gesundheit der Tiere. Englische Namen aus `LanguageDatabase.activeLanguage.defInjections` (nur `<defName>.label`), einmal je Spielstart gelesen.
Beispieldaten (`docs/kartei-beispiel/`, Website `beispiel/`) wachsen mit jedem Schritt mit. Jeder Schritt einzeln testbar und im Stream abnehmbar.

## Offen
- [UNGEKLÄRT] Todesdatum der Verstorbenen.
- Erweiterung (Geflecht, Vorräte, Tiere, Wiki): Vorschlag oben, Zustimmung des Nutzers zum Format offen.
- Website: `BombingFritz/StreamKartei` (eigenes Repository, RimWorld-Seite seit dessen PR #16), https://bombingfritz.github.io/StreamKartei/rimworld/. Die Kachel auf der Startseite erscheint erst mit dem ersten veröffentlichten RimWorld-Stand (Eintrag in `index.json`).
- Reale Abnahme: Teil 1 off stream am 02.12.2026 bestanden (Server-Issue #98). Offen: Serverneustart mit `hello`, `!privat` mit einem Zuschauer-Pawn, Beobachtung im Stream.
