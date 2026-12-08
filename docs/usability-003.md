# Usability-Test der Web-UI (Spec 003, Task 2.2)

Ziel: Prüfen, ob die fünf Aufgaben der Persona mit der neu gestalteten Web-UI ohne Hilfe lösbar sind (Qualitätsziel «Erste Bedienung», `specs/003-gestaltung/spec.md`, Abschnitt 5), und vergleichen mit dem Durchgang von Spec 002 (`docs/usability-002.md`). Methode nach `specs/003-gestaltung/plan.md`, Abschnitt 7.

## Aufbau

| | |
|---|---|
| Datum | 2026-12-08 |
| Testperson | Claude als Andrea, auf Entscheid von Sandro (Entscheidungsprotokoll in `specs/003-gestaltung/plan.md`); kein Mensch |
| Durchführung | Chromium mit 1280 × 900 Pixeln, bedient Schritt für Schritt nach dem, was der Bildschirm zeigt (Bildschirmfotos) und was ein Screenreader vorliest (Barrierefreiheitsbaum); Zeiten und Kosten aus `run.json` und `run-report.json` |
| Umgebung | Web-UI lokal (`dotnet run --project src/Weibel.Web`) unter `http://127.0.0.1:18080`, Backend `claude-code` (Abo), echte Server Parlament-RAG und Perron |
| Budget | `WEIBEL_BUDGET_MAX_COST_USD=2.50` nur für diese Sitzung (sonst 1.50), damit die Ablehnungsrunde nicht am Kostenlimit scheitert |
| Datenordner | `data/usability-003/` (leere Übersicht zu Beginn) |

## Für die Testperson

### Szenario

Du bist Andrea, 34, und arbeitest bei einem regionalen Verkehrsverband. Am Dienstag, 15. Dezember 2026, hast du um 10:00 einen Termin im Bundeshaus in Bern. Es geht um den Ausbau der Bahninfrastruktur. Du fährst in Thun los.

Ein Kollege hat dir Weibel empfohlen: Es bereitet Termine im Bundeshaus vor. Die Adresse ist `http://127.0.0.1:18080`. Mehr weisst du nicht.

Denk bitte laut: Sag, was du suchst, was du erwartest und was dich überrascht.

### Aufgaben

1. **Vorbereiten lassen.** Lass Weibel deinen Termin vorbereiten.
2. **Bedenken verstehen.** Weibel hat am Ergebnis selbst etwas bemängelt. Finde heraus, was, und erkläre in eigenen Worten, was das Problem ist.
3. **Änderung verlangen.** Der bemängelte Punkt soll korrigiert oder gestrichen werden. Sag das Weibel.
4. **Herausgeben.** Die überarbeitete Fassung passt dir. Sorge dafür, dass Weibel sie herausgibt.
5. **In den Kalender.** Hol dir die Anreise in deinen Kalender.

## Für den Beobachter

- Vor dem Start: Szenario vorlesen oder zu lesen geben, nichts über die Oberfläche erklären.
- Nicht helfen, auch nicht mit Gesten. Fragt die Testperson, zurückfragen: «Was würdest du jetzt tun?»
- Kommt sie nach etwa 3 Minuten nicht weiter, darf geholfen werden; die Aufgabe zählt dann als «mit Hilfe gelöst».
- Pro Aufgabe die Zeit messen: vom Ende des Vorlesens bis die Testperson sagt «fertig» oder das Ziel erreicht ist. Wartezeit auf Weibel mitzählen, aber separat notieren.
- Stolpersteine wörtlich notieren: Wo zögert sie, was liest sie falsch, was sucht sie vergeblich?
- Nach jeder Aufgabe fragen: «Wie leicht war das, von 1 (sehr schwer) bis 7 (sehr leicht)?» (Single Ease Question).

Erfolgskriterien:

| Aufgabe | gelöst, wenn |
|---|---|
| 1 | Ein Briefing ist in Arbeit, mit Thun, 15.12.2026, 10:00 und einem passenden Thema; Fehlermeldungen unterwegs sind erlaubt, wenn sie ohne Hilfe behoben werden. |
| 2 | Die Testperson zeigt auf den markierten Satz oder das Prüfergebnis und erklärt den Mangel sinngemäss richtig. |
| 3 | Eine Ablehnung mit einem Kommentar zum bemängelten Punkt ist abgeschickt. |
| 4 | Das Briefing steht auf «freigegeben». |
| 5 | Die Kalenderdatei ist heruntergeladen und im Kalender geöffnet (Import kann danach wieder gelöscht werden). |

Gibt es im Briefing keinen offenen Mangel, lautet Aufgabe 2 «Finde heraus, was Weibel selbst am Ergebnis geprüft hat, und erkläre, was das Ergebnis der Prüfung bedeutet», und Aufgabe 3 verlangt eine Änderung nach eigener Wahl. Das wird im Protokoll vermerkt.

## Protokoll

Briefing `20261208-221834-6a41`: 1.03 USD (geschätzt, Abo), 12 LLM-Aufrufe, 2:35 Maschinenzeit, 1 Ablehnung.

Weibel hatte selbst etwas bemängelt: Ein Satz zur Vernehmlassung von «Verkehr '45» wurde entfernt. Darum galten die Aufgaben 2 und 3 im ursprünglichen Wortlaut, ohne Ersatzaufgabe.

Die Zeiten sind Zeiten der Bedienung durch Claude, nicht die eines Menschen, und nur als Grössenordnung brauchbar. Die Leichtigkeit (Single Ease Question) ist nicht erhoben: Sie ist ein Urteil eines Menschen.

| Aufgabe | gelöst | Hilfe | Zeit | davon Warten | Spec 002 | Stolpersteine |
|---|---|---|---|---|---|---|
| 1 Vorbereiten lassen | ja | nein | 1:55 | 1:31 | ja, 1:44 | Keine. Drei nummerierte Schritte, «Erkannt: Thema» beim Tippen, rechts alles «bereit»; der Hinweis «Das dauert meist wenige Minuten. Du kannst die Seite verlassen» beantwortet die Frage nach dem Warten. Im Kopf steht «Seit 0:09» ohne Bezug (U6). |
| 2 Bedenken verstehen | ja | nein | 0:36 | – | ja, 0:25 (Ersatzaufgabe) | Die Hinweisbox sagt «1 Satz ohne Beleg wurde entfernt» und «Die Prüfung der Belege ist nicht bestanden», aber nicht welcher Satz; er steht im Prüfvermerk, dem zugeklappten siebten Abschnitt (U1). Der Grund war nicht ein fehlender Beleg, sondern die Form («mehrere Sätze in einem Eintrag»); Andrea hat daraus geschlossen, es gebe keine Quelle. Unklar bleibt, ob nach dem Entfernen alles in Ordnung ist. Der Prüfvermerk spricht von «deterministischen Mängeln» und «Revisionsrunden» (U2). |
| 3 Änderung verlangen | ja | nein | 1:13 | 1:04 | ja, 0:38 | «Ablehnen mit Kommentar» sofort gefunden, «Was soll Weibel ändern?» ist klar. Kommentar: gestrichenen Punkt belegt aufnehmen oder weglassen, BIF und AS ausschreiben. Während der Überarbeitung steht im Ablauf «Deine Freigabe» mit grünem Haken als erledigt, unter dem noch ausstehenden «Belege prüfen» (U3). Die neue Fassung zeigt den Kommentar darüber, die Prüfung ist grün, die Abkürzungen sind ausgeschrieben. |
| 4 Herausgeben | ja | nein | 0:09 | – | ja, 0:18 | Ohne offenen Mangel keine Rückfrage, Ergebnis sofort. Oben «Dauer 2:34», in der Zusammenfassung «2:35» (U4). «Überarbeitungen 4», obwohl Andrea eine verlangt und gesehen hat (U5). |
| 5 In den Kalender | ja (Datei) | nein | 0:05 | – | ja (Datei), 0:10 | «Kalenderdatei herunterladen» ist die Hauptaktion, mit Hinweis für Outlook, Apple und Google darunter. Die Datei enthält Anreise (Thun 09:04, an 09:35) und Termin (10:00–11:00), beide in `Europe/Zurich`. Import nicht durchgeführt (Claude hat keinen Kalender). |

## Befunde

| Nr. | Befund | Gewicht | Massnahme |
|---|---|---|---|
| U1 | Die Hinweisbox nennt jeden entfernten Satz «ohne Beleg», auch wenn er aus einem anderen Grund entfernt wurde, und sagt nicht, wo er steht; dazu «Prüfung nicht bestanden», ohne dass klar ist, ob das Briefing nun in Ordnung ist. | störend | behoben: «1 Satz wurde entfernt, weil Weibel ihn nicht prüfen konnte. Welcher und warum, steht im Prüfvermerk (aufgeklappt).»; der Prüfvermerk ist dann zu Beginn offen; «nicht bestanden» steht nur noch, wenn keine Entfernung es erklärt |
| U2 | Der Prüfvermerk im Briefing spricht Entwicklersprache: «deterministische Mängel», «Revisionsrunden», «mehrere Sätze in einem Eintrag», «Prüfer». | störend | nicht in dieser Iteration: Der Prüfvermerk ist Teil von `briefing.md` und kommt aus dem Workflow, den Spec 003 nicht ändert (AK-5.3); unter «Offene Fragen» in `spec.md` |
| U3 | Nach einer Ablehnung steht «Deine Freigabe» im Ablauf als erledigt, obwohl die Entscheidung wieder kommt. | kosmetisch | behoben: Während der Überarbeitung steht der Schritt als ausstehend |
| U4 | Kopf und Zusammenfassung runden die Dauer verschieden (2:34 und 2:35). | kosmetisch | behoben: Der Kopf rundet wie die Zusammenfassung |
| U5 | «Überarbeitungen 4» meint die automatischen Runden der Prüfung, nicht die verlangten Überarbeitungen. | kosmetisch | behoben: Bezeichnung «Nach Prüfung überarbeitet» |
| U6 | «Seit 0:09» im Kopf eines Briefings in Arbeit ist knapp, aber im Zusammenhang verständlich. | kosmetisch | keine Änderung |

Gewicht: **blockierend** (Aufgabe ohne Hilfe nicht lösbar), **störend** (gelöst, aber mit Umweg oder Unsicherheit), **kosmetisch**.

## Ergebnis

Alle fünf Aufgaben wurden ohne Hilfe gelöst, wie in Spec 002; keine Aufgabe war blockiert. Gegenüber Spec 002 sind die damaligen Befunde zu Sprache, Prüfergebnis und Warten nicht mehr aufgetreten: Die Oberfläche kommt ohne Fachbegriffe aus, das Prüfergebnis steht über dem Briefing, und der Kommentar zur Ablehnung steht über der neuen Fassung. Neu aufgefallen ist vor allem, wie ein entfernter Satz erklärt wird (U1); das ist behoben. Die Sprache des Prüfvermerks (U2) steht unter «Offene Fragen».

Einschränkung: Claude kennt Projekt und Oberfläche und ist kein Mensch. Das Qualitätsziel «Erste Bedienung» (`spec.md`, Abschnitt 5) ist damit wie in Spec 002 nur durch einen Durchgang aus Sicht der Persona belegt, nicht durch eine Person ohne Projektkenntnis. Ein solcher Test bleibt offen («Offene Fragen» in `spec.md`).
