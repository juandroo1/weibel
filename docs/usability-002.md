# Usability-Test der Web-UI (Spec 002, Task 2.2)

Ziel: Prüfen, ob eine Person die fünf Aufgaben der Persona ohne Hilfe löst (Qualitätsziel «Erste Bedienung», `specs/002-web-ui/spec.md`, Abschnitt 5). Methode nach `specs/002-web-ui/plan.md`, Abschnitt 8.

## Aufbau

| | |
|---|---|
| Datum | 2026-12-07 |
| Testperson | Claude als Andrea, auf Wunsch von Sandro (Entscheidungsprotokoll in `specs/002-web-ui/plan.md`); kein Mensch, keine zweite Person |
| Durchführung | Chromium mit 1280 × 900 Pixeln, bedient Schritt für Schritt nach dem, was der Bildschirm zeigt (Bildschirmfotos) und was ein Screenreader vorliest (Barrierefreiheitsbaum); Zeiten und Kosten aus `run.json` und `run-report.json` |
| Umgebung | Web-UI lokal (`dotnet run --project src/Weibel.Web`) unter `http://127.0.0.1:18080`, Backend `claude-code` (Abo), echte Server Parlament-RAG und Perron |
| Budget | `WEIBEL_BUDGET_MAX_COST_USD=2.50` nur für diese Sitzung (sonst 1.50), damit die Ablehnungsrunde nicht am Budget scheitert |
| Datenordner | `data/usability-002/` (leere Läufe-Liste zu Beginn) |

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
- Pro Aufgabe die Zeit messen: vom Ende des Vorlesens bis die Testperson sagt «fertig» oder das Ziel erreicht ist. Wartezeit auf Weibel (Fortschritt) mitzählen, aber separat notieren, falls auffällig.
- Stolpersteine wörtlich notieren: Wo zögert sie, was liest sie falsch, was sucht sie vergeblich?
- Nach jeder Aufgabe fragen: «Wie leicht war das, von 1 (sehr schwer) bis 7 (sehr leicht)?» (Single Ease Question).

Erfolgskriterien:

| Aufgabe | gelöst, wenn |
|---|---|
| 1 | Ein Lauf ist gestartet, mit Thun, 15.12.2026, 10:00 und einem passenden Thema; Fehlermeldungen unterwegs sind erlaubt, wenn sie ohne Hilfe behoben werden. |
| 2 | Die Testperson zeigt auf den markierten Satz oder den Prüfvermerk und erklärt den Mangel sinngemäss richtig. |
| 3 | Eine Ablehnung mit einem Kommentar zum bemängelten Punkt ist abgeschickt. |
| 4 | Der Lauf steht auf «freigegeben». |
| 5 | `anreise.ics` ist heruntergeladen und im Kalender geöffnet (Import kann danach wieder gelöscht werden). |

Gibt es im Lauf keinen offenen Mangel, lautet Aufgabe 2 «Finde heraus, was Weibel selbst am Ergebnis geprüft hat, und erkläre, was das Ergebnis der Prüfung bedeutet», und Aufgabe 3 verlangt eine Änderung nach eigener Wahl. Das wird im Protokoll vermerkt.

## Protokoll

Lauf `20261207-173216-2e8d`: 0.81 USD (geschätzt, Abo), 10 LLM-Aufrufe, 1:55 Maschinenzeit, 1 Revisionsrunde, 1 Ablehnung.

Der Prüf-Agent fand keinen Mangel. Darum galt die Ersatzaufgabe 2 («Finde heraus, was Weibel selbst am Ergebnis geprüft hat, und erkläre, was das Ergebnis der Prüfung bedeutet»), und Aufgabe 3 verlangte eine Änderung nach eigener Wahl.

Die Zeiten sind Zeiten der Bedienung durch Claude, nicht die eines Menschen, und nur als Grössenordnung brauchbar. Die Leichtigkeit (Single Ease Question) ist nicht erhoben: Sie ist ein Urteil eines Menschen.

| Aufgabe | gelöst | Hilfe | Zeit | davon Warten | Leichtigkeit (1–7) | Stolpersteine |
|---|---|---|---|---|---|---|
| 1 Vorbereiten lassen | ja | nein | 1:44 | 1:27 | – | Datum vorbelegt mit morgen, musste geändert werden (erwartet). Fachbegriffe ohne Erklärung: «Lauf», «Parlament-RAG», «3 Tools», «LLM-Aufrufe», «Claude-Code-CLI», «Prüf-Agent», «Bereinigung», «Trace im Aspire Dashboard» (B4). Kein Hinweis, wie lange das Warten dauert (B5). Rahmen um die Überschrift sieht aus wie ein markiertes Feld (B6). |
| 2 Bedenken verstehen (Ersatz) | ja | nein | 0:25 | – | – | Über dem Briefing steht nichts zum Prüfergebnis; der «Prüfvermerk» steht am Ende, nach etwa zwei Bildschirmhöhen (B1). Mit dem Prüfvermerk ist das Ergebnis erklärbar: jeder Satz belegt, Quellen in diesem Lauf abgerufen, keine Mängel. Unklar bleibt, was bei «Autor (Überarbeitung 1)» überarbeitet wurde. |
| 3 Änderung verlangen (Ersatz) | ja | nein | 0:38 | 0:28 | – | «Ablehnen mit Kommentar» sofort gefunden, Kommentar bekommt den Fokus, «Was soll er ändern?» ist klar. Kommentar: Abkürzungen BIF, AS 2035, AK35, EP 27 ausschreiben. Die neue Fassung zeigt weder den Kommentar noch, was sich geändert hat; zum Prüfen muss das ganze Briefing nochmals gelesen werden (B2). Ergebnis: AS 2025, AS 2035, EP 27, BAV ausgeschrieben, AK35 nur halb (B8). |
| 4 Herausgeben | ja | nein | 0:18 | 0:05 | – | Ohne Mangel keine Rückfrage, Ergebnis sofort. Zwei verschiedene «Dauer» auf derselben Seite: oben 0:00, im Ergebnis 1:55 (B3). |
| 5 In den Kalender | ja (Datei) | nein | 0:10 | – | – | «Kalenderdatei (anreise.ics)» unter «Herunterladen» sofort gefunden, Seite bleibt stehen. Die Datei enthält Anreise (Thun 09:04, Ankunft Bundeshaus 09:35) und Termin (10:00–11:00), beide in `Europe/Zurich`. Import in einen Kalender nicht durchgeführt (Claude hat keinen). Kein Hinweis, was mit der Datei zu tun ist (B7). |

## Befunde

| Nr. | Befund | Gewicht | Massnahme |
|---|---|---|---|
| B1 | Ohne Mangel steht über dem Briefing nichts zum Prüfergebnis, nur im Prüfvermerk am Ende. | störend | behoben: kurzer Hinweis «Geprüft» über dem Briefing mit Verweis auf den Prüfvermerk |
| B2 | Nach einer Ablehnung zeigt die neue Fassung den eigenen Kommentar nicht mehr. | störend | behoben: «Dein Kommentar zur Ablehnung n» über der neuen Fassung; was sich geändert hat (Vergleich der Fassungen) steht unter «Offene Fragen» in `spec.md` |
| B3 | Oben «Dauer» der letzten Fortsetzung (0:00), im Ergebnis die Dauer des ganzen Laufs (1:55). | störend | behoben: Ist der Lauf nicht am Arbeiten, zeigt auch die Kopfzeile die Maschinenzeit des ganzen Laufs |
| B4 | Fachbegriffe ohne Erklärung (Lauf, Tools, LLM, CLI, Prüf-Agent, Bereinigung, Trace). | störend | nicht in dieser Iteration: Sprache der Oberfläche für Nicht-Entwickler unter «Offene Fragen» in `spec.md` |
| B5 | Kein Hinweis, wie lange ein Lauf dauert und ob man die Seite verlassen darf. | kosmetisch | behoben: Hinweis während des Laufs |
| B6 | Nach dem Laden hat die Überschrift einen Fokusrahmen und sieht aus wie ein markiertes Feld. | kosmetisch | behoben: kein Rahmen bei programmatischem Fokus auf Überschriften (Tab-Fokus unverändert sichtbar) |
| B7 | Kein Hinweis, wie die Kalenderdatei in den Kalender kommt. | kosmetisch | behoben: Satz unter «Herunterladen» |
| B8 | AK35 nach der Ablehnung nur halb ausgeschrieben. | kosmetisch | keine Änderung an der Web-UI; Qualität des Autors, kein Befund zur Bedienung |

Gewicht: **blockierend** (Aufgabe ohne Hilfe nicht lösbar), **störend** (gelöst, aber mit Umweg oder Unsicherheit), **kosmetisch**.

## Ergebnis

Alle fünf Aufgaben wurden ohne Hilfe gelöst; keine Aufgabe war blockiert. Die Befunde betreffen Orientierung und Sprache, nicht die Bedienung selbst. B1, B2, B3, B5, B6 und B7 sind in einer Iteration behoben, B4 steht unter «Offene Fragen».

Einschränkung: Claude kennt Projekt und Oberfläche und ist kein Mensch. Das Qualitätsziel «Erste Bedienung» (spec.md, Abschnitt 5) ist damit nur durch einen Durchgang aus Sicht der Persona belegt, nicht durch einen Test mit einer Person ohne Projektkenntnis. Ein solcher Test bleibt offen («Offene Fragen» in `spec.md`).
