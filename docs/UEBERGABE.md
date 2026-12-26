# Übergabe

Einstieg für eine neue Sitzung. Stand: 20.12.2026, Version 0.2.0; ergänzt am 23.12.2026 (#82). Diese Datei beschreibt nur den Zeitpunkt der Übergabe; maßgeblich bleiben die verlinkten Dokumente und GitHub. Nach dem Lesen den tatsächlichen Stand dort prüfen.

## Zuerst lesen
1. `AGENTS.md` (Regeln), dann `docs/specs/mod.md`, `docs/ARCHITEKTUR.md`, `docs/OFFEN.md`, `docs/BUGS.md`.
2. `docs/SPIELTEST.md`, bevor etwas im Spiel geprüft wird: Anleitung, automatischer Test, häufige Fehler.

## Laufende Arbeit: Branch `kriegsschrei` (#68, Stand 26.12.2026)
Noch nichts gebaut. #81 und die Wünsche vom 24.12.2026 sind gemergt (PR #85) und auf dem Streaming-PC installiert; Beobachtung im Stream steht aus.
- **Grundschrei** vom Nutzer ausgesucht: „Battlecry.wav“ von spookymodem, https://freesound.org/people/spookymodem/sounds/249807/, CC0 (auf der Seite geprüft am 26.12.2026). Stereo, 44,1 kHz, 16 Bit, 2,4 s; der Schrei liegt zwischen 0,4 und 1,8 s, der Rest ist Stille. Vor der Aufnahme schneiden, auf Mono umrechnen, lauter machen und in `LIZENZ.md` eintragen.
- **Bauplan (Vorschlag, noch nicht bestätigt):** Kauf wie beim Gruß an RICS vorbei; Tonhöhe und Lautstärke nach Geschlecht, Alter, Körperbau und Eigenschaften laut Tabelle in #68; Sprechblase, keine Wirkung im Spiel, Karma neutral. Befehl, Preis und Wartezeit nennt der Nutzer noch oder bekommt sie als einstellbare Vorgabe genannt.
- **Neuer Ordner `Sounds`:** in `mod-paket.yml` und in `trupp-test.ps1` (`-EigeneDll`) mitkopieren, sonst fehlt der Ton im Paket.
- **Spieltests nur auf Zuruf** des Nutzers (26.12.2026).

## Was seit dem 18.12.2026 dazukam
- Stehlen, Entführen und Lösegeld funktionieren im Spiel (PR #71), Schoki zurück (PR #72), „Schlaumeier“ für `!privat` (PR #74, #57), Wilderer und Raubzwerge (PR #75, #73).
- Automatischer Spieltest für Wilderer und Raubzwerge, Anleitung und Fehlermuster.
- 20.12.2026: Dulli-Trupp „Die Amerikaner kommen“ (#77), Tierschutz-Aktivisten und Wilderer repariert; Teststand in `ARCHITEKTUR.md`, „RimWorld-Stand“.

## Als Nächstes
1. **Abnahme im Stream** (0.2.0 ist veröffentlicht und seit 20.12.2026 installiert)**:** Wilderer und Raubzwerge (#73), Schlaumeier (#57), Entführung und Lösegeld; mit der nächsten Version auch die Amerikaner (#77). Was der Nutzer dabei beurteilt, steht in `SPIELTEST.md`. Die Issues erst danach schließen. Bei #57 das Server-Issue #218 nur verlinken.
2. **Übersichts-PDF:** nennt Wilderer, Raubzwerge und Amerikaner noch nicht (siehe `OFFEN.md`).
3. **RICS ersetzen** (#82, Ziel des Nutzers vom 23.12.2026): Entwurf `specs/rics-ersatz.md`, Fragen beantwortet. Programmiert wird erst auf Auftrag des Nutzers, zuerst #81. Vor dem Schreiben der Ersatzteile den Abschnitt „Eigenständig bauen“ lesen: Quellcode von RICS dabei nicht öffnen.

Weitere Ideen stehen in den offenen Issues, u. a. #68 (Kriegsschrei), #65 (Pawn umbauen), #58 (Bodycount-Befehl), #5 (Preisinflation).

## Dem Nutzer gemeldet, nicht entschieden
- Ein Startparameter, der die Dulli-Variante für Tests festlegt, würde den automatischen Spieltest deutlich verkürzen.

## Arbeitsweise, die sich bewährt hat
- Kleine Schritte: bauen, im Spiel prüfen, dann erst Doku und Commit. Grüne Unit-Tests haben fast keinen der Funde vom 19.12.2026 gezeigt.
- Verhalten eines Trupps vorab in wenigen Punkten vorschlagen und bestätigen lassen; Zahlen (Felder, Tempo, Größe) dabei nennen. Bei den Raubzwergen hat der Nutzer genau dort korrigiert.
- Die KI prüft die technische Machbarkeit, der Nutzer Balancing und Spielgefühl (Nutzer, 19.12.2026). Aufteilung und offene Tests für den Nutzer: `SPIELTEST.md`, „Wer prüft was“.
- Zahlen im Bericht zählen, nicht schätzen, und Ungeprüftes nennen.
- Den Branch veröffentlicht der Nutzer in GitHub Desktop („Publish branch“), wenn die Sitzung nicht pushen kann; danach legt die Sitzung den PR an. Gemergt wird nur vom Nutzer.
