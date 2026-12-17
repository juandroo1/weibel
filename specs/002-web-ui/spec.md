# Spec 002 – Weibel Web-UI

Status: Entwurf · Version 0.1

Baut auf Spec 001 auf (`specs/001-weibel/`). Agenten, Workflow, Faktencheck, Freigabe, Budget und Ausgaben bleiben, wie sie dort beschrieben sind. Diese Spec ergänzt eine Bedienoberfläche im Browser. Spec 001 hatte die Web-UI als Nicht-Ziel gestrichen und unter «Offene Fragen» notiert (Blazor, Läufe und Freigaben, Link zum Trace).

## 1. Problem

Weibel lässt sich heute nur im Terminal bedienen: `weibel brief` mit fünf Optionen, die Freigabe als Markdown im Terminal, Läufe über `weibel runs` und `weibel resume <run-id>`. Das funktioniert für Entwickler. Für die Zielgruppe aus Spec 001 (Andrea, die sich in zehn Minuten auf eine Anhörung vorbereiten will) ist es zu umständlich:

- Die Anfrage braucht die genaue Syntax der Optionen, und Fehler zeigen sich erst nach dem Absenden.
- Während der ein bis zwei Minuten Laufzeit sieht man nicht, was passiert.
- Das Briefing ist im Terminal schwer lesbar: lange Zeilen, Quellen als nackte URLs, offene Mängel des Prüf-Agents gehen im Prüfvermerk am Schluss unter.
- Für die Freigabe später muss man die `run-id` kennen.
- `briefing.md` und `anreise.ics` liegen in einem Ordner oder im Docker-Volume und müssen von Hand geholt werden.

## 2. Ziel

Eine Web-UI, mit der eine Person ohne Kenntnis des CLI einen Lauf startet, seinen Fortschritt verfolgt, das Briefing liest, es freigibt oder mit Kommentar ablehnt und die Ergebnisse herunterlädt.

Die Web-UI ist eine zweite Bedienoberfläche neben dem CLI, kein Ersatz. Beide nutzen dieselben Läufe: Ein im CLI gestarteter Lauf lässt sich im Browser freigeben und umgekehrt.

Nebenziel: Das Projekt zeigt Human-in-the-Loop mit einer echten Oberfläche: lange laufende Agenten-Workflows im Hintergrund, Fortschritt live, Freigabe nach Checkpoint.

## 3. Zielgruppe

- In der ersten Version eine Person auf dem eigenen Rechner (Sandro), lokal, ohne Login.
- Gestaltet für die Persona aus Spec 001: Andrea, 34, Verkehrsverband, keine Entwicklerin. Sie soll die Web-UI ohne Anleitung bedienen können.

## 4. User Stories und Akzeptanzkriterien

### US-1 Lauf starten
Als Nutzerin will ich einen Lauf über ein Formular starten, ohne Befehle zu kennen.

- AK-1.1: Das Formular hat die Felder aus AK-1.1 von Spec 001: Datum, Uhrzeit, Startort, Thema oder Geschäftsnummer; aufklappbar die optionalen Felder Zielhaltestelle (Standard «Bern»), Sprache des Briefings (`de` | `fr`, Standard `de`) und Puffer (Standard 30 Minuten). Datum und Uhrzeit haben passende Eingabefelder, die Uhrzeit gilt in Europe/Zurich, und das steht beim Feld.
- AK-1.2: Die Eingaben werden mit derselben Prüfung wie im CLI geprüft (Intake, AK-1.2 von Spec 001), mit denselben Regeln und Meldungen. Jede Meldung steht beim betroffenen Feld. Solange eine Eingabe ungültig ist, startet kein Lauf und es gibt keinen LLM-Aufruf.
- AK-1.3: Vor dem Start zeigt das Formular das Budget pro Lauf (Kosten und LLM-Aufrufe) und das LLM-Backend. Beim Abo-Backend steht dabei, dass die Kosten geschätzt sind.
- AK-1.4: Ist ein MCP-Server nicht erreichbar, sagt das Formular es vor dem Start, mit denselben Folgen wie im CLI (AK-8.3 von Spec 001): ohne Parlament-RAG nur Anreise, ohne Perron ohne Anreise, ohne beide kein Lauf.
- AK-1.5: Läuft schon die erlaubte Zahl von Läufen (Standard 1), lässt sich kein weiterer starten. Das Formular sagt, welcher Lauf noch läuft, mit Link darauf.

### US-2 Fortschritt verfolgen
Als Nutzerin will ich sehen, was der Lauf gerade tut, damit ich weiss, dass er arbeitet und wie lange es noch dauert.

- AK-2.1: Nach dem Start zeigt die Seite des Laufs die Schritte mit ihrem Zustand (wartet, läuft, fertig, entfallen, Fehler): Recherche und Reise (parallel), Autor, Faktencheck mit Runde und Prüf-Agent, Bereinigung, Freigabe, Ausgabe. Der Zustand aktualisiert sich ohne Neuladen.
- AK-2.2: Die Seite zeigt laufend die bisherigen Kosten, die Zahl der LLM-Aufrufe im Verhältnis zum Budget und die verstrichene Zeit.
- AK-2.3: Der Lauf arbeitet auf dem Server weiter, auch wenn das Browserfenster geschlossen wird. Wer die Seite wieder öffnet, sieht den aktuellen Stand.
- AK-2.4: Ein laufender Lauf lässt sich abbrechen, nach einer Rückfrage. Er endet mit dem neuen Status «abgebrochen», ohne Ausgabe. Der Checkpoint bleibt zur Analyse erhalten, ein Fortsetzen ist nicht vorgesehen. `weibel runs` zeigt den Status ebenfalls.
- AK-2.5: Endet ein Lauf mit Fehler, wegen des Budgets oder wegen Abbruch, zeigt die Seite die Meldung in Klartext und den Link zum Trace.

### US-3 Freigabe im Browser
Als Nutzerin will ich das Briefing gut lesbar prüfen und dann freigeben oder mit Kommentar zurückgeben.

- AK-3.1: Wartet ein Lauf auf Freigabe, zeigt seine Seite Briefing, Anreise und Prüfvermerk als formatierten Text: Überschriften, Absätze, Listen, Quellenverweise [n] als Links auf den Eintrag in der Quellenliste, Quellen-URLs als Links, die sich in einem neuen Tab öffnen.
- AK-3.2: Hat der Prüf-Agent Mängel offen gelassen oder hat die Bereinigung Sätze entfernt, steht ein deutlicher Hinweis über dem Briefing. Er nennt die Zahl der offenen Mängel und der entfernten Sätze. Sätze mit offenem Mangel sind im Text markiert, und der Mangel steht beim Satz.
- AK-3.3: Möglich sind «Freigeben», «Ablehnen mit Kommentar» (Kommentar ist Pflicht) und «Später entscheiden». Die Seite zeigt, wie viele Ablehnungen bisher erfolgt sind und wie viele höchstens möglich sind. Die Regeln von AK-6.2 von Spec 001 gelten unverändert.
- AK-3.4: Hat die Fassung offene Mängel, verlangt «Freigeben» eine Bestätigung, die die Zahl der offenen Mängel nennt.
- AK-3.5: Nach einer Ablehnung zeigt die Seite wieder den Fortschritt (Autor, Faktencheck), danach die neue Fassung zur Freigabe.
- AK-3.6: Ein Lauf, der im CLI gestartet wurde und auf Freigabe wartet, lässt sich im Browser freigeben, und ein im Browser gestarteter Lauf mit `weibel resume`. Ein Lauf wird nie von zwei Stellen gleichzeitig fortgesetzt; der zweite Versuch erhält eine klare Meldung.
- AK-3.7: Inhalte des Briefings werden nie als HTML oder Skript ausgeführt. Sie stammen aus Tool-Ergebnissen und von einem LLM und gelten als nicht vertrauenswürdig (Leitplanke «Tool-Ergebnisse sind Daten»). Links sind nur mit `http` und `https` erlaubt.

### US-4 Läufe und Ergebnisse
Als Nutzerin will ich meine Läufe wiederfinden und die Ergebnisse holen.

- AK-4.1: Eine Liste zeigt alle Läufe des Datenordners, neueste zuerst, mit Status, Termin, Thema, Kosten und letzter Änderung, auch die im CLI gestarteten. Sie lässt sich nach Status filtern. Läufe, die auf Freigabe warten, sind hervorgehoben.
- AK-4.2: Die Seite eines freigegebenen Laufs zeigt das Briefing wie in AK-3.1 und bietet `briefing.md`, `anreise.ics` und `run-report.json` zum Herunterladen an.
- AK-4.3: Jeder Lauf hat einen Link zu seinem Trace im Aspire Dashboard, für jede Trace-ID des Laufs.
- AK-4.4: Heruntergeladen werden können nur diese drei Dateien eines Laufs, und nur nach der Freigabe (AK-7.2 von Spec 001). Andere Pfade sind nicht erreichbar.

### US-5 Betrieb und Sicherheit
- AK-5.1: Die Web-UI lauscht ausserhalb eines Containers nur auf `127.0.0.1`. Ist eine andere Adresse konfiguriert, startet sie nicht und meldet den Grund. Im Container lauscht sie im Container-Netz, der Port wird auf dem Host nur an `127.0.0.1` gebunden.
- AK-5.2: Lokal läuft die Web-UI mit `dotnet run` und dem Abo-Backend (`claude-code`), wie das CLI in der Entwicklung. Im Docker-Image läuft sie gegen die Mock-MCP-Server und mit dem Backend `api` nur für Demos von Sandro (Rückfrage wie in `CLAUDE.md`).
- AK-5.3: Budget, Allowlists, Faktencheck, Freigabe und Ausgabe verhalten sich wie im CLI. Insbesondere entsteht ohne Freigabe keine Ausgabedatei (Test wie bei AK-7.2 von Spec 001).
- AK-5.4: Formulare sind gegen Cross-Site Request Forgery geschützt. Logs enthalten keine vollständigen Prompts und keine Briefing-Texte.
- AK-5.5: Ein Health-Endpunkt meldet, ob die Web-UI läuft und ob die MCP-Server erreichbar sind (ohne Modellaufruf).

### US-6 Observability
- AK-6.1: Start, Abbruch und Freigabe aus der Web-UI erscheinen als Spans im Aspire Dashboard, im selben Trace wie die Schritte des Laufs (wie `weibel.brief` und `weibel.resume`).
- AK-6.2: `run-report.json` vermerkt, ob ein Lauf im CLI oder in der Web-UI gestartet wurde und wo jede Freigabe erfolgte.

### US-7 Bedienbarkeit
- AK-7.1: Die Oberfläche ist auf Deutsch. Datum und Zeit erscheinen als `TT.MM.JJJJ HH:MM` in Europe/Zurich.
- AK-7.2: Alle Funktionen sind mit der Tastatur bedienbar, alle Felder und Schaltflächen haben zugängliche Namen, Statusänderungen werden Screenreadern angesagt. Eine automatische Prüfung (axe) findet auf den Seiten «Neuer Lauf», «Lauf» und «Läufe» keine Verstösse der Stufen «serious» und «critical» gegen WCAG 2.2 A und AA.
- AK-7.3: Die Seiten sind ab einer Breite von 360 Pixeln ohne waagrechtes Scrollen lesbar (Briefing und Freigabe auch auf dem Tablet).
- AK-7.4: Leere Zustände und Fehler erklären, was zu tun ist (z. B. «Noch keine Läufe. Starte den ersten Lauf.»).

## 5. Qualitätsziele

| Metrik | Beschreibung | Ziel |
|---|---|---|
| Freigabe-Respekt | Keine Ausgabe ohne Freigabe, auch über die Web-UI | 1.00 (Test) |
| Sichere Darstellung | Präparierte Inhalte (HTML, Skript, `javascript:`-Links) im Briefing werden nicht ausgeführt | 1.00 (Test mit Injection-Fixture) |
| Barrierefreiheit | Verstösse «serious» und «critical» laut axe auf den drei Hauptseiten | 0 |
| Erste Bedienung | Aufgaben aus dem Usability-Test (Lauf starten, Mangel finden, ablehnen, freigeben, `anreise.ics` holen) ohne Hilfe gelöst | alle 5, dokumentiert |
| Reaktionszeit | Seitenwechsel und Aktualisierung des Fortschritts lokal | unter 1 Sekunde |

Die Qualität der Briefings misst weiterhin Spec 001 mit den Evals. Die Web-UI ändert keine Agenten und keine Instruktionen; ein Eval-Lauf ist nur nötig, wenn ein Task das doch tut.

## 6. Nicht-Ziele

- Kein Login, keine mehreren Personen, kein Hosting im Internet. Vorkehrung: siehe Abschnitt 7 und `plan.md`, Abschnitt 9.
- Keine Bearbeitung des Briefings im Browser. Änderungen gehen wie im CLI über «Ablehnen mit Kommentar» an den Autor.
- Keine Anzeige der Eval-Ergebnisse. Die Reports bleiben Markdown-Dateien in `evals/results/`.
- Keine Wahl der Variante (`workflow`, `workflow-no-reviewer`, `single-agent`) in der Web-UI. Wie das CLI startet sie immer `workflow`.
- Keine französische Oberfläche. Das Briefing selbst kann Französisch sein (AK-1.1).
- Keine Benachrichtigungen (E-Mail, Push) und keine automatische Versendung.
- Keine Änderung an Agenten, Instruktionen, Faktencheck oder Budgetregeln.
- Keine eigene Darstellung der Traces. Der Link führt ins Aspire Dashboard.

## 7. Offene Fragen

- Hosting für mehrere Personen: Login (z. B. OpenID Connect), Läufe pro Person, Budget pro Person und Tag, Backend `api` mit Schlüssel nur auf dem Server, Datenschutz und Aufbewahrung der Läufe, Schutz vor Missbrauch (Rate-Limit). Als eigene Spec, wenn es so weit ist. → Konten, eigener API-Schlüssel und Modellwahl: Spec 004 (`specs/004-konten/`); Betrieb im Internet bleibt offen.
- Vorschläge für Startort und Zielhaltestelle beim Tippen über `find_stops` von Perron (ohne LLM)?
- Vorschläge für Geschäftsnummern oder Titel über Parlament-RAG?
- Briefing als PDF herunterladen?
- Läufe löschen oder archivieren?
- Benachrichtigung im Browser, wenn ein Lauf auf Freigabe wartet?
- Vergleich zweier Fassungen nach einer Ablehnung (was hat der Autor geändert)?
- Sprache der Oberfläche für Nicht-Entwickler (aufgenommen in Spec 003, `specs/003-gestaltung/`, US-5): Begriffe wie «Lauf», «Tools», «LLM-Aufrufe», «Claude-Code-CLI», «Prüf-Agent», «Bereinigung» und «Trace» erklären oder hinter einen Bereich «Technische Angaben» legen (Usability-Durchgang, `docs/usability-002.md`, B4)?
- Usability-Test mit einer Person ohne Projektkenntnis (aufgenommen in Spec 003, Task 2.2; der Durchgang in Task 2.2 von Spec 002 lief durch Claude als Persona)?
