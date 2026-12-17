# Grundschreie für den Kriegsschrei

Entwurf für Issue #68 (`$Grrr`). Drei kurze Grundschreie, selbst erzeugt per Formant-Synthese, ohne fremde Tondateien. Fassung 2: Stimmlippen-Pulse, Jitter und Shimmer, wandernde Vokale, Rauheit, etwas Raumhall.

| Datei | Klang |
|---|---|
| `Grrr.wav` | tiefes, rollendes Knurren mit rauer Unterstimme, gut 1 s |
| `Aaargh.wav` | Schlachtruf „Aaaarrgh!“: harter Einsatz, steigt, kippt, endet gerollt, gut 1,5 s |
| `Hah.wav` | kurzer Ausruf „Hah!“ mit gehauchtem Anlaut, gut 0,6 s mit Nachhall |

Im Spiel verändert die Mod sie je nach Pawn in Tonhöhe (damit auch Tempo) und Lautstärke (Zuordnung in #68).

Neu erzeugen (numpy und scipy nötig, feste Zufallszahl, gleiche Dateien bei jedem Lauf):

```
python3 tools/kriegsschrei/erzeugen.py Sounds/Kriegsschrei --hoerprobe /tmp/hoerprobe
```

`--hoerprobe` schreibt je Grundschrei eine Folge: Mann, Frau, Kind, Alt, Dick, Dünn, Weichei. Die Hörproben gehören nicht ins Repository.
