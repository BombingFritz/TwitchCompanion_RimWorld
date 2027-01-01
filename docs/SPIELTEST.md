# Spieltest

Wie die Mod im echten Spiel geprüft wird, ohne Twitch und ohne den echten Server, und welche Fehler dabei immer wieder auftraten. Stand: 19.12.2026 (RimWorld 1.7.5041, RICS 1.58). Einzelne Fehler mit Ursache stehen in `BUGS.md`, geprüfte Stände in `ARCHITEKTUR.md`, Abschnitt „RimWorld-Stand“.

## Reihenfolge der Prüfungen
| Stufe | Wie | Findet | Findet nicht |
|---|---|---|---|
| 1. Build und Unit-Tests | `dotnet build TwitchCompanion -c Release`, `dotnet test` in `Source` | Rechenfehler, Auswahl, Texte, Verbindung zum Server | ob das Spiel die Aufträge ausführt |
| 2. Automatischer Spieltest | `tools/spieltest/trupp-test.ps1` | Trupp zieht leer oder einzeln ab, Fehler im Log, falsche Größe | Aussehen, Begegnungen mit Kolonisten |
| 3. Spieltest von Hand | Entwicklermodus, siehe unten | Gegenwehr, Flucht, Briefe, Laden | Verhalten mit echten Zuschauern |
| 4. Nutzer | eigene Kolonie, dann Stream | Balancing, Spielgefühl, echte Zuschauer | |

Stufe 1 reicht für neues Verhalten nie: Fast alle Funde vom 19.12.2026 hatten grüne Unit-Tests.

## Wer prüft was (Nutzer, 19.12.2026)
Die KI spielt nicht: Sie steuert keine Kolonie über Stunden, sondern stellt einzelne Situationen nach. Sie prüft die **technische Machbarkeit**. Ob etwas Spaß macht, fair ist und im Stream wirkt, beurteilt der **Nutzer**.

| KI (Attrappe, Schnelltest-Karte) | Nutzer (eigene Kolonie, Stream) |
|---|---|
| Kommt der Trupp, führt er sein Ziel aus, zieht er ab? | Ist er zu stark, zu schwach, zu selten, zu teuer? |
| Fehler und Warnungen im Log, Zustand im Speicherstand | Spielgefühl, Humor, Lesbarkeit der Briefe im laufenden Spiel |
| Nachgestellte Einzelfälle: zu nahe kommen, ein Verlust, Laden | Echte Verteidigung mit Türen, Fallen, Türmen und vielen Kolonisten |
| Grenzwerte zählen (Größe, Felder, Beute) | ob diese Grenzwerte richtig gewählt sind |
| Befehle, Käufe, Antworten gegen die Attrappe | echter Server, echte Zuschauer, mehrere gleichzeitig, Wirkung im Stream |
| kurze Läufe bei kleiner Bedrohung (35) | große, reiche Kolonie, lange Spielstände, andere Mods |

Regeln dafür:
- **Erst selbst prüfen**, was in der linken Spalte steht. Den Nutzer nicht um Tests bitten, die ein Skript oder ein nachgestellter Fall beantwortet.
- **Balancing nicht als geprüft melden.** Werte messen und nennen, die Entscheidung dem Nutzer überlassen.
- **Je Neuerung eine kurze Liste für den Nutzer** (höchstens fünf Punkte) mit: was tun, worauf achten, warum die KI es nicht prüfen kann. Sie gehört in den PR unter „Reale Abnahme offen“.

### Offene Tests für den Nutzer, Version 0.2.0
1. **Wilderer und Raubzwerge in deiner Kolonie** (Testknopf in den Mod-Einstellungen, vorher speichern): Sind 15 Felder Abstand richtig, oder werden Kolonisten bei der Arbeit zu leicht erschossen? Im Test lag eine Kolonistin nach rund drei Sekunden am Boden.
2. **Raubzwerge angreifen**, mit deiner normalen Verteidigung: Sind sie zäh genug, ohne unfair zu sein? Fliehen sie zu früh?
3. **Erz:** Drei bis sechs Felder je Besuch (bei drei Zwergen), der Rest bleibt liegen. Ist das ein Verlust, egal oder ein Geschenk?
4. **Entführung und Lösegeld im Stream:** Versteht der Chat `!lösegeld`, passen Frist (10 min) und Höhe (300 bis 1200 Pfennig)?
5. **Preis und Häufigkeit von `$Dullitrupp`**, jetzt mit neun Varianten.

### Offene Tests für den Nutzer, Amerikaner (#77)
1. **In deiner Kolonie mit Chemfuel** (Testknopf, vorher speichern): Sind zwei bis vier mit exzellenter Flakrüstung eine Herausforderung oder unfair? Reicht „langsam“ als Ausgleich?
2. **Beute für dich:** Wer sie besiegt, bekommt exzellente Gewehre und Rüstungen. Zu viel Belohnung?
3. **Loch in der Wand:** Ist der Schaden lustig oder ärgerlich? Sie nehmen meist die Wand, nicht die Tür.
4. **Grenze 300** zwischen Schrotflinte und Sturmgewehr: passt sie zu deiner Kolonie? Die Einstellungen zeigen die aktuelle Bedrohung.
5. **Geschenk ohne Chemfuel:** Kommt der Witz im Stream an, oder wirkt der kurze Auftritt am Kartenrand zu blass?

### Offene Tests für den Nutzer, Wilderer jagen gemeinsam
1. **In deiner Kolonie verfolgen** (Testknopf, vorher speichern): Ist die gemeinsame Jagd spannend oder zu schwer zu stoppen? Die Beute liegt bis zum Abzug unbewacht am Kartenrand; holt ihr sie ins Lager, ist sie für die Wilderer verloren.
2. **Schwere MP beim Dritten:** Lohnt sich ein Nahkampfangriff noch?

### Offene Tests für den Nutzer, Einstellungsfenster
1. **Findest du alles wieder**, und steht jede Einstellung dort, wo du sie suchst?
2. **Reicht die Übersicht im Stream**, oder fehlt dort ein Knopf?

### Offene Tests für den Nutzer, Kriegsschrei (#68)
1. **Stimmen durchhören** (Entwicklermodus, Figur auswählen, Mod-Einstellungen, Reiter „Test“): Klingen Mann, Frau, Kind, Alte und Dicke verschieden genug, und ist es lustig?
2. **Lautstärke im Stream:** neben Musik und deiner Stimme gut hörbar, ohne zu erschrecken? Regler in den Einstellungen.
3. **Preis und Wartezeit** (50 Pfennig, 10 min je Zuschauer): zu oft oder zu selten?
4. **Sind die fünf Schreiarten** verschieden und lustig genug? Einzelne lassen sich löschen, weitere einfach dazulegen.
5. **Passt die Wirkung** (30 s, Nahkampf, Tempo, Schmerz), auch wenn ein Angreifer schreit?

## Einrichten (einmalig)
- **Eigener Datenordner**, nie der echte: einen Ordner anlegen und die echte `Config` hineinkopieren. Das Spiel legt den Rest selbst an. Der Ordner gehört nicht in einen Temp-Ordner; dort löscht ihn Windows irgendwann.
- **Steam muss laufen**, sonst fehlen die Workshop-Mods Harmony und RICS. RimWorld selbst darf nicht laufen.
- Node für die Attrappe, Windows PowerShell 5.1 für die Skripte.
- Die Mod muss im `Mods`-Ordner liegen. Welcher Stand getestet wird, zeigt die Versionsangabe der DLL; das Skript nennt sie in der ersten Zeile.

## Automatischer Test
```
powershell -ExecutionPolicy Bypass -File tools\spieltest\trupp-test.ps1 -Trupp Raubzwerge -Spiel "<RimWorld-Ordner>" -Testordner "<Testordner>"
```
- `-Trupp` ist `Raubzwerge`, `Wilderer` oder `Amerikaner`. `-EigeneDll` setzt für die Dauer des Tests die selbst gebaute Mod ein (DLL, `Defs`, `Languages`, `Sounds`) und danach die vorherige zurück. Bricht der Test hart ab, liegt die vorherige unter `_Mod-vor-test` im Testordner; das Skript startet dann nicht, bis sie zurückgelegt ist.
- `-Chemfuel` (für die Amerikaner) kauft vorher 150 Chemfuel im Laden von RICS. Ohne den Schalter prüft der Test das Buch.
- Ablauf: Einstellungen im Testordner sichern und anpassen (keine Abklingzeit, 15 s Beitrittsfenster, keine Abstimmungen, alle 6000 Ticks ein Speicherstand), Attrappe und Schnelltest-Karte starten, `$Dullitrupp` kaufen, bis die Variante kommt, Speicherstände und Log auswerten, alles zurücksetzen.
- Ergebnis: je Prüfung `ok` oder `FEHLER`; der Exitcode ist die Zahl der Fehler. Dauer etwa 5 bis 20 Minuten, weil die Variante ausgelost wird.
- Während des Tests das Spielfenster nicht minimieren und nicht hineinklicken. Es darf im Hintergrund liegen.
- **Gegentest:** Eine neue Prüfung erst dann trauen, wenn sie an einem bekannt fehlerhaften Stand `FEHLER` meldet. Dafür den alten Commit mit `git archive` in einen Temp-Ordner entpacken, `tools/spieltest` dazukopieren, bauen und das Skript dort mit `-EigeneDll` starten. So fiel am 19.12.2026 auf, dass die Zählung der Felder immer `ok` meldete.
- **Neuer Trupp:** in `trupp-test.ps1` Erkennung und Größe in `$plan` eintragen und die eigenen Prüfungen bei „Auswerten“ ergänzen. Was nicht im Speicherstand steht, braucht eine Logzeile der Mod (ohne Zuschauernamen).

### Bausteine für eigene Tests
`tools/spieltest/spieltest.ps1` einbinden (Aufruf im Dateikopf). Wichtigste Funktionen:

| Funktion | Zweck |
|---|---|
| `Start-Attrappe`, `Start-Testspiel`, `Stop-Testspiel`, `Stop-Attrappe` | beenden nur, was sie selbst gestartet haben |
| `Set-Testeinstellungen`, `Restore-Testeinstellungen` | Einstellungen im Testordner anpassen und zurücksetzen |
| `Send-Chat`, `Send-Attrappe`, `Get-Gesendet` | Chat, Raid, `!privat`, Abstimmung einspeisen; Antworten lesen. Alle Steuerbefehle stehen im Kopf von `tools/attrappe-server.mjs` |
| `Find-Log` | Zeilen im Log des Spiels suchen |
| `Get-NeueStaende`, `Read-Stand`, `Get-Menschen` | Speicherstände lesen: Ort, Auftrag, Waffe, Tasche, Getragenes, Zustand, Tick des Abgangs |
| `Get-EchteDaten`, `Compare-EchteDaten` | prüfen, dass echte Einstellungen und Spielstände unberührt bleiben |

## Von Hand
- **Trupp schicken:** Mod-Einstellungen „Twitch Companion“, Reiter „Test“, je Variante ein Knopf (nur im Entwickler- oder Testmodus).
- **Begegnungen nachstellen:** Entwickler-Aktionen öffnen und im Suchfeld „teleport“ oder „kill“ eingeben. „T: Teleport“ nimmt eine Figur auf und setzt sie anderswo ab, auch nachdem man über den Brief zum Trupp gesprungen ist. Hinterherlaufen klappt nicht, der Trupp ist zu schnell weg.
- Vorher prüfen, ob der Kolonist kämpfen darf; die Schnelltest-Kolonisten verweigern oft Gewalt.
- **Auswerten:** speichern und den Stand lesen ist genauer als Bildschirmfotos. Ein Screenshot zeigt weder Auftrag noch Tasche.
- **Ferngesteuerte Klicks:** Kurze Klicks gehen verloren. Maus hinbewegen, 0,5 s warten, drücken, 0,2 s halten, loslassen. Das Spielfenster muss vorn sein. Bei einer Fehlerzeile öffnet der Entwicklermodus das Log-Fenster und verdeckt die Knöpfe.

## Szenen stellen
Für Fälle, die der automatische Test nicht herbeiführt (Chemfuel hinter Wänden, Verlust im richtigen Augenblick), hat sich am 20.12.2026 bewährt: das Repository in einen Temp-Ordner kopieren, dort eine Datei ergänzen, die im Takt der Mod Wände und Vorräte aufstellt, den Trupp mit `Dullis.TestSpawn` schickt, das Tempo hochsetzt und Ort, Auftrag und Last jedes Einzelnen loggt. Mehrere Szenen laufen so in wenigen Minuten nacheinander. Diese Fassung nie einchecken; danach mit dem echten Build den automatischen Test laufen lassen.

## Häufige Fehler
„Automatisch“ heißt: `trupp-test.ps1` prüft es für Raubzwerge und Wilderer. Sonst steht dabei, worauf man achten muss.

### Fehler der Mod
| Muster | Beispiele | Woran man es erkennt | Geprüft |
|---|---|---|---|
| **Trupp zieht ohne Beute ab.** Die fertigen Abläufe des Spiels (`LordJob_Steal`, `LordJob_Kidnap`) suchen nur wenige Felder um den Angreifer | Wichtel, Entführer | Tasche und Hände leer, obwohl `WegSeit` gesetzt ist | automatisch |
| **Grundauftrag gewinnt zwischen zwei Prüfungen.** Endet ein Auftrag, gibt das Spiel sofort einen eigenen; der sieht aus wie der der Mod | Ein Raubzwerg ging allein voraus, weil `Goto` zum Kartenrand für das Warten gehalten wurde | Abgang einzelner weit vor den anderen | automatisch (höchstens 600 Ticks Abstand; schlägt bei Raubzwergen gelegentlich an, siehe `OFFEN.md`) |
| **Nach Echtzeit statt Spielzeit geprüft** | bei dreifachem Tempo laufen Trupps zwischen zwei Prüfungen davon; Tierschützer schlugen in der Sekunde bis zur Prüfung das Tier nieder | Fehler nur bei hohem Tempo | von Hand bei Tempo 3 |
| **Figur passt nicht zur Aufgabe.** Vorgeschichte, Alter und Merkmale werden ausgelost | Wilderer ohne Erlaubnis zur Gewalt (`Attempted to calculate value for disabled stat`), dementer Greis mit Gewehr | Fehlerzeile beim Schießen oder Schürfen; Geisteszustand `WanderConfused` | automatisch |
| **Trupp zu klein bei kleiner Bedrohung** | ein einzelner Raubzwerg, zwei von vier Wichteln | Zahl im Log „Dulli-Trupp: …“ | automatisch |
| **Trupp zu gründlich** | Raubzwerge bauten zu dritt 81 Felder ab (erste Fassung, nie ausgeliefert) | liegen gebliebene Stapel zählen | automatisch (höchstens 2 Felder je Zwerg) |
| **Verweis auf Gelöschtes beim Speichern** | `Lord_… is referenced … but is not deep-saved` nach einem Auftragswechsel | Warnung im Log beim Speichern | automatisch |
| **Statischer Zustand überlebt das Laden** | Lösegeld-Sammlung lief im geladenen Stand weiter | zwei Stände nacheinander laden, dann alte Befehle probieren | von Hand |
| **Zahlenfeld des Spiels korrigiert beim Tippen** | aus „55“ wurde 15, 515, dann 600 | im Feld mit Mindestwert zweistellig tippen; eigenes Feld über `NumberInput` | von Hand |
| **Zu früh abgemeldet** | kein Lösegeld, weil der Trupp beim Zugreifen schon vergessen war | Brief oder Umbenennung fehlt | von Hand |
| **Fehler in jedem Bild** | Takt lief nach gescheitertem Start weiter | Log wächst sehr schnell | automatisch (Fehlerzeilen) |

| **Gemeinsame Gruppe, einer fällt weg** | Amerikaner ließen ihr Chemfuel fallen, Wilderer ihr Wild, als ein anderer starb: Das Spiel vergibt der Gruppe (`Lord`) neue Aufgaben und bricht alle Aufträge ab | Beute liegt nach dem Verlust wieder auf der Karte | von Hand |
| **Selbstverteidigung bricht den Auftrag ab** | Träger ließen alles fallen, sobald sie getroffen wurden (Stream vom 23.12.2026); ohne Gegner fiel es in keinem Test auf | Diebe immer auch unter Angriff testen | von Hand (Kampfszene) |
| **Nur reserviert statt nicht da** | Amerikaner gingen leer heim, weil ein anderer Trupp derselben Fraktion den Stapel reserviert hatte | mehrere Trupps gleichzeitig auf der Karte | automatisch (`-Chemfuel`), aber nur zufällig |
| **Warten am Kartenrand** | Drei von vier Amerikanern gingen heim, bevor sie losgelaufen waren | Trupp schrumpft in den ersten Ticks | von Hand (Wandszene) |

### Fehler an der Grenze zu RICS
| Muster | Beispiele | Woran man es erkennt |
|---|---|---|
| **Geänderte Signatur nach RICS-Update** | `Bal.GetKarmaEmoji` bekam einen zweiten Parameter; danach fehlten alle Kaufmeldungen | Ausnahme im Log nach jedem Kauf; nach jedem Update einmal `!bal` und einen Kauf testen |
| **RICS verwirft still** | Raid unter der Mindestzahl | Raid mit einem Mitmacher einspeisen, Meldung muss genau einmal kommen |
| **RICS ruft zweimal auf** | doppelte Raidmeldung | Zeilen im Log zählen |

### Fehler beim Testen selbst
Diese kosten am meisten Zeit, weil sie wie Fehler der Mod aussehen.

| Falle | Folge | Abhilfe |
|---|---|---|
| Falsche DLL im `Mods`-Ordner | alter Stand wird geprüft | erste Zeile des Skripts lesen; nach eigenen Tests das freigegebene Paket zurücklegen |
| Spiel minimiert gestartet | Absturz, Grafikspeicher für ein Fenster der Größe null | normal starten |
| Steam aus | Harmony und RICS fehlen | `Start-Testspiel` prüft es |
| Testkäufer ist pleite | Käufe scheitern still, es sieht aus, als käme die Variante nie (19.12.2026: drei Karten umsonst) | Startgeld geben und jeden Kauf im Log prüfen („Dulli-Trupp gekauft“); das Skript macht beides |
| Zuschauer hat nie geschrieben | `!givecoins` landet auf einem Eintrag ohne Twitch-ID | erst eine Nachricht schicken |
| Kauf scheitert an Grenzen für Zuschauer | sieht aus, als käme kein Trupp | `Send-Chat … -Mod` |
| Mehr als fünf Befehle je Minute von einem Testzuschauer | Der Spamschutz verwirft den Befehl, er sieht kaputt aus (`$leave`, 01.01.2027) | Befehle auf mehrere Zuschauer verteilen |
| PowerShell gibt bei nur einem Treffer kein Array zurück | `[-1]` liefert dann einen Buchstaben statt der Zeile | Ergebnisse immer in `@(…)` setzen |
| Log am falschen Ort gesucht | leere Suche | Das Log liegt auch mit `-savedatafolder` im echten Log-Ordner; jeder Start überschreibt es |
| Trupp kommt nicht | Auslosung oder kein erreichbares Erz | neue Karte; am 19.12.2026 kamen Raubzwerge einmal in 18 Käufen nicht |
| Felsen im Speicherstand gezählt | zu wenige | Unversehrte Felsen stehen gepackt in der Karte, nur angeschlagene einzeln. Stattdessen frische Stapel zählen |
| Abgereiste gesucht | Figur fehlt | Das Spiel räumt sie nach einiger Zeit auf; alle Stände der Reihe nach lesen. Getragenes ist nach dem Abgang weg, die Tasche bleibt |
| Aus wenigen Beobachtungen geschlossen | falsche Aussage („nur einzelne Felder“) | zählen und dazuschreiben, was nicht gemessen ist |
| Logzeile mit Zeilenumbruch (`\r`) | Beim Einlesen fehlt der Rest, ein vorhandenes Buch galt als verschwunden (20.12.2026) | `\r` und `\n` vor dem Loggen ersetzen |
| PowerShell unterscheidet keine Groß- und Kleinschreibung bei Variablen | `$t` überschrieb `$T`, das Testspiel lief nach dem Test weiter | sprechende Namen für gemeinsame Variablen |
| PowerShell 5.1 liest UTF-8 ohne BOM falsch | Umlaute und „ “ zerstören Skripte | Skripte mit BOM speichern |

## Nicht abgedeckt
- Laden eines Spielstands mit laufendem Wilderer- oder Raubzwerg-Trupp; nach dem Laden kennt die Mod ihn nicht mehr, er sollte dann einfach abziehen.
- Früherer Abzug bei erschöpftem Vorkommen; Wilderer: Aufhören beim Rückzug, Schusswechsel auf Entfernung. Ablegen, Feuerschutz und Abzug nach Verlusten sind nur mit gestellten Szenen geprüft (01.01.2027), und zwar in der Fassung, in der jeder allein jagte.
- Wilderer, gemeinsame Jagd (seit 01.01.2027): in gestellten Szenen geprüft sind Mitschießen, höchstens ein Träger gleichzeitig, Träger fällt, Beute geklaut, Abzug mit Beute. Nach der letzten Korrektur (nach jedem Jagdauftrag warten) liefen am 01.01.2027 zwölf Szenen: keiner ging vorzeitig allein. Einmal ging einer leer aus, weil ein anderes Wesen die Beute gerade in Gebrauch hatte (vermutlich ein fressendes Tier). **Offen:** tollwütiges Tier.
- Wilderer, die ohne Beute verschwinden, und im Log „Trupp Poach: … NullReferenceException“: Endet ein Jagdauftrag am Kartenrand (Tier tot, Schießen abgebrochen), ging der Schütze sofort allein weg. Seit dem 01.01.2027 wartet er danach (zwölf Szenen ohne Rückfall). Ein Trupp mit einer solchen Zeile ist immer ein Fehler.
- Eigene Ereignisse (seit 01.01.2027): am 01.01.2027 in gestellten Szenen geprüft sind Razzia (mit und ohne Drogen, Türen, angegriffen, Wagen zerstört, mitten im Einsatz geladen, Blaulicht), Komet (Einschlag, Feuer, Erz) und Rudel (zwei Tiere, Abzug nach Stunden; bis zum Kartenrand brauchen sie im Schritt noch einige Stunden). **Offen:** große Rudel und der Start über eine echte Abstimmung.
- Entführte von Hand zurückholen und Sammlung beenden: am 01.01.2027 mit und ohne laufende Sammlung geprüft, die Funktionen wurden direkt aufgerufen. **Offen:** das Anklicken der Knöpfe und die Rückzahlung schon gezahlter Beiträge.
- Amerikaner: Laden mit laufendem Trupp, Abzug nach 16 Spielstunden, Geschütztürme, hinter ihnen zugemauertes Loch.
- Tierschutz: zurückgelassenes Tier am Boden, wenn die Aktivisten entkommen sind.
- Automatische Tests der übrigen Varianten, von Entführung und Lösegeld.
- RimWorld 1.6, echter Server, Stream.
- Die Auslosung lässt sich nicht vorgeben. Ein Startparameter für die Variante (nur für Tests) würde den automatischen Test deutlich verkürzen.

## Danach
1. Testspiel und Attrappe beendet, Einstellungen im Testordner zurückgesetzt.
2. Freigegebenes Paket wieder im `Mods`-Ordner.
3. Echte Daten unverändert (`Compare-EchteDaten`). Hat der Nutzer zwischendurch selbst gespielt, gibt es Unterschiede; dann die Uhrzeiten vergleichen.
4. Ergebnis in `ARCHITEKTUR.md` eintragen, neue Fehler in `BUGS.md`, neue Muster hier.
