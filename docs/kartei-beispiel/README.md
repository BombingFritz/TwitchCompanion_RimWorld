# Beispieldaten Stream-Kartei RimWorld (Dummys)

Erfundene Daten im Format von `docs/specs/kartei.md` und der Server-Spec `stream-kartei.md`, Stufe 2. Alle Namen sind ausgedacht; kein Bezug zu echten Zuschauern. Für Website, Server und Tests.

| Datei | Inhalt |
|---|---|
| `rimworld/pawns.json` | Personalakten: 4 Kolonisten, 1 Verstorbener, so wie sie veröffentlicht würden (ohne Twitch-IDs) |
| `rimworld/colony.json` | Statistik der Kolonie für die Unterseite |
| `an-den-server.json` | Körper von `POST /api/kartei/rimworld`: beide Teile, Personalakten mit `linkedUserId` (hier erfunden: `1000001` …, nur Ziffern), die der Server vor dem Veröffentlichen entfernt |

Die Dateien erzeugt die Mod selbst aus `Core/KarteiBeispiel.cs`; der Test `KarteiBeispielTests` prüft, dass sie aktuell sind. Neu erzeugen im Ordner `Source`:

```
KARTEI_BEISPIEL_SCHREIBEN=1 dotnet test
```
