# Changelog

Format nach [Keep a Changelog](https://keepachangelog.com/de/1.1.0/), Versionen nach [Semantic Versioning](https://semver.org/lang/de/). Versionen stehen nur hier und in Git-Tags (`vX.Y.Z`); Tags und Releases legt Fritz in der GitHub-Oberfläche an.

## [Unveröffentlicht]
### Neu und geändert (nach dem Stream vom 30.12.2026, Nutzer 31.12.2026)
- **Der Kriegsschrei wirkt:** 30 Sekunden lang trifft die Figur im Nahkampf besser (+2), läuft 20 % schneller und spürt 20 % weniger Schmerz. Blutrünstige, Psychopathen und Raufbolde bekommen das Anderthalbfache, Weicheier die Hälfte. Dauer einstellbar.
- **Fünf Schreiarten** je Stimme statt einer, und jede Figur hat ihre eigene feste Tonhöhe. Bisher klangen alle fast gleich.
- **Alle Befehle gehen mit `$`:** `$joinraid`, `$pawn`, `$joinqueue`, `$leave`, `$lösegeld`. Mit `!` gehen sie weiter. Einladungen und Hinweise nennen nur noch `$`.
- **Wilderer ziehen gemeinsam ab:** Wer Beute hat, legt sie am Kartenrand ab, wartet und gibt den anderen Feuerschutz. Zu dritt hat einer eine schwere MP für nahe Gegner.
### Neu und geändert (Nutzer 01.01.2027)
- **Drei eigene Ereignisse für die Erzähler-Abstimmung:** Bei der **Polizei-Razzia** kommen Beamte mit Einsatzwagen und Blaulicht und beschlagnahmen Drogen; sie kämpfen nur, wenn ihr sie angreift. Der **flammende Komet** schlägt mit Vorwarnung im Freien ein, legt Feuer und lässt Erz zurück. Das **mordlustige Rudel** hat zufällige Stärke und zieht nach 6 bis 10 Spielstunden ab.
- **Wilderer jagen zusammen:** Alle schießen auf dasselbe Tier, einer trägt es an den Kartenrand, die übrigen nehmen sich schon das nächste vor. Hat jeder eines, ziehen sie gemeinsam ab. Vorher jagte jeder allein, was bei wehrhaftem Wild schiefging.
- **Entführte von Hand zurückholen:** Klemmt `$lösegeld`, steht der Kolonist in den Mod-Einstellungen unter „Übersicht“ mit Knöpfen zum Zurückholen und zum Beenden der Sammlung.
- **Einstellungen mit Reitern** statt einer langen Seite: Übersicht, Raids, Abstimmung, Käufe, Laden & Chat, Karma & Kartei. Warnungen stehen gesammelt ganz oben in der Übersicht, dort sind auch die Knöpfe für den Notfall. Alle Testknöpfe liegen in einem eigenen Reiter, den nur der Entwickler- oder Testmodus zeigt. Gespeicherte Werte bleiben erhalten. Zahlenfelder ändern die Eingabe beim Tippen nicht mehr: Eine unerlaubte Zahl wird rot, bis dahin gilt der alte Wert.
### Geändert (Kriegsschrei, Nutzer 30.12.2026, #68)
- Der Schrei klingt höher, schneller und comichafter. Männer haben eine tiefe Stimme, Frauen, Kinder und Kaninchen eine eigene hohe.
- Leiser: Der Regler steht ab Werk auf 25 % und geht bis 100 %. Wartezeit je Zuschauer 10 statt 5 min.
### Geprüft (RICS 1.59)
- Das Update vom 29.12.2026 ändert keine Stelle, an der die Mod hängt; alle Patches werden gesetzt.
### Neu (Einladung im Chat bei Streamer-Raid und Killerkaninchen, Nutzer 27.12.2026)
- Kommt ein Twitch-Raid an, schreibt der Bot in den Chat, wie man mitmacht: „Gleich wird geraidet! Wer mitraiden will, schreibt !joinraid in den Chat und nimmt teil, wenn noch Platz ist.“ Dazu die Zeit bis zum Angriff. Bisher stand die Einladung nur im Spiel. Bei einem friedlichen Folgeraid lädt er zum Besuch ein. Abschaltbar.
- **Killerkaninchen:** Auch hier lädt der Bot beim Kauf im Chat ein, mit Käufer, Frist und `!joinraid`. Abschaltbar.
- Auch die Einladung zum Dulli-Trupp sagt jetzt „wenn noch Platz ist“.
### Neu (Kriegsschrei, Nutzer 17.12.2026, #68)
- **`$Grrr`** (auch mit mehr „r“, oder `$Kriegsschrei`) lässt die eigene Figur hörbar schreien, mit Sprechblase. Ist gerade ein Angreifer mit dem Namen des Käufers da (Killerkaninchen, Dulli-Trupp, Twitch-Raid), schreit der.
- Die Stimme passt zur Figur: Frauen, Kinder und Dünne höher, Alte und Dicke tiefer, Weicheier leiser, Blutrünstige lauter, Kaninchen sehr hoch.
- 50 Pfennig, je Zuschauer mit Wartezeit, kein Karma, keine Wirkung im Spiel. Preis, Wartezeit und Lautstärke sind einstellbar, mit Testknopf für die ausgewählte Figur.
- Grundschrei: „Battlecry.wav“ von spookymodem (freesound.org, CC0).
### Neu und geändert (Dulli-Trupp nach dem Stream vom 23.12.2026, Nutzer 24.12.2026)
- **Einladung im Chat:** Der Bot nennt beim Kauf den Trupp und den Anführer und lädt zum Mitmachen ein (`!joinraid`, jetzt 60 statt 45 s), erinnert 20 s vor Schluss und nennt danach, wer mit Beute entkam. Bisher stand die Einladung nur kurz im Spiel. Abschaltbar.
- **Belohnung:** Bringt die eigene Figur etwas von der Karte, gibt es 600 Pfennig, für den Käufer als Anführer 900 (einstellbar).
- **Weihnachtsmarkt und Kegelclub** kommen im Drogenrausch (Go-Juice), kräftig und als ordentliche Nahkämpfer.
- **Mindestens halbe Stärke:** Auch ohne Mitmacher kommt mindestens die Hälfte dessen, was die Bedrohung trägt (aufgefüllt höchstens bis 20). Wilderer, Raubzwerge und Amerikaner behalten ihre eigenen Grenzen.
- **Diebe stecken ihre Beute ein.** Auf dem Arm ließen sie sie fallen, sobald sie sich wehrten. Verpacktes wie Möbel bleibt auf dem Arm. Wer etwas auf dem Arm trägt (Möbel, Tier, Kolonist, Wild, Chemfuel), läuft weiter, statt sich zu wehren und es fallen zu lassen.
### Geändert (Laden, Nutzer 24.12.2026)
- Je Kauf gibt es jetzt mindestens einen halben Stapel des Spiels, z. B. 75 statt 2 Rausch und 13 statt 3 Dosenbrot. Ein schon eingerichteter Laden wird beim ersten Start einmalig angehoben; höhere eigene Grenzen bleiben.
### Behoben (Spam-Verwarnungen)
- Verwarnungen „im Chat“ erschienen nur im Spiel, wenn Antworten sonst im Spiel stehen. Jetzt gehen sie wirklich in den Chat.
### Behoben (Diebe, Tierschutz-Aktivisten, Entführer; Nutzer 23.12.2026, #81)
- Kommen sie nicht an ihr Ziel, brechen sie jetzt durch Türen und Wände, wie die Amerikaner. Das gilt für Wichtel, Tattergreise, Weihnachtsmarkt, Kegelclub, Tierschutz-Aktivisten, Nackideis, Genies und Twitch-Raids, die jemanden entführen wollen.
- Fällt die Tür hinter einem Dieb zu, bricht er zuerst hinaus. Vorher hob er die Beute immer wieder auf und ließ sie fallen.
- Tierschutz-Aktivisten nehmen das kleinste Tier, das sie erreichen, auch aus einem Gehege, und tragen es hinaus. Vorher warteten sie vor dem Stall des kleinsten Tiers.
- Ein Tier gilt erst als geschnappt, wenn es einer auf dem Arm hat, nicht mehr durch die Wand hindurch. Bleibt es zurück, gehört es wieder der Kolonie, ob verletzt oder gesund.
- Entführer nehmen nur so viele mit wie vorgesehen (einen, ab sechs Angreifern zwei). Lagen mehrere am Boden, bedienten sich bisher auch die Begleiter.
- Im Log steht je Dieb, was er trägt, fallen lässt und mitnimmt (ohne Namen).
### Doku (RICS ersetzen, Nutzer 23.12.2026, #82)
- Ziel festgelegt: RICS wird schrittweise durch eigenen Code ersetzt, weil durch die Abhängigkeit zuletzt Fehler in die Mod kamen (ADR 0002, Entwurf `docs/specs/rics-ersatz.md`). Fragen zum Entwurf vom Nutzer beantwortet. Noch nichts umgesetzt, die Mod braucht RICS weiter.
- Mod-Beschreibung, README und `docs/LIZENZ.md` nennen Twitch Toolkit und RICS als Wegbereiter und Inspiration.
### Neu (Dulli-Trupp „Die Amerikaner kommen“, Nutzer 19. und 20.12.2026, #77)
- Zwei bis vier stark übergewichtige, langsame, aber bestens ausgerüstete Amerikaner wollen nur eines: das Chemfuel der Kolonie. Ist der Weg versperrt, gehen sie durch die Wand. Jeder nimmt eine Traglast mit. Ab Bedrohung 300 tragen sie Sturmgewehre, darunter Schrotflinten.
- Kolonisten lassen sie in Ruhe, solange niemand näher als 15 Felder kommt oder auf sie schießt. Fällt der Erste, ziehen alle ab.
- Gibt es kein Chemfuel, lassen sie ein Buch über „Freiheit & Demokratie“ da und gehen.
- Kommt zufällig beim Kauf von `$Dullitrupp`, mit Testknopf in den Einstellungen.
### Behoben (Tierschutz-Aktivisten, Nutzer 20.12.2026)
- Die Aktivisten schlugen das Tier, das sie „befreien“ wollten, selbst nieder und ließen es dann liegen; es gehörte danach ihnen. Jetzt nehmen sie es mit, sobald einer daneben steht. Ist es verletzt am Boden, trägt es einer hinaus. Bleibt es zurück oder werden alle Aktivisten besiegt, gehört es wieder der Kolonie.
### Behoben (Wilderer)
- Fällt einer von zwei Wilderern, nimmt der andere sein erlegtes Wild jetzt mit. Vorher ließ er es fallen.
### Werkzeuge (Spieltest)
- `trupp-test.ps1` prüft auch die Amerikaner, mit `-Chemfuel` samt gekauftem Vorrat. `-EigeneDll` setzt jetzt die ganze gebaute Mod ein, nicht nur die DLL; sonst fehlten neue Definitionen.

## [0.2.0] – 2026-12-19
Neu gegenüber 0.1.0: RimWorld 1.7, kaufbare Angriffe (Killerkaninchen und neun Arten von Dulli-Trupps), Entführung mit Lösegeld aus dem Chat, Gruß, Karma in zwei Ebenen, Stream-Kartei, Folgeraids, `!privat` für übernommene Figuren und viele Korrekturen aus Streams und Spieltests. Voraussetzungen: RimWorld 1.6 oder 1.7 (zuletzt nur 1.7.5041 im Spiel geprüft), RICS 1.58, Server ab `main` `cc6da34`, für die Stream-Kartei ab `d3a4ccc`. Mod aus dem angehängten Zip, der Ordner gehört in `Mods`.

Noch nicht im Stream erprobt: Entführung und Lösegeld, Schlaumeier (#57), Wilderer und Raubzwerge (#73).
### Doku und Werkzeuge (Spieltest)
- `docs/SPIELTEST.md`: wie im Spiel getestet wird, häufige Fehler und woran man sie erkennt. `tools/spieltest/`: automatischer Spieltest für Wilderer und Raubzwerge gegen die Attrappe und Bausteine für weitere Tests.
### Neu (Dulli-Trupps Wilderer und Raubzwerge, Nutzer 19.12.2026, #73)
- **Wilderer:** zwei bis drei mit guten Gewehren jagen Wildtiere und nehmen sie mit. Kolonisten lassen sie in Ruhe, solange ihnen niemand näher als 15 Felder kommt oder auf sie schießt. Kommen nur, wenn es Wildtiere auf der Karte gibt.
- **Raubzwerge:** drei bis fünf bärtige Bergleute, besonders zäh und gut im Nahkampf, bauen gemeinsam am wertvollsten erreichbaren Vorkommen je ein bis zwei Felder ab und ziehen dann zusammen mit Erz ab; was sie nicht tragen, bleibt gesperrt liegen. Sie wehren sich, packen aber nach dem ersten Drittel Verlust ein. Kommen nur, wenn Erz erreichbar ist.
- Beide kommen zufällig beim Kauf von `$Dullitrupp` und haben Testknöpfe in den Einstellungen; der Brief ist gelb statt rot.
### Behoben (Spieltest zu #73)
- Wechselte ein Trupp sein Ziel, während das Spiel speicherte, warnte es vor einem fehlenden Verweis („Lord … is not deep-saved“).
### Geändert (Nutzer, 19.12.2026)
- Weihnachtswichtel haben wieder eine Schoki in der Tasche; sie war nicht der Grund, warum sie nichts stahlen. Das Übersichts-PDF stimmt damit wieder mit seiner Quelle überein.
### Behoben (Spieltest vom 19.12.2026, RimWorld 1.7.5041)
- Wichtel, Tattergreise, Weihnachtsmarktbesucher und Kegelclub stehlen jetzt wirklich: Sie laufen zum Wertvollsten, das sie in der Kolonie erreichen, und tragen es von der Karte. Vorher suchten sie nur ein paar Felder um sich herum, also am Kartenrand, und zogen leer ab. Die Schoki vom 17.12. war nicht die Ursache. Kommen sie nicht an die Beute heran (z. B. hinter Türen), greifen sie an, bis ein Weg frei ist.
- Entführer (Twitch-Raid, Nackideis, Genies) gehen zum Kolonisten am Boden, auch wenn er weit weg liegt. Vorher zogen sie dann ohne ihn ab.
- Nach einer Entführung kamen weder die Umbenennung („Der entführte …“) noch das Lösegeld, weil die Mod den Trupp beim Zugreifen schon vergessen hatte.
- Entführte verbluten nicht mehr in der Gefangenschaft, bevor der Chat zahlen kann: Die Entführer verbinden ihre Wunden. Stirbt jemand trotzdem, sagt der Brief das.
- Ein Twitch-Raid unter der RICS-Mindestzahl wird nur noch einmal gemeldet. Vorher kam gleich danach eine zweite, falsche Meldung („nur 1 Mitmacher“).
- Nach dem Laden eines Spielstands entfällt eine laufende Lösegeld-Sammlung jetzt wirklich, und die Beiträge kommen zurück. Vorher lief sie weiter; beim Bezahlen wäre eine Figur aus dem vorigen Spiel in den geladenen Stand gekommen.
- Ohne geladenes Harmony (z. B. RimWorld ohne Steam gestartet) meldet sich die Mod einmal und bleibt aus, statt in jedem Bild einen Fehler zu schreiben.
- Einstellungen nennen die richtige Spanne der Kampfkraft je Dulli (30 bis 85); im Brief steht „1 Gemeldeter hatte keinen Platz“.
### Neu (`!privat` nach der Übernahme einer Figur, #57)
- Schaltet jemand `!privat` ein, heißt seine Figur im Spiel „Schlaumeier“ (durchnummeriert: „Schlaumeier 2“, …), auch wenn sie entführt oder verstorben ist. Die Figur gehört ihm weiter; Pfennig, Karma und RICS-Zuordnung bleiben. Nach dem Ausschalten bleibt der Name, bis RICS einen geänderten Anzeigenamen einsetzt.
- Die Mod holt die Privat-Liste des Servers nach jedem Verbinden und nach jedem Laden. So fällt auch auf, wer `!privat` eingeschaltet hat, während sie nicht verbunden war, und alte Spielstände werden korrigiert.
- `$Gruß` findet einen „Schlaumeier“ nicht mehr über den Twitch-Namen, und „Gruß von …“ nennt Zuschauer mit `!privat` nicht mehr.
- Die Attrappe (`tools/attrappe-server.mjs`) kennt die Privat-Liste.
### Doku (Serverstand 1.4.0)
- `docs/ARCHITEKTUR.md`, „Serverstand und Integration“: Server-Release 1.4.0 (`ebcf506`) gelesen, kein Breaking Change für die Mod; Installation auf dem Streaming-PC nicht nachgewiesen. Dazu der Stand der Kartei-Erweiterung: am 17.12.2026 mit allen neuen Feldern veröffentlicht, Anzeige der Website ungeprüft.
### Doku und Werkzeuge (Mod-Paket)
- Workflow `.github/workflows/mod-paket.yml`: baut die Mod bei jedem Push auf `main` (mit Unit-Tests) und legt den fertigen Mod-Ordner als Zip zum Herunterladen ab; bei einem veröffentlichten Release hängt er das Zip dort an. Kein Zusammenkopieren einzelner Ordner mehr (Nutzer, 17.12.2026). README: Abschnitt „Installieren“.
### Geändert (Stream-Kartei, Größe)
- Die Grenze für eine Sendung an den Server (Vorgabe 256 KB wie beim Server) ist in den Einstellungen änderbar („Größte Sendung (KB)“); dort steht auch die Größe der letzten Sendung. Grund und Verhalten erklärt die Spec `kartei.md`, Abschnitt „Größe und Grenze“. Höhere Grenze beim Server angefragt (Server-Issue #217).
### Neu (Stream-Kartei, Wiki-Links)
- `pawns.json` und `colony.json` haben `wiki`: angezeigter Begriff → englischer Name, damit die Website Waffen, Kleidung, Merkmale, Krankheiten, Xenotypen, Fertigkeiten, Tierarten, Training, Biom, Erzähler und Schwierigkeit ins englische RimWorld-Wiki verlinken kann. Der englische Name kommt aus den Übersetzungsdaten des Spiels; ob er im deutschen Spiel überall gefüllt ist, ist im Spiel noch zu prüfen.
### Neu (Stream-Kartei, Tiere)
- `colony.json` hat `colonyAnimals`: alle Tiere der Kolonie mit Art, Geschlecht, Alter, Lebensabschnitt, Training, Gesundheit, Bindung an einen Kolonisten und Eltern (Stammbaum, soweit in der Kolonie geboren), dazu `colonyAnimalsDeceased` (verstorbene Eltern lebender Tiere) und `colonyAnimalsTruncated` (über 300 Tiere). Für die neue Unterseite „Tiere“ der Website.
### Neu (Stream-Kartei, Vorräte)
- `colony.json` hat `supplies`: was auf der Heimatkarte in Lagerzonen und Regalen liegt, als Summe je Sorte (Nahrung, Mahlzeiten, Medizin, Drogen, Waffen, Kleidung, Rohstoffe, Silber) mit Stückzahl und Marktwert, dazu der Nährwert für Menschen. Für die neue Unterseite „Vorräte“ der Website (Nutzer 17.12.2026: Summen reichen).
### Neu (Stream-Kartei, soziales Geflecht)
- `pawns.json` hat je Figur `social` (Beziehungen und Meinungen zu den anderen Figuren des Stands, über Kennungen) und `familyOutside` (Verwandte außerhalb der Kolonie mit Namen, Nutzer 17.12.2026), oben `socialThresholds` (Grenzen für Freund und Rivale aus dem Spiel). Für die neue Unterseite „Soziales Geflecht“ der Website. Spec `kartei.md`, Abschnitt „Soziales Geflecht“.
### Geändert (Stream-Kartei, #57)
- Jede Figur hat in der Kartei eine neutrale Kennung `id`; Beziehungen verweisen mit `otherId` darauf statt mit dem Namen (`other` entfällt). So steht der Name einer Figur, die wegen `!privat` ausgeblendet ist, nicht mehr in den Beziehungen anderer Kolonisten. Beziehungen zu den der Mod bekannten `!privat`-Figuren und zu Figuren außerhalb des Stands fallen weg. **Erst nach dem Website-Update einspielen**, sonst fehlen dort die Beziehungen.
### Behoben (Stream vom 16.12.2026, RimWorld 1.7, RICS 1.58)
- Nach Käufen fehlten die Meldung im Spiel und der Kontostand, auch der Hinweis „zu wenig Pfennig“; ebenso bei Gruß, Dulli-Trupp, Killerkaninchen und Lösegeld. Ursache: RICS 1.58 hat die Methode für das Karma-Gesicht geändert. Die Mod passt sich jetzt an die RICS-Version an. Fehlt das Guthaben einmal, kommt die Meldung trotzdem.
- Ein Twitch-Raid fiel ohne Hinweis aus, weil RICS mindestens 7 Mitmacher verlangt („Minimum raiders to trigger raid“) und nur 5 dabei waren. Die Mod nennt die Mindestzahl jetzt beim Öffnen des Beitrittsfensters, meldet einen verworfenen Raid im Spiel (neuer Patch P17) und warnt im Log und in den Einstellungen. Empfehlung: in RICS auf 1 stellen; die Stärke begrenzt die Mod ohnehin.
- Weihnachtswichtel: zählen jetzt mit 30 statt 55 Kampfkraft (sie sind seit dem 12.12. bewusst schwach), damit mehr der Gemeldeten kommen. Keine Schoki mehr in der Tasche: Damit hielten sie ihr Diebesgut schon für erbeutet und zogen sofort ab.
- Gruß: Die eigene Figur des Absenders wird über die Twitch-ID gefunden statt über den Namen. Die Antwort sagt, ob sich die Figuren jetzt mehr mögen oder erst am nächsten Spieltag wieder.
### Geändert (Nutzer, 17.12.2026)
- Killerkaninchen billiger (40 % statt 50 % eines neuen Kolonisten), Dulli-Trupp teurer (75 % statt 60 %); die genauen Zahlen sind ein Vorschlag.
- Beitrittsfenster für Killerkaninchen und Dulli-Trupp 45 s statt 90 s; danach geht der Angriff sofort los.
- Die vier Werte haben neue Schlüssel in den Mod-Einstellungen, damit die neuen Vorgaben auch bei bestehenden Einstellungen greifen.
### Doku und Werkzeuge
- `docs/uebersicht/`: Übersicht zum Teilen als PDF (zwei Seiten, alle Mitspielmöglichkeiten und Dulli-Trupps) samt HTML-Quelle und Skript zum Neuerzeugen.
- `tools/sigdump/`: Entwicklerwerkzeug zum Prüfen von RimWorld-Schnittstellen in der Referenz-DLL.
### Geändert (Nutzer, 14.12.2026)
- Spam-Verwarnungen erscheinen in der Vorgabe im Chat (über den Bot), auch wenn Antworten sonst nur im Spiel kommen; wer spammt, schaut oft nicht auf den Stream. Abschaltbar in den Einstellungen („Spam-Verwarnungen im Chat“).
### Geändert (Nutzer, 13.12.2026)
- Gruß zwischen zwei Figuren: +1 Meinung für 7 Tage statt +3, dafür jeden Spieltag wiederholbar; es stapelt sich bis +7.
- Nackideis geben einen nicht ausgelösten Kolonisten mit 50 % Wahrscheinlichkeit nach 2 bis 4 Spieltagen doch zurück: „Auch wir Nudisten haben Ansprüche …“.
### Hinzugefügt (Entführung und Lösegeld, Nutzer 12.12.2026)
- Jeder Dulli-Trupp hat ein Ziel, das der Ankunftsbrief nennt: Nackideis und Genies entführen, Tattergreise, Weihnachtsmarkt, Kegelclub und Wichtel stehlen Vorräte. Die Briefe sind ausführlicher und lustiger.
- Neue Variante **Tierschutz-Aktivisten**: viele, schnell, unbewaffnet, ohne Nahkampferfahrung; sie schnappen sich ein Tier der Kolonie und rennen damit davon.
- **Entführung:** Twitch-Raids und entführende Trupps verschleppen Kolonisten, die am Boden liegen (einen, ab 6 Angreifern zwei), und ziehen dann ab. Der Entführte heißt „Der entführte …“.
- **Lösegeld über den Chat:** `!lösegeld <Betrag>` legt Pfennig zusammen, 10 Minuten lang, Höhe nach dem Wert des Kolonisten (300–1200). Kommt es zusammen, kehrt er zurück – manchmal mit einer Folge (z. B. Nudist nach den Nackideis); sonst bekommt jeder sein Geld zurück.
### Behoben (Test des Dulli-Trupps, 12.12.2026)
- Dullis kamen mit zufälligem Xenotyp, z. B. Impids mit Feueratem, die die Basis anzündeten, oder Neandertaler. Jetzt sind alle Baseliner, nur die Genies sind Genies.
- Weihnachtswichtel sind jetzt klein, flink und schwach (schmaler Körper, kaum Nahkampf, mit Biotech passende Gene).
- Testknöpfe und Kampfkraft je Variante fehlten auf `main` (Commit kam nach dem Merge von #50); jetzt dabei, dazu ein Regler für simulierte Mitmacher.
### Hinzugefügt
- Gruß: Haben beide Zuschauer eine Figur, mögen sich die beiden danach ein wenig mehr (+3 Meinung für 7 Tage, gegenseitig).
### Hinzugefügt (kaufbare Ereignisse, Nutzer 12.12.2026)
- **Dulli-Trupp** (`$Dullitrupp`, etwas teurer als das Killerkaninchen, Mitmachen mit `!joinraid`): ein kleiner Angriff in zufälliger Variante – Nackidei-Raid (nackt, unbewaffnet), Tattergreis-Attacke (alt, mit Rückenproblemen), Weihnachtsmarktbesucher im Spiel-Winter bzw. sonst Kegelclub (nur mit Bierflaschen), Genies (Biotech; Hemd, Hose, Nahkampfwaffen, ein Buch) und im Dezember Weihnachtswichtel (rote Mütze, Schoki in der Tasche). Brief wie bei einem Raid erklärt, wer kommt. Die Bierflaschen sind das Bier des Spiels, das selbst eine Nahkampfwaffe ist. Größe nach Bedrohung mit eigener Kampfkraft je Variante (Tattergreise 45 bis Genies 85); die Einstellungen zeigen die Größen und haben im Entwickler- oder Testmodus Testknöpfe je Variante.
- **Gruß aus dem Chat** (`$Gruß @Name`, 150 Pfennig): +3 Stimmung für einen Tag am Kolonisten eines anderen Zuschauers, jeder weitere Gruß verlängert um einen Tag. Der Name darf leicht falsch geschrieben sein, `@` ist erlaubt. Neuer Gedanke „Gruß von …“ (`Defs/ThoughtDefs`).
### Behoben (Stream-Kartei)
- Eine leere Kolonie (keine Kolonisten, keine Verstorbenen, z. B. beim Anlegen einer neuen) geht nicht mehr an den Server. Im Stream vom 02.12.2026 zeigte die Website sonst eine Dreiviertelstunde lang eine leere Kolonie.
### Hinzugefügt (Server)
- Name und Version an den Server (Issue #47, Server-Spec `verbraucher-kennung.md`): Jede Anfrage trägt `client=rimworld&client_version=<Version>`, damit die Webkonsole des Servers die Mod mit Version anzeigt. Die Version liest das Projekt beim Bauen aus diesem CHANGELOG (erste `## [x.y.z]`) und hängt den Git-Commit an, z. B. `0.1.0+c983dd4`; die Mod-Einstellungen zeigen sie. Ältere Server übergehen den Parameter.
### Hinzugefügt (RimWorld 1.7)
- Als kompatibel mit RimWorld 1.7 gekennzeichnet (geprüft mit 1.7.5028, Harmony 3.0, RICS 1.57); 1.6 läuft weiter. Geänderte Verbindungseinstellungen greifen unter 1.7 wieder binnen Sekunden, und die Meldung „Server nicht erreichbar“ ist wieder verständlich.
### Geändert (Raids, nach dem Stream vom 02.12.2026)
- Kein automatisches Beitreten mehr: Bei einem eingehenden Raid ist nur dabei, wer `!joinraid` schreibt. Vorher kamen alle auf die Liste, die in den 10 min davor geplaudert hatten – vor allem Stammzuschauer, auch solche mit eigenem Kolonisten und sogar ein Bot.
- Folgeraids nach einem Angriff: unter 10 min kommen die Raider friedlich als Besuchergruppe mit ihren Namen, unter 20 min mit halber Stärke, unter 30 min stimmt der Chat ab „friedlich oder feindlich?“ (ohne Ergebnis halbe Stärke). Wer bei einem friedlichen Besuch mitmacht, verliert kein Karma.
- „Der böse …“: Macht ein Zuschauer mit eigenem Kolonisten bei einem Raid mit, heißt sein Raider „Der böse <Name>“ und ist Feind seines Kolonisten (neue Beziehung „Feind“/„Feindin“, Ordner `Defs/`).
### Hinzugefügt
- Stream-Kartei: Die Mod baut Personalakten der Kolonisten (Lebenslauf, Eigenschaften, Fertigkeiten, Gesundheit, Ausrüstung, Beziehungen, Abschüsse) und Verstorbenen sowie eine Statistik der Kolonie (Wohlstand, Bewohner, Erzähler, Karma der Kolonie, Mods) im Format von `docs/specs/kartei.md`, höchstens alle 10 min und nur bei Änderung. Dazu eine Vorschau-Datei (Einstellung, Vorgabe aus). Erfundene Beispieldaten in `docs/kartei-beispiel/`.
- Stream-Kartei: Die Mod sendet den Stand auf Wunsch an den Server (Einstellung „An den Server senden“, Vorgabe aus), der ihn auf der Website Stream-Kartei veröffentlicht (`POST /api/kartei/rimworld`, Server ab `main` `d3a4ccc`, Server-Issue #98). Pflichtfelder und 256 KB werden vorab geprüft; nach einem Neustart des Servers (`hello`) geht der Stand sofort erneut raus. Twitch-IDs nur lokal an den Server und nur aus Ziffern, auch bei Verstorbenen; die Website zeigt keine.
### Behoben
- Stream-Kartei: Der Server lehnte den Stand ab („linkedUserId muss eine Twitch-ID aus Ziffern sein“), sobald ein Kolonist keinem Zuschauer gehörte: Die Mod schickte dann `linkedUserId: null` statt das Feld wegzulassen. Ihre eigene Prüfung ließ `null` durch; jetzt nicht mehr.
- Einstellungsfenster ließ sich nicht scrollen; alles ab „Erlaubte Befehle“ (Ereignisse, Karma, Stream-Kartei, Killerkaninchen, Testmodus) war unsichtbar. Ursache: Umbruch in eine zweite Spalte außerhalb des Fensters.
- Stream-Kartei: Wer zuerst die Vorschau geschrieben und danach „An den Server senden“ eingeschaltet hat, dessen Stand ging erst nach einer Änderung im Spiel an den Server. Jetzt geht er beim Einschalten sofort raus.
### Geändert
- Karma nach dem Test (Nutzer, 22.11.2026): neuer Kolonist +5 fürs Kolonie-Karma, je Raider −4 (doppelt so viel wie ein Kaninchen); als Karma-Folge nie Pyromane und nie faul; Schalter, ob die ausgleichende Gerechtigkeit zur Wahl steht (Vorgabe) oder ohne Abstimmung eintritt. Das Killerkaninchen hat nur noch einen Befehl: `$Killerkaninchen`.
### Hinzugefügt
- Karma in zwei Ebenen (#24): Die Mod verändert das RICS-Karma der Zuschauer (Ware kaufen +2, Killer-Kaninchen −20, mitmachen −10, `!joinraid` bei feindlichem Raid −10); schlechtes Karma macht einen gekauften Kolonisten schwierig (schlechte Eigenschaft, unter 40 auch schwer krank), sehr gutes gibt eine gute Eigenschaft. Dazu ein laufendes Karma der Kolonie aus allen Einlösungen und gewählten Ereignissen (−100 bis +100, im Spielstand, klingt ab). Ausgleichende Gerechtigkeit: Ab ±40 steht in Abstimmungen mit wachsender Chance etwas Verheerendes (gutes Karma) oder ein Segen (schlechtes Karma) zur Wahl.
- Killer-Kaninchen: kaufbar mit `$Killer-Kaninchen` für die Hälfte eines neuen Kolonisten. Es trägt den Namen des Käufers und greift die Kolonie an; andere machen 90 s lang mit `!joinraid` als weitere Kaninchen mit. Wie viele angreifen, begrenzt die Bedrohung der Kolonie (Faktor einstellbar), höchstens alle 20 min ein Angriff.

## [0.1.0] – 2026-11-22
Erster Stand zum Spielen im Stream: Stufe 1 (Chat und Pfennig über den Server), Ausmisten, Warteschlange, Spamschutz, Ereignis-Abstimmung über Twitch, eingehende Raids als Angriff mit begrenzter Stärke, Korrekturen aus dem ersten Stream. Voraussetzungen: Server ab `main` `cc6da34` (Server-PR #83) mit Scope `channel:manage:polls`; RICS 1.56 (im Stream am 20.11.2026 genutzt) oder 1.57 (am Quellcode geprüft, Branch `1.6`, `430df7c`), in RICS „Twitch-Raids“ an; RimWorld 1.6.
### Geändert
- Ausmisten gegen Befehlsflut: Antworten nur im Spiel (eine Einblendung je Befehl mit Guthaben), erlaubte Befehle für Zuschauer (Kauf, neuer Kolonist, Warteschlange, Raid-Beitritt), Lootbox beim ersten Befehl automatisch geöffnet, neue Kolonisten nur zufällig und höchstens einer je 30 min, Knopf „Laden auf Auswahl beschränken“ (8 Items mit eigenen Namen und Grenze je Kauf).
- Holz heißt im Laden jetzt „Holz“ statt „Holz vor der Hütte“, damit `$Holz 20` in jeder Spielsprache greift. Neu im Laden: Schoki (Schokolade, max. 5) und Hausmittel (Kräutermedizin, max. 3). Wer den Laden schon beschränkt hat, drückt den Knopf noch einmal.
- Warteschlange vereinfacht: nur noch `!joinqueue` (ohne `!acceptpawn`, `!queuestatus`, `!leavequeue`). Wer sich zuletzt anstellt, steht vorne (Patch P8); anstellen einmal je Stream; 30 min nach Streamende wird die Liste geleert. Im RICS-Fenster „Pawn Queue“ ist der Vorderste vorausgewählt (Patch P9), „Assign“ vergibt sofort.
- `!leave`: Der Kolonist bleibt in der Kolonie und heißt „Dulli“ (durchnummeriert, Patches P10, P11). Einstellbar: verlässt stattdessen die Kolonie unter seinem Namen. Zuweisen im Fenster „Pawn Queue“ nur an jemanden ohne Kolonist (P12); wer per `!pawn` kauft, fliegt aus der Warteschlange.

### Behoben
- Twitch-Raid zu stark: Es kämpfen nur so viele Raider, wie die Bedrohung trägt (Faktor einstellbar), der raidende Kanal ist immer dabei (Patch P15, #31).
- Warnung beim Laden, wenn in RICS die Twitch-Raids aus sind (#30).
- Zuweisen eines Kolonisten aus der Warteschlange schenkte dem Zuschauer 100 Pfennig und 100 Karma (Fehler in RICS 1.56, Patch P14).
- Deutsche Texte mit fehlenden Platzhaltern ergänzt (Karma-Zahl, Platz in der Warteschlange), damit RimWorld keine Übersetzungsfehler meldet.
- „Preise nach Zuschauzeit setzen“ und „Laden auf diese Auswahl beschränken …“ speicherten ohne geladenen Spielstand (z. B. im Hauptmenü) einen leeren RICS-Laden und leerten damit `StoreItems.json`. Jetzt brechen beide ab und speichern nichts.
- Wettbonus gab es beim ersten Start auch für eine längst beendete Wette; jetzt nur für Wetten, die vor höchstens 10 min endeten.
- Keine Lootbox-Begrüßung mehr, wenn die erste Nachricht des Tages selbst `!openlootbox` ist (Patch P7).

### Hinzugefügt
- Twitch-Abstimmung und Raid über den Server (Server-PR #83, `cc6da34`): Die Ereignis-Abstimmung startet eine echte Twitch-Abstimmung (`POST /api/twitch/poll/start`) und übernimmt `poll_result`, mit neuem Versuch bei laufender fremder Abstimmung; Test-Abstimmung bleibt für den Testmodus. Eingehende Raids (`raid`) öffnen das RICS-Beitrittsfenster mit dem raidenden Kanal als Anführer; Plaudernde der letzten 10 min treten automatisch bei. Vorerst immer als Angriff. Attrappe spielt Abstimmung und Raid.
- Ereignis-Abstimmung (Stufe 3, #4), vorerst als Test-Abstimmung im Spiel: Nach 60 min Gnadenfrist ab Streambeginn schlägt der Erzähler alle 30 min ein gutes und ein schlechtes Ereignis, „Nichts passiert“ oder „Wetterwechsel“ und ein neutrales vor (eigene Liste ohne Verheerendes und extrem Gutes, `docs/ereignisse.md`); Gewinner kommen im Stream nicht wieder; Liste vom Nutzer gekürzt (ohne Muskelparasiten, Schlafkrankheit, Mechaniten), dazu die Baby-Kapsel aus Biotech; nach einem Ereignis des Spiel-Erzählers 10 min Ruhe (Patch P13). Einblendung mit Restzeit und Test-Stimmen. Twitch-Abstimmung folgt nach Server-Issue #81. Einstellungen jetzt mit Bildlauf.
- Spamschutz: über 5 Befehle je Minute oder über 10 je 10 min geben eine Verwarnung (mit Hinweis auf die Grenzen), nach 3 ignoriert der Bot den Zuschauer bis Streamende (auch keine Pfennig); Verwarnungen werden nach dem Stream gelöscht.
- Chat kurz und auf Deutsch: deutsche Sprachdatei mit 223 RICS-Chattexten, Umschreibung fest eingebauter englischer Texte, kurze `!bal`-Antwort (Patch P6), Schalter in den Einstellungen.
- Wirtschaft (#10, #11): Knopf „Preise nach Zuschauzeit setzen“ (Items ×10 auf den RICS-Standard, Tiere mindestens 1 h, neuer Kolonist 2 h, Spargel 10 min), Knopf für die Währung „Pfennig“, Lootbox-Chancen (über 150 nur 1 zu 20, Patch P5), Wettbonus (1000 ausgezahlte Kanalpunkte = 1 Zuschaustunde, über den gemergten Endpunkt der Wette und die Privat-Liste). Serverstand auf den gemergten Vertrag der Chat-Brücke (`3b4e320`) nachgetragen.
- Serveranbindung für Stufe 1 (0.1, #2), gegen den **noch nicht gemergten** Server-Vertrag „Chat-Brücke“ (Server-Issues #74, #79): Befehle `!…` und Käufe `$…` über `GET /api/chat/stream`, Antworten gebündelt über `POST /api/chat/send` (Funktion `rimworld`, 429 mit `retryAfterMs`), Wiederverbindung nach 5 s, doppelte Ereignisse verworfen. Coins für plaudernde Zuschauer über `GET /api/chat/active`, nur in der Kategorie RimWorld (`GET /api/twitch/channel`); Patch P4 hält die Coin-Vergabe von RICS sonst an; E2 nimmt Lurkern nach dem Laden die Aktivität. `!privat`-Hinweis einmal je Stream. Status in den Mod-Einstellungen, Befehlszeile `-twitchcompanion-server=…`, Attrappe `tools/attrappe-server.mjs`, Tests der Verbindung gegen eine Attrappe.
- Grundgerüst der Mod (0.1, #2): Mod-Daten, RICS-Zugriff per Reflexion, Patches P1 bis P3, Zusammenfassen der Chatzeilen, Hinweis an `!privat`-Zuschauer, Testmodus mit Testnachricht in den Einstellungen, Unit-Tests. Noch ohne Serveranbindung.
- Planung auf Grundlage von RICS: Spec-Entwurf der Mod, ADR 0001, Regeln für KI-Assistenten nach dem Vorbild des Wett-Widgets, Lizenzseite, PR-Vorlage, offene Punkte, Serveranforderungen als Server-Issues #79, #80, #81 und Ergänzung zu #74 angelegt, Feature-Issues #2 bis #5, Entwürfe entfernt. RICS-Stand auf Branch `1.6` (1.57) geprüft, Spieltest mit RICS 1.56 ohne Twitch-Token.
