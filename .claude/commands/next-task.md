Lies `CLAUDE.md` sowie `spec.md`, `plan.md` und `tasks.md` der aktiven Spec (laut `CLAUDE.md` `specs/004-konten/`), bei Bezügen auch `specs/001-weibel/`, `specs/002-web-ui/` und `specs/003-gestaltung/`.

Bearbeite den Task $ARGUMENTS. Ist nichts angegeben, nimm den ersten offenen Task in `tasks.md`.

1. `git checkout main && git pull`, dann Branch anlegen, wie ihn `tasks.md` der aktiven Spec vorgibt (Spec 004: `task/004-<nr>-<kurzname>`).
2. Fasse zusammen, was der Task verlangt und welche Akzeptanzkriterien aus `spec.md` betroffen sind.
3. Prüfe bei neuen Funktionen des Agent Framework, des MCP-SDK oder des Anthropic-Pakets die aktuelle Doku oder die offiziellen Samples, bevor du Code schreibst.
4. Schlage einen kurzen Umsetzungsplan vor (Dateien, Tests, Instruktionen im Wortlaut, Änderungen an Docker oder `.env.example`, offene Punkte) und warte auf meine Bestätigung.
5. Setze den Task um, inklusive Tests. Passe Dockerfiles, `docker-compose.yml` und `.env.example` im selben Task an, falls nötig.
6. Führe `dotnet build -warnaserror`, `dotnet format --verify-no-changes` und `dotnet test` aus und behebe Fehler.
7. Prüfe den Container: `docker compose up -d --build`, `docker compose run --rm weibel check` (mindestens gegen die Mocks). Prüfe bei neuen Workflow-Schritten, ob sie als Spans im Aspire Dashboard erscheinen.
8. Betrifft der Task Agenten, Instruktionen, Workflow oder Guardrails und existiert der Eval-Runner schon: Schätze die Kosten mit `--dry-run`, führe dann `evals --suite smoke --mode recorded` aus und zeige die Veränderung. Bei `full` oder `live` vorher bei mir nachfragen.
9. Hake den Task in `tasks.md` ab, aktualisiere README und `.env.example` falls nötig, ergänze bei Abweichungen das Entscheidungsprotokoll in `plan.md`.
10. Committe in sinnvollen Schritten (Conventional Commits, Englisch), pushe den Branch und eröffne mit `gh pr create` einen Pull Request gemäss `CLAUDE.md`. Nicht mergen.
