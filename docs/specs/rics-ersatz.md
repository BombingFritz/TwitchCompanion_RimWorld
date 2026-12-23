# Spec: RICS ersetzen

**Status:** Entwurf (23.12.2026), nichts umgesetzt. Fragen vom Nutzer am 23.12.2026 beantwortet (Abschnitt „Entschieden“). Ziel und Gründe: [ADR 0002](../adr/0002-rics-ersetzen.md). Aufgabenstand: Issue #82.

## Ziel
Die Mod läuft ohne RICS. Für Zuschauer ändert sich möglichst nichts: gleiche Befehle, gleiche Preise, gleicher Kontostand, gleiche Figur. Abweichungen stehen unter „Bewusste Änderungen“.

## Nicht-Ziele
- Kein Nachbau des ganzen Funktionsumfangs von RICS, nur was der Stream nutzt.
- Keine Änderung am Server und an der Chat-Brücke.
- Kein direkter Twitch-Weg und keine Steam-Fassung (eigene Entscheidung, ADR 0002).
- Neue Wünsche wie Preisinflation (#5), Raid-Rollen (#3) oder Pawn umbauen (#65) kommen nicht nebenbei mit. Sie werden danach voraussichtlich einfacher.

## Eigenständig bauen
Voraussetzung dafür, dass die Lizenz später frei wählbar ist:
- Gebaut wird nach dieser Spec, `mod.md`, den Entscheidungen in `OFFEN.md` und den Programmschnittstellen von RimWorld.
- Beim Schreiben der Ersatzteile werden die Quellen von RICS und Twitch Toolkit **nicht geöffnet**; eine KI-Sitzung, die sie gelesen hat, schreibt diese Teile nicht. Diese Spec ist in einer Sitzung entstanden, die RICS gelesen hat. Sie beschreibt deshalb nur Verhalten, keine Umsetzung von RICS.
- Ist unklar, wie sich RICS verhält: im Spiel beobachten oder den Nutzer fragen, was gewünscht ist.
- Keine Texte, Grafiken oder Einstellungsdateien aus RICS übernehmen. Antworten an Zuschauer werden neu formuliert.
- Anbindung und Fehlersuche am noch vorhandenen RICS (Ordner `Rics/`) sind davon getrennt und dürfen es weiter lesen.
- Ideen und Spielprinzipien (Coins, `!joinraid`, Lootbox, Warteschlange) übernehmen wir bewusst und nennen die Vorbilder (Abschnitt „Würdigung“).

## Was ersetzt wird
| Teil | Verhalten | Schon eigener Code |
|---|---|---|
| **Konten** | je Zuschauer (Twitch-ID): Name, Pfennig, Karma 0 bis 200, zuletzt aktiv, Rollen | Karma-Regeln, Wettbonus |
| **Auszahlung** | alle 2 min an Zuschauer, die in den letzten 30 min geschrieben haben, nur in der Kategorie RimWorld; Zuschlag für Subs und VIPs; Lurker nichts | Kategorie, aktive Chatter |
| **Laden** | acht Waren mit eigenen Namen, Preis und Höchstmenge je Kauf; Lieferung per Transportkapsel | `ShopSelection`, `Economy` |
| **Lootbox** | eine je Tag, öffnet sich beim ersten Befehl; 95 % 25 bis 150, sonst bis 750 Pfennig | `LootboxOdds` |
| **Neuer Kolonist** | `!pawn`: zufällig, heißt wie der Zuschauer, höchstens einer je 30 min und einer je Person | `PawnGate`, Folgen des Karmas |
| **Zuordnung** | welche Figur gehört wem; auch für Gruß, Lösegeld, „Schlaumeier“, „Der böse …“ und Kartei | Regeln dazu |
| **Warteschlange** | `!joinqueue`, wer zuletzt kommt, steht vorne, einmal je Stream; Fenster zum Zuweisen | `QueueRules` |
| **`!leave`** | Figur bleibt als „Dulli“ oder verlässt die Kolonie | Dulli-Namen, Verbannen |
| **Twitch-Raid** | Beitrittsfenster, `!joinraid`, Angreifer mit Zuschauernamen | Stärke, Folgeraids, Ziele, Entführung |
| **Befehle und Antworten** | Befehl erkennen, eine Einblendung je Befehl | `CommandFilter`, `SpamGuard`, `ReplyComposer` |

Maßgeblich für die Einzelheiten bleibt `mod.md`.

### Bewusste Änderungen
Entschieden (Nutzer, 23.12.2026), wirksam mit der Umstellung der Konten (Schritt 5):
- **Karma ändert die Auszahlung nicht mehr.** Bisher war es ein Faktor (Karma 50 halbe, 200 doppelte Pfennig). Es prägt weiter gekaufte Kolonisten. Es sinkt oder steigt nicht von selbst.
- **Zuschlag nur noch für Subs und VIPs**, Moderatoren bekommen keinen mehr. Höhe einstellbar, zunächst wie in den RICS-Einstellungen des Nutzers (RICS-Vorgabe je Auszahlung: Grundbetrag 10, Sub +5, VIP +3). Wer beides ist, bekommt wie bisher beide.
- **Neue Zuschauer starten bei 0 Pfennig.** Vorhandene Guthaben bleiben. Die tägliche Lootbox beim ersten Befehl gibt es weiter.
- **Keine Befehle für Streamer und Moderatoren** zum Verwalten (Pfennig, Karma, Laden, Sperren). Bei Bedarf später.

Vorschlag:
- **Raid ohne Mindestzahl:** Der raidende Kanal reicht. Die Stärke begrenzt ohnehin die Bedrohung der Kolonie.
- **Raid nur einmal melden**, keine zweite Einstellung mehr, die ihn still abschaltet.
- **Kauf ganz oder gar nicht:** Erst prüfen, dann liefern, dann abbuchen. Scheitert die Lieferung, kostet es nichts.
- **Ein Ort für Preise**, den Anzeige, Prüfung und Abbuchung gemeinsam nutzen.

Bleibt wie heute (Nutzer, 23.12.2026): `!joinraid` kostet bei einem feindlichen Twitch-Raid sofort Karma, auch wenn der Raid danach ausfällt.

## Aufbau
Zuerst eine Trennschicht aus wenigen eigenen Schnittstellen (Namen vorläufig). Die übrige Mod kennt nur noch diese:

| Schnittstelle | Aufgabe |
|---|---|
| `IAccounts` | Konto finden oder anlegen, Pfennig und Karma lesen und ändern, Aktivität vermerken |
| `IShop` | Ware finden, Preis nennen, kaufen |
| `IPawnClaims` | Figur eines Zuschauers, Zuschauer einer Figur, zuordnen, lösen, neuen Kolonisten erzeugen |
| `IPawnQueue` | anstellen, Vorderster, entfernen, leeren |
| `IRaids` | Beitrittsfenster öffnen, beitreten, Angriff auslösen |

- Schritt 1 stellt dahinter die heutige Anbindung an RICS, ohne Änderung am Verhalten. Danach wird je Teil die eigene Fassung eingesetzt.
- Je Teil gibt es bis zur Abnahme im Stream einen Schalter zurück auf RICS. Danach fällt die alte Anbindung dieses Teils weg, damit nicht dauerhaft zwei Fassungen zu pflegen sind. Bei den Konten gelten die besonderen Regeln unter „Übernahme der Stände“.
- Regeln ohne Spielbezug kommen wie bisher nach `Core/` mit Unit-Tests.

### Speicherung (Vorschlag)
- **Konten** gelten für alle Spielstände gemeinsam (Nutzer, 23.12.2026) und liegen in einer eigenen Datei im Konfigurationsordner der Mod, damit Zuschauer ihr Guthaben bei einer neuen Kolonie behalten.
- Geschrieben wird erst in eine zweite Datei, dann getauscht; die letzten Fassungen bleiben als Sicherung liegen. Ist die Datei beschädigt, lädt die Mod die Sicherung und meldet es, statt leer anzufangen.
- **Zuordnung und Warteschlange** liegen im Spielstand, weil die Figuren dort leben.
- Gespeichert werden Twitch-ID, Name, Pfennig, Karma und Zeitpunkte, kein Chattext. `!privat`-Zuschauer bekommen keinen neuen Eintrag. Vor der Umsetzung in `LIZENZ.md`, „Daten und Verbindungen“, eintragen.

## Übernahme der Stände
Der heikelste Teil: Geht hier etwas schief, verlieren Zuschauer Pfennig oder Figur.
1. **Übernommen wird, solange RICS noch geladen ist**, über die vorhandene Anbindung. So muss die Mod kein fremdes Dateiformat lesen. Die Zuordnung der Figuren muss vor dem Entfernen von RICS im Spielstand der Mod stehen, denn danach fehlt der Teil von RICS, der sie lädt.
2. Vorher Sicherung des Konfigurationsordners und des Spielstands.
3. Die Mod zählt vorher und nachher: Zuschauer, Summe Pfennig, Zahl der Zuordnungen, offene Lootboxen. Abweichungen werden gemeldet, die Übernahme gilt dann nicht.
4. **Nur eine Stelle führt die Konten.** Nach der Umschaltung zahlt und bucht allein die Mod; RICS zahlt nichts mehr aus. Beide nebeneinander zu führen, gäbe doppelte oder verlorene Pfennig.
5. Ein Weg zurück ist nur möglich, bis Zuschauer mit den neuen Konten eingekauft haben. Danach hieße zurück: Stand der Sicherung.
6. Die Übernahme läuft einmal; ein zweiter Aufruf ändert nichts. Weitere Spielstände übernehmen beim ersten Laden ihre Zuordnungen, solange RICS noch geladen ist.
7. **Spielstand ohne RICS laden** zuerst an einer Kopie prüfen: Was RICS selbst im Spielstand ablegt und wie das Spiel auf das Fehlen reagiert, ist [UNGEKLÄRT].

## Schritte
Jeder Schritt ist ein eigener PR mit Unit-Tests, Test gegen die Attrappe, Spieltest und Abnahme im Stream. Der nächste beginnt erst danach.

| Schritt | Inhalt | Fertig, wenn |
|---|---|---|
| 0 | Offene Fehler der Trupps (#81), weil der eigene Raid auf denselben Bausteinen aufbaut | #81 abgenommen |
| 1 | Trennschicht | kein Zugriff auf RICS außerhalb von `Rics/`; Verhalten unverändert |
| 2 | Laden und Lootbox | alle acht Waren kaufbar, richtige Abbuchung auch bei Fehlern; Konten noch bei RICS |
| 3 | Twitch-Raid | Angriff, halbe Stärke, friedlicher Besuch, Abstimmung, Entführung |
| 4 | Neue Kolonisten, Zuordnung, Warteschlange, `!leave` | Zuordnungen übernommen und verglichen; Zuweisen im eigenen Fenster |
| 5 | Konten, Auszahlung, Befehle und Antworten | Stände übernommen und verglichen; RICS nur noch installiert, ohne Aufgabe |
| 6 | RICS entfernen: `Rics/`, `ChatTranslator`, `RICS_Chat.xml`, Abhängigkeit in `About.xml`; Abgleich des Codes; Lizenz | Spielstand lädt ohne RICS, ein Stream ohne RICS abgenommen, Autor von RICS informiert |

Die Reihenfolge geht vom geringsten zum größten Risiko: Laden und Raid lassen sich gefahrlos zurückschalten, die Konten nicht.

**Aufwand:** grob 1.500 bis 2.500 Zeilen neuer Code (Schätzung). Dafür entfallen rund 1.100 Zeilen Anbindung.

## Prüfungen
- **Unit-Tests:** Preise, Höchstmengen, zu wenig Guthaben, Lieferung schlägt fehl, doppelte Nachricht, Lootbox je Tag, Auszahlung (Kategorie, Lurker, Pause, Zuschläge, Karma ohne Einfluss), Warteschlange, beschädigte Kontodatei, Übernahme einmal und zweimal.
- **Attrappe:** alle Zuschauerbefehle, Verbindungsabbruch, `!privat` vor und nach dem Kauf einer Figur.
- **Spieltest:** Speichern und Laden mit offenem Beitrittsfenster und mit Warteschlange; Spielstand mit und ohne RICS; RimWorld 1.7, dazu 1.6, solange es als unterstützt gilt.
- **Stream:** Abnahme durch den Nutzer nach jedem Schritt.

## Lizenz
- Bis Schritt 6 bleibt die Mod unter AGPL-3.0, auch in Zwischenfassungen. Bereits veröffentlichte Fassungen behalten ihre Lizenz.
- Danach ist MIT angestrebt. Voraussetzungen: keine Anbindung an RICS mehr, keine aus RICS abgeleiteten Texte (`RICS_Chat.xml`, `ChatTranslator`), und der übrige Code ist einmal gezielt mit RICS verglichen, mit festgehaltenem Ergebnis. Auffälliges wird vorher neu geschrieben.
- Den Wechsel bestätigt der Nutzer. MIT erlaubt anderen auch, die Mod ohne Offenlegung ihres Quellcodes weiterzugeben; AGPL nicht. Keine Rechtsberatung.

## Würdigung
Twitch Toolkit und RICS haben gezeigt, wie Zuschauer in RimWorld mitspielen können, und dieses Projekt erst möglich gemacht. Auch wenn der Code neu entsteht, bleiben beide mit Link genannt (Nutzer, 23.12.2026): in der README, in `LIZENZ.md` und in der Mod-Beschreibung (`About.xml`), später auch auf einer Workshop-Seite. Die Nennung ist Dank und Verweis, kein Hinweis auf übernommenen Code, und legt keine Unterstützung durch die Autoren nahe.

## Regelwerk für Zuschauer
Die Pfennig-Regeln müssen dort zusammen an einer Stelle erklärt sein (Nutzer, 23.12.2026): Grundbetrag, Zuschlag für Subs und VIPs mit Zahlen, tägliche Lootbox, Wettbonus. Stand der Seite [RimWorld-Preisliste](https://bombingfritz.github.io/RimWorld-Preisliste/) am 23.12.2026: Der Zuschlag steht ohne Zahlen nur im ersten Reiter und fehlt bei den ausführlichen Pfennig-Regeln.
- Mit Schritt 5 zu ändern: „Dein Karma wirkt als Faktor“ entfällt, Moderatoren fallen beim Zuschlag weg.
- Die Seite liegt in einem eigenen Repository und wird dort geändert, zeitgleich mit der Fassung im Stream.

## Entschieden (Nutzer, 23.12.2026)
| Frage | Entscheidung |
|---|---|
| RICS-Befehle für Streamer und Moderatoren | vorerst keine |
| Zuschlag bei der Auszahlung | Subs und VIPs; im Regelwerk zusammen mit dem Wettbonus erklären |
| Karma und Auszahlung | kein Einfluss auf Pfennig |
| Karma bei `!joinraid` | sofort, wie heute |
| Startguthaben | nichts |
| Lieferung gekaufter Ware | Transportkapsel |
| Konten | gemeinsam für alle Spielstände |
| Autor von RICS | vor der ersten Fassung ohne RICS Bescheid geben und danken; die KI entwirft den Text, der Nutzer schickt ihn ab |

## Offen
- Direkter Twitch-Weg für eine Steam-Fassung: nach Schritt 6 entscheiden (Vorschlag).
- Werte des Nutzers für Grundbetrag und Zuschläge vor Schritt 5 aus seinen RICS-Einstellungen ablesen.
- Wie ein Spielstand ohne RICS lädt: [UNGEKLÄRT], siehe „Übernahme der Stände“.
