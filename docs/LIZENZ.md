# Lizenz und Einordnung

Diese Seite beschreibt, unter welcher Lizenz die Mod steht, worauf sie aufbaut und welche Daten sie verarbeitet. Sie ist kein Lizenztext und keine Rechtsberatung; maßgeblich ist der Text in [`LICENSE`](../LICENSE).

## Einordnung
| Frage | Antwort |
|---|---|
| Modul oder Serverkern? | Eigenständige Mod für RimWorld. Keine Änderung am Server. |
| Lizenz | GNU AGPL-3.0, unveränderter Standardtext |
| Warum AGPL | Die Mod wird gegen RICS (AGPL-3.0) gebaut und greift per Harmony in RICS ein (ADR 0001). |
| Gilt nicht für | Den Twitch Companion JS server. Er ist ein eigenes Programm mit eigener Lizenz; die Mod spricht nur über dessen HTTP-Schnittstellen mit ihm. |
| Quellcode | Öffentlich in diesem Repository (erfüllt die Quellcode-Pflicht der AGPL, auch §13). |

## Verhältnis zum Server
- Kein Code aus dem Server, kein Code von hier im Server.
- Genutzte Schnittstellen: „Chat-Brücke“ (Server-Issues #74, #79, gemergt), Stand der Wette, Privat-Liste; nur HTTP auf localhost; Stand in `ARCHITEKTUR.md`.

## Verwendete Bestandteile
| Bestandteil | Herkunft | Lizenz / Hinweis |
|---|---|---|
| Code der Mod | im Auftrag des Nutzers mit einem KI-Assistenten (Claude Code) geschrieben | AGPL-3.0 (dieses Repository) |
| RICS | `ekudram/-cap-RimworldInteractiveChatServices` | AGPL-3.0; zur Laufzeit per Reflexion genutzt, nicht mitgeliefert |
| Harmony | `pardeike/Harmony` | MIT; nur referenziert, zur Laufzeit von der Harmony-Mod |
| RimWorld-Referenzen | NuGet `Krafs.Rimworld.Ref` | nur zum Bauen, nicht mitgeliefert |
| .NET-Framework-Referenzen | NuGet `Microsoft.NETFramework.ReferenceAssemblies` | MIT; nur zum Bauen |
| Testwerkzeuge | NuGet `xunit`, `xunit.runner.visualstudio`, `Microsoft.NET.Test.Sdk` | Apache-2.0 bzw. MIT; nur für Tests, nicht mitgeliefert |
| Bilder in `Textures/TwitchCompanion` (Einsatzwagen, Komet, Lichtschein) | im Auftrag des Nutzers mit Claude Code per Skript gezeichnet (01.01.2027), ohne fremde Vorlage | AGPL-3.0 (dieses Repository) |
| Alle Schreie in `Sounds/TwitchCompanion/Kriegsschrei/Tief` und `/Hoch` (#68) | [„Battlecry.wav“](https://freesound.org/people/spookymodem/sounds/249807/) von spookymodem, freesound.org, ausgewählt vom Nutzer | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/), auf der Seite geprüft am 26.12.2026; mitgeliefert, bearbeitet: Stille abgeschnitten, Mono, lauter; daraus je fünf tiefe und hohe Fassungen mit veränderter Tonhöhe, Länge und Klangfarbe (30. und 31.12.2026). Nennung freiwillig |

Fremder Code: keiner bisher. Die deutsche Sprachdatei übersetzt Texte aus RICS (AGPL-3.0) und steht wie die Mod unter AGPL-3.0.

## Wegbereiter und Inspiration
Diese Mod steht auf den Ideen zweier Projekte, die Zuschauer schon vorher in RimWorld mitspielen ließen (Nutzer, 23.12.2026):
| Projekt | Autor | Lizenz | Bedeutung für diese Mod |
|---|---|---|---|
| [Twitch Toolkit](https://github.com/hodlhodl1132/TwitchToolkit) | hodlhodl1132 | AGPL-3.0 | Wegbereiter: Zuschauer, Coins und Käufe aus dem Chat in RimWorld |
| [RICS](https://github.com/ekudram/-cap-RimworldInteractiveChatServices) ([CAP] Rimworld Interactive Chat Service) | Captolamia (`ekudram`) | AGPL-3.0 | Inspiration und bis heute technische Grundlage |

RICS soll durch eigenen, neu geschriebenen Code ersetzt werden (ADR 0002, #82). Die Nennung bleibt auch danach. Sie ist ein Dank und bedeutet nicht, dass die Autoren diese Mod unterstützen. Bis RICS entfernt und der Code abgeglichen ist, bleibt die Lizenz AGPL-3.0; danach ist MIT angestrebt.

## Daten und Verbindungen
| Verbindung / Speicherung | Zweck | Daten |
|---|---|---|
| Server auf diesem PC (`http://localhost:3000`, einstellbar) | Befehle empfangen, Chatzeilen senden, Liste aktiver Chatter und Kategorie; später Raids, Abstimmungen | Empfang: Login, Anzeigename, Twitch-User-ID, Abzeichen, Befehlstext (nur `!…`/`$…`), Kennzeichen `!privat`; aktive Chatter mit ID, Login, Name, Zeitpunkt der letzten Nachricht, Abzeichen (ohne Text); Kategorie und Live-Status; Wettbonus: Stand der letzten Wette mit bis zu 10 Tippern je Ausgang (ID, Login, Name, Einsatz, Auszahlung). Senden: Antworten von RICS, Wettbonus-Zeile mit Logins der Gewinner. Nur im Arbeitsspeicher |
| Server: Privat-Liste (`GET /api/privacy/optouts`, Ereignis `privacy`) | Wettbonus ohne `!privat`; Figuren von `!privat`-Zuschauern heißen „Schlaumeier“ (#57); Kartei vorab filtern | Empfang: Twitch-User-IDs aller Zuschauer mit `!privat`, nach jedem Verbinden, nach jedem Laden eines Spielstands und bei einer neuen Wette. Nur im Arbeitsspeicher; kein Name im Log |
| Server: Kennung (Issue #47) | Webkonsole des Servers zeigt, welche Verbraucher in welcher Version laufen | An jeder Anfrage Name `rimworld` und Version der Mod; keine Daten über Zuschauer |
| Server: Abstimmung und Raid (`POST /api/twitch/poll/start`, Ereignisse `poll_result`, `raid`) | Twitch-Abstimmung über Spielereignisse, Raid im Spiel | Senden: Titel und Namen der Ereignisse, Dauer, Kanalpunkte je Zusatzstimme (keine Personendaten). Empfang: Stimmen je Option; raidender Kanal (ID, Login, Name) und Zuschauerzahl. Der Name des raidenden Kanals und der beitretenden Plaudernden (ohne `!privat`, die liefert der Server nicht) erscheinen im Spiel als Raider. Nur im Arbeitsspeicher; RICS selbst merkt sich die Raider-Namen im Spielstand |
| Stream-Kartei, Vorschau-Datei (Vorarbeit) | Personalakten und Kolonie-Statistik vorab ansehen | Nur auf Wunsch (Einstellung, Vorgabe aus) im RimWorld-Konfigurationsordner: Namen und Spieldaten der Kolonisten, ob eine Figur einem Zuschauer gehört (ohne welchem), keine Twitch-Daten |
| Stream-Kartei, an den Server (Spec `kartei.md`) | öffentliche Website `BombingFritz/StreamKartei` | Nur auf Wunsch (Einstellung, Vorgabe aus): wie die Vorschau, dazu je verknüpfter Figur die Twitch-ID nur lokal an den Server (zum Ausblenden bei `!privat`; der Server entfernt sie vor dem Veröffentlichen). Der Server veröffentlicht den Stand im Repository `StreamKartei`, Zweig `data` |
| Karma | Zuschauer-Karma in RICS ändern, Karma der Kolonie führen | Zuschauer-Karma liegt wie bisher in RICS (`viewers.json`); das Kolonie-Karma ist eine Zahl im Spielstand ohne Personendaten. Der Brief „Karma“ nennt den Käufer eines neuen Kolonisten mit dessen Karma-Stufe |
| Killer-Kaninchen (im Spiel) | kaufbarer Angriff, Beitritt mit `!joinraid` | Namen von Käufer und Beitretenden (ohne `!privat`, deren Befehle ignoriert die Mod) erscheinen im Spiel als Namen der Kaninchen und im Brief; nur im Spielstand. Seit 27.12.2026 nennt der Bot über den Server den Käufer in der Einladung im Chat (abschaltbar) |
| Dulli-Trupp und Gruß (im Spiel) | kaufbarer kleiner Angriff, Gruß an einen Kolonisten | Dulli-Trupp: Namen von Käufer und Beitretenden im Brief und an den Angreifern (ohne `!privat`, die nehmen nicht teil); seit 24.12.2026 schreibt der Bot über den Server in den Chat, wer den Trupp anführt und wer mit Beute entkam (abschaltbar), und schreibt die Belohnung in RICS gut; Twitch-ID dafür nur im Arbeitsspeicher, solange der Trupp da ist. Gruß: Name des Absenders im Gedanken des Kolonisten (im Spielstand) und in der Einblendung; im Log ohne Namen |
| Kriegsschrei (im Spiel) | Figur des Käufers schreit | Twitch-ID und Zeitpunkt des letzten Kaufs nur im Arbeitsspeicher (Wartezeit); Sprechblase und Log ohne Namen; wer `!privat` ist, nimmt nicht teil |
| Entführung und Lösegeld (im Spiel) | Lösegeld für entführte Kolonisten im Chat sammeln | Name des Kolonisten im Brief und im Namen „Der entführte …“; Beiträge je Zuschauer (ID, Login, Pfennig) nur im Arbeitsspeicher bis zur Rückzahlung; im Log ohne Namen |
| Log (`Player.log`) im Normalbetrieb | Verbindungsstatus, Fehler | keine Namen und kein Chattext von der Mod; `!privat`-Umschalten nur als Anzahl |
| RICS-Dateien (von RICS selbst) | Zuschauer, Coins, Karma, Kolonisten | wie bisher in RICS; Zuschauer mit `!privat` werden nicht eingetragen |
| Mod-Einstellungen | Brücke an/aus, Server-Adresse, Kategorieprüfung, Testmodus, Preisfaktor, Lootbox- und Wettbonus-Schalter, IDs der belohnten Wetten (höchstens 50), zuletzt gesehener Live-Zeitpunkt; später Werte für Inflation, Raid, Abstimmungen | Twitch-User-IDs (ohne Namen) aller, die sich im laufenden Stream angestellt haben (`!joinqueue`, einmal je Stream), und Anzahl der Spam-Verwarnungen je ID; beides geleert 30 min nach Streamende |
| RICS-Zuschauerliste (`viewers.json`, von RICS) | Plaudernde Zuschauer ohne Befehl legt RICS über die Mod an, damit sie Coins bekommen | Login, Twitch-User-ID, Coins, Karma (wie RICS es auch mit eigener Twitch-Verbindung täte) |
| Log (`Player.log`) im Testmodus | Kontrolle der Antworten | RICS-Antworten, oft mit Zuschauernamen; nur lokal |
| Spielstand | Kolonisten tragen Zuschauernamen (RICS) | ohne `!privat`-Zuschauer: Schaltet jemand `!privat` später ein, heißt die Figur „Schlaumeier“; die Mod merkt sich dazu nur Kennung der Figur und neuen Namen. Die Zuordnung zur Twitch-ID führt weiter RICS |

Keine Telemetrie, keine KI- oder Cloud-Dienste, keine Verbindung zu Twitch.
