# ADR 0002: RICS durch eigenen Code ersetzen

**Status:** Ziel vom Nutzer festgelegt (23.12.2026), Ausarbeitung Entwurf. Issue #82, Ausarbeitung in [`specs/rics-ersatz.md`](../specs/rics-ersatz.md). Löst [ADR 0001](0001-ergaenzung-zu-rics.md) ab, sobald RICS entfernt ist; bis dahin gilt ADR 0001 für die laufende Fassung weiter.

**Kontext:**
- **Anlass (Nutzer, 23.12.2026):** Durch die Abhängigkeit von RICS wurden zuletzt Fehler in unsere Mod hineingepatcht. RICS 1.58 gab einer internen Methode einen zweiten Parameter; im Stream vom 16.12.2026 fehlten dadurch nach jedem Kauf, Gruß und Lösegeld die Meldung und der Kontostand, ohne dass sich an unserer Mod etwas geändert hatte.
- Weitere Fehler kamen aus dem Verhalten von RICS und brauchten eigene Umgehungen: Scheinzuschauer mit +100 Pfennig und +100 Karma je Zuweisung (P14), zu starker Raid (P15), still verworfener Raid (P17). Einzelheiten in [`BUGS.md`](../BUGS.md).
- Das ist kein Vorwurf an RICS. Unsere Mod greift per Reflexion und Harmony in das Innenleben von RICS; das ist keine zugesagte Schnittstelle und darf sich dort jederzeit ändern. Die Schwäche liegt in unserer Art der Anbindung.
- Genutzt wird nur noch ein kleiner Teil: Konten, Laden mit acht Waren, neue Kolonisten, Warteschlange, Lootbox und Twitch-Raid. Die Twitch-, YouTube- und Kick-Verbindung von RICS ist beim Nutzer aus. Killerkaninchen, Dulli-Trupps, Gruß, Lösegeld, Karma-Regeln, Abstimmungen und Stream-Kartei sind eigener Code; mehrere davon nutzen die Konten und Zuordnungen von RICS.

**Entscheidung:**
- Die Mod ersetzt RICS vollständig durch eigenen Code und braucht es danach nicht mehr.
- Schrittweise: zuerst eine Trennschicht, dann Teil für Teil, jeder Schritt einzeln im Stream erprobt.
- Eigenständig geschrieben: Grundlage sind unsere Specs, Entscheidungen des Nutzers und das Spiel, nicht der Quellcode von RICS oder Twitch Toolkit. Regeln dafür in der Ausarbeitung, Abschnitt „Eigenständig bauen“.
- Pfennig, Karma und Kolonisten der Zuschauer bleiben erhalten.
- **Twitch Toolkit und RICS werden dauerhaft als Wegbereiter und Inspiration genannt** (Nutzer, 23.12.2026), auch nach dem Ersatz: in README, `LIZENZ.md` und Mod-Beschreibung.
- Lizenz: Angestrebt ist MIT wie bei den anderen Modulen des Nutzers, frühestens mit der ersten Fassung ohne RICS und nach dem Abgleich des Codes. Bis dahin bleibt es bei AGPL-3.0. Den Wechsel bestätigt der Nutzer dann ausdrücklich.

**Nicht entschieden:** ein direkter Twitch-Weg ohne den JS-Server (für eine Fassung im Steam Workshop). Er widerspräche der Regel „Twitch nur über den Server“ und braucht ein eigenes ADR.

**Verworfene Alternativen:**
- Bei RICS bleiben und nach jedem Update nachbessern: Fehler zeigen sich dann oft erst im Stream.
- RICS auf einem alten Stand festhalten: Über den Workshop kommen Updates von selbst, und neue RimWorld-Versionen brauchen sie.
- RICS forken: großer fremder Code, den wir pflegen müssten, bei dauerhaft AGPL.
- Zwei Fassungen, mit und ohne RICS: doppelte Pflege.
- Alles in einem Zug ersetzen: Fehler wären keinem Teil zuzuordnen, und die Stände der Zuschauer stünden auf dem Spiel.

**Konsequenzen:**
- Updates von RICS können die Mod nicht mehr stören; die meisten Patches entfallen. Es bleiben P13 und P16, die am Spiel selbst ansetzen.
- Fehler und Anpassungen an neue RimWorld-Versionen in diesen Teilen liegen künftig allein bei uns.
- Was RICS sonst kann (weitere Befehle, YouTube, Kick, Unterstützung anderer Mods), fällt weg, soweit es nicht ausdrücklich nachgebaut wird.
- Während des Umbaus laufen eigene Teile und RICS nebeneinander; nach jedem RICS-Update ist bis zum Schluss zu prüfen.
