# Tasks 001 – Weibel

Immer nur einen Task gleichzeitig bearbeiten. Ein Task ist erst erledigt, wenn die Definition of Done in `CLAUDE.md` erfüllt ist.

## Phase 0 – Setup

- [x] 0.0 MCP-Endpunkt in Parlament-RAG (`C:\code\vibe\python-proj\parlament-rag`, dort eigener Branch ab aktuellem `main`, Tests und PR): FastMCP mit Streamable HTTP im FastAPI-App unter `:8000/mcp`, Tools `search_debates`, `get_document`, `get_business` ohne LLM-Aufruf (plan.md, Abschnitt 3); Service `web` dort auf Host-Port 8090, README dort anpassen. Danach exakte Schemas beider MCP-Server in plan.md, Abschnitt 3, eintragen
- [x] 0.1 Repo-Grundgerüst: Solution mit den Projekten gemäss CLAUDE.md, `global.json`, `Directory.Build.props` (Nullable, TreatWarningsAsErrors), `Directory.Packages.props`, `.editorconfig`, `.gitignore`, `.env.example`, README-Skelett, MIT-Lizenz. GitHub-Repo anlegen und ersten Stand auf `main` pushen (Ausnahme vom Branch-Prinzip, da `main` noch nicht existiert)
- [x] 0.2 Docker: Dockerfiles (Non-Root), `docker-compose.yml` mit `weibel`, `aspire-dashboard`, `mock-parlament`, `mock-perron`, `evals` (Profile), `.dockerignore`, `extra_hosts` für `host.docker.internal`. CLI-Befehl `weibel check` (vorerst nur MCP-Verbindung)
- [x] 0.3 GitHub Actions: Build, Format, Tests, Compose-Build, Smoke-Test `weibel check` gegen die Mocks

## Phase 1 – Grundlagen

- [x] 1.1 Spike Agent Framework: Agent mit Claude, MCP-Tools über den MCP-Client, strukturierte Ausgabe mit Anthropic, Mini-Workflow mit Fan-out (Parallelität messen), Request/Response für eine Freigabe, dateibasierter Checkpoint (`FileSystemJsonCheckpointStore`) und Fortsetzen in einem neuen Prozess. APIs und Paketnamen verifizieren, Ergebnis in plan.md, Abschnitt 2, nachtragen. Spike-Code danach entfernen oder unter `samples/` ablegen
- [x] 1.2 Replay-Mock-MCP-Server (eine Anwendung, zwei Instanzen, `tools/list` aus der Fixture) mit der Zuordnungsstrategie aus plan.md, Abschnitt 3, und `fixture_miss`; Aufzeichnungs-Decorator im MCP-Client (`WEIBEL_RECORD_DIR`). Zusätzliche Fixtures für Injection, Timeout, leere Ergebnisse und nicht erreichbaren Server
- [x] 1.3 Konfiguration (Options-Pattern mit Validierung), Modelle pro Rolle, Preise pro Modell, Fake-Chat-Client für Tests, Budget-Middleware für Kosten und Anzahl LLM-Aufrufe (AK-8.2), Modellprüfung in `weibel check` mit Schalter `--no-model` (CI-Smoke-Test darauf umstellen), OpenTelemetry-Export ins Aspire Dashboard (AK-9.1)

## Phase 2 – Agenten und Workflow

- [x] 2.1 Anfrage-Modell und Intake ohne LLM mit injizierbarer Uhr (AK-1.1 bis AK-1.3)
- [x] 2.2 Recherche-Agent mit Allowlist (Filter und Middleware) und strukturierter Ausgabe inkl. Datenstand (AK-2.1 bis AK-2.3)
- [x] 2.3 Reise-Agent mit Allowlist und strukturierter Ausgabe, späteste realistische Verbindung (AK-3.1 bis AK-3.3)
- [x] 2.4 Autor-Agent mit festen Abschnitten, Zitaten und Datenstand (AK-4.1 bis AK-4.5)
- [x] 2.5 Faktencheck: deterministische Prüfung, Prüf-Agent, Revisionsschleife, Bereinigung (AK-5.1 bis AK-5.4)
- [x] 2.6 Workflow-Graph mit Fan-out/Fan-in, Schleifen, Freigabe im Terminal, Ablehnungen, Checkpoints, `weibel resume` (interaktiv, `--approve`, `--reject`), `weibel runs`, Exit-Codes (AK-6.1 bis AK-6.4)
- [x] 2.7 Ausgabe: `briefing.md`, `anreise.ics`, `run-report.json` mit Trace-ID (AK-7.1, AK-7.2, AK-9.2)
- [x] 2.8 Guardrails: Injection-Tests mit Fixtures und Canary-String, Teilresultat bei Ausfall eines MCP-Servers (AK-8.1, AK-8.3)
- [x] 2.9 Varianten `single-agent` und `workflow-no-reviewer` mit identischem Rahmen (plan.md, Abschnitt 1)

## Phase 3 – Evals

- [x] 3.1 Szenario-Set v1: 12 Szenarien `dev`, darin je mindestens 2 französisch, fehlerhaft, Injection, Ausfall, Ablehnung (Merkmale dürfen sich überlappen), jedes mit fester Uhr. Entwurf von Claude, Prüfung und Freigabe durch Sandro (Entscheidungsprotokoll); Claude prüft Format und Abdeckung mit Tests
- [ ] 3.2 Eval-Runner mit Modi `recorded` und `live`, Varianten `workflow`, `workflow-no-reviewer` und `single-agent`, Freigabe-Policy, deterministische Prüfungen, `--dry-run`, Vergleich mit letztem Lauf (AK-10.1 bis AK-10.3)
- [ ] 3.3 Reiseprüfung `travel_check`: Referenz aus dem Szenario (`recorded`) bzw. Referenzabfrage an Perron direkt nach dem Lauf (`live`), mit Toleranz
- [ ] 3.4 Judge-Prüfungen mit Rubrik und eigenem Modell, blind für die Variante; Stichprobe von Hand nach Variante geschichtet dokumentieren
- [ ] 3.5 Szenario-Set auf 20 `dev` und 10 `test` ausbauen (Sandro schreibt), Report mit Tabellen

## Phase 4 – Auswertung

- [ ] 4.1 Vergleich auf `dev` im Modus `recorded`: `single-agent`, `workflow-no-reviewer`, `workflow`, 3 Wiederholungen. Kosten vorher mit `--dry-run` schätzen und bestätigen lassen
- [ ] 4.2 Fehler anhand der Traces analysieren und Instruktionen gezielt verbessern, höchstens 3 Iterationen pro Variante, dokumentiert
- [ ] 4.3 Schlussvergleich auf `test`, Modus `live` und `recorded`, 3 Wiederholungen. Danach keine Optimierung mehr auf `test`

## Phase 5 – Portfolio

- [ ] 5.1 README: Leitfrage und Antwort, Architektur- und Workflow-Diagramm, Screenshot eines Traces im Aspire Dashboard, Beispiel-Briefing, Ergebnistabellen, Guardrails, bekannte Grenzen, Verweise auf Parlament-RAG und Perron, Hinweis auf den SDD-Workflow
- [ ] 5.2 Kurzes Video oder GIF eines Laufs mit Freigabe
