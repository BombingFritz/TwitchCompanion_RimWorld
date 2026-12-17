# Grundschreie für den Kriegsschrei

Entwurf für Issue #68 (`$Grrr`). Drei kurze Grundschreie, selbst erzeugt per Formant-Synthese, ohne fremde Tondateien:

| Datei | Klang |
|---|---|
| `Grrr.wav` | tiefes, rollendes Knurren (dunkles „o“), knapp 1 s |
| `Aaargh.wav` | Schlachtruf „Aaargh!“, steigt an und fällt ab, gut 1 s |
| `Hah.wav` | kurzer, harter Ausruf „Hah!“, unter 0,4 s |

Im Spiel verändert die Mod sie je nach Pawn in Tonhöhe (damit auch Tempo) und Lautstärke (Zuordnung in #68).

Neu erzeugen (numpy und scipy nötig, feste Zufallszahl, gleiche Dateien bei jedem Lauf):

```
python3 tools/kriegsschrei/erzeugen.py Sounds/Kriegsschrei --hoerprobe /tmp/hoerprobe
```

`--hoerprobe` schreibt je Grundschrei eine Folge: Mann, Frau, Kind, Alt, Dick, Dünn, Weichei. Die Hörproben gehören nicht ins Repository.
