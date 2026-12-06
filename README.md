# Weibel

[![CI](https://github.com/juandroo1/weibel/actions/workflows/ci.yml/badge.svg)](https://github.com/juandroo1/weibel/actions/workflows/ci.yml)

Ein Multi-Agent-System in .NET, das einen Termin im Bundeshaus vorbereitet: Aus Datum, Uhrzeit, Startort und Thema oder Geschäftsnummer erstellt es ein Briefing mit Quellenangaben und einen Anreiseplan. Ein Faktencheck prüft das Briefing, und ein Mensch gibt es frei, bevor etwas ausgegeben wird.

> **Status:** im Aufbau. Umsetzung nach [`specs/001-weibel/tasks.md`](specs/001-weibel/tasks.md).

## Leitfrage

Lohnt sich Multi-Agent? Was bringen Rollentrennung und Faktencheck-Schleife bei Qualität, Kosten und Latenz im Vergleich zu einem einzelnen Agenten mit allen Tools? Gemessen wird mit Szenario-Evals in drei Varianten: `single-agent`, `workflow-no-reviewer` und `workflow`. Antwort und Ergebnistabellen folgen, sobald die Evals gelaufen sind.

Die Szenarien stehen in [`evals/scenarios/`](evals/scenarios/), eines pro Zeile im Format von plan.md, Abschnitt 8. `dev.jsonl` enthält 12 Szenarien zum Entwickeln (Basis, Geschäftsnummer, Französisch, anderer Puffer, fehlerhafte Angaben, Injection, Ausfall eines Servers, Ablehnungen), jedes mit fester Uhr und eigenem Fixture-Set. Das zurückgehaltene Test-Set folgt mit Task 3.5.

## Architektur

```
weibel brief / resume (CLI) · Weibel.Evals
          │
   Intake (deterministisch)
          │
   ┌──────┴──────────┐          parallel
Recherche-Agent   Reise-Agent
   │ MCP              │ MCP
Parlament-RAG     Perron
   └──────┬──────────┘
     Autor-Agent  ◄── Mängel ── Faktencheck (deterministisch + Prüf-Agent)
          │
     Freigabe durch einen Menschen (Checkpoint)
          │
     briefing.md · anreise.ics · run-report.json
```

Für die Evals gibt es drei Varianten mit gleichem Rahmen (Faktencheck mit Revisionsschleife, Freigabe, Ausgabe, gleiches Modell und Budget):

| Variante | Agenten | Prüf-Agent |
|---|---|---|
| `workflow` | Recherche, Reise, Autor, Prüfer | ✓ |
| `workflow-no-reviewer` | Recherche, Reise, Autor | – |
| `single-agent` | ein Agent mit allen Tools beider MCP-Server (`prompts/single.md`, `WEIBEL_MODEL_SINGLE`); überarbeitet ohne Tools | – |

`brief` startet immer `workflow`; die anderen Varianten wählt der Eval-Runner. Die Variante steht in `run.json` und `run-report.json`.

- **Agenten und Workflow:** [Microsoft Agent Framework](https://github.com/microsoft/agent-framework) 1.28 mit Claude über die Anthropic API.
- **Daten:** ausschliesslich über MCP: Debatten und Geschäfte aus [Parlament-RAG](https://github.com/juandroo1/Parlament-RAG), Verbindungen des öffentlichen Verkehrs aus [Perron](https://github.com/juandroo1/perron).
- **Observability:** OpenTelemetry, Traces im Aspire Dashboard.
- **Guardrails:** Tool-Allowlist pro Agent, Tool-Ergebnisse gelten als Daten und nicht als Anweisungen, Budget pro Lauf, keine Ausgabe ohne Freigabe.
  - Jede Instruktion trägt eine geheime Kennung (Canary). Tool-Aufrufe mit ihr werden verweigert, Erkenntnisse, Sätze und Notizen mit ihr verworfen. Steht sie trotzdem im Briefing, bricht der Lauf vor der Freigabe ab.
  - Verbindungen, deren Perron-Ergebnis nicht zum verlangten Ziel führt, entfernt der Faktencheck. Termin und Ort im Kalender kommen aus der Anfrage, nie vom Modell.
  - Fällt Parlament-RAG aus, entsteht ein Briefing nur mit Anreise, ohne Faktencheck; fällt Perron aus, eines ohne Anreise. Beides steht als Vermerk oben im Briefing und unter `outages` in `run-report.json`. Als ausgefallen gilt ein Server, der beim Start nicht erreichbar ist oder bei dem jeder Tool-Aufruf scheitert (Timeout `WEIBEL_MCP_TIMEOUT_SECONDS`).

## Projektstruktur

| Projekt | Inhalt |
|---|---|
| `Weibel.Core` | Modelle, Konfiguration, Budget, Telemetrie, MCP-Anbindung |
| `Weibel.Agents` | Agenten mit Instruktionen, Tool-Allowlists und Ausgabeschemas |
| `Weibel.Workflow` | Workflow-Graph, Faktencheck, Freigabe, Checkpoints, Ausgabe |
| `Weibel.Cli` | CLI `weibel` (`brief`, `resume`, `runs`, `check`) |
| `Weibel.Evals` | Eval-Runner, Prüfungen, Judge, Report |
| `Weibel.Mocks` | Replay-Mock-MCP-Server für Tests und Evals |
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
| 1 | Fehler (ungültige Anfrage, beide MCP-Server nicht erreichbar, Abbruch während der Arbeit) |
| 2 | wartet auf Freigabe |
| 3 | Budget erreicht; der Checkpoint bleibt zur Analyse, ein Fortsetzen ist nicht vorgesehen |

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

### Traces

Jeder Befehl ist ein Trace im Aspire Dashboard (`http://127.0.0.1:18888`), mit Spans pro Workflow-Schritt (`invoke_workflow`, `executor.process`), pro Agent, pro LLM-Aufruf (Modell, Dauer, Tokens), pro MCP-Tool-Aufruf, für den Faktencheck und die Freigabe (AK-9.1). `brief` und jedes `resume` sind je ein Trace; `run.json` führt ihre IDs. Lokale Läufe ohne Docker exportieren mit `OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317` ins Dashboard. Prompts, Antworten und Tool-Argumente stehen nur mit `WEIBEL_TRACE_SENSITIVE=true` im Trace.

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

## Ergebnisse (Zwischenstand)

Vergleich auf `dev` (20 Szenarien, Modus `recorded`, 3 Wiederholungen), vor (Task 4.1, 04.12.2026) und nach der Optimierung der Instruktionen (Task 4.2, 05.12.2026):

| | `single-agent` | `workflow-no-reviewer` | `workflow` |
|---|---|---|---|
| Erfolg | 87 % → 92 % | 85 % → 98 % | 90 % → 98 % |
| Faktentreue (Sätze, Judge) | 0.957 → 0.988 | 0.937 → 0.974 | 0.962 → 0.985 |
| Nicht neutrale Sätze | 3 → 0 | 5 → 0 | 5 → 0 |
| Kosten pro Lauf | 0.17 → 0.16 USD | 0.29 → 0.27 USD | 0.42 → 0.44 USD |
| Latenz p50 | 34 → 26 s | 49 → 46 s | 84 → 83 s |
| Timeout von Parlament-RAG (dev-19) | 1/3 → 0/3 | 3/3 | 3/3 |

Kurz: Die Instruktionen bewegen mehr als die Architektur. Zwei Iterationen haben jede Variante stärker verbessert, als sich die Varianten vorher unterschieden. Der Prüf-Agent senkt den Anteil nicht gestützter Sätze weiterhin (2.6 % → 1.5 %). Der Single-Agent ist ähnlich faktentreu, günstiger und schneller, schreibt aber kürzere Briefings und scheitert, wenn ein Server ausfällt. Report: [`evals/results/report-full-recorded.md`](evals/results/report-full-recorded.md), Auswertungen: [`evals/analysis-4.1.md`](evals/analysis-4.1.md) (Fehlerklassen) und [`evals/analysis-4.2.md`](evals/analysis-4.2.md) (Iterationen).

Schlussvergleich auf dem zurückgehaltenen Test-Set `test` (Task 4.3, 05./06.12.2026), 3 Wiederholungen. Modus `recorded` mit 10 Szenarien gegen die Mocks, Modus `live` mit 8 Szenarien gegen Parlament-RAG und Perron; Injection und Ausfall laufen nur in `recorded`. Danach wird auf `test` nicht mehr optimiert.

| | `single-agent` | `workflow-no-reviewer` | `workflow` |
|---|---|---|---|
| Erfolg (`recorded` / `live`) | 97 % / 96 % | 90 % / 92 % | 90 % / 100 % |
| Nicht gestützte Sätze (`recorded` / `live`) | 1.6 % / 1.7 % | 4.5 % / 3.2 % | 3.5 % / 0.5 % |
| Nicht neutrale Sätze (`recorded` / `live`) | 1 / 0 | 0 / 0 | 1 / 0 |
| Kosten pro Lauf mit LLM (`recorded` / `live`) | 0.48 / 0.66 USD | 0.77 / 0.72 USD | 0.81 / 0.90 USD |
| Latenz p50 (`recorded` / `live`) | 57 / 62 s | 63 / 58 s | 82 / 85 s |
| Budgetabbrüche (`recorded` / `live`) | 0 / 0 | 3 / 0 | 2 / 0 |

Kurz: Die Neutralitätsregeln tragen auch auf neuen Themen. Bei der Faktentreue ist `test` etwas schwächer als `dev`; ein Teil davon sind Beratungsdaten, die im Tool-Ergebnis stehen, die der Judge aber nicht sieht. Eine Rangfolge der Varianten lässt sich nicht festlegen: In `recorded` liegt der Single-Agent vorn, in `live` `workflow`. Der Unterschied zwischen den Modi ist so gross wie der zwischen den Varianten. Stabil ist nur, dass der Prüf-Agent die nicht gestützten Sätze gegenüber dem Workflow ohne Prüfer senkt. Die Workflow-Varianten kosten auf `test` deutlich mehr als auf `dev` und brechen beim grossen Geschäft 26.023 (Bilaterale III) teils am Budget von 1.50 USD ab. Drei Wiederholungen reichen nicht für Signifikanzaussagen. Reports: [`evals/results/report-test-recorded.md`](evals/results/report-test-recorded.md), [`evals/results/report-test-live.md`](evals/results/report-test-live.md), Auswertung: [`evals/analysis-4.3.md`](evals/analysis-4.3.md).

## Bekannte Grenzen

- Das zurückgehaltene Test-Set (`evals/scenarios/test.jsonl`) hat Claude entworfen und Sandro geprüft und freigegeben, entgegen spec.md, Abschnitt 5 («schreibt ein Mensch»). Ausgleich: eigene Themen, Startorte und Fixture-Sets, die in `dev` nicht vorkommen; beim Optimieren der Instruktionen (Task 4.2) werden weder `test.jsonl` noch Ergebnisse von `test` gelesen. Siehe Entscheidungsprotokoll in [plan.md](specs/001-weibel/plan.md).
- Die zweite Stichprobe zur Prüfung des Judge (Task 4.1) hat Claude geprüft, nicht ein Mensch, entgegen spec.md, Abschnitt 5 (Faktentreue «stichprobenweise von Hand geprüft»). Dasselbe gilt für die dritte Stichprobe (Task 4.3). Von Hand geprüft ist nur Stichprobe 1 (Task 3.4). Siehe [`evals/judge-review.md`](evals/judge-review.md).
- Ein Briefing ohne inhaltliche Aussagen besteht die Evals, wenn es das offen sagt: Keine Prüfung verlangt Inhalt. Auf `test` kam das einmal vor, als das Backend dem Recherche-Agenten keine Tools gab (`evals/analysis-4.3.md`, Abschnitt 5).

## Arbeitsweise

Spec-driven Development: [`spec.md`](specs/001-weibel/spec.md) beschreibt Anforderungen und Akzeptanzkriterien, [`plan.md`](specs/001-weibel/plan.md) Architektur, Eval-Methodik und das Entscheidungsprotokoll, [`tasks.md`](specs/001-weibel/tasks.md) die Umsetzungsschritte. Umgesetzt mit Claude Code; Regeln in [`CLAUDE.md`](CLAUDE.md).

## Lizenz

[MIT](LICENSE). Die Daten stammen aus den Projekten Parlament-RAG (Open Data der Parlamentsdienste) und Perron (öffentlicher Verkehr Schweiz); es gelten deren Bedingungen.
