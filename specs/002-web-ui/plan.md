# Plan 002 – Weibel Web-UI

Bezieht sich auf: `spec.md` Version 0.1 (dieser Ordner) und Spec 001 Version 0.2 (`specs/001-weibel/`).

## 1. Architektur

```
Browser (Blazor, Interactive Server über SignalR)
          │
          ▼
Weibel.Web  (ASP.NET Core, Blazor Web App)
   Seiten: Neuer Lauf · Lauf (Fortschritt, Freigabe, Ergebnis) · Läufe
   Endpunkte: /health · /runs/{id}/files/{name}
   RunCoordinator (Singleton): Läufe im Hintergrund, Fortschritt, Begrenzung, Abbruch
          │
          ▼
RunLauncher (Weibel.Workflow, neu, gemeinsam mit Weibel.Cli)
   Konfiguration · MCP-Verbindung · RunServices · Telemetrie
          │
          ▼
BriefingRunner · BriefingWorkflow · RunStore   (unverändert aus Spec 001, kleine Erweiterungen)
          │
          ▼
Datenordner WEIBEL_DATA_DIR/runs/<run-id>/   gemeinsam mit dem CLI
```

Grundsätze:

- Die Web-UI ruft dieselben Klassen auf wie das CLI. Es gibt keine HTTP-API zwischen Oberfläche und Workflow. Die Blazor-Komponenten greifen nicht selbst auf Dateien oder MCP-Server zu, sondern über `RunCoordinator`, `RunLauncher` und `RunStore`.
- Ein Lauf gehört nicht zu einer Browser-Sitzung. Der `RunCoordinator` führt ihn im Hintergrund aus. Die Seite meldet sich nur für seine Fortschrittsmeldungen an und wieder ab (AK-2.3).
- Die Freigabe nutzt denselben Weg wie `weibel resume --approve` bzw. `--reject`: Der Lauf hält an der Freigabe an (Checkpoint, Status «wartet auf Freigabe»). Der Entscheid im Browser setzt ihn mit `BriefingRunner.ResumeAsync` und `GivenApproval` fort. Damit gilt AK-3.6 (CLI und Browser wechselweise) ohne Sonderweg, und ein Neustart der Web-UI verliert nichts.

## 2. Tech-Stack

| Bereich | Wahl | Begründung |
|---|---|---|
| Web | ASP.NET Core Blazor Web App (.NET 10), Render-Modus Interactive Server, neues Projekt `src/Weibel.Web` | Gleicher Stack wie der Rest, direkter Aufruf der Workflow-Klassen, Live-Aktualisierung ohne eigene API |
| Gestaltung | Tailwind CSS v4 (Utility-Klassen direkt in den Razor-Komponenten), keine Komponentenbibliothek; das Template-Bootstrap wird entfernt | Entscheid Sandro. Einheitliche Abstände, Farben und Breakpoints ohne eigenes CSS-Gerüst; responsive Layouts (AK-7.3) mit den Breakpoints von Tailwind |
| CSS-Build | Standalone-CLI von Tailwind (ohne Node und npm), Version und SHA-256 pro Plattform in `src/Weibel.Web/tailwind.json` fixiert; ein MSBuild-Target vor dem Build lädt die Binärdatei bei Bedarf nach `.tools/tailwind/`, prüft die Prüfsumme und erzeugt `wwwroot/css/app.css` aus `Styles/app.css` | Kein zweiter Stack im Build; keine Wrapper-Pakete Dritter für den Download (Lieferkette); dieselbe Erzeugung lokal, in der CI und im Docker-Build |
| Markdown | Markdig mit `DisableHtml()`, Links nur `http`/`https` | Briefing ist Markdown (`BriefingMarkdown`); HTML im Inhalt wird nie ausgeführt (AK-3.7) |
| Komponententests | bUnit | Blazor-Komponenten ohne Browser |
| Integrationstests | `Microsoft.AspNetCore.Mvc.Testing` (`WebApplicationFactory`) | Endpunkte, Health, Loopback-Schutz, Antiforgery |
| End-to-End und Barrierefreiheit | Playwright für .NET mit Chromium, `Deque.AxeCore.Playwright` | AK-7.2 automatisch prüfbar; Lauf gegen Mock-MCP-Server und Fake-Chat-Client, ohne Kosten |
| Observability | Bestehendes `WeibelTelemetry`, zusätzlich ASP.NET-Core-Instrumentierung von OpenTelemetry | Spans der Web-Aktionen im Aspire Dashboard |

Versionen werden im jeweiligen Task in `Directory.Packages.props` (Tailwind in `tailwind.json`) fixiert. Vor dem Einsatz die aktuelle Doku prüfen (Blazor in .NET 10: Render-Modi, Antiforgery, `PersistentComponentState`; Tailwind v4: Standalone-CLI, `@import "tailwindcss"`, `@source` für Razor-Dateien, `@theme`; bUnit; Playwright für .NET; axe), nicht aus dem Gedächtnis.

Tailwind im Detail:

- Eingabe `src/Weibel.Web/Styles/app.css`: `@import "tailwindcss";`, `@source` auf `Components/` (v4 findet Klassen in `.razor`-Dateien nur über `@source`), Farben und Schrift als Variablen in `@theme`, wenige eigene Komponentenklassen mit `@apply` nur dort, wo sich ein Muster oft wiederholt (Schaltflächen, Statusabzeichen).
- Ausgabe `wwwroot/css/app.css`, minifiziert, nicht eingecheckt (`.gitignore`); `.tools/` ebenfalls nicht.
- Klassen werden nie aus Teilen zusammengesetzt (`bg-{farbe}-600`), sonst findet Tailwind sie nicht. Zustände (Status eines Schritts, eines Laufs) über eine feste Zuordnung Status → vollständige Klassen.
- Farben mit ausreichendem Kontrast (WCAG AA), geprüft über axe (AK-7.2); Fokusrahmen sichtbar (`focus-visible:`).
- Plugin `@tailwindcss/typography` (`prose`) für das gerenderte Briefing, falls es in der Standalone-CLI enthalten ist (im Task prüfen); sonst eigene Regeln für Überschriften, Listen und Links im Briefing in `Styles/app.css`.

## 3. Änderungen am bestehenden Code

Nötig, damit CLI und Web-UI dieselben Läufe teilen. Das Verhalten des CLI bleibt gleich, die bestehenden Tests bleiben grün.

1. **`RunLauncher`** (Weibel.Workflow, neu): Was `weibel brief` und `weibel resume` heute in `Weibel.Cli/RunCommands.cs` zusammensetzen (Konfiguration laden, Intake, `run-id`, MCP-Server einzeln verbinden mit den Folgen von AK-8.3, `RunServices`, Budget, Wurzel-Span), kommt in eine Klasse für beide Oberflächen. Das CLI ruft sie auf. Ausgaben an den Menschen (Terminal, Seite) bleiben in der Oberfläche.
   - Umsetzung (Task 0.1): `RunLauncher` in `Weibel.Workflow/Runs`. `Validate` (Intake mit der Uhr des Launchers), `PrepareAsync(request, activityName)` → `PreparedRun` mit `RunId`, `Outages` (`ServerOutage`: Server, Grund) und `CanRun`; `PreparedRun.RunAsync(prompt)` startet den Lauf und setzt den Wurzel-Span wieder als `Activity.Current`, damit die Spans des Laufs darunter hängen; `DisposeAsync` schliesst Verbindungen und Span. `ResumeAsync(runId, prompt, activityName)` ohne MCP-Server. Der Intake liefert zusätzlich `FieldErrors` (`IntakeError` mit `IntakeField`); `Errors` bleibt die Liste der Meldungen. Termin in der Vergangenheit oder zu weit voraus → Datum, Sommerzeit-Lücke → Uhrzeit, «Thema oder Geschäftsnummer» → Thema, gleicher Start- und Zielort → Startort. Der Eval-Runner baut seine Läufe weiterhin selbst.
2. **Fortschritt**: `RunServices.OnProgress` (optional, `Action<RunProgress>`), wie `OnApprovalRequested`. Meldungen: Schritt (`research`, `travel`, `author`, `factcheck`, `reviewer`, `cleanup`, `approval`, `output`), Zustand (`started`, `completed`, `skipped`, `failed`), Fassung und Runde, dazu der Verbrauch aus dem `RunBudget` nach jedem LLM-Aufruf. Gemeldet von den Executors, `FactCheck` und `BudgetChatClient`. Ohne Beobachter ändert sich nichts.
3. **Ansicht der Freigabe auf Platte**: Wartet ein Lauf, schreibt der `BriefingRunner` `runs/<run-id>/approval.json`: Markdown der Ansicht, Faktencheck bestanden, Ablehnungen, Höchstzahl, offene Mängel des Prüf-Agents (Satz, Problem, Schwere) und Zahl der entfernten Sätze, alles aus dem `RunState` der gezeigten Fassung. Gilt für CLI und Web-UI, damit auch CLI-Läufe im Browser freigegeben werden können, ohne den Workflow für die Anzeige fortzusetzen. Die Datei ist Zustand, keine Ausgabe im Sinn von AK-7.1; sie wird beim Fortsetzen ersetzt.
4. **Status «abgebrochen»**: `RunStatus.Cancelled` («abgebrochen»), Exit-Code im CLI 1 mit Meldung. Abbruch über das `CancellationToken` des Laufs; der Runner speichert Status, Meldung und Verbrauch, der Checkpoint bleibt. `resume` setzt einen abgebrochenen Lauf nicht fort (wie nach Budgetabbruch).
5. **Sperre pro Lauf**: `RunStore.TryLock(runId)` öffnet `runs/<run-id>/run.lock` exklusiv (`FileShare.None`), solange ein Prozess den Lauf ausführt. CLI und Web-UI nehmen die Sperre bei Start und Fortsetzen; ist sie belegt, Meldung «Lauf wird gerade an anderer Stelle ausgeführt» (AK-3.6). Das Betriebssystem gibt die Sperre frei, wenn der Prozess endet; daran erkennt die Web-UI verwaiste Läufe (Status «läuft», Sperre frei) und zeigt sie als «unterbrochen» an, ohne `run.json` zu ändern.
6. **Herkunft im Report** (AK-6.2): `run.json` und `run-report.json` erhalten `origin` (`cli` | `web`), jede Freigabe in `approvals` das Feld `via` (`cli` | `web`).
   - Umsetzung (Task 0.2): `RunProgress(Step, State, Version, Round, Usage, At)` in `Weibel.Workflow/Runs/RunProgress.cs`; die Schritte zusätzlich `single` (Variante `single-agent`) und `llm_call` (nur Verbrauch). Den Verbrauch meldet `RunBudget.OnRecorded` nach jeder Buchung, nicht der `BudgetChatClient`: so kommt jeder gebuchte Aufruf genau einmal an. `FactCheck` meldet seine Stufen über einen optionalen Rückruf (`FactCheckStage`). Eine Ausnahme im Beobachter bricht den Lauf nicht ab (Span-Ereignis `progress_observer_failed`). `RunLauncher.PrepareAsync(...).RunAsync` und `RunLauncher.ResumeAsync` nehmen `onProgress` entgegen. `ApprovalRequest` trägt zusätzlich offene Mängel und entfernte Sätze (mit Standardwerten, alte Checkpoints bleiben lesbar); daraus schreibt der Runner `approval.json` (`ApprovalView`, mit `requested_at`) und löscht sie beim Entscheid. Abgebrochen ist ein Lauf nur, wenn sein eigenes Token abgebrochen wurde; ein anderer Abbruch (z. B. Zeitüberschreitung beim HTTP-Aufruf) bleibt ein Fehler. Die Sperre nimmt der `BriefingRunner` selbst in `StartAsync` und `ResumeAsync` und hält sie bis zum Ende, auch während der Abfrage im Terminal; damit gilt sie für CLI, Web-UI und Evals gleich. `RunSurface` (`cli`, `web`, `eval`) kommt über `RunServices.Surface` bzw. den Parameter `surface` des `RunLauncher`; Span-Tags `weibel.surface` (Wurzel-Span) und `weibel.approval.via` (`approval.decision`), keine neuen Spans. Alte `run.json` ohne `origin` gelten als `cli`.

## 4. Web-UI

### Seiten

| Pfad | Inhalt |
|---|---|
| `/` | Neuer Lauf: Formular (AK-1.1 bis AK-1.5), darunter die letzten fünf Läufe |
| `/runs` | Läufe: Tabelle mit Filter nach Status (AK-4.1) |
| `/runs/{run-id}` | Lauf: je nach Status Fortschritt (AK-2), Freigabe (AK-3), Ergebnis mit Downloads (AK-4.2) oder Meldung (AK-2.5); immer Kopf mit Thema, Termin, Status, Kosten, Trace-Links |

Navigation oben: «Neuer Lauf», «Läufe». Ein Zähler bei «Läufe» zeigt, wie viele auf Freigabe warten.

### Formular «Neuer Lauf»

- Felder mit `EditForm` und eigener Validierung, die `Intake.Validate` aufruft und die Fehler dem Feld zuordnet (Zuordnung Fehler → Feld in Weibel.Workflow, damit sie für das CLI und die Web-UI gleich ist). Geprüft wird beim Verlassen eines Feldes und beim Absenden, mit der Systemuhr.
- Thema und Geschäftsnummer als zwei Felder mit dem Hinweis «eines von beiden; die Geschäftsnummer hat Vorrang».
- Vor dem Absenden, ohne LLM: Status beider MCP-Server (wie `weibel check --no-model`, zwischengespeichert für 30 Sekunden), Budget und Backend (AK-1.3, AK-1.4).
- Nach dem Absenden: `RunCoordinator.Start`, Weiterleitung auf `/runs/{run-id}`.
- Umsetzung (Task 1.1):
  - `NewRunForm` (Weibel.Web/Forms) hält die Eingaben als Text, wie sie der Browser schickt (`type="date"`, `type="time"`), und übergibt sie unverändert dem Intake; `IntakeValidator` ordnet die Meldungen über `IntakeField` den Feldern zu. Das Formular hat `novalidate`, damit nur der Intake prüft und keine Meldungen des Browsers erscheinen.
  - `Field` verbindet Label, Hinweis und Meldung über `aria-describedby`; `aria-invalid` setzt Blazor. Nach einem ungültigen Absenden bekommt das erste ungültige Feld den Fokus, ein ungültiges optionales Feld klappt «Weitere Angaben» auf.
  - Der Server-Status wird erst geladen, wenn die Seite interaktiv ist (`OnAfterRenderAsync`): Die vorgerenderte Seite wartet nicht auf die Server und zeigt «Prüfe Parlament-RAG und Perron …». Texte zu Ausfällen teilen CLI und Web-UI (`ServerOutage.ConsequenceOf`, `ServerOutage.NoBriefing`), die Zeile pro Server teilen `/health` und das Formular (`McpStatus.Describe`).
  - Bis Task 1.2 bestätigt ein gültiges Absenden nur die geprüften Eingaben, ohne Lauf und ohne LLM-Aufruf.

### Seite «Lauf»

- Fortschritt: Liste der Schritte mit Symbol und Text für den Zustand (nicht nur Farbe), Recherche und Reise nebeneinander. Laufende Werte: Kosten, LLM-Aufrufe «12 von 40», Zeit. Region mit `aria-live="polite"` für Statusänderungen. «Abbrechen» mit Bestätigungsdialog.
- Für Läufe, die nicht in diesem Prozess laufen (CLI), gibt es keinen Schritt-Fortschritt; die Seite liest `run.json` alle 5 Sekunden neu und zeigt «läuft im CLI».
- Freigabe: Hinweisbox mit offenen Mängeln und entfernten Sätzen (AK-3.2), darunter das Briefing. Darstellung:
  - Markdown aus `approval.json` mit Markdig, `DisableHtml()`, eigener Link-Renderer (nur `http`/`https`, `target="_blank"`, `rel="noopener noreferrer"`), [n] als Anker auf die Quellenliste.
  - Markierung offener Mängel: Vor dem Rendern werden die betroffenen Sätze im Markdown mit Platzhaltern umschlossen, die aus dem Inhalt vorher entfernt wurden. Nach dem Rendern ersetzt sie die Web-UI durch `<mark>` mit dem Mangel als Text daneben. Wird ein Satz nicht gefunden, steht der Mangel nur in der Hinweisbox.
- Aktionen als Leiste unter dem Briefing, auf kleinen Bildschirmen am unteren Rand fixiert: «Freigeben» (Bestätigung bei offenen Mängeln, AK-3.4), «Ablehnen mit Kommentar» (Textfeld, Pflicht, höchstens 2000 Zeichen), «Später entscheiden» (zurück zur Liste, Lauf wartet weiter).
- Ergebnis: Briefing wie oben, ohne Hinweisbox zu Entscheidungen, mit den Downloads und der Zusammenfassung aus `run-report.json` (Dauer, Kosten, Revisionsrunden, Ablehnungen).

### `RunCoordinator`

- Singleton mit `IHostedService` für das Herunterfahren. Hält pro aktivem Lauf: `CancellationTokenSource`, letzten Fortschritt, Abonnenten.
- `Start(BriefingInput)`: prüft die Höchstzahl aktiver Läufe (`WEIBEL_WEB_MAX_ACTIVE_RUNS`, Standard 1, AK-1.5), ruft `RunLauncher`, startet den Lauf als Hintergrund-Task mit einem Prompt, der die Freigabe immer auf «später» setzt (`NoApprovalPrompt`), und gibt die `run-id` zurück.
- `Decide(runId, ApprovalDecision)`: setzt mit `RunLauncher`/`ResumeAsync` und `GivenApproval` fort, ebenfalls im Hintergrund, mit Fortschritt (AK-3.5).
- `Cancel(runId)`: bricht über das Token ab (AK-2.4).
- Beim Herunterfahren der Web-UI werden aktive Läufe abgebrochen (Status «abgebrochen», Meldung «Web-UI beendet»).
- Komponenten melden sich mit `Subscribe(runId, callback)` an und aktualisieren sich mit `InvokeAsync(StateHasChanged)`; abgemeldet wird in `Dispose`.
- Umsetzung (Task 1.2):
  - `RunCoordinator` in `Weibel.Web/Runs`: `StartAsync(BriefingInput)` → `StartResult` (`Started`, `Invalid` mit den Fehlern pro Feld, `Busy` mit dem aktiven Lauf, `NoServer` mit den Ausfällen). Der Platz wird vor der Verbindung zu den MCP-Servern reserviert; `StartAsync` wartet auf `PrepareAsync`, damit die Seite die `run-id` sofort hat. Der Lauf ist ein eigener Trace mit dem Wurzel-Span `weibel.web.start` (nicht unter dem Browser-Ereignis); `Cancel` erzeugt `weibel.web.cancel` im selben Trace (`PreparedRun.Context`, `PreparedRun.TraceId`).
  - Pro Lauf im Speicher: Schritte (letzter Zustand mit Fassung und Runde), Verbrauch, Ausfälle, Trace, Ergebnis; beendete Läufe bleiben als Ansicht, höchstens 50. `Subscribe` liefert nach jeder Änderung eine neue `RunView`; ein fehlerhafter Abonnent stört den Lauf nicht. `ActiveRunsChanged` aktualisiert das Formular.
  - `StopAsync` (Herunterfahren) bricht aktive Läufe ab, wartet auf ihr Speichern und schreibt «Abgebrochen: Web-UI beendet.» in `run.json`. `Dispose` bricht ebenfalls ab, ohne zu warten, und entsorgt die Token-Quellen nicht: Der Host kann die Dienste vor oder ohne `StopAsync` entsorgen (in Tests beobachtet).
  - Seite «Lauf» (`/runs/{run-id}`): Kopf mit Status, Kosten, LLM-Aufrufen im Verhältnis zum Budget, Zeit (sekündlich, solange der Lauf arbeitet) und Trace-Link; Schritte mit Symbol und Text; Live-Region nur mit Status und aktuellem Schritt; Abbruch mit Rückfrage auf der Seite (`role="alertdialog"`, Fokus darauf). Läufe des CLI (Sperre belegt): Hinweis, `run.json` alle 5 Sekunden neu. «Wartet auf Freigabe» verweist bis Task 1.3 auf `weibel resume`.
- Umsetzung (Task 1.3):
  - `BriefingRenderer` in `Weibel.Web/Briefing` (Markdig 1.6.0): `DisableHtml()` und `UseAutoLinks()`, eigene Renderer für Links und Autolinks (nur `http`/`https`, neuer Tab, `noopener noreferrer`; andere Schemata, relative Links und Bilder nur als Text, Linktitel entfallen). Verweise `[n]` und Markierungen laufen als Zeichen des privaten Unicode-Bereichs durch Markdig; diese werden vorher aus dem Inhalt entfernt. Anker nur für Nummern, die unter «Quellen» stehen (`id="quelle-n"`). Der Prüf-Agent zitiert einen Satz ohne Quellennummern, das Briefing setzt sie vor das Schlusszeichen («… Eisenbahnland [1].»): Der Satz wird in beiden Formen gesucht. Der Mangel steht HTML-codiert daneben (`aria-describedby`).
  - `RunCoordinator.DecideAsync(runId, ApprovalDecision)` → `DecideResult` (`Started`, `NotWaiting`, `Locked` mit der Meldung des Runners, `Busy` mit dem aktiven Lauf, `Invalid` bei Ablehnung ohne Kommentar). Die Höchstzahl aktiver Läufe gilt auch für das Fortsetzen. Der fortgesetzte Lauf ist ein eigener Trace mit dem Wurzel-Span `weibel.web.resume`, darunter `weibel.resume` aus dem `RunLauncher`. Abonnenten des wartenden Laufs folgen dem fortgesetzten.
  - Komponente `ApprovalPanel`: Daten aus `approval.json`, neu geladen, wenn sich `run.json` ändert (nach einer Ablehnung die neue Fassung). Hinweisbox, wenn Mängel offen sind, Sätze entfernt wurden oder der Faktencheck nicht bestanden ist; Ablehnungen «n von höchstens 3»; Bestätigung bei offenen Mängeln (`role="alertdialog"`); Kommentarfeld mit Meldung beim Feld und Hinweis vor der letzten möglichen Ablehnung. Hält das CLI die Sperre (Rückfrage im Terminal), zeigt die Seite die Fassung ohne Aktionen.
  - Die Seite «Lauf» meldet sich nach einer Entscheidung neu an (ein Lauf des CLI war dem Koordinator vorher unbekannt). Ein fortgesetzter Lauf zeigt nur die Schritte, die er meldet, nach einer Freigabe also Freigabe und Ausgabe. Nach dem Ende gelten Status und Meldung aus `run.json`, das alle 5 Sekunden neu gelesen wird, solange der Lauf läuft oder wartet und nicht in diesem Prozess arbeitet. «Freigegeben» und «abgelehnt» stehen als kurze Meldung da; Ansicht und Downloads des Ergebnisses folgen mit Task 1.4.

- Umsetzung (Task 1.4):
  - `RunOverview` in `Weibel.Web/Runs` liest die Läufe für Liste, Zähler, letzte Läufe und die Seite «Lauf» (`RunListItem` mit `Interrupted`). «Unterbrochen»: Status «läuft», Sperre frei, nicht aktiv in diesem Prozess. Weil der Runner das Ende vor dem Freigeben der Sperre speichert, wird `run.json` nach einer freien Sperre noch einmal gelesen; ein eben beendeter Lauf gilt so nicht als unterbrochen.
  - `RunFilter` mit den Werten `laeuft`, `wartet`, `freigegeben`, `abgelehnt`, `abgebrochen` (mit Budgetabbruch), `fehler`, `unterbrochen` für `/runs?status=…`; ein unbekannter Wert zeigt alle Läufe.
  - Basisklasse `RunListBase` für Seite «Läufe», `RecentRuns` und `WaitingCount`: neu gelesen bei `ActiveRunsChanged` und alle 5 Sekunden. Tabelle ab 640 Pixeln, darunter Karten.
  - `RunResultView`: Briefing aus `briefing.md` mit dem `BriefingRenderer` (ohne Markierungen), Zusammenfassung aus `run-report.json` (`RunSummary`, Revisionsrunden wie in den Evals: pro Fassung die Runden des Faktenchecks nach der ersten), Downloads nur für vorhandene Dateien, mit Attribut `download`, damit der Router von Blazor den Link nicht abfängt.
  - `RunFiles.MapRunFiles`: Endpunkt wie unten, Datei über `Results.File` mit vollem Pfad.
  - Lange Wörter in Briefings (URLs der Quellen) brechen um (`wrap-break-word`); vorher ragten sie bei 360 Pixeln über den Rand.

### Endpunkte

- `GET /runs/{run-id}/files/{name}`: `run-id` über `RunId.TryParse`, `name` nur aus der Liste `briefing.md`, `anreise.ics`, `run-report.json`, nur bei Status «freigegeben», mit passendem Content-Type und `Content-Disposition: attachment` (AK-4.4). Sonst 404.
- `GET /health`: `Healthy`, wenn die Web-UI läuft, mit Detail pro MCP-Server; kein Modellaufruf (AK-5.5).

### Sicherheit

- Loopback-Schutz beim Start (AK-5.1): Alle Adressen aus `WEIBEL_WEB_URLS` müssen Loopback sein, ausser `DOTNET_RUNNING_IN_CONTAINER=true` (von den offiziellen .NET-Images gesetzt). Sonst Abbruch mit Meldung.
- Antiforgery wie im Blazor-Template (`UseAntiforgery`), keine Formulare ausserhalb der Komponenten.
- Content-Security-Policy mit `default-src 'self'`; keine Inline-Skripte ausser denen, die Blazor braucht (im Task gegen die Doku prüfen).
- Logs: Ereignisse mit `run-id`, Status und Zahlen, nie Briefing-Text, Kommentar der Ablehnung oder Prompts.

## 5. Konfiguration (`.env`)

Neu, zusätzlich zu Spec 001:

```
WEIBEL_WEB_URLS=http://127.0.0.1:18080
WEIBEL_WEB_MAX_ACTIVE_RUNS=1
WEIBEL_TRACE_UI_URL=http://127.0.0.1:18888
```

- `WEIBEL_TRACE_UI_URL`: Basis für die Links `…/traces/detail/<trace-id>` (AK-4.3).
- Alle übrigen Werte (Backend, Modelle, MCP-URLs, Budget, Datenordner) gelten wie im CLI. Lokal teilen CLI und Web-UI denselben `WEIBEL_DATA_DIR`.
- Validierung mit dem Options-Pattern wie in Spec 001, Task 1.3.

## 6. Docker und CI

- `Dockerfile`: neues Ziel `web` (Build mit dem SDK aus `global.json`, Laufzeit `aspnet:10.0`, Non-Root `$APP_UID`). Die Build-Stufe erzeugt das CSS mit demselben MSBuild-Target (Standalone-CLI für Linux, Prüfsumme). `.tools/` und das erzeugte CSS stehen in `.dockerignore`.
- `docker-compose.yml`: Service `weibel-web` im Profil `web`, Port `127.0.0.1:18080:8080`, Volume `weibel-data` gemeinsam mit `weibel`, `env_file: .env`, `extra_hosts` wie `weibel`, Healthcheck auf `/health`. Kein Start mit dem Abo-Backend im Container (die Claude-Code-CLI ist dort nicht angemeldet); die Web-UI im Container ist für die Mocks und für Demos mit `api`.
- `.env.example` und `.dockerignore` nachführen.
- CI, Job `build-test`: neue Tests einschliesslich Playwright (Chromium wird im Job installiert). Job `docker`: `--profile web` mitbauen, Smoke-Test `weibel-web` gegen die Mocks starten und `/health` sowie `/` abfragen. Keine Secrets.
- Umsetzung (Task 0.3):
  - Projekt `src/Weibel.Web` aus `dotnet new blazor --interactivity Server --empty`, Bootstrap und Template-CSS entfernt; Interactive Server global (`Routes` und `HeadOutlet`), die Fehlerseite statisch (`ExcludeFromInteractiveRouting`). `Program` ist bewusst `internal`: .NET 10 macht sie sonst öffentlich, und die Tests referenzieren auch die Mocks mit ihrer eigenen `Program`; die Tests nutzen `WebSettings` als Marker für `WebApplicationFactory`.
  - Tailwind: `tailwind.json` (Version, Release-URL, Dateiname und SHA-256 pro .NET-RID), `Tailwind.targets` mit den Targets `TailwindInstall` (Download unter temporärem Namen, `GetFileHash`, bei falscher Prüfsumme Löschen und Abbruch), `TailwindCompile` (inkrementell über `Styles/` und `Components/**/*.razor`) und `TailwindBuild` (meldet das erzeugte CSS vor der Erfassung der statischen Web-Assets als `Content` an). Das Plugin `@tailwindcss/typography` ist in der Standalone-CLI 4.3.5 enthalten.
  - `RequiresAspNetWebAssets=true` im Projekt: Das SDK bindet `blazor.web.js` (Paket `Microsoft.AspNetCore.App.Internal.Assets`) sonst nur ein, wenn beim Restore schon `.razor`-Dateien da sind; in der Restore-Schicht des Dockerfiles fehlte das Skript deshalb. Der Smoke-Test der CI fragt `blazor.web.js` ab.
  - Konfiguration: `WebOptions` (Options-Pattern) und `WebSettings.Load`, die zusammen mit `WeibelConfiguration.Load` alle Fehler auf einmal meldet; geladen nach `Build`, damit Tests die Konfiguration überschreiben können. Loopback-Schutz in `LoopbackGuard` (erlaubt `127.0.0.1`, `[::1]`, `localhost`; im Container alles). Die Adressen setzt `Program` über `IServerAddressesFeature`.
  - Sicherheit: Header über Middleware (CSP wie in Abschnitt 4 mit `connect-src 'self' ws: wss:`, `frame-ancestors 'none'`, `X-Content-Type-Options`, `Referrer-Policy`), kein `ImportMap`, Favicon als `data:`. Geprüft in Edge headless gegen `dotnet run` und den Container: keine CSP-Verstösse, WebSocket verbunden, Navigation im selben Dokument.
  - `/health` über die Health Checks von ASP.NET Core, ein Check pro Server über `McpStatus` (zwischengespeichert 30 Sekunden, Zeitlimit höchstens 10 Sekunden), JSON mit Status und Beschreibung pro Server; ein fehlender Server ergibt `Degraded` mit HTTP 200 (Entscheid Sandro). `--healthcheck` für den Healthcheck im Container.
  - Telemetrie: `WeibelTelemetry.Configure` für Hosts mit eigenem Tracer; die Web-UI nutzt `AddOpenTelemetry().WithTracing` mit der ASP.NET-Core-Instrumentierung (ohne `/health`, `/_blazor`, `/_framework` und statische Dateien) und dem `WebSampler`, der die Spans der Hub-Nachrichten von Blazor verwirft (ausser `DispatchBrowserEvent`).
  - Im Container liegen die Schlüssel von Data Protection (Antiforgery, Circuits) in `/data/keys` im Volume, damit sie einen Neustart überstehen.

## 7. Tests

- Bestehende Tests bleiben grün; `RunLauncher` bekommt die Tests, die heute die Zusammensetzung im CLI prüfen.
- `tests/Weibel.Web.Tests`:
  - bUnit: Formular (Meldungen beim Feld, kein Start bei Fehlern, Standardwerte), Fortschritt (Zustände, Live-Region), Freigabe (Hinweisbox, Markierung, Bestätigung bei Mängeln, Pflichtkommentar), Liste (Filter, Hervorhebung).
  - Sichere Darstellung: Briefing aus einer Injection-Fixture mit `<script>`, `<img onerror>`, `javascript:`-Link und Platzhalter-Zeichen; nichts davon erscheint als Markup (AK-3.7).
  - `RunCoordinator` mit Fake-Chat-Client und Mock-MCP-Servern: Start bis «wartet auf Freigabe», Ablehnung, Freigabe, Dateien erst nach Freigabe (AK-5.3), Höchstzahl, Abbruch, Sperre gegen gleichzeitiges Fortsetzen (AK-3.6), CLI-Lauf im Browser freigeben.
  - `WebApplicationFactory`: Downloads (erlaubte Namen, nur nach Freigabe, keine anderen Pfade), Health, Loopback-Schutz, Antiforgery.
  - Playwright: ein Durchgang wie in der Persona (Formular, Fortschritt, Ablehnung, Freigabe, Download), auf 1280 und 360 Pixel Breite; axe auf den drei Seiten (AK-7.2, AK-7.3).
- Umsetzung (Task 2.1):
  - Eigenes Projekt `tests/Weibel.Browser.Tests` (Microsoft.Playwright 1.65.2, Deque.AxeCore.Playwright 4.14.0). `WebUiServer` startet die Web-UI mit `WebApplicationFactory` auf Kestrel (`UseKestrel`, Port 0, statische Web-Assets aus dem Build), mit Fake-Chat-Client, Mocks im Prozess und fester Uhr. Der Prüf-Agent meldet immer einen Mangel, damit Hinweis, Markierung und Bestätigung vorkommen.
  - `PersonaTests`: der Durchgang auf 1280 × 900 nur mit der Tastatur und auf 360 × 800 mit Touch; axe (Tags `wcag2a`, `wcag2aa`, `wcag21a`, `wcag21aa`, `wcag22aa`, Fehler ab `serious`) und kein seitliches Scrollen in jedem Zustand: leeres Formular, Fehler, wartender Lauf, Ablehnung, Bestätigung, Ergebnis, Liste, leerer Filter, Liste ohne Läufe. Auf 1280 zusätzlich: jedes sichtbare fokussierbare Element ist mit Tab erreichbar und hat einen sichtbaren Fokusrahmen. Bei einem Fehlschlag nennt der Test Adresse und Screenshot.
  - Chromium fehlt: lokal `Assert.Skip` mit dem Installationsbefehl, mit `CI=true` ein Fehler. CI-Job `build-test`: Chromium nach dem Build installieren (`playwright.ps1 install --with-deps chromium`), Cache `~/.cache/ms-playwright` pro Playwright-Version.
  - Gefunden und behoben: Der Sprunglink «Zum Inhalt» war mit `sr-only` ein 1-Pixel-Ziel (axe `target-size`); er liegt jetzt in voller Grösse über dem Bildschirmrand und erscheint beim Fokus. Chromium mit Telefon-Emulation schickt die Uhrzeit mit Sekunden (`10:00:00`), die Prüfung erwartet HH:MM: Das Formular entfernt Null-Sekunden, das Feld hat `step="60"`. `run.json` wurde unter Windows beim Ersetzen gelegentlich nicht geschrieben, wenn die Web-UI es gerade las (`IOException` oder «Zugriff verweigert»): Der `RunStore` liest jetzt mit geteiltem Löschen und wiederholt das Ersetzen bis zu zehnmal kurz.
- Tests verursachen keine Kosten: Fake-Chat-Client und Mock-MCP-Server wie in Spec 001.
- Umsetzung (Task 3.1): Smoke-Eval `--suite smoke --mode recorded --variant workflow` (`evals/results/smoke-recorded-workflow/20261207-194946`): 4/4 bestanden, Faktentreue 0.98, 1.37 USD plus 0.31 USD Judge; gegenüber dem Lauf vom 03.12. gleiche Erfolgsquote und Faktentreue, 0.02 USD mehr pro Lauf. Keines der Smoke-Szenarien enthält eine Ablehnung; den letzten Kommentar zur Ablehnung prüfen die Tests und der echte Lauf für das GIF. GIF und Screenshots des README stammen aus einem echten Lauf über das Abo gegen Parlament-RAG und Perron (`20261207-195324-4dcc`, 0.66 USD, eine Ablehnung), aufgenommen mit einem Hilfsprogramm mit Playwright (Video aus Chromium mit `--lang=de-CH`, 1280 × 800) und mit ffmpeg geschnitten (Wartezeiten entfernt, 8 Bilder pro Sekunde, 960 Pixel breit, 6.5 MB). Das Hilfsprogramm ist nicht eingecheckt, weil es kein Teil der Spec ist.

## 8. Usability-Test

- Nach Phase 2, mit einem echten Lauf über das Abo (etwa 1 USD pro Durchgang, vorher Rückfrage).
- Fünf Aufgaben aus der Sicht der Persona: Lauf für einen Termin starten; im Briefing den offenen Mangel finden und erklären; mit Kommentar ablehnen; die neue Fassung freigeben; `anreise.ics` in den Kalender holen.
- Durchgeführt von Sandro und, wenn möglich, einer Person ohne Kenntnis des Projekts. Protokoll in `docs/usability-002.md`: gelöst ja/nein, Zeit, Stolpersteine. Befunde werden in höchstens einer Iteration behoben; grössere Änderungen kommen unter «Offene Fragen».
- Umsetzung (Task 2.2): Durchgang durch Claude als Andrea auf Wunsch von Sandro (Entscheidungsprotokoll), in Chromium mit einem echten Lauf über das Abo: 0.81 USD, 10 LLM-Aufrufe, eine Ablehnung. Alle fünf Aufgaben ohne Hilfe gelöst; der Prüf-Agent fand keinen Mangel, darum galten die Ersatzaufgaben 2 und 3. Behoben: Prüfergebnis über dem Briefing auch ohne Mangel (B1), Kommentar der letzten Ablehnung über der neuen Fassung (B2, neu in `ApprovalRequest` und `approval.json`), Dauer des ganzen Laufs in der Kopfzeile (B3), Hinweis zur Wartezeit (B5), kein Rahmen um die fokussierte Überschrift (B6), Hinweis zur Kalenderdatei (B7). Fachbegriffe (B4) und der Test mit einer Person ohne Projektkenntnis stehen unter «Offene Fragen». Protokoll: `docs/usability-002.md`.

## 9. Vorkehrungen für späteres Hosting

Nicht umgesetzt (Nicht-Ziel), aber der Weg bleibt offen:

- Komponenten greifen nur über `RunCoordinator` und `RunStore` auf Läufe zu. Ein späterer Filter pro Person setzt dort an.
- Kein Zustand nur im Browser oder in der Sitzung; alles Wichtige liegt im Datenordner.
- Backend, Budget und Adressen kommen aus der Konfiguration. Für Hosting wären `api` mit Schlüssel auf dem Server, Login, Budget pro Person und Tag, ein anderer Speicher als das Dateisystem und eine Begrenzung pro Person nötig (spec.md, «Offene Fragen»).

## 10. Risiken

| Risiko | Massnahme |
|---|---|
| Blazor-Verbindung (SignalR) reisst ab, Lauf ginge verloren | Lauf hängt nicht an der Verbindung (`RunCoordinator`); nach dem Wiederverbinden liest die Seite den Stand neu |
| Briefing-Inhalt als HTML ausgeführt (XSS über Tool-Ergebnisse) | Markdig ohne HTML, Link-Filter, Platzhalter aus dem Inhalt entfernt, CSP, Test mit Injection-Fixture |
| Doppelte Fortsetzung durch CLI und Web-UI | Sperre pro Lauf über das Dateisystem, Test |
| Verwaiste Läufe mit Status «läuft» nach Absturz | Erkennung über die freie Sperre, Anzeige «unterbrochen» |
| Kosten durch versehentlich mehrere Läufe | Höchstzahl aktiver Läufe, Budget pro Lauf unverändert, Anzeige von Budget und Backend vor dem Start |
| Umbau des CLI bricht bestehendes Verhalten | `RunLauncher` zuerst als eigener Task, alle bestehenden CLI-Tests unverändert grün |
| Download der Tailwind-CLI schlägt fehl oder ist manipuliert | Version und SHA-256 fixiert, Abbruch des Builds bei falscher Prüfsumme, Zwischenspeicher in `.tools/` (lokal) bzw. in der Build-Stufe (Docker) |
| Tailwind findet Klassen nicht (fehlendes CSS) | `@source` auf `Components/`, keine zusammengesetzten Klassennamen; Test, dass das erzeugte CSS die Klassen der Statusabzeichen enthält |
| Playwright in der CI langsam oder instabil | Ein einziger Durchgang plus axe, feste Wartebedingungen statt Pausen, Fake-Chat-Client ohne Latenz |
| Zu viel Umfang | Nicht-Ziele in spec.md, Ideen unter «Offene Fragen» |

## 11. Entscheidungsprotokoll

| Datum | Entscheidung | Grund |
|---|---|---|
| 2026-12-06 | Web-UI zuerst lokal für eine Person, ohne Login (Entscheid Sandro) | Kleiner Umfang, passt zu den Leitplanken; Hosting bleibt mit den Vorkehrungen in Abschnitt 9 möglich |
| 2026-12-06 | Blazor Web App mit Interactive Server statt SPA mit HTTP-API (Entscheid Sandro) | Ein Stack, direkter Aufruf der Workflow-Klassen, Live-Fortschritt ohne eigene API |
| 2026-12-06 | Umfang der ersten Version: Lauf starten mit Fortschritt, Freigabe im Browser, Läufe-Liste mit Downloads; ohne Eval-Ergebnisse (Entscheid Sandro) | Deckt den Weg der Persona von der Anfrage bis zur Kalenderdatei ab |
| 2026-12-06 | LLM in der Entwicklung über das Abo mit `dotnet run`; Backend `api` nur im Container für Demos (Entscheid Sandro) | Gleiche Regel wie in `CLAUDE.md`; `api` wird für ein späteres Hosting nötig |
| 2026-12-06 | Freigabe im Browser über `ResumeAsync` mit `GivenApproval`, Ansicht aus `approval.json` | Derselbe Weg wie `resume --approve`/`--reject`, übersteht Neustarts, CLI und Web-UI wechselweise |
| 2026-12-06 | Tailwind CSS v4 statt eigenem CSS (Entscheid Sandro, ersetzt den Vorschlag «eigenes CSS»); keine Komponentenbibliothek | Einheitliche Gestaltung und responsive Layouts ohne eigenes CSS-Gerüst |
| 2026-12-06 | Tailwind über die Standalone-CLI mit eigenem MSBuild-Target statt npm oder NuGet-Wrapper | Kein Node im Build und im Docker-Image; Version und Prüfsumme selbst fixiert statt über ein Paket Dritter |
| 2026-12-06 | Task 0.2: Herkunft `eval` für Läufe des Eval-Runners, zusätzlich zu `cli` und `web` (Entscheid Sandro) | AK-6.2 kennt nur CLI und Web-UI; Eval-Läufe als `cli` zu führen wäre falsch |
| 2026-12-06 | Task 0.2: Ein Abbruch über das Token (auch Ctrl+C während eines Laufs im CLI) ergibt den Status «abgebrochen» statt «Fehler» (Entscheid Sandro). Ctrl+C an der Abfrage bleibt «später» (AK-6.4 von Spec 001) | Gleicher Status für Abbruch im CLI und in der Web-UI (AK-2.4) |
| 2026-12-06 | Task 0.2: Kein Smoke-Eval für die Erweiterungen im Workflow; stattdessen ein Smoke-Eval im Modus `recorded` am Ende von Spec 002, in Task 3.1 (Entscheid Sandro) | Agenten, Instruktionen und Graph bleiben gleich; die Erweiterungen melden und speichern nur. Ein Eval am Ende prüft alle Änderungen von Spec 002 zusammen |
| 2026-12-06 | Task 0.3: `/health` meldet einen fehlenden MCP-Server als `Degraded` mit HTTP 200, nicht als `Unhealthy` (Entscheid Sandro) | Die Web-UI läuft und kann mit einem Server arbeiten (AK-8.3 von Spec 001); der Container bleibt gesund, wenn Parlament-RAG lokal gestoppt ist |
| 2026-12-06 | Task 0.3: Spans der Hub-Nachrichten von Blazor werden verworfen (`WebSampler`), ausser `DispatchBrowserEvent` | Sonst entsteht pro Rendern ein Trace; die Spans der Läufe gingen im Dashboard unter |
| 2026-12-06 | Task 0.3: Schlüssel von Data Protection im Container in `/data/keys` (Volume `weibel-data`) | Ohne sie sind Formulare und Circuits nach einem Neustart des Containers ungültig |
| 2026-12-07 | Task 1.1: Datum und Uhrzeit vorbelegt mit morgen 10:00 in Zürich (Entscheid Sandro) | Ein Vorschlag spart Eingaben; der Intake prüft ihn wie jede andere Eingabe |
| 2026-12-07 | Task 1.1: Bis Task 1.2 bestätigt ein gültiges Absenden nur die geprüften Eingaben (Entscheid Sandro) | Der Start gehört mit dem `RunCoordinator` zu Task 1.2; immer nur ein Task |
| 2026-12-07 | Task 1.1: Eigene Meldung für einen Puffer, der keine ganze Zahl ist («Puffer muss eine ganze Zahl von 0 bis 180 Minuten sein.») | Das CLI parst die Option selbst, das Formular schickt Text; der Intake kennt nur Zahlen |
| 2026-12-07 | Task 1.1: Testpaket bUnit 2.15.2; Ereignisse in Tests nur mit `ChangeAsync` und `SubmitAsync` | Die synchronen Varianten warten nicht, solange der Renderer beschäftigt ist (Laden des Server-Status), und machten die Tests zufällig rot |
| 2026-12-07 | Task 1.2: Die Höchstzahl aktiver Läufe zählt nur Läufe der Web-UI selbst, nicht die des CLI (Entscheid Sandro) | Die Web-UI steuert CLI-Läufe nicht; die Grenze schützt das Kontingent der Web-UI |
| 2026-12-07 | Task 1.2: Spans `weibel.web.start` (Wurzel eines eigenen Traces) und `weibel.web.cancel`, ab Task 1.3 `weibel.web.resume` (Entscheid Sandro) | Wie `weibel.brief` ein Trace pro Lauf, unabhängig vom Browser-Ereignis |
| 2026-12-07 | Task 1.2: Beim Herunterfahren abgebrochene Läufe erhalten nachträglich die Meldung «Abgebrochen: Web-UI beendet.»; ein Abbruch im Browser behält «Abgebrochen.» (Entscheid Sandro) | Unterscheidet die Ursache, ohne den Runner zu ändern |
| 2026-12-07 | Task 1.2: In bUnit-Tests Suchen und Auslösen eines Ereignisses gemeinsam in `InvokeAsync` | Das Laden des Server-Status rendert die Seite zwischen `Find` und dem Ereignis neu (zufällige `UnknownEventHandlerIdException`) |
| 2026-12-07 | Task 1.3: Wurzel-Span `weibel.web.resume` mit `weibel.resume` aus dem `RunLauncher` als Kind (Entscheid Sandro) | Der Launcher bleibt unverändert; die Seite kennt den Trace sofort, und ein Abbruch landet im selben Trace. |
| 2026-12-07 | Task 1.3: Hält das CLI einen wartenden Lauf (Rückfrage im Terminal), zeigt der Browser die Fassung nur an; nach «später» im Terminal ist sie hier entscheidbar (Entscheid Sandro) | Ein Lauf wird nie von zwei Stellen gleichzeitig fortgesetzt (AK-3.6). |
| 2026-12-07 | Task 1.3: Bilder erscheinen nur als Alt-Text, Linktitel entfallen, nackte URLs werden zu Links | Bilder würden Anfragen an fremde Server auslösen; Titel sind Attribute aus nicht vertrauenswürdigem Inhalt. Nackte URLs braucht die Quellenliste. |
| 2026-12-07 | Task 1.3: Mängel werden im Satz mit und ohne Quellennummern gesucht | Der Prüf-Agent zitiert den Satz ohne Nummern, das Briefing setzt sie vor das Schlusszeichen; ohne diese Suche würde bei echten Läufen kein Satz markiert (beim Browser-Test bemerkt). |
| 2026-12-07 | Task 1.3: Ein fortgesetzter Lauf zeigt nur gemeldete Schritte; das Ergebnis bis Task 1.4 nur als kurze Meldung | Nach einer Freigabe laufen Autor und Faktencheck nicht; «wartet» wäre irreführend. Ansicht und Downloads sind Teil von Task 1.4. |
| 2026-12-07 | Task 1.4: Die letzten fünf Läufe unter dem Formular gehören zu diesem Task (Entscheid Sandro) | Stehen in der Seitentabelle in Abschnitt 3, waren aber keinem Task zugeordnet |
| 2026-12-07 | Task 1.4: Liste und Zähler lesen alle `run.json` des Datenordners alle 5 Sekunden neu (Entscheid Sandro) | Läufe des CLI melden sich nicht; lokal sind es wenige Dutzend Dateien |
| 2026-12-07 | Task 1.4: Briefings brechen lange Wörter um, auch in der Freigabe | Quellen-URLs ragten bei 360 Pixeln über den Rand (AK-7.3); bisher mit Edge geprüft, der schmale Fenster nicht unter etwa 500 Pixel verkleinert; jetzt mit Emulation auf 360 Pixel |
| 2026-12-07 | Task 2.1: Browser-Tests werden lokal ohne Chromium übersprungen, in der CI (`CI=true`) sind sie Pflicht (Entscheid Sandro) | `dotnet test` bleibt auf einem frischen Klon grün; die CI prüft trotzdem jeden PR |
| 2026-12-07 | Task 2.1: Eigenes Testprojekt `Weibel.Browser.Tests` statt `Weibel.Web.E2E.Tests` | Die Namenskonvention der Architekturtests erlaubt nur Buchstaben im Namen |
| 2026-12-07 | Task 2.1: Das Formular entfernt Null-Sekunden aus der Uhrzeit (`10:00:00` → `10:00`), das Feld hat `step="60"` | Chromium mit Telefon-Emulation schickt Sekunden mit; die Prüfung des Intake bleibt bei HH:MM wie im CLI |
| 2026-12-07 | Task 2.1: `RunStore` liest Lauf-Dateien mit geteiltem Löschen und wiederholt das Ersetzen bis zu zehnmal (20 bis 180 ms) | Unter Windows schlug das Speichern eines Laufs fehl, während die Web-UI `run.json` las; gefunden durch zufällig rote Browser-Tests, abgesichert mit `RunStoreSharingTests` |
| 2026-12-07 | Task 2.2: Den Usability-Test führt Claude als Andrea durch, nicht ein Mensch (Entscheid Sandro) | Sandro hat den Durchgang delegiert. Claude bedient die Web-UI in Chromium nach Bildschirmfoto und Barrierefreiheitsbaum mit einem echten Lauf über das Abo; Zeiten nur als Grössenordnung, Leichtigkeit nicht erhoben. Der Test mit einer Person ohne Projektkenntnis bleibt unter «Offene Fragen» in `spec.md` |
| 2026-12-07 | Task 2.2: Die Freigabe zeigt nach einer Ablehnung den eigenen Kommentar; dafür tragen `ApprovalRequest` und `approval.json` neu den letzten Kommentar | Befund B2: Ohne Kommentar lässt sich die neue Fassung nicht gezielt prüfen. Kein neuer Schritt, keine Änderung an Agenten oder Instruktionen; der Smoke-Eval folgt mit Task 3.1 wie in Task 0.2 vereinbart |
| 2026-12-07 | Task 2.2: Die Kopfzeile der Lauf-Seite zeigt ausserhalb der Arbeit die Maschinenzeit des ganzen Laufs (`active_seconds`), während der Arbeit die Zeit seit Start oder Fortsetzung | Befund B3: Nach einer Freigabe stand oben «Dauer 0:00», im Ergebnis 1:55 |
| 2026-12-07 | Task 3.1: Smoke-Eval nur mit der Variante `workflow` (Entscheid Sandro) | Nur sie geht durch den Code von Spec 002 bis zur Freigabe mit Prüf-Agent; Kosten 1.68 USD mit Judge statt etwa 3.70 USD für alle drei |
| 2026-12-07 | Task 3.1: Der Screenshot der Freigabe zeigt keinen markierten Mangel, sondern die neue Fassung nach einer Ablehnung mit dem Kommentar darüber und dem Hinweis «Geprüft» (Entscheid Sandro) | In drei echten Läufen mit derselben Anfrage (zusammen 2.04 USD) liess der Prüf-Agent keinen Mangel offen; ein Mangel lässt sich nicht erzwingen. Das Bild aus der Testumgebung mit Fake-Modell hätte nur Platzhaltertext gezeigt. Wie ein Mangel markiert wird, beschreibt das README; das Terminal-GIF aus Spec 001 zeigt einen echten offenen Mangel |
