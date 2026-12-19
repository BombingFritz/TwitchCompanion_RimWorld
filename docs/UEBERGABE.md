# Übergabe

Einstieg für eine neue Sitzung. Stand: 19.12.2026, Version 0.2.0. Diese Datei beschreibt nur den Zeitpunkt der Übergabe; maßgeblich bleiben die verlinkten Dokumente und GitHub. Nach dem Lesen den tatsächlichen Stand dort prüfen.

## Zuerst lesen
1. `AGENTS.md` (Regeln), dann `docs/specs/mod.md`, `docs/ARCHITEKTUR.md`, `docs/OFFEN.md`, `docs/BUGS.md`.
2. `docs/SPIELTEST.md`, bevor etwas im Spiel geprüft wird: Anleitung, automatischer Test, häufige Fehler.

## Was seit dem 18.12.2026 dazukam
- Stehlen, Entführen und Lösegeld funktionieren im Spiel (PR #71), Schoki zurück (PR #72), „Schlaumeier“ für `!privat` (PR #74, #57), Wilderer und Raubzwerge (PR #75, #73).
- Automatischer Spieltest für Wilderer und Raubzwerge, Anleitung und Fehlermuster.

## Als Nächstes
1. **Release 0.2.0:** Der Abschnitt im `CHANGELOG.md` steht. Tag `v0.2.0` und Release legt der Nutzer nach dem Merge an; der Workflow hängt das Zip an. Danach dieses Zip auf dem Streaming-PC installieren (RimWorld geschlossen, alte Fassung sichern).
2. **Abnahme im Stream:** Wilderer und Raubzwerge (#73), Schlaumeier (#57), Entführung und Lösegeld. Was der Nutzer dabei beurteilt, steht in `SPIELTEST.md`. Die Issues erst danach schließen. Bei #57 das Server-Issue #218 nur verlinken.
3. **Amerikaner:** nächster Dulli-Trupp, Beschreibung in `OFFEN.md`. Vorher klären (Nr. 14 dort): Grenze zwischen Sturmgewehr und Schrotflinte, Größe, Kampfkraft. Noch kein GitHub-Issue; vor dem Anlegen fragen. Vorbilder im Code: `RaidGoals.SendThieves` (Beute auf Chemfuel einschränken), `TroopTemper.ShouldFlee` (hier schon beim ersten Verlust), `MapTroops.cs` (Trupp, der nicht die Kolonie angreift). `trupp-test.ps1` gleich mit erweitern.
4. **Übersichts-PDF:** nennt Wilderer und Raubzwerge noch nicht (siehe `OFFEN.md`).

Weitere Ideen stehen in den offenen Issues, u. a. #68 (Kriegsschrei), #65 (Pawn umbauen), #58 (Bodycount-Befehl), #5 (Preisinflation).

## Dem Nutzer gemeldet, nicht entschieden
- `!joinraid` kostet laut Code auch dann 10 Karma, wenn der Raid verworfen wird.
- Ein Startparameter, der die Dulli-Variante für Tests festlegt, würde den automatischen Spieltest deutlich verkürzen.

## Arbeitsweise, die sich bewährt hat
- Kleine Schritte: bauen, im Spiel prüfen, dann erst Doku und Commit. Grüne Unit-Tests haben fast keinen der Funde vom 19.12.2026 gezeigt.
- Verhalten eines Trupps vorab in wenigen Punkten vorschlagen und bestätigen lassen; Zahlen (Felder, Tempo, Größe) dabei nennen. Bei den Raubzwergen hat der Nutzer genau dort korrigiert.
- Die KI prüft die technische Machbarkeit, der Nutzer Balancing und Spielgefühl (Nutzer, 19.12.2026). Aufteilung und offene Tests für den Nutzer: `SPIELTEST.md`, „Wer prüft was“.
- Zahlen im Bericht zählen, nicht schätzen, und Ungeprüftes nennen.
- Den Branch veröffentlicht der Nutzer in GitHub Desktop („Publish branch“), wenn die Sitzung nicht pushen kann; danach legt die Sitzung den PR an. Gemergt wird nur vom Nutzer.
