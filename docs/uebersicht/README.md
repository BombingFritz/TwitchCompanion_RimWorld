# Übersicht zum Teilen

`RimWorld-im-Stream-Mitspielen.pdf`: zwei Seiten A4, die zeigen, was Zuschauer alles tun können – ohne das ganze Regelwerk (das steht auf der Regelseite `BombingFritz/RimWorld-Preisliste`). Bewusst ohne genaue Preise und Zeiten, damit sie beim Balancing nicht veraltet. Wunsch des Nutzers, 14.12.2026.

Quelle ist `uebersicht.html` (Schriften Inter und Noto Color Emoji). Neu erzeugen mit Node und Playwright (Chromium):

```
node docs/uebersicht/render.js "$PWD/docs/uebersicht/uebersicht.html" "$PWD/docs/uebersicht/RimWorld-im-Stream-Mitspielen.pdf"
```

Das Skript meldet, ob eine Seite überläuft (Wert > 0) und wie viel Platz vor der Fußzeile bleibt. Bei neuen Funktionen hier nachziehen.
