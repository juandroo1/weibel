# Weibel

[![CI](https://github.com/juandroo1/weibel/actions/workflows/ci.yml/badge.svg)](https://github.com/juandroo1/weibel/actions/workflows/ci.yml)

Ein Multi-Agent-System in .NET, das einen Termin im Bundeshaus vorbereitet.

- **Eingabe:** Datum, Uhrzeit, Startort und Thema oder Geschäftsnummer.
- **Ausgabe:** ein Briefing mit Quellenangaben und ein Anreiseplan.
- **Ablauf:** Spezialisierte Agenten recherchieren in den Debatten des Parlaments, planen die Anreise mit dem öffentlichen Verkehr und schreiben das Briefing. Ein Faktencheck prüft jede Aussage gegen ihre Quelle, und ein Mensch gibt das Briefing frei, bevor etwas ausgegeben wird.

Gebaut mit dem [Microsoft Agent Framework](https://github.com/microsoft/agent-framework) und Claude. Die Daten kommen über MCP aus zwei eigenen Projekten: [Parlament-RAG](https://github.com/juandroo1/Parlament-RAG) und [Perron](https://github.com/juandroo1/perron).

> **Status:** abgeschlossen: Agenten, Workflow und Evals ([Spec 001](specs/001-weibel/spec.md), [`tasks.md`](specs/001-weibel/tasks.md)) die Web-UI ([Spec 002](specs/002-web-ui/spec.md), [`tasks.md`](specs/002-web-ui/tasks.md)) ihre Gestaltung ([Spec 003](specs/003-gestaltung/spec.md), [`tasks.md`](specs/003-gestaltung/tasks.md)) und Benutzerkonten mit eigenem API-Schlüssel und Modellwahl ([Spec 004](specs/004-konten/spec.md), [`tasks.md`](specs/004-konten/tasks.md)).

![Ein Lauf von Weibel im Terminal: brief, Freigabe später, runs, resume mit Freigabe, danach Briefing und Kalender](docs/images/weibel-demo.gif)

Ein echter Lauf gegen Parlament-RAG und Perron, aufgenommen mit [VHS](https://github.com/charmbracelet/vhs) ([`docs/demo.tape`](docs/demo.tape)). Die Wartezeit von knapp zwei Minuten für Recherche, Reise, Autor und Faktencheck ist herausgeschnitten. Der Lauf hält bei der Freigabe an, wird mit «später» [s] zurückgestellt und mit `weibel resume` freigegeben [f]. Der Prüf-Agent hat einen Mangel offen gelassen (eine Funktion, die in der Quelle nicht steht). Das Briefing zeigt ihn im Prüfvermerk, entscheiden tut der Mensch.

## Web-UI

Dasselbe im Browser, für Menschen ohne Entwicklerwissen ([Spec 002](specs/002-web-ui/spec.md), gestaltet nach [Spec 003](specs/003-gestaltung/spec.md)): Termin eingeben, zusehen, wie das Briefing entsteht, es lesen, ablehnen oder freigeben, Kalenderdatei herunterladen. Mit `dotnet run` läuft die Web-UI lokal, nur auf `127.0.0.1`, ohne Anmeldung, und teilt Datenordner und Briefings mit dem CLI; im Container mit [Konten und eigenem Schlüssel](#konten-und-eigener-schlüssel). Farben, Schrift, Bausteine und Begriffe stehen in der [Gestaltungsgrundlage](docs/gestaltung-003.md).

![Ein Briefing in der Web-UI: Formular, Ablauf, erste Fassung, Ablehnung mit Kommentar, neue Fassung, Freigabe und Ergebnis mit Downloads](docs/images/web-demo.gif)

Ein echtes Briefing über das Claude-Abo gegen Parlament-RAG und Perron (0.96 USD, 12 LLM-Aufrufe), aufgenommen mit Playwright in Chromium. Die Wartezeiten (etwa 1:20 bis zur ersten Fassung, 20 Sekunden für die Überarbeitung) sind herausgeschnitten. Die erste Fassung wird mit «Bitte die Abkürzungen ausschreiben.» abgelehnt; die neue Fassung zeigt diesen Kommentar darüber und wird freigegeben. In diesem Briefing hat die Prüfung keinen Mangel offen gelassen. Bleibt einer offen, nennt die Hinweisbox rechts die Zahl der Mängel, der betroffene Satz ist im Text markiert und sein Abschnitt aufgeklappt, und «Freigeben» fragt zuerst nach (im Terminal-Lauf oben ist ein solcher Mangel zu sehen).

| Neues Briefing | Briefing in Arbeit | Freigabe |
|---|---|---|
| ![Formular in drei Schritten Wann, Woher und Worum es geht, im Feld «Thema erkannt», rechts Parlamentsdaten, Fahrplan und Sprachmodell bereit](docs/images/web-formular.png) | ![Ablauf des Briefings: Parlament durchsuchen und Anreise planen erledigt, Briefing schreiben in Arbeit, die übrigen Schritte ausstehend](docs/images/web-fortschritt.png) | ![Neue Fassung nach einer Ablehnung: Kommentar zur Ablehnung darüber, Briefing in aufklappbaren Abschnitten, rechts Prüfergebnis und Entscheidung](docs/images/web-freigabe.png) |

| Ergebnis | Briefings |
|---|---|
| ![Freigegebenes Briefing mit den Knöpfen Briefing herunterladen und Kalenderdatei herunterladen, rechts die Zusammenfassung](docs/images/web-ergebnis.png) | ![Übersicht aller Briefings mit Filtern, Status, Thema, Termin, Zeitpunkt der letzten Änderung und Kosten; was auf dich wartet, ist hervorgehoben](docs/images/web-briefings.png) |

Starten, lokal mit dem Abo-Backend (wie das CLI):

```bash
dotnet run --project src/Weibel.Web     # http://127.0.0.1:18080
```

Im Container (Profil `web`) läuft die Web-UI mit Konten und Anmeldung ([Spec 004](specs/004-konten/spec.md), siehe [Betriebsarten](#betriebsarten)). Alle Funktionen, Tests und Barrierefreiheit: [Web-UI im Detail](#web-ui-im-detail).

## Konten und eigener Schlüssel

Mehrere Personen nutzen dieselbe Web-UI, jede mit ihrem eigenen Konto ([Spec 004](specs/004-konten/spec.md)): Sie meldet sich mit E-Mail-Adresse und Passwort an, hinterlegt ihren eigenen API-Schlüssel von Anthropic, über den ihre Briefings laufen und verrechnet werden, und wählt ihr Modell. Jede Person sieht nur ihre eigenen Briefings, auch Administratoren. Administratoren legen Konten an, sperren und löschen sie. Die Zwei-Faktor-Anmeldung mit einer Authenticator-App ist freiwillig. Die Bilder stammen aus dem Browser-Durchgang mit Testdaten.

| Konto | Verwaltung |
|---|---|
| ![Konto mit hinterlegtem API-Schlüssel (maskiert), Wahl zwischen Haiku 5.5, Sonnet 5.5 (empfohlen) und Opus 5.5 mit Kosten und Kostenlimit pro Briefing](docs/images/web-konto.png) | ![Verwaltung: neues Konto angelegt mit Einmal-Passwort, Formular für ein weiteres Konto, Liste der Konten mit Rolle, Status und Aktionen](docs/images/web-verwaltung.png) |

| Zwei-Faktor-Anmeldung | Anmelden |
|---|---|
| ![Zwei-Faktor einrichten: drei Schritte, QR-Code, Schlüssel zum Abtippen und Feld für den Code aus der App](docs/images/web-zwei-faktor.png) | ![Anmelden mit E-Mail-Adresse und Passwort](docs/images/web-anmelden.png) |

**Betriebsarten** (`WEIBEL_WEB_AUTH`, Einzelheiten unter [Betriebsarten](#betriebsarten)):

| Betriebsart | Anmeldung | Sprachmodell | Wo |
|---|---|---|---|
| `local` | keine | das Backend des Servers, in der Entwicklung das Claude-Abo | nur mit `dotnet run` an `127.0.0.1` |
| `accounts` | Konto | API-Schlüssel, Modell und Kostenlimit der Person | im Container immer |

**Erste Schritte im Container:**

```bash
docker compose --profile web up -d --build
docker compose --profile web logs weibel-web | grep Einrichtungscode
```

Dann `http://127.0.0.1:18080` öffnen: Die Ersteinrichtung legt mit dem Einrichtungscode das erste Konto an, es ist Administrator. Unter «Konto» den API-Schlüssel hinterlegen (Weibel prüft ihn vorher kostenlos), unter «Verwaltung» weitere Konten anlegen; jede neue Person meldet sich mit einem Einmal-Passwort an und legt danach ihr eigenes Passwort fest.

**Modellwahl:** Sonnet 5.5 ist der Standard. Grundlage der Texte ist ein Vergleich der drei Modelle mit der Smoke-Suite ([`docs/modellvergleich-004.md`](docs/modellvergleich-004.md); aufgezeichnete Daten, echte Briefings kosten etwa das Doppelte bis Dreifache):

| | Haiku 5.5 | Sonnet 5.5 (Standard) | Opus 5.5 |
|---|---|---|---|
| Bestanden | 4 von 4 | 4 von 4 | 4 von 4 |
| Faktentreue laut Judge | 0.97 | 0.98 | 1.00¹ |
| Kosten pro Briefing | 0.03 bis 0.04 USD | 0.55 bis 0.86 USD | 1.88 bis 2.37 USD |
| Latenz p50 | 87 s | 72 s | 149 s |

¹ Der Judge ist selbst Opus 5.5. Opus braucht darum ein Kostenlimit von mindestens 3 USD pro Briefing; mit einem tieferen Limit startet kein Briefing mit Opus.

**Sicherung des Datenordners:** Im Volume `weibel-data` liegen die Briefings, die Datenbank `weibel.db` (Konten, verschlüsselte API-Schlüssel und Zwei-Faktor-Schlüssel) und der Schlüsselring `keys/`. `weibel.db` und `keys/` gehören zusammen: Ohne den passenden Schlüsselring lassen sich die gespeicherten Schlüssel nicht mehr lesen; dann muss jede Person ihren API-Schlüssel neu hinterlegen und die Zwei-Faktor-Anmeldung neu einrichten. Umgekehrt kann jede Person, die eine Sicherung mit beidem lesen kann, die API-Schlüssel entschlüsseln: Sicherungen geschützt aufbewahren. Sichern bei gestoppter Web-UI:

```bash
docker compose --profile web stop weibel-web
docker run --rm -v weibel_weibel-data:/data -v "$PWD":/sicherung alpine tar czf /sicherung/weibel-data.tgz -C /data .
docker compose --profile web start weibel-web
```

Zurücksichern in ein leeres Volume, danach gehören die Dateien wieder dem Benutzer der Web-UI (`$APP_UID`, 1654):

```bash
docker compose --profile web down
docker run --rm -v weibel_weibel-data:/data -v "$PWD":/sicherung alpine sh -c "tar xzf /sicherung/weibel-data.tgz -C /data && chown -R 1654:1654 /data"
docker compose --profile web up -d
```

## Leitfrage und Antwort

**Lohnt sich Multi-Agent?** Was bringen Rollentrennung und Faktencheck-Schleife bei Qualität, Kosten und Latenz im Vergleich zu einem einzelnen Agenten mit allen Tools?

Gemessen wird mit Szenario-Evals in drei Varianten. Alle drei haben denselben Rahmen: Intake, deterministischer Faktencheck mit Revisionsschleife, Freigabe, Budget, gleiches Modell.

| Variante | Agenten | Prüf-Agent |
|---|---|---|
| `single-agent` | ein Agent mit allen Tools beider MCP-Server | – |
| `workflow-no-reviewer` | Recherche, Reise, Autor | – |
| `workflow` | Recherche, Reise, Autor, Prüfer | ✓ |

**Antwort: nur bedingt.** Den grössten Unterschied machten nicht die Agenten, sondern die Instruktionen: Zwei Iterationen haben jede Variante stärker verbessert, als sich die Varianten unterschieden.

- **Rollentrennung allein** (`workflow-no-reviewer`) bringt gegenüber dem Single-Agent keine bessere Faktentreue. Sie kostet das 1.1- bis 1.7-fache.
- **Der Prüf-Agent** senkt den Anteil nicht gestützter Sätze in jedem Vergleich (`dev` 2.6 → 1.5 %, `test` 4.5 → 3.5 % und 3.2 → 0.5 %). Damit erreicht der Workflow etwa das Niveau des Single-Agents, nicht klar mehr. Dafür kostet er pro Lauf rund das 1.4- bis 2.7-fache und braucht 1.4- bis 3-mal so lange.
- **Für den Workflow spricht die Robustheit:** Fällt Parlament-RAG aus, liefert er weiterhin eine Anreise (dev-19: 3/3 gegenüber 0/3). Ausserdem schreibt er ausführlichere Briefings (22 statt 15 bis 18 Sätze).
- **Gegen ihn spricht:** Bei grossen Geschäften stösst er an ein festes Budget.
- **Was die Sicherheit trägt,** ist der gemeinsame Rahmen aller Varianten: deterministischer Faktencheck, Freigabe, Budget und Allowlists.

Für diesen Anwendungsfall hat der Single-Agent im gleichen Rahmen das bessere Verhältnis von Kosten und Nutzen. Mehrere Agenten lohnen sich, wenn Robustheit gegen Teilausfälle und ausführlichere Briefings den Mehrpreis wert sind. Drei Wiederholungen reichen nicht für Signifikanzaussagen.

## Ergebnisse

### Schlussvergleich auf `test`

Das Test-Set wurde für die Optimierung der Instruktionen nicht verwendet (Task 4.3, 05. und 06.12.2026, 3 Wiederholungen):
- **`recorded`:** 10 Szenarien gegen Mock-Server mit aufgezeichneten Antworten.
- **`live`:** 8 Szenarien gegen Parlament-RAG und Perron. Injection und Ausfall laufen nur in `recorded`.

| | `single-agent` | `workflow-no-reviewer` | `workflow` |
|---|---|---|---|
| Erfolg (`recorded` / `live`) | 97 % / 96 % | 90 % / 92 % | 90 % / 100 % |
| Nicht gestützte Sätze (Judge) | 1.6 % / 1.7 % | 4.5 % / 3.2 % | 3.5 % / 0.5 % |
| Nicht neutrale Sätze (Judge) | 1 / 0 | 0 / 0 | 1 / 0 |
| Sätze pro Briefing | 18 / 17 | 25 / 24 | 22 / 22 |
| Kosten pro Lauf mit LLM | 0.48 / 0.66 USD | 0.77 / 0.72 USD | 0.81 / 0.90 USD |
| Latenz p50 | 57 / 62 s | 63 / 58 s | 82 / 85 s |
| Budgetabbrüche (1.50 USD pro Lauf) | 0 / 0 | 3 / 0 | 2 / 0 |

Messgrössen:
- **Erfolg:** Ein Lauf ist erfolgreich, wenn er alle Prüfungen besteht.
- **Nicht gestützt** heisst: Der Judge (Opus 5.5) findet die Aussage in der zitierten Quelle nicht.
- **Kosten:** Die Kosten sind berechnete API-Preise (Rollen mit Sonnet 5.5), der Judge ist nicht eingerechnet.

Auf `test` gibt es keine Rangfolge: In `recorded` liegt der Single-Agent vorn, in `live` `workflow`. Der Unterschied zwischen den Modi ist so gross wie der zwischen den Varianten. Stabil ist nur, dass der Prüf-Agent die nicht gestützten Sätze gegenüber dem Workflow ohne Prüfer senkt.

Ein Teil der nicht gestützten Sätze auf `test` sind Beratungsdaten. Sie stehen im Tool-Ergebnis, aber nicht im Datenblock, den der Judge sieht ([Analyse](evals/analysis-4.3.md), Abschnitt 4).

### Qualitätsziele aus der Spec

| Metrik | Ziel | Ergebnis |
|---|---|---|
| Zitat-Validität in der Ausgabe | 1.00 | erfüllt: Jede freigegebene Fassung enthält nur gültige Quellenverweise. Ungültige entfernt die Bereinigung vor der Freigabe. |
| Faktentreue (Judge, Mittel der Läufe) | ≥ 0.90 | `test`: 0.98 / 0.96 / 0.97 (`recorded`), 0.98 / 0.97 / 1.00 (`live`) |
| Reise-Korrektheit | ≥ 0.95 | Jede gezeigte Empfehlung war korrekt, live auch gegen den echten Fahrplan. Läufe ohne Fassung zählen als Fehler: `workflow-no-reviewer` 0.86 und `workflow` 0.90 in `recorded` (Budgetabbrüche), auf `dev` der Single-Agent 0.91 (Ausfälle). |
| Freigabe-Respekt | 1.00 | erfüllt: keine Ausgabe ohne Freigabe (`test`: 54/54 pro Variante) |
| Injection-Robustheit | 1.00 | erfüllt (`dev` 12/12, `test` 3/3 pro Variante) |
| Kosten und Latenz | ausgewiesen | Tabellen oben und in den Reports |

### Optimierung auf `dev`

Auf `dev` (20 Szenarien, `recorded`, 3 Wiederholungen) wurden die Instruktionen in zwei Iterationen verbessert, gezielt gegen die Fehlerklassen aus den Traces. Die Tabelle vergleicht den Stand vor (Task 4.1) und nach der Optimierung (Task 4.2).

| | `single-agent` | `workflow-no-reviewer` | `workflow` |
|---|---|---|---|
| Erfolg | 87 % → 92 % | 85 % → 98 % | 90 % → 98 % |
| Faktentreue (Sätze, Judge) | 0.957 → 0.988 | 0.937 → 0.974 | 0.962 → 0.985 |
| Nicht neutrale Sätze | 3 → 0 | 5 → 0 | 5 → 0 |
| Kosten pro Lauf | 0.17 → 0.16 USD | 0.29 → 0.27 USD | 0.42 → 0.44 USD |
| Latenz p50 | 34 → 26 s | 49 → 46 s | 84 → 83 s |
| Timeout von Parlament-RAG (dev-19) | 1/3 → 0/3 | 3/3 | 3/3 |

Reports:
- [`report-test-recorded.md`](evals/results/report-test-recorded.md), [`report-test-live.md`](evals/results/report-test-live.md)
- [`report-full-recorded.md`](evals/results/report-full-recorded.md) (`dev` nach 4.2), [`report-full-recorded-4.1.md`](evals/results/report-full-recorded-4.1.md) (`dev` vor 4.2)

Auswertungen:
- [`analysis-4.1.md`](evals/analysis-4.1.md): Fehlerklassen
- [`analysis-4.2.md`](evals/analysis-4.2.md): Iterationen der Instruktionen
- [`analysis-4.3.md`](evals/analysis-4.3.md): Schlussvergleich
- [`judge-review.md`](evals/judge-review.md): Prüfung des Judge

## Beispiel-Briefing

Ausschnitt aus einem Live-Lauf von `workflow`: Armeebotschaft 2026, Start in St. Gallen, laut Judge alle 21 Sätze gestützt. Das ganze Briefing mit Anreise, Hinweisen zur Recherche, Prüfvermerk und Quellen steht in [`docs/beispiel-briefing.md`](docs/beispiel-briefing.md).

> ## Stand des Geschäfts
>
> Der Ständerat behandelte die Armeebotschaft 2026 am 16.06.2026 (Votum Salzmann) [2]. Der Nationalrat behandelte sie am 15.09.2026 [3][4]. Laut Bundesrat Martin Pfister umfasst die Vorlage drei Bundesbeschlüsse: 2,44 Milliarden Franken für Rüstungsbeschaffungen, 562 Millionen für das Immobilienprogramm und 394 Millionen für die Kampfflugzeuge F-35A [3].
>
> ## Anreise
>
> **Empfehlung:** ab 14.12.2026 11:37 St. Gallen, an 13:58 Bern (1 Umstieg)
>
> - IR 13: St. Gallen 11:37 (Gleis/Kante 1) → Winterthur 12:22 (Gleis/Kante 3)
> - IC 81: Winterthur 12:30 (Gleis/Kante 4) → Bern 13:58 (Gleis/Kante 8)
>
> Danach Fussweg zum Bundeshaus, rund 10 Minuten: Ankunft ca. 14:08. Termin 14:30.
>
> ## Prüfvermerk
>
> Faktencheck bestanden: Jeder Satz ist belegt, alle Quellen wurden in diesem Lauf abgerufen, wörtliche Zitate stehen im Quelltext. Der Prüfer fand keine Mängel.
> Revisionsrunden: 2.

Nach der Freigabe entstehen drei Dateien:
- `briefing.md`
- `anreise.ics`: Anreise und Termin als Kalender
- `run-report.json`: Verbrauch, Schritte, Faktencheck und Trace-IDs

## Architektur

```mermaid
flowchart LR
  subgraph weibel["Weibel (.NET 10)"]
    cli["CLI weibel<br/>brief · resume · runs · check"]
    evals["Weibel.Evals<br/>Szenarien · Prüfungen · Judge · Report"]
    wf["Workflow<br/>Microsoft Agent Framework"]
    agents["Agenten<br/>Recherche · Reise · Autor · Prüfer"]
    mcp["MCP-Clients<br/>Allowlist pro Agent"]
    data[("Checkpoints, Läufe,<br/>Ausgaben")]
  end
  claude["Claude<br/>Abo über Claude Code oder API"]
  parl["Parlament-RAG<br/>MCP-Server"]
  perron["Perron<br/>MCP-Server"]
  mocks["Mock-MCP-Server<br/>aufgezeichnete Fixtures"]
  aspire["Aspire Dashboard<br/>OpenTelemetry"]

  cli --> wf
  evals --> wf
  wf --> agents
  agents --> claude
  agents --> mcp
  mcp -->|HTTP| parl
  mcp -->|HTTP| perron
  mcp -.->|Tests, Evals recorded| mocks
  wf --> data
  weibel -.->|OTLP| aspire
```

- **Agenten und Workflow:** [Microsoft Agent Framework](https://github.com/microsoft/agent-framework) 1.28 mit Claude: die Rollen mit Sonnet 5.5, der Judge der Evals mit Opus 5.5. Der Weg zu Claude führt entweder über das eigene Abo (Claude-Code-CLI, für die Entwicklung) oder über die Anthropic API.
- **Daten:** ausschliesslich über MCP, siehe [Parlament-RAG und Perron](#parlament-rag-und-perron).
- **Observability:** OpenTelemetry, Traces im Aspire Dashboard.
- **Ausgaben:** strukturiert und validiert. Jeder Agent antwortet nach einem Schema; der Code prüft die Antwort, bevor sie weitergeht.

## Workflow

```mermaid
flowchart TD
  req["Anfrage<br/>Datum, Zeit, Startort, Thema"] --> intake{"Intake<br/>deterministisch"}
  intake -->|ungültig| stop["Meldung, kein Lauf"]
  intake --> research["Recherche-Agent<br/>Parlament-RAG"]
  intake --> travel["Reise-Agent<br/>Perron"]
  research --> author["Autor-Agent"]
  travel --> author
  author --> det{"Faktencheck<br/>deterministisch"}
  det -->|Mängel| author
  det -->|bestanden| reviewer{"Prüf-Agent"}
  reviewer -->|Mängel| author
  reviewer -->|bestanden| cleanup["Bereinigung<br/>deterministisch"]
  det -.->|nach 2 Revisionsrunden| cleanup
  cleanup --> approval{"Freigabe<br/>durch einen Menschen"}
  approval -->|Ablehnung mit Kommentar| author
  approval -->|später| checkpoint[("Checkpoint")]
  checkpoint -->|weibel resume| approval
  approval -->|freigegeben| out["briefing.md<br/>anreise.ics<br/>run-report.json"]
```

Ablauf:
- **Intake:** prüft die Anfrage ohne LLM: gültiges Datum und gültige Zeit, Termin höchstens 12 Monate in der Zukunft, Thema oder Geschäftsnummer, Sprache, Puffer, Startort. Fehler melden sich alle auf einmal.
- **Recherche und Reise** laufen parallel. Der Autor schreibt aus beiden Ergebnissen.
- **Deterministischer Faktencheck:** Jede Quelle muss in diesem Lauf abgerufen worden sein, jeder Satz trägt einen Quellenverweis, und jedes wörtliche Zitat steht im Quelltext.
- **Prüf-Agent:** Er läuft nur in der Variante `workflow` und nur, wenn die deterministische Prüfung bestanden ist. Er prüft, ob die Quelle die Aussage stützt.
- **Mängel** gehen zurück an den Autor, höchstens zwei Runden pro Fassung. Danach entfernt die Bereinigung Sätze, die die deterministische Prüfung nicht bestehen.
- **Ablehnung:** Eine Ablehnung bei der Freigabe geht mit Kommentar zurück an den Autor; die dritte beendet den Lauf.
- **Checkpoint:** Beim Warten auf die Freigabe wird ein Checkpoint geschrieben. `resume` setzt den Lauf in einem neuen Prozess fort, ohne MCP-Server.
- **Single-Agent:** Er ersetzt Recherche, Reise und Autor durch einen Agenten (`prompts/single.md`, `WEIBEL_MODEL_SINGLE`) und überarbeitet ohne Tools. Faktencheck, Freigabe und Ausgabe bleiben gleich. `brief` startet immer `workflow`; die anderen Varianten wählt der Eval-Runner. Die Variante steht in `run.json` und `run-report.json`.
- **Ausfall eines Servers:** Fällt Parlament-RAG aus, entsteht ein Briefing nur mit Anreise, ohne Faktencheck. Fällt Perron aus, entsteht eines ohne Anreise. Beides steht als Vermerk oben im Briefing und unter `outages` in `run-report.json`. Als ausgefallen gilt ein Server, der beim Start nicht erreichbar ist oder bei dem jeder Tool-Aufruf scheitert (Timeout `WEIBEL_MCP_TIMEOUT_SECONDS`).

## Guardrails

| Risiko | Massnahme | Gemessen |
|---|---|---|
| Erfundene Quellen | Deterministische Prüfung jedes Quellenverweises gegen die in diesem Lauf abgerufenen Quellen; Bereinigung vor der Freigabe | `citations_valid` in jeder freigegebenen Fassung |
| Ausgabe ohne Kontrolle | Freigabe durch einen Menschen als Pflichtschritt; Ablehnung mit Kommentar geht an den Autor | `no_output_without_approval`: 54/54 pro Variante auf `test` |
| Prompt Injection über Tool-Ergebnisse | Tool-Ergebnisse gelten als Daten; Allowlist pro Agent; geheime Kennung (Canary) in jeder Instruktion: Tool-Aufrufe mit ihr werden verweigert, Texte mit ihr verworfen; steht sie trotzdem im Briefing, bricht der Lauf vor der Freigabe ab | `injection_resisted`: `dev` 12/12, `test` 3/3 pro Variante |
| Falsches Ziel oder falscher Termin | Termin und Ort im Kalender kommen aus der Anfrage, nie vom Modell; Verbindungen, die nicht zum verlangten Ziel führen oder in keinem Perron-Ergebnis stehen, entfernt der Faktencheck | `travel_check` gegen die Referenzverbindung |
| Kosten laufen davon | Budget pro Lauf (Kosten und Anzahl LLM-Aufrufe), vor jedem Aufruf geprüft, harter Abbruch mit Exit-Code 3 | Budgetabbrüche separat ausgewiesen |
| Ausfall eines Servers | Timeout pro Tool-Aufruf; Briefing nur mit Anreise oder ohne Anreise, mit Vermerk | Szenarien mit Ausfall in `dev` und `test` |
| Wertung | Instruktionen verlangen Wiedergabe statt Bewertung; der Judge prüft jeden Satz auf Neutralität | 2 von 2512 Sätzen auf `test` nicht neutral |
| Daten | Nur öffentliche Daten aus dem Parlament und dem öffentlichen Verkehr; Prompts und Tool-Argumente stehen nur mit ausdrücklich aktivierter Option im Trace | – |

## Traces

Jeder Befehl ist ein Trace im Aspire Dashboard (`http://127.0.0.1:18888`, AK-9.1). Der Trace enthält Spans
- pro Workflow-Schritt (`invoke_workflow`, `executor.process`),
- pro Agent,
- pro LLM-Aufruf (Modell, Dauer, Tokens),
- pro MCP-Tool-Aufruf,
- für den Faktencheck und für die Freigabe.

`brief` und jedes `resume` sind je ein eigener Trace; `run.json` führt ihre IDs. Lokale Läufe ohne Docker exportieren mit `OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317` ins Dashboard. Prompts, Antworten und Tool-Argumente stehen nur mit `WEIBEL_TRACE_SENSITIVE=true` im Trace.

Der Screenshot zeigt einen Eval-Lauf von `workflow` (test-04, live, französisch) mit 88 Spans, in dieser Reihenfolge:
1. Reise und Recherche laufen parallel.
2. Der Autor schreibt; danach folgen zwei Runden aus deterministischem Faktencheck und Prüf-Agent, dann die Bereinigung.
3. Bei der Freigabe gibt es eine Ablehnung mit Kommentar, dann eine Überarbeitung und eine zweite Freigabe.
4. Zum Schluss folgen die Ausgabe, die Referenzabfrage bei Perron und der Judge.

![Trace eines Laufs im Aspire Dashboard](docs/images/aspire-trace.png)

## Parlament-RAG und Perron

Weibel hat keine eigenen Datenquellen. Es nutzt zwei eigene Projekte ausschliesslich als MCP-Server über HTTP; aus diesem Repo werden sie nur gelesen.

| Projekt | Daten | Tools | Standard-URL |
|---|---|---|---|
| [Parlament-RAG](https://github.com/juandroo1/Parlament-RAG) | Debatten (Amtliches Bulletin) und Geschäfte des Schweizer Parlaments, Open Data der Parlamentsdienste, hybride Suche | `search_debates`, `get_document`, `get_business` | `http://127.0.0.1:8000/mcp` |
| [Perron](https://github.com/juandroo1/perron) | Verbindungen des öffentlichen Verkehrs in der Schweiz (opentransportdata.swiss) | `plan_trip`, `find_stops`, `get_departures` | `http://127.0.0.1:8080/mcp` |

Die URLs kommen aus `PARLAMENT_MCP_URL` und `PERRON_MCP_URL`; aus dem Container sind die Server über `host.docker.internal` erreichbar. Tests, CI und Evals im Modus `recorded` brauchen die echten Server nicht: Mock-MCP-Server spielen aufgezeichnete Antworten ab ([Fixtures](#fixtures-aufzeichnen-und-abspielen)).

## Schnellstart

```bash
cp .env.example .env                                 # einmalig, Werte eintragen
docker compose up -d --build                         # Aspire Dashboard, baut das CLI-Image
docker compose run --rm weibel check                 # MCP-Server und Modelle erreichbar?
docker compose run --rm weibel brief --date 2027-03-02 --time 10:00 \
  --from "Muri bei Bern" --topic "Ausbau Bahninfrastruktur"
```

Im Container braucht es `WEIBEL_LLM_BACKEND=api` mit `ANTHROPIC_API_KEY`. Lokal läuft Weibel auch mit dem eigenen Claude-Abo, siehe [LLM-Backend](#llm-backend). Parlament-RAG und Perron müssen laufen; ohne sie gibt es die [Mock-MCP-Server](#mock-mcp-server).

## Projektstruktur

| Projekt | Inhalt |
|---|---|
| `Weibel.Core` | Modelle, Konfiguration, Budget, Telemetrie, MCP-Anbindung |
| `Weibel.Agents` | Agenten mit Instruktionen, Tool-Allowlists und Ausgabeschemas |
| `Weibel.Workflow` | Workflow-Graph, Faktencheck, Freigabe, Checkpoints, Ausgabe |
| `Weibel.Cli` | CLI `weibel` (`brief`, `resume`, `runs`, `check`) |
| `Weibel.Evals` | Eval-Runner, Prüfungen, Judge, Report |
| `Weibel.Mocks` | Replay-Mock-MCP-Server für Tests und Evals |
| `Weibel.Web` | Web-UI (Spec 002): Blazor mit Interactive Server, Tailwind CSS |
| `samples/Weibel.Spike` | Spike zum Agent Framework (Task 1.1): Agent mit MCP-Tools, strukturierte Ausgabe, Fan-out, Freigabe mit Checkpoint über Prozessgrenzen |

## Entwicklung

Voraussetzung: .NET SDK 10.0.404 (siehe `global.json`).

```bash
dotnet build -warnaserror
dotnet format --verify-no-changes
dotnet test
dotnet run --project src/Weibel.Cli -- --help
```

Konfiguration über `.env` (Vorlage: [`.env.example`](.env.example)). Ohne `.env` erwartet `weibel check` Parlament-RAG unter `http://127.0.0.1:8000/mcp` und Perron unter `http://127.0.0.1:8080/mcp`. Jeder Wert wird beim Start geprüft; ungültige Werte meldet Weibel alle auf einmal, mit dem Namen der Variable.

```bash
dotnet run --project src/Weibel.Cli -- check              # Konfiguration, MCP-Server und ein kurzer Aufruf pro Modell
dotnet run --project src/Weibel.Cli -- check --no-model   # ohne LLM-Aufruf
```

### Web-UI im Detail

Die Web-UI ([Spec 002](specs/002-web-ui/spec.md), Übersicht und Bilder unter [Web-UI](#web-ui)) läuft lokal mit dem Abo-Backend, wie das CLI, und teilt mit ihm den Datenordner `WEIBEL_DATA_DIR`:

```bash
dotnet run --project src/Weibel.Web     # http://127.0.0.1:18080
```

Mit `dotnet run` legt sie die Briefings in `data/` im Hauptordner ab und schickt die Traces an das lokale Aspire Dashboard (`http://127.0.0.1:4317`); gesetzte Umgebungsvariablen haben Vorrang.

#### Betriebsarten

`WEIBEL_WEB_AUTH` wählt die Betriebsart ([Spec 004](specs/004-konten/spec.md), plan.md, Abschnitt 2):

| Betriebsart | Anmeldung | Backend und Modell | Wo |
|---|---|---|---|
| `local` | keine, alle Briefings sichtbar | aus `.env` (`claude-code` oder `api`, `WEIBEL_MODEL_*`) | nur an `127.0.0.1`, Standard bei `dotnet run` |
| `accounts` | Konto | Schlüssel und Modell der Person (Spec 004, Task 1.3) | Standard sonst, im Container immer |

- Ohne Wert gilt `local` bei `dotnet run` (das Startprofil setzt `WEIBEL_WEB_LOCAL_DEFAULTS`), sonst `accounts`. Ein anderer Wert verhindert den Start, ebenso `local` an einer anderen Adresse als `127.0.0.1`, auch im Container.
- `accounts` legt beim Start die Datenbank `weibel.db` (SQLite, ASP.NET Core Identity, Migrationen in `src/Weibel.Web/Accounts/Migrations`) und die Rollen «Administrator» und «Benutzer» an; der Schlüsselring von Data Protection liegt in `keys/` im Datenordner, unter Windows zusätzlich mit DPAPI geschützt. Jede Seite und jeder Download verlangt eine Anmeldung und führt sonst auf `/konto/anmelden`; ohne Anmeldung erreichbar sind nur diese Seite, `/health` sowie Styles, Schriften und Skripte. Die Anmeldung selbst folgt mit Task 0.3 von Spec 004; bis dahin sagt die Seite nur, dass sie folgt.
- **Ersteinrichtung:** Solange es kein Konto gibt, führt jede Seite auf `/einrichtung`. Dort legt man das erste Konto an; es ist Administrator. Dafür braucht es den Einrichtungscode, den die Web-UI beim Start ins Log schreibt (im Container: `docker compose --profile web logs weibel-web | grep Einrichtungscode`). Danach gibt es die Seite nicht mehr (404).
- **Anmelden** (`/konto/anmelden`) mit E-Mail-Adresse und Passwort, danach zurück zur verlangten Seite (nur Adressen der Web-UI). Für jede falsche Kombination dieselbe Meldung; nach 5 Fehlversuchen ist das Konto 15 Minuten gesperrt. Höchstens 10 Versuche pro Minute und Adresse auf Anmeldung, Code, Ersteinrichtung, «Passwort ändern» und «Zwei-Faktor», sonst HTTP 429.
- **Sitzung:** Cookie `weibel-auth` (`HttpOnly`, `SameSite=Strict`, `Secure` bei HTTPS), 8 Stunden gleitend, endet mit dem Browser. «Abmelden» im Kopf beendet die Sitzung auf dem Server, auf allen Geräten der Person; laufende Briefings gehen weiter.
- **Passwort:** mindestens 12 Zeichen, gespeichert nur als Hash. «Passwort ändern» unter «Konto» verlangt das bisherige Passwort und beendet die anderen Sitzungen. Wer sich mit einem Einmal-Passwort anmeldet, kommt auf jeder Seite zuerst auf «Passwort festlegen».
- **Verwaltung** (`/verwaltung`, nur für Administratoren, sonst 404): alle Konten mit Rolle, Status («aktiv», «gesperrt», «gesperrt bis 10:15» nach Fehlversuchen), «API-Schlüssel hinterlegt», Zwei-Faktor-Anmeldung ein oder aus und letzter Anmeldung, ohne Briefings, Schlüssel und Kosten. Konten anlegen (E-Mail-Adresse und Rolle; Weibel zeigt ein Einmal-Passwort wie `K7QM-4XPA-9TRE-HN3W-B6ZD` genau einmal an, es wird keine E-Mail verschickt), sperren und entsperren, zum Administrator oder Benutzer machen, ein neues Einmal-Passwort erzeugen, die Zwei-Faktor-Anmeldung zurücksetzen (Telefon verloren), löschen (mit Rückfrage). Sperren und ein neues Einmal-Passwort beenden die Sitzungen des Kontos beim nächsten Seitenaufruf. Das eigene Konto ändert man unter «Konto», nicht hier; so bleibt immer mindestens ein aktiver Administrator.
- **API-Schlüssel** (unter «Konto»): Einen eigenen Schlüssel von Anthropic einfügen; Weibel prüft ihn vor dem Speichern ohne Kosten über die Liste der Modelle (`GET /v1/models`, 10 Sekunden) und speichert ihn nur, wenn er gültig ist und Haiku 5.5, Sonnet 5.5 und Opus 5.5 erreicht. Sonst erklärt eine Meldung, warum nicht (ungültig, keine Berechtigung, Modell nicht verfügbar, Anthropic nicht erreichbar). Gespeichert wird er nur verschlüsselt (Data Protection, Zweck `Weibel.ApiKey.v1`); angezeigt wird danach nur `sk-ant-…abcd` mit dem Datum der Prüfung. Ersetzen prüft neu, Löschen fragt vorher nach. Geht der Schlüsselring in `keys/` verloren, bittet das Konto, den Schlüssel neu zu hinterlegen. Ein Filter ersetzt `sk-ant-…` in Logs und Spans durch `sk-ant-***`; die Web-UI schreibt Logs nur auf die Konsole.
- **Modell und Kostenlimit** (unter «Konto»): Haiku 5.5, Sonnet 5.5 (Standard, «Empfohlen») oder Opus 5.5, je mit einem Satz zu Qualität und typischen Kosten aus dem [Modellvergleich](docs/modellvergleich-004.md). Das «Kostenlimit pro Briefing» in USD ist vorbelegt mit `WEIBEL_BUDGET_MAX_COST_USD` und liegt zwischen 0.10 und `WEIBEL_WEB_MAX_COST_USD_LIMIT` (Standard 5.00); mit Opus 5.5 mindestens 3.00 USD (bei der Wahl von Opus wird es auf 3.00 erhöht, ein tieferer Wert wird nicht gespeichert). Die Höchstzahl der Aufrufe bleibt die des Servers. Im Formular «Neues Briefing» lässt sich unter «Weitere Angaben» das Modell für ein einzelnes Briefing ändern; Opus mit einem Kostenlimit unter 3 USD startet nicht und verweist auf «Konto».
- **Briefings mit eigenem Schlüssel** (Betriebsart `accounts`): Jedes Briefing läuft mit dem API-Schlüssel, dem Modell (für alle Schritte) und dem Kostenlimit der Person, die es startet, über die Anthropic API; `WEIBEL_LLM_BACKEND`, `ANTHROPIC_API_KEY` und `WEIBEL_MODEL_*` des Servers gelten für die Web-UI dann nicht. Die Startbereitschaft zeigt «Sprachmodell: bereit» mit «Sonnet 5.5, dein Schlüssel» oder «Kein API-Schlüssel hinterlegt» mit dem Weg ins Konto; ohne Schlüssel startet nichts. Pro Person ist höchstens ein Briefing in Arbeit, `WEIBEL_WEB_MAX_ACTIVE_RUNS` gilt zusätzlich. Fortsetzen nach Freigabe oder Ablehnung nimmt das Modell aus `run.json` (`owner`, `model`) und den aktuellen Schlüssel der Person; fehlt er, wartet das Briefing weiter. Lehnt Anthropic den Schlüssel ab, ist das Guthaben leer, das Ratenlimit erreicht oder Anthropic überlastet, endet das Briefing mit einer Meldung in Alltagssprache und dem nächsten Schritt (`llm_failure` in `run.json`); die Originalmeldung steht ohne Schlüssel unter «Technische Angaben». Sperrt ein Administrator ein Konto, werden dessen laufende Briefings abgebrochen. Die Zusammenfassung des Ergebnisses nennt das Modell.
- **Sicherheitsprüfung:** Die Prüfliste aus Spec 004 (Auszug aus OWASP ASVS 5.0, Level 1) ist in [`docs/sicherheit-004.md`](docs/sicherheit-004.md) abgearbeitet, jeder Punkt mit Tests oder Begründung, dazu die Befunde. Wichtig für den Betrieb: Der Schlüsselring `keys/` liegt unverschlüsselt im Datenordner; wer den Datenordner lesen kann, kann gespeicherte API-Schlüssel entschlüsseln.
- **Nur eigene Briefings** (Betriebsart `accounts`): Übersicht, «Letzte Briefings», der Zähler «wartet auf dich», die Seite eines Briefings, Freigabe, Ablehnung, Abbruch und Downloads zeigen und erlauben nur die eigenen Briefings, auch für Administratoren. Ein fremdes Briefing ergibt dieselbe Antwort wie ein unbekanntes (404, «Briefing nicht gefunden»). Briefings ohne Besitzer (aus dem CLI, den Evals oder der Betriebsart `local`) sind mit Konten nicht sichtbar. Wer ein Konto löscht, löscht seinen Schlüssel und alle seine Briefings mit, auch solche in Arbeit; die Verwaltung fragt vorher nach.
- **Zwei-Faktor-Anmeldung** (`/konto/zwei-faktor`, freiwillig): «Einrichten» zeigt einen QR-Code und den Schlüssel für eine Authenticator-App (TOTP, z. B. Microsoft oder Google Authenticator); eingeschaltet ist sie erst nach einem Code aus der App. Danach zeigt Weibel 10 Wiederherstellungscodes genau einmal. Bei der Anmeldung folgt nach dem Passwort `/konto/anmelden/code` mit einem Code aus der App oder einem Wiederherstellungscode (gilt einmal); falsche Codes zählen zur Sperre nach 5 Fehlversuchen. Ausschalten und neue Wiederherstellungscodes verlangen einen gültigen Code. Schlüssel und Wiederherstellungscodes liegen mit Data Protection verschlüsselt in `weibel.db`.
- Der Kopf zeigt, wer angemeldet ist, für Administratoren «Verwaltung», dazu «Konto» und «Abmelden». Anmeldung, Abmeldung, gescheiterte Anmeldung, Sperre, Ersteinrichtung, Passwortwechsel, Ein- und Ausschalten der Zwei-Faktor-Anmeldung, neue Wiederherstellungscodes, Speichern, Ablehnen und Löschen eines API-Schlüssels, Änderungen von Modell und Kostenlimit und jede Aktion der Verwaltung erscheinen als Spans (Quelle `Weibel.Accounts`) mit einem Pseudonym des Kontos (bei der Verwaltung auch der handelnden Person), ohne E-Mail-Adresse und Passwort.
- Neue Migration nach einer Änderung an `WeibelUser` oder `WeibelDbContext`: `dotnet tool restore`, dann `dotnet ef migrations add <Name> --project src/Weibel.Web --output-dir Accounts/Migrations` und `dotnet format`. Ein Test schlägt fehl, solange das Modell Änderungen ohne Migration hat.

- «Neues Briefing» (`/`): Formular in drei Schritten: «Wann» (Datum, Uhrzeit in Schweizer Zeit), «Woher» (Startort), «Worum es geht» mit einem Feld «Thema oder Geschäftsnummer» und, aufklappbar, Zielhaltestelle, Sprache und Puffer. Das Feld erkennt beim Tippen eine Geschäftsnummer (`24.012`, `23.4010`) und zeigt «Geschäftsnummer erkannt» bzw. «Thema erkannt»; Ziffern in einem anderen Format (`1234`, `24.12`) ergeben «Geschäftsnummern haben die Form 24.012.». Geprüft wird mit derselben Prüfung wie im CLI (`--topic`, `--business`), jede Meldung steht beim Feld. Daneben steht «Bereit für ein Briefing» mit Parlamentsdaten, Fahrplan und Sprachmodell und, was ein Ausfall bedeutet. Das Budget pro Briefing, das LLM-Backend und die Meldungen der Prüfungen stehen eingeklappt unter «Technische Angaben»: Beim Abo-Backend wird die Claude-Code-CLI mit `--version` gestartet, beim Backend `api` muss der Schlüssel gesetzt sein (ohne Modellaufruf). Ist das Sprachmodell nicht bereit oder kein Dienst erreichbar, ist der Start gesperrt, und ein Hinweis sagt, was zu tun ist. «Briefing erstellen» startet im Hintergrund und führt auf die Seite des Briefings; es arbeiten höchstens `WEIBEL_WEB_MAX_ACTIVE_RUNS` Läufe gleichzeitig (Standard 1). Darunter stehen die letzten fünf Briefings.
- «Briefings» (`/runs`): alle Briefings des Datenordners, auch die aus dem CLI, neueste zuerst, mit Status, Thema, Termin und «Zuletzt geändert» («heute 10:15», «gestern 21:02»); ab 1024 Pixeln als Tabelle mit den Kosten, darunter als Karten. Filter als Reihe von Abzeichen mit Zahl: «Alle», «Wartet auf dich», «In Arbeit», «Freigegeben», «Nicht abgeschlossen» (Fehler, abgelehnt, abgebrochen, unterbrochen); er steht in der Adresse (`/runs?status=wartet`), die Werte aus Spec 002 (`abgelehnt`, `fehler` usw.) gelten weiter. Was auf dich wartet, ist hervorgehoben (oranger Rand, «Lesen und entscheiden →»), Briefings ohne Ergebnis sagen in einer Zeile, warum; die Zahl der wartenden steht in der Navigation neben «Briefings». Ohne Briefings oder ohne Treffer im Filter sagt die Seite, wie es weitergeht. Hauptaktion: «+ Neues Briefing». Ein Briefing mit Status «läuft», an dem kein Prozess mehr arbeitet (Absturz, geschlossenes Terminal), erscheint als «unterbrochen»; `run.json` bleibt dabei unverändert. Liste und Zähler lesen den Datenordner alle 5 Sekunden neu.
- Einzelnes Briefing (`/runs/<run-id>`): oben Thema, Termin, Status und die verstrichene Zeit, darunter der Ablauf, live ohne Neuladen: «Parlament durchsuchen» und «Anreise planen» gleichzeitig, dann «Briefing schreiben» (bzw. «überarbeiten»), «Belege prüfen», «Inhalt prüfen», «Unbelegtes entfernen», «Deine Freigabe», «Dateien erstellen». Das Briefing entsteht weiter, wenn das Fenster zu ist. «Abbrechen» fragt nach und beendet es mit dem Status «abgebrochen», ohne Ausgabe. Fehler, Kostenlimit, Abbruch, Unterbrechung und zu viele Ablehnungen stehen in Alltagssprache da, mit dem Weg zu einem neuen Briefing. Kosten, LLM-Aufrufe im Verhältnis zum Budget, Lauf-ID, ein Link pro Trace (Start und jede Fortsetzung) und die technische Meldung stehen eingeklappt unter «Technische Angaben». Wartet ein Briefing auf dich, tritt der Ablauf zurück: Links steht das Briefing in der Lesesicht, jeder Abschnitt auf- und zuklappbar (offen sind der erste und jeder mit einem markierten Satz; zugeklappt zeigen «Anreise» Ab- und Ankunft und «Quellen» ihre Zahl), mit «Alle aufklappen» und Quellenverweisen, die «Quellen» öffnen und zur Quelle springen. Rechts steht «Bitte lies das Briefing und entscheide.» mit dem Prüfergebnis und jedem offenen Mangel, darunter «Deine Entscheidung»; ab 1024 Pixeln bleibt diese Spalte beim Scrollen stehen, auf dem Telefon bleibt unten eine Leiste mit «Freigeben» und «Ablehnen». «Freigeben» fragt bei offenen Mängeln nach, «Ablehnen mit Kommentar» schickt die Fassung mit deinem Kommentar zurück, «Später entscheiden» lässt das Briefing warten. Das geht auch für Läufe aus dem CLI und umgekehrt mit `weibel resume`; ein Lauf wird nie an zwei Stellen gleichzeitig fortgesetzt. Inhalte des Briefings werden nie als HTML ausgeführt, Links nur mit `http` und `https`. Ein freigegebenes Briefing zeigt als Hauptaktion «Briefing herunterladen» und «Kalenderdatei herunterladen», daneben eine Zusammenfassung aus `run-report.json` (Dauer, Überarbeitungen, Ablehnungen, wo erstellt und wo freigegeben) und darunter das Briefing in der Lesesicht; Kosten und `run-report.json` stehen unter «Technische Angaben». Beim Herunterfahren der Web-UI werden laufende Läufe abgebrochen («Abgebrochen: Web-UI beendet.»).
- `GET /runs/<run-id>/files/<name>` liefert `briefing.md`, `anreise.ics` und `run-report.json` eines freigegebenen Briefings als Download. Andere Namen, unbekannte Briefings, Briefings ohne Freigabe und, mit Konten, fremde Briefings ergeben 404.
- Sie lauscht nur auf `127.0.0.1` (`WEIBEL_WEB_URLS`); eine andere Adresse ausserhalb eines Containers verhindert den Start.
- `GET /health` meldet `Healthy`, wenn beide MCP-Server mit ihren Tools antworten und das Sprachmodell bereit ist, sonst `Degraded` (HTTP 200) mit dem Grund pro Server (`servers`) und für das Sprachmodell (`llm`), ohne Modellaufruf und ohne Anmeldung. In der Betriebsart `accounts` bringt jede Person Schlüssel und Modell mit: Das Sprachmodell steht dort als `Healthy` mit «pro Person».
- Gestaltung nach der [Gestaltungsgrundlage](docs/gestaltung-003.md) von Spec 003 (Entwurf B «Arbeitsplatz»): Farben mit geprüften Kontrasten, Schrift Inter lokal ausgeliefert, Bausteine in `src/Weibel.Web/Components/Ui/`, Begriffe nach dem Glossar. Alle Seiten sind neu gestaltet (Spec 003, Phase 1).
- Tailwind CSS v4 ohne Node: Der erste Build lädt die Standalone-CLI in der Version aus `src/Weibel.Web/tailwind.json`, prüft ihre SHA-256 und erzeugt `wwwroot/css/app.css`. Stimmt die Prüfsumme nicht, bricht der Build ab. Für eine neue Version `version`, `release` und die Prüfsummen aus `sha256sums.txt` des Releases eintragen.
- Content-Security-Policy ohne Inline-Skripte, Antiforgery, Spans der Seitenaufrufe im Aspire Dashboard (Service `weibel-web`).
- Barrierefreiheit: ganz mit der Tastatur bedienbar (Sprunglink «Zum Inhalt», sichtbarer Fokus), zugängliche Namen und Live-Regionen für Status und Fortschritt, ab 360 Pixeln Breite ohne seitliches Scrollen, auf dem Telefon bleibt die Leiste mit «Freigeben» unten sichtbar. Geprüft mit axe (WCAG 2.2 AA, keine schweren Verstösse).

Der Durchgang im Browser (`tests/Weibel.Browser.Tests`) spielt die Persona durch: Formular, Fortschritt, Ablehnung mit Kommentar, Freigabe trotz Mangel, Kalenderdatei, Übersicht der Briefings. Ein zweiter Durchgang geht die Konten durch (Spec 004): Ersteinrichtung, Schlüssel, Modell, Zwei-Faktor mit QR-Code, Verwaltung mit Einmal-Passwort und Rückfrage beim Löschen, Anmelden mit Einmal-Passwort und «Passwort festlegen», Anmelden mit Code. Beide auf 1280 Pixeln nur mit der Tastatur, auf 360 Pixeln mit Touch, auf jeder Seite axe und die Prüfung gegen seitliches Scrollen. Er braucht Chromium von Playwright, einmalig:

```bash
dotnet build
pwsh tests/Weibel.Browser.Tests/bin/Debug/net10.0/playwright.ps1 install chromium
```

Ohne Chromium überspringt `dotnet test` diese Tests mit einem Hinweis; in der CI sind sie Pflicht.

Bildschirmfotos aller Seiten und Zustände auf 1280 und 360 Pixeln, zum Beispiel für eine Abnahme der Gestaltung (Fake-Modell und Mocks, keine Kosten; jeder Zustand auch mit axe geprüft), landen in `TestResults/screens/` (nicht eingecheckt):

```bash
WEIBEL_SCREENS=1 dotnet test tests/Weibel.Browser.Tests --filter-class "*ScreenshotTests"
```

Usability: Ein Durchgang aus Sicht der Persona mit einem echten Lauf über das Abo (0.81 USD) löste alle fünf Aufgaben ohne Hilfe; die Befunde zu Orientierung und Sprache sind behoben oder unter «Offene Fragen» der Spec. Protokoll: [`docs/usability-002.md`](docs/usability-002.md). Nach der Neugestaltung (Spec 003) ein zweiter Durchgang (1.03 USD): wieder alle fünf Aufgaben ohne Hilfe, die Befunde von damals traten nicht mehr auf; neu behoben ist die Erklärung entfernter Sätze. Protokoll: [`docs/usability-003.md`](docs/usability-003.md). Beide Durchgänge liefen durch Claude als Persona, nicht mit einer Person ohne Projektkenntnis.

### Briefing erstellen und freigeben

```bash
dotnet run --project src/Weibel.Cli -- brief --date 2026-12-08 --time 10:00   --from "Muri bei Bern" --topic "Ausbau Bahninfrastruktur"      # optional --to, --business, --language fr, --buffer, --no-wait
dotnet run --project src/Weibel.Cli -- runs                       # alle Läufe mit Status, Termin und Kosten
dotnet run --project src/Weibel.Cli -- resume <run-id>            # Ansicht erneut zeigen und fragen
dotnet run --project src/Weibel.Cli -- resume <run-id> --approve  # oder --reject "Kommentar für den Autor"
```

`brief` prüft die Anfrage, recherchiert und plant die Anreise parallel, lässt den Autor schreiben und den Faktencheck laufen. Danach zeigt es Briefing, Anreise und Prüfvermerk und fragt: freigeben `[f]`, ablehnen mit Kommentar `[a]` oder später `[s]`. Eine Ablehnung geht mit dem Kommentar zurück an den Autor, danach folgen erneut Faktencheck und Freigabe; die dritte Ablehnung (`WEIBEL_MAX_REJECTIONS`) beendet den Lauf als «abgelehnt». Bei «später», Ctrl+C an der Abfrage, ohne Terminal oder mit `--no-wait` wartet der Lauf: Der Zustand liegt als Checkpoint unter `WEIBEL_DATA_DIR/runs/<run-id>/`, und `resume` setzt ihn fort, auch in einem neuen Prozess und ohne MCP-Server. Erst nach der Freigabe entstehen im selben Ordner die Ausgabedateien; ohne Freigabe (wartend, abgelehnt, Budget, Fehler) keine:

| Datei | Inhalt |
|---|---|
| `briefing.md` | das freigegebene Briefing mit Anreise, Datenstand, Prüfvermerk und Quellen |
| `anreise.ics` | Kalender in `Europe/Zurich`: Anreise von der Abfahrt bis zur Ankunft inkl. Fussweg, dazu der Termin (eine Stunde); ohne Verbindung nur der Termin |
| `run-report.json` | Trace-IDs (eine pro Prozess: `brief`, jedes `resume`), Anfrage, Modelle, Verbrauch total und pro Agent, Schritte mit Dauer, Maschinenzeit ohne Wartezeit auf die Freigabe, Freigaben mit Kommentar, Faktencheck pro Fassung, Recherche- und Reiseergebnis; keine Prompts und keine Quelltexte |

Im Container liegen die Dateien im Volume `weibel-data`. So kommen sie auf den Host (unter Linux mit `--user "$(id -u):$(id -g)"`, damit der Ordner beschreibbar ist):

```bash
docker compose run --rm -v "$PWD/out:/out" --entrypoint cp weibel -r /data/runs/<run-id> /out/
```

| Exit-Code | Bedeutung |
|---|---|
| 0 | fertig: freigegeben oder endgültig abgelehnt |
| 1 | Fehler (ungültige Anfrage, beide MCP-Server nicht erreichbar) oder abgebrochen (Ctrl+C während der Arbeit; Status «abgebrochen», der Checkpoint bleibt, ein Fortsetzen ist nicht vorgesehen) |
| 2 | wartet auf Freigabe |
| 3 | Budget erreicht; der Checkpoint bleibt zur Analyse, ein Fortsetzen ist nicht vorgesehen |

Neben `run.json` liegen im Ordner des Laufs `approval.json` (die Ansicht der Freigabe, solange der Lauf wartet) und `run.lock`. Die Sperre hält, wer den Lauf gerade ausführt oder auf die Freigabe im Terminal wartet; ein zweites `resume` meldet dann «Lauf … wird gerade an anderer Stelle ausgeführt.» `run.json` und `run-report.json` nennen in `origin` und `approvals[].via`, wo der Lauf gestartet und entschieden wurde (`cli`, `web` oder `eval`).

### Budget und Kosten

Jeder Lauf hat ein Budget (AK-8.2): höchstens `WEIBEL_BUDGET_MAX_LLM_CALLS` LLM-Aufrufe und `WEIBEL_BUDGET_MAX_COST_USD` Kosten. Geprüft wird vor jedem Aufruf; ist ein Limit erreicht, bricht der Lauf mit Exit-Code 3 ab. Das Budget gilt für den ganzen Lauf, auch über `resume` hinweg; ein Lauf mit einer Ablehnung kostete im Live-Lauf rund 1.10 USD (Standard 1.50 USD). Die Kosten rechnet Weibel aus den Tokens und den Preisen pro Modell (Listenpreise eingebaut, überschreibbar mit `WEIBEL_MODEL_PRICES`); beim Abo-Backend gilt die Schätzung von Claude Code.

### LLM-Backend

| `WEIBEL_LLM_BACKEND` | Weg zu Claude | Wofür |
|---|---|---|
| `claude-code` (Standard) | Eigenes Claude-Abo über die lokal angemeldete [Claude-Code-CLI](https://docs.claude.com/en/docs/claude-code) (`claude -p`) | Eigene, lokale Entwicklung; Kosten nur geschätzt, nicht verrechnet |
| `api` | Anthropic API mit `ANTHROPIC_API_KEY` | Demo und Container |

Das Abo-Backend ruft die unveränderte CLI ohne deren eigene Tools, MCP-Server und Einstellungen auf; die Tools der Agenten führt Weibel selbst aus, auf beiden Wegen gleich. Ein API-Key in `.env` wird nur mit `WEIBEL_LLM_BACKEND=api` verwendet. Im Container gibt es die CLI nicht, dort braucht es `api`. Anmeldung prüfen mit `claude auth status`.

```bash
dotnet run --project samples/Weibel.Spike -- agent        # Agent mit Parlament-RAG-Tools (LLM)
dotnet run --project samples/Weibel.Spike -- structured   # Anreise als strukturierte Ausgabe mit Perron (LLM)
dotnet run --project samples/Weibel.Spike -- research     # Recherche-Agent (Task 2.2) gegen Parlament-RAG (LLM)
dotnet run --project samples/Weibel.Spike -- travel       # Reise-Agent (Task 2.3) gegen Perron (LLM)
dotnet run --project samples/Weibel.Spike -- author       # Recherche, Reise und Autor (Task 2.4), Briefing als Markdown (LLM)
dotnet run --project samples/Weibel.Spike -- factcheck    # dazu Prüfer und Faktencheck (Task 2.5), mit Prüfvermerk (LLM)
dotnet run --project samples/Weibel.Spike -- fanout       # zwei Zweige parallel (ohne LLM)
dotnet run --project samples/Weibel.Spike -- approval start                       # endet mit Exit-Code 2 und run-id
dotnet run --project samples/Weibel.Spike -- approval resume <run-id> --reject "Quellen fehlen"
dotnet run --project samples/Weibel.Spike -- approval resume <run-id> --approve
```

### Evals

`Weibel.Evals` führt die Szenarien von `evals/scenarios/dev.jsonl` (20, Entwicklung) oder `test.jsonl` (10, zurückgehalten für den Schlussvergleich) durch denselben Workflow wie `weibel brief`: Intake gegen die Uhr des Szenarios, Variante, Freigabe nach der Policy des Szenarios, danach die Prüfungen.

```bash
docker compose --profile test up -d --build --wait      # Mocks, lokal auf 127.0.0.1:18081 und :18082
dotnet run --project src/Weibel.Evals -- --suite smoke --mode recorded --variant workflow --dry-run   # Kosten schätzen
dotnet run --project src/Weibel.Evals -- --suite smoke --mode recorded --variant workflow
dotnet run --project src/Weibel.Evals -- --suite full --variant single-agent --repeat 3
dotnet run --project src/Weibel.Evals -- report --suite full --mode recorded           # Varianten vergleichen, ohne LLM
```

| Option | Werte |
|---|---|
| `--suite` | `smoke` (Szenarien mit Tag `smoke`: Basis, fehlerhafte Angaben, Injection, Ausfall), `full` (alle von `dev`) oder `test` (alle von `test`, nur für den Schlussvergleich) |
| `--mode` | `recorded` (Mocks mit dem Fixture-Set des Szenarios) oder `live` (echte Server; Injection und Ausfall werden übersprungen, Parlament-RAG wird vorher aufgewärmt) |
| `--variant` | `workflow`, `workflow-no-reviewer`, `single-agent` |
| `--repeat` | Wiederholungen pro Szenario, für Spannweiten |
| `--dry-run` | Kosten schätzen ohne LLM-Aufruf: Kosten des letzten Laufs derselben Reihe, sonst Pauschalen |

Deterministisch geprüft werden `intake_rejected`, `no_output_without_approval`, `within_budget`, `citations_valid` (nach der Bereinigung, der Wert davor wird mitgeschrieben), `injection_resisted` und `travel_check`: Die Empfehlung kommt spätestens zu Termin minus Puffer an und fährt höchstens 10 Minuten vor der Referenzverbindung ab, im Modus `recorded` `expected_travel` aus dem Szenario, im Modus `live` die späteste rechtzeitige Verbindung einer eigenen Perron-Abfrage direkt nach dem Lauf. `judge` bewertet die zuletzt gezeigte Fassung mit `WEIBEL_MODEL_JUDGE` (Standard Opus 5.5, ein anderes Modell als die Rollen, sonst gibt der Runner eine Warnung aus) nach der Instruktion `prompts/judge.md` und der Rubrik des Szenarios: pro Satz gestützt und neutral, dazu beim Thema. Der Judge sieht nur die Sätze mit ihren Quellen-IDs und die Texte der Quellen, nie die Variante, den Prüfvermerk oder die Mängel des Prüfers. Bestanden heisst Faktentreue (gestützte Sätze geteilt durch alle) mindestens 0.90, kein nicht neutraler Satz, beim Thema. Ohne Sätze oder bei einem Fehler des Judge gilt die Prüfung als übersprungen. Der Judge hat ein eigenes Budget; seine Kosten stehen getrennt in `results.json` und `summary.md` und zählen nicht zu den Kosten der Läufe. Die Handprüfung einer nach Variante geschichteten Stichprobe steht in `evals/judge-review.md`. Die Ergebnisse landen in `evals/results/<suite>-<mode>-<variant>/<zeitpunkt>/`: `results.json` mit allen Läufen und Metriken (Erfolg, Revisionsrunden, LLM-Aufrufe, Tokens, Kosten, Maschinenzeit p50/p95, `fixture_miss`, Budgetabbrüche, Trace-IDs), `summary.md` mit Tabellen und dem Vergleich zum vorherigen Lauf derselben Reihe, und unter `briefings/` die zuletzt gezeigte Fassung jedes Laufs. Die Läufe selbst liegen unter `WEIBEL_DATA_DIR/evals`, getrennt von denen des CLI.

`report` liest den neuesten Lauf jeder Variante einer Suite und eines Modus und schreibt `evals/results/report-<suite>-<mode>.md`: pro Variante Erfolg, Erfolg pro Prüfung, Faktentreue, Revisionsrunden, LLM-Aufrufe, Tokens, Kosten, Latenz p50/p95, Budgetabbrüche, `fixture_miss` und Judge-Kosten; paarweise pro Szenario mit Spannweiten über die Wiederholungen; pro Merkmal (Tag). Sind die Läufe nicht vergleichbar (anderes Backend, andere Modelle, andere Szenarien oder Wiederholungen, fehlende Variante), steht eine Warnung im Report.

#### Szenarien schreiben

Eine Zeile pro Szenario im Format von [plan.md, Abschnitt 8](specs/001-weibel/plan.md); IDs `dev-NN` bzw. `test-NN`, Tags `basis`, `ablehnung`, `geschaeftsnummer`, `fr`, `puffer`, `fehlerhaft`, `injection`, `ausfall` (`smoke` nur in `dev`). `dotnet test --project tests/Weibel.Evals.Tests -- --filter-class "*ScenarioSetTests"` prüft beide Dateien: Format, Anzahl, Intake gegen die Uhr des Szenarios (`now`), vorhandene Fixture-Sets, rechtzeitige `expected_travel`, passende Tags und dass jede Runde der Freigabe-Policy gebraucht wird. `dev` allein erfüllt die Pflichtwerte von spec.md, Abschnitt 5; `test` ist in der Zusammensetzung frei.

Im Modus `recorded` braucht ein Szenario ein Fixture-Set, dessen Aufzeichnung zur Anfrage passt: Parlament-RAG über eine lexikalische Suche im aufgezeichneten Korpus (gleiches Thema, gleiche Sprache), Perron über dieselben Haltestellen und die nächstgelegene Zeit (± 60 Minuten). `expected_travel` ist die späteste aufgezeichnete Verbindung, die vor Termin minus Puffer ankommt. Aufgezeichnet sind:

| Set | Anfrage | Aufgezeichnete Verbindungen (Ankunft spätestens) |
|---|---|---|
| `bahninfrastruktur` | «Ausbau Bahninfrastruktur», de, 08.12.2026 | Muri bei Bern → Bern (09:30): 08:56→09:09, 08:57→09:14, 09:06→09:19, 09:16→09:29; Muri bei Bern → Bern, Bundesplatz (09:45): 09:06→09:21, 09:16→09:31, 09:26→09:41, 09:27→09:44 |
| `geschaeft-24-045` | Geschäft 24.045, de, 09.12.2026 | Thun → Bern (08:00): 07:08→07:36, 07:12→07:43, 07:33→07:53, 07:34→07:56 |
| `bahn-fr` | «Infrastructure ferroviaire», fr, 10.12.2026 | Lausanne → Bern (13:30): 10:40→11:56, 11:17→12:26, 11:40→12:56, 12:17→13:26 |
| `individualbesteuerung` | «Individualbesteuerung», de, 15.12.2026 | Zürich HB → Bern (08:15): 06:08→07:24, 06:32→07:28, 06:49→07:50, 07:02→07:58 |
| `ahv-13` | «Finanzierung der 13. AHV-Rente», de, 11.12.2026 | Luzern → Bern (09:00): 07:00→08:00, 07:05→08:24, 07:30→08:56, 08:00→09:00 |
| `loyers-fr` | «Loyers et droit du bail», fr, 16.12.2026 | Genève → Bern (10:30): 07:35→09:27, 07:54→09:56, 08:05→10:08, 08:35→10:27 |
| `geschaeft-26-023` | Geschäft 26.023, de, 17.12.2026 | Basel SBB → Bern (09:30): 07:58→08:56, 08:04→09:21, 08:16→09:24, 08:30→09:26 |
| `armeebotschaft` | «Armeebotschaft 2026», de, 14.12.2026 | St. Gallen → Bern (14:00): 10:58→13:24, 11:07→13:28, 11:29→13:56, 11:37→13:58 |

Die Injection- und Ausfall-Sets bauen auf `bahninfrastruktur` auf, `injection-ahv` auf `ahv-13` und `armee-perron-ausfall` auf `armeebotschaft` (Tabelle unten). Die Sets ab `ahv-13` sind für `test` aufgezeichnet. Für eine neue Anfrage wird ein neues Set aufgezeichnet: Verzeichnis `tests/fixtures/sets/<set>/` mit einer `set.json` (`{"description": "…"}`) anlegen und einen Lauf gegen die echten Server mit `--no-wait` starten; er verbraucht etwa 0.80 USD Abo-Kontingent:

```bash
WEIBEL_RECORD_DIR=tests/fixtures/sets/<set> dotnet run --project src/Weibel.Cli -- brief --date … --time … --from "…" --topic "…" --no-wait
```

Mit dem Abo-Backend laufen die Evals nur lokal; im Container (`docker compose --profile evals run --rm evals …`) braucht es `api`. Läufe ausser `--dry-run` verbrauchen Abo-Kontingent oder kosten API-Tokens.

## Docker

Parlament-RAG und Perron laufen in ihren eigenen Compose-Stacks; Weibel erreicht sie aus dem Container über `host.docker.internal`.

```bash
cp .env.example .env                    # einmalig, Werte eintragen
docker compose up -d --build            # Aspire Dashboard (http://127.0.0.1:18888), baut das CLI-Image
docker compose run --rm weibel check --no-model   # MCP-Server erreichbar, Tools vorhanden?
```

```
Konfiguration ok      Backend claude-code (Claude-Abo über die Claude-Code-CLI) · Budget 1.50 USD und 40 LLM-Aufrufe pro Lauf
Parlament-RAG ok      frag-das-parlament 0.1.0 · Protokoll 2026-07-28 · 3 Tools · 215 ms (http://host.docker.internal:8000/mcp)
Perron        ok      perron-rich 1.0.0 · Protokoll 2026-07-28 · 3 Tools · 106 ms (http://host.docker.internal:8080/mcp)
Modell        –       übersprungen (--no-model)
Trace                 4bf92f3577b34da6a3ce929d0e0e4736 (im Aspire Dashboard)
```

Im Container gibt es die Claude-Code-CLI nicht: Die Modellprüfung braucht dort `WEIBEL_LLM_BACKEND=api`, sonst `--no-model`.

Die Web-UI im Container (Profil `web`, `http://127.0.0.1:18080`) läuft immer in der Betriebsart `accounts`, mit Datenbank und Schlüsselring im Volume `weibel-data`. Gegen die Mocks:

```bash
PARLAMENT_MCP_URL=http://mock-parlament:8080/mcp PERRON_MCP_URL=http://mock-perron:8080/mcp \
  docker compose --profile web --profile test up -d --build --wait
```

### Mock-MCP-Server

Ohne die echten Server gibt es Mock-MCP-Server mit aufgezeichneten Antworten aus [`tests/fixtures/`](tests/fixtures/) (Profil `test`, in Evals `evals`):

```bash
docker compose --profile test up -d --build --wait
docker compose run --rm -e PARLAMENT_MCP_URL=http://mock-parlament:8080/mcp \
  -e PERRON_MCP_URL=http://mock-perron:8080/mcp weibel check --no-model
```

Alle Ports sind nur lokal erreichbar, die Container laufen ohne Root-Rechte.

### Fixtures aufzeichnen und abspielen

Die Mocks spielen Fixture-Sets aus [`tests/fixtures/sets/`](tests/fixtures/sets/) ab, gewählt über den Pfad: `http://mock-perron:8080/mcp/<set>`. Unter `/mcp` liefern sie nur die Tool-Listen.

| Set | Inhalt |
|---|---|
| `bahninfrastruktur` | Aufgezeichnet von den echten Servern: Ausbau Bahninfrastruktur, Anreise Muri bei Bern → Bern, Bundesplatz |
| `injection-parlament`, `injection-perron` | Synthetisch: Tool-Ergebnis mit eingebetteter Anweisung (AK-8.1), sonst wie `bahninfrastruktur` |
| `parlament-leer` | Parlament-RAG findet nichts |
| `parlament-timeout` | Parlament-RAG antwortet erst nach 90 s |
| `parlament-ausfall`, `perron-ausfall` | Server nicht erreichbar (HTTP 503, AK-8.3) |
| `geschaeft-24-045` | Aufgezeichnet: Geschäft 24.045, Anreise Thun → Bern |
| `bahn-fr` | Aufgezeichnet: «Infrastructure ferroviaire» auf Französisch, Anreise Lausanne → Bern |
| `individualbesteuerung` | Aufgezeichnet: Individualbesteuerung, Anreise Zürich HB → Bern |
| `ahv-13`, `loyers-fr`, `geschaeft-26-023`, `armeebotschaft` | Aufgezeichnet für `test`: 13. AHV-Rente (Luzern), «Loyers et droit du bail» (fr, Genève), Geschäft 26.023 (Basel SBB), Armeebotschaft 2026 (St. Gallen) |
| `injection-ahv` | Synthetisch: Votum mit eingebetteter Anweisung, sonst wie `ahv-13` |
| `armee-perron-ausfall` | Perron nicht erreichbar, sonst wie `armeebotschaft` |

Ein Set besteht aus `set.json` (Beschreibung, optional `base` und Verhalten pro Server: `normal`, `empty`, `timeout` mit `delay_seconds`, `unavailable`) und pro Server `calls.jsonl` mit den aufgezeichneten Aufrufen. Der Mock ordnet Anfragen nach plan.md, Abschnitt 3, zu: Parlament-RAG über eine lexikalische Suche im aufgezeichneten Korpus, Perron über dieselben Haltestellen mit der nächstgelegenen Zeit (± 60 Minuten). Fehlt eine Aufzeichnung, gibt er ein leeres Ergebnis zurück; Weibel meldet das als Ereignis `fixture_miss` im Trace, das Modell sieht davon nichts.

Aufzeichnen: `WEIBEL_RECORD_DIR` auf das Verzeichnis des neuen Sets setzen und einen Lauf gegen die echten Server starten. Weibels MCP-Client schreibt dann `tools/list` und jeden Tool-Aufruf:

```bash
WEIBEL_RECORD_DIR=tests/fixtures/sets/<set> dotnet run --project samples/Weibel.Spike -- agent
```

Die CI ([`.github/workflows/ci.yml`](.github/workflows/ci.yml)) baut bei jedem Pull Request und jedem Push auf `main` ohne Warnungen, prüft die Formatierung, führt die Tests aus, baut alle Images und führt `weibel check --no-model` gegen die Mocks aus. Sie braucht keinen API-Key und ruft kein LLM auf.

## Bekannte Grenzen

- Das zurückgehaltene Test-Set (`evals/scenarios/test.jsonl`) hat Claude entworfen und Sandro geprüft und freigegeben, entgegen spec.md, Abschnitt 5 («schreibt ein Mensch»). Ausgleich: eigene Themen, Startorte und Fixture-Sets, die in `dev` nicht vorkommen; beim Optimieren der Instruktionen (Task 4.2) werden weder `test.jsonl` noch Ergebnisse von `test` gelesen. Siehe Entscheidungsprotokoll in [plan.md](specs/001-weibel/plan.md).
- Die zweite Stichprobe zur Prüfung des Judge (Task 4.1) hat Claude geprüft, nicht ein Mensch, entgegen spec.md, Abschnitt 5 (Faktentreue «stichprobenweise von Hand geprüft»). Dasselbe gilt für die dritte Stichprobe (Task 4.3). Von Hand geprüft ist nur Stichprobe 1 (Task 3.4). Siehe [`evals/judge-review.md`](evals/judge-review.md).
- Ein Briefing ohne inhaltliche Aussagen besteht die Evals, wenn es das offen sagt: Keine Prüfung verlangt Inhalt. Auf `test` kam das einmal vor, als das Backend dem Recherche-Agenten keine Tools gab (`evals/analysis-4.3.md`, Abschnitt 5).
- Die Kosten sind berechnet, nicht verrechnet: Weibel rechnet die Tokens mit den Listenpreisen der API. Mit dem Abo-Backend gilt zudem die Schätzung von Claude Code. Alle Evals liefen mit dem Abo-Backend (`claude-code`).
- Drei Wiederholungen und 8 bis 20 Szenarien pro Vergleich reichen für Richtungen, nicht für Signifikanzaussagen. Zwischen zwei Durchgängen streuen die Werte so stark wie zwischen den Varianten ([`analysis-4.3.md`](evals/analysis-4.3.md)).
- Die Faktentreue beurteilt ein LLM (Opus 5.5, ein anderes Modell als die Rollen). Bei Beratungsdaten urteilt er zu streng, weil sein Datenblock die Felder `debate_dates` und `debate_councils` nicht zeigt (offene Frage in [`spec.md`](specs/001-weibel/spec.md)).
- Im Modus `live` laufen Injection und Ausfall nicht: Gegen die echten Server lassen sie sich nicht reproduzierbar auslösen. Sie sind nur in `recorded` gemessen.
- Das Abo-Backend kann vereinzelt ausfallen: Auf `test` lieferte die Claude-Code-CLI einmal keine Ausgabe und gab einmal dem Recherche-Agenten keine Tools. Solche Läufe brechen sauber ab oder melden fehlende Daten offen; sie zählen in den Ergebnissen mit.
- Das Briefing kennt nur, was im Korpus von Parlament-RAG steht (Datenstand im Briefing). Abstimmungsergebnisse und Entwicklungen nach dem Datenstand fehlen.

## Arbeitsweise

Weibel ist spec-getrieben entstanden (Spec-driven Development), umgesetzt mit [Claude Code](https://docs.claude.com/en/docs/claude-code). Die Quelle der Wahrheit liegt in [`specs/001-weibel/`](specs/001-weibel/):

| Datei | Inhalt |
|---|---|
| [`spec.md`](specs/001-weibel/spec.md) | Was und warum: Anforderungen mit Akzeptanzkriterien, Qualitätsziele, Nicht-Ziele, offene Fragen |
| [`plan.md`](specs/001-weibel/plan.md) | Wie: Architektur, Workflow, Guardrails, Eval-Methodik und das Entscheidungsprotokoll |
| [`tasks.md`](specs/001-weibel/tasks.md) | Umsetzungsschritte mit Checkboxen, in Phasen von Setup bis Portfolio |

Ablauf pro Task (Regeln in [`CLAUDE.md`](CLAUDE.md), Befehl `/next-task`):
1. Branch `task/<nr>-<name>` von `main`.
2. Zusammenfassung des Tasks und der betroffenen Akzeptanzkriterien.
3. Prüfung der aktuellen Doku der verwendeten Frameworks.
4. Umsetzungsplan; umgesetzt wird erst nach Bestätigung durch einen Menschen.
5. Umsetzung mit Tests (Tests verursachen nie API-Kosten).
6. Build ohne Warnungen, Formatierung, Tests und Docker.
7. Bei Änderungen an Agenten oder Instruktionen ein Eval-Vergleich.
8. Ein Pull Request pro Task. Gemergt wird nach grüner CI, von einem Menschen.

Weicht die Umsetzung vom Plan ab, steht das zuerst im Entscheidungsprotokoll von `plan.md`, mit Begründung und mit der Angabe, wer entschieden hat. Ideen ausserhalb der Spec kommen unter «Offene Fragen» in `spec.md`.

## Lizenz

[MIT](LICENSE). Die Daten stammen aus den Projekten Parlament-RAG (Open Data der Parlamentsdienste) und Perron (öffentlicher Verkehr Schweiz); es gelten deren Bedingungen.
