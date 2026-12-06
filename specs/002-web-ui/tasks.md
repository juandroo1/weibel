# Tasks 002 – Weibel Web-UI

Immer nur einen Task gleichzeitig bearbeiten. Ein Task ist erst erledigt, wenn die Definition of Done in `CLAUDE.md` erfüllt ist. Branches heissen `task/002-<nr>-<kurzname>`, z. B. `task/002-1.3-freigabe`.

## Phase 0 – Grundlagen

- [x] 0.1 `RunLauncher` in Weibel.Workflow: Zusammensetzung von `brief` und `resume` aus `Weibel.Cli/RunCommands.cs` herauslösen (Konfiguration, Intake, `run-id`, MCP-Verbindung mit den Folgen von AK-8.3 aus Spec 001, `RunServices`, Budget, Wurzel-Span). Das CLI nutzt ihn; Verhalten und alle bestehenden Tests unverändert. Zuordnung der Intake-Fehler zu Feldern (plan.md, Abschnitt 3.1 und 4)
- [x] 0.2 Erweiterungen im Workflow (plan.md, Abschnitt 3.2 bis 3.6): Fortschrittsmeldungen `OnProgress`, `approval.json` beim Warten, Status «abgebrochen» mit Abbruch über das Token, Sperre pro Lauf (`run.lock`) in CLI und Runner, `origin` und `approvals[].via` in `run.json` und `run-report.json`. `weibel runs` zeigt «abgebrochen». Neue Spans erscheinen im Aspire Dashboard (AK-2.4, AK-3.6, AK-6.2)
- [x] 0.3 Projekt `src/Weibel.Web` (Blazor Web App, Interactive Server) und `tests/Weibel.Web.Tests`: Layout mit Navigation, Tailwind CSS v4 über die Standalone-CLI mit MSBuild-Target, Version und Prüfsumme fixiert (plan.md, Abschnitt 2), Konfiguration mit Validierung (`WEIBEL_WEB_URLS`, `WEIBEL_WEB_MAX_ACTIVE_RUNS`, `WEIBEL_TRACE_UI_URL`), Loopback-Schutz, Antiforgery, CSP, `/health`, OpenTelemetry. Dockerfile-Ziel `web`, Service `weibel-web` (Profil `web`), `.env.example`, CI (Build, Smoke-Test `/health` gegen die Mocks). `CLAUDE.md` (Projektstruktur, Docker, Befehle) und README-Abschnitt «Entwicklung» nachführen (AK-5.1, AK-5.2, AK-5.4, AK-5.5)

## Phase 1 – Funktionen

- [ ] 1.1 Seite «Neuer Lauf»: Formular mit Feldern und Standardwerten, Prüfung mit dem Intake und Meldungen beim Feld, Status der MCP-Server, Budget und Backend vor dem Start (AK-1.1 bis AK-1.4)
- [ ] 1.2 `RunCoordinator` und Seite «Lauf» mit Fortschritt: Läufe im Hintergrund, Höchstzahl aktiver Läufe, Fortschritt live mit Kosten, Aufrufen und Zeit, Abbruch mit Rückfrage, Meldungen bei Fehler, Budget und Abbruch, CLI-Läufe mit Abfrage von `run.json`, Herunterfahren (AK-1.5, AK-2.1 bis AK-2.5, AK-6.1)
- [ ] 1.3 Freigabe im Browser: sichere Darstellung mit Markdig, Quellen als Links und Anker, Hinweisbox und Markierung offener Mängel, Freigeben mit Bestätigung bei Mängeln, Ablehnen mit Pflichtkommentar, Später; Fortsetzen über `GivenApproval`, auch für CLI-Läufe; Test mit Injection-Fixture (AK-3.1 bis AK-3.7, AK-5.3)
- [ ] 1.4 Seite «Läufe» und Ergebnis: Liste mit Filter und Hervorhebung, Zähler in der Navigation, Ergebnis mit Zusammenfassung, Download-Endpunkt mit Prüfung von Lauf, Name und Status, Links zum Trace, Anzeige «unterbrochen» für verwaiste Läufe, leere Zustände (AK-4.1 bis AK-4.4, AK-7.4)

## Phase 2 – Qualität

- [ ] 2.1 Barrierefreiheit und kleine Bildschirme: Tastaturbedienung, zugängliche Namen, Live-Regionen, Layout ab 360 Pixeln, fixierte Aktionsleiste; Playwright-Durchgang wie die Persona auf 1280 und 360 Pixeln mit axe, in der CI (AK-7.1 bis AK-7.3)
- [ ] 2.2 Usability-Test nach plan.md, Abschnitt 8, mit echtem Lauf über das Abo (Kosten vorher bestätigen lassen), Protokoll in `docs/usability-002.md`, Befunde in höchstens einer Iteration beheben

## Phase 3 – Portfolio

- [ ] 3.1 Smoke-Eval `evals --suite smoke --mode recorded` als Gesamtprüfung der Änderungen von Spec 002 am Workflow (Kosten vorher mit `--dry-run` schätzen und bestätigen lassen, Ergebnis im PR). README: Abschnitt Web-UI mit Screenshots (Formular, Fortschritt, Freigabe mit markiertem Mangel), Start lokal und im Container, Hinweis auf Spec 002; kurzes GIF eines Laufs im Browser mit Ablehnung und Freigabe
