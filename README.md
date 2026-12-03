# Weibel

Ein Multi-Agent-System in .NET, das einen Termin im Bundeshaus vorbereitet: Aus Datum, Uhrzeit, Startort und Thema oder Geschäftsnummer erstellt es ein Briefing mit Quellenangaben und einen Anreiseplan. Ein Faktencheck prüft das Briefing, und ein Mensch gibt es frei, bevor etwas ausgegeben wird.

> **Status:** im Aufbau. Umsetzung nach [`specs/001-weibel/tasks.md`](specs/001-weibel/tasks.md).

## Leitfrage

Lohnt sich Multi-Agent? Was bringen Rollentrennung und Faktencheck-Schleife bei Qualität, Kosten und Latenz im Vergleich zu einem einzelnen Agenten mit allen Tools? Gemessen wird mit Szenario-Evals in drei Varianten: `single-agent`, `workflow-no-reviewer` und `workflow`. Antwort und Ergebnistabellen folgen, sobald die Evals gelaufen sind.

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

- **Agenten und Workflow:** [Microsoft Agent Framework](https://github.com/microsoft/agent-framework) 1.28 mit Claude über die Anthropic API.
- **Daten:** ausschliesslich über MCP: Debatten und Geschäfte aus [Parlament-RAG](https://github.com/juandroo1/Parlament-RAG), Verbindungen des öffentlichen Verkehrs aus [Perron](https://github.com/juandroo1/perron).
- **Observability:** OpenTelemetry, Traces im Aspire Dashboard.
- **Guardrails:** Tool-Allowlist pro Agent, Tool-Ergebnisse gelten als Daten und nicht als Anweisungen, Budget pro Lauf, keine Ausgabe ohne Freigabe.

## Projektstruktur

| Projekt | Inhalt |
|---|---|
| `Weibel.Core` | Modelle, Konfiguration, Budget, Telemetrie, MCP-Anbindung |
| `Weibel.Agents` | Agenten mit Instruktionen, Tool-Allowlists und Ausgabeschemas |
| `Weibel.Workflow` | Workflow-Graph, Faktencheck, Freigabe, Checkpoints, Ausgabe |
| `Weibel.Cli` | CLI `weibel` (`brief`, `resume`, `runs`, `check`) |
| `Weibel.Evals` | Eval-Runner, Prüfungen, Judge, Report |
| `Weibel.Mocks` | Replay-Mock-MCP-Server für Tests und Evals |

## Entwicklung

Voraussetzung: .NET SDK 10.0.404 (siehe `global.json`).

```bash
dotnet build -warnaserror
dotnet format --verify-no-changes
dotnet test
dotnet run --project src/Weibel.Cli -- --help
```

Konfiguration über `.env` (Vorlage: [`.env.example`](.env.example)). Docker, Mock-MCP-Server und CI folgen mit den nächsten Tasks.

## Arbeitsweise

Spec-driven Development: [`spec.md`](specs/001-weibel/spec.md) beschreibt Anforderungen und Akzeptanzkriterien, [`plan.md`](specs/001-weibel/plan.md) Architektur, Eval-Methodik und das Entscheidungsprotokoll, [`tasks.md`](specs/001-weibel/tasks.md) die Umsetzungsschritte. Umgesetzt mit Claude Code; Regeln in [`CLAUDE.md`](CLAUDE.md).

## Lizenz

[MIT](LICENSE). Die Daten stammen aus den Projekten Parlament-RAG (Open Data der Parlamentsdienste) und Perron (öffentlicher Verkehr Schweiz); es gelten deren Bedingungen.
