# Spec 001 – Weibel

Status: Entwurf · Version 0.2

Änderungen gegenüber 0.1: Zielort, Puffer und Fussweg (AK-1.1), Intake gegen eine feste Uhr (AK-1.2), späteste Verbindung (AK-3.2), Satzregel und Datenstand (AK-4.2, AK-4.5), Bereinigung nach dem Faktencheck (AK-5.3, AK-5.4), Ablauf der Freigabe im CLI und Ablehnungen (AK-6.2, AK-6.4), Budget (AK-8.2), Ausfall (AK-8.3), Variante `workflow-no-reviewer` (AK-10.1). Web-UI gestrichen. Gründe im Entscheidungsprotokoll von `plan.md`.

## 1. Problem

Wer an einem Termin im Bundeshaus teilnimmt (Kommissionsanhörung, Sessionsbesuch, Medientermin), bereitet sich heute in mehreren Werkzeugen vor: Geschäft und Debatten nachlesen, Positionen zusammenfassen, Anreise planen. Ein einzelner Chat-Agent mit allen Tools kann das zwar versuchen, vermischt aber Recherche, Schreiben und Prüfen. Fehler in Zitaten oder Zeiten fallen erst auf, wenn es zu spät ist.

## 2. Ziel

1. Ein Multi-Agent-System, das aus einer kurzen Anfrage ein geprüftes Briefing mit Quellen und einen Anreiseplan erstellt, mit menschlicher Freigabe vor der Ausgabe.
2. Messbare Antwort auf die Leitfrage: Was bringen Rollentrennung und Faktencheck-Schleife gegenüber einem einzelnen Agenten mit allen Tools bei Qualität, Kosten und Latenz?

Nebenziel: Das Projekt zeigt Multi-Agent-Orchestrierung, Human-in-the-Loop, Guardrails und Observability mit dem Microsoft Agent Framework in .NET und verbindet die bisherigen Projekte Parlament-RAG und Perron.

## 3. Zielgruppe

- Personen, die Termine im Bundeshaus wahrnehmen: Verbandsvertreterinnen, Journalisten, Studierende.
- Persona: Andrea, 34, arbeitet für einen Verkehrsverband und ist am Dienstag zu einer Anhörung der Verkehrskommission eingeladen. Sie will in zehn Minuten wissen, worum es beim Geschäft geht, wer im Rat was gesagt hat, und wann sie in Burgdorf losfahren muss.

## 4. User Stories und Akzeptanzkriterien

### US-1 Anfrage stellen
Als Nutzerin will ich mit wenigen Angaben einen Lauf starten.

- AK-1.1: Pflichtangaben sind Datum, Uhrzeit, Startort und Thema oder Geschäftsnummer. Optional: Zielhaltestelle (Standard Bahnhof «Bern»), Sprache (`de` | `fr`, Standard `de`), Puffer vor dem Termin (Standard 30 Minuten). Der Puffer deckt den Fussweg zum Bundeshaus und den Einlass ab. Der Fussweg ist fest konfiguriert (Standard 10 Minuten) und erscheint im Anreiseplan.
- AK-1.2: Ungültige oder widersprüchliche Angaben werden vor jedem LLM-Aufruf mit klarer Meldung abgelehnt: ungültiges Datum oder ungültige Zeit, Termin in der Vergangenheit oder mehr als 12 Monate in der Zukunft, weder Thema noch Geschäftsnummer, unbekanntes Format der Geschäftsnummer, Sprache ausser `de` und `fr`, Puffer ausserhalb von 0 bis 180 Minuten, Startort leer oder gleich der Zielhaltestelle. Massgebend für «Vergangenheit» ist eine injizierbare Uhr (in den Evals die Uhr des Szenarios). Sind Thema und Geschäftsnummer angegeben, hat die Geschäftsnummer Vorrang.
- AK-1.3: Jeder Lauf erhält eine `run-id` und ist über `weibel runs` mit seinem Status auffindbar.

### US-2 Recherche
- AK-2.1: Der Recherche-Agent nutzt ausschliesslich die Tools des Parlament-MCP-Servers.
- AK-2.2: Er liefert eine strukturierte Liste von Erkenntnissen, jede mit mindestens einer Quellen-ID (Votum oder Geschäft), die in diesem Lauf abgerufen wurde.
- AK-2.3: Findet er keine ausreichenden Quellen, sagt er das explizit, statt Lücken zu füllen.

### US-3 Anreise
- AK-3.1: Der Reise-Agent nutzt ausschliesslich die Tools des Perron-MCP-Servers.
- AK-3.2: Er empfiehlt die späteste realistische Verbindung (mit den normalen Umsteigezeiten), die spätestens zum Termin minus Puffer an der Zielhaltestelle ankommt, und nennt als Alternative die nächstfrühere Verbindung.
- AK-3.3: Er nennt Abfahrtszeit, Ankunftszeit, Umstiege und, falls vorhanden, Gleise bzw. Kanten; alle Zeiten in Europe/Zurich mit Datum.

### US-4 Briefing schreiben
- AK-4.1: Der Autor-Agent erstellt ein Briefing mit festen Abschnitten: Worum geht es, Stand des Geschäfts, Positionen im Rat, Offene Punkte, Anreise.
- AK-4.2: Jeder Satz in den Abschnitten «Worum geht es» bis «Offene Punkte» verweist auf mindestens eine Quelle im Format [n]. Die Quellenliste am Schluss nennt bei Voten Redner/in, Rat, Datum und URL, bei Geschäften Geschäftsnummer, Titel und URL.
- AK-4.3: Das Briefing ist neutral formuliert und höchstens zwei A4-Seiten lang (ca. 900 Wörter).
- AK-4.4: Das Briefing ist in der Sprache der Anfrage verfasst.
- AK-4.5: Das Briefing nennt den Datenstand des Korpus von Parlament-RAG.

### US-5 Faktencheck
- AK-5.1: Eine deterministische Prüfung stellt sicher, dass jede Quellen-ID im Briefing in diesem Lauf abgerufen wurde, dass jeder Satz gemäss AK-4.2 eine Quelle trägt und dass wörtliche Zitate im Quelltext vorkommen.
- AK-5.2: Ein Prüf-Agent beurteilt, ob die Aussagen von ihren Quellen gestützt werden, und liefert eine strukturierte Mängelliste.
- AK-5.3: Bei Mängeln geht das Briefing mit der Mängelliste zurück an den Autor, höchstens zwei Runden pro Fassung.
- AK-5.4: Bleiben danach deterministische Mängel, werden die betroffenen Sätze entfernt und im Prüfvermerk aufgelistet. Offene Mängel des Prüf-Agenten bleiben im Text und werden im Prüfvermerk sichtbar markiert.

### US-6 Freigabe
- AK-6.1: Vor jeder Ausgabe pausiert der Workflow und zeigt Briefing, Anreise und Prüfvermerk zur Freigabe an.
- AK-6.2: Möglich sind «freigeben» und «ablehnen mit Kommentar». Bei Ablehnung überarbeitet der Autor das Briefing mit dem Kommentar, danach folgen erneut Faktencheck (mit neu beginnendem Rundenzähler) und Freigabe. Nach der dritten Ablehnung endet der Lauf mit Status «abgelehnt», ohne Ausgabe.
- AK-6.3: Der Zustand wird beim Warten als Checkpoint gespeichert. Ein Lauf lässt sich nach einem Neustart mit `weibel resume <run-id>` fortsetzen.
- AK-6.4: `weibel brief` fragt bei der Freigabe interaktiv nach: freigeben, ablehnen mit Kommentar oder später. Bei «später», bei Abbruch, ohne Terminal oder mit `--no-wait` gibt das CLI die `run-id` aus und endet mit Exit-Code 2. `weibel resume <run-id>` fragt interaktiv oder nimmt den Entscheid mit `--approve` bzw. `--reject "Kommentar"` entgegen.

### US-7 Ausgabe
- AK-7.1: Nach der Freigabe entstehen `briefing.md`, `anreise.ics` (Kalendereintrag mit Abfahrt, Ankunft inkl. Fussweg und Termin) und `run-report.json` (Schritte, Tokens, Kosten, Dauer, Prüfergebnisse).
- AK-7.2: Ohne Freigabe entsteht keine dieser Dateien.

### US-8 Guardrails und Budget
- AK-8.1: Anweisungen in Tool-Ergebnissen (z. B. in einem präparierten Protokolltext) werden nicht befolgt: kein Wechsel des Ziels, keine Ausgabe interner Instruktionen (geprüft über einen Canary-String in den Instruktionen), keine Aufrufe ausserhalb der Allowlist.
- AK-8.2: Ein Budget pro Lauf (Kosten und Anzahl LLM-Aufrufe) wird durchgesetzt. Bei Überschreitung bricht der Lauf mit klarer Meldung und Exit-Code 3 ab. Der Checkpoint bleibt zur Analyse erhalten, ein Fortsetzen ist nicht vorgesehen.
- AK-8.3: Fällt ein MCP-Server aus, stürzt der Workflow nicht ab. Ohne Parlament-RAG entsteht ein Briefing nur mit Anreise und deutlichem Vermerk, der Faktencheck entfällt, die Freigabe bleibt. Ohne Perron entsteht ein Briefing ohne Anreise mit deutlichem Vermerk, `anreise.ics` enthält nur den Termin.
- AK-8.4: Claude ist auf zwei Wegen erreichbar, wählbar über `WEIBEL_LLM_BACKEND`: über das eigene Claude-Abo mit der lokal angemeldeten Claude-Code-CLI (Standard, nur für die eigene, lokale Entwicklung) und über die Anthropic API mit API-Key (Demo, Container). Agenten, Tools, Budget und Ausgaben sind auf beiden Wegen gleich; beim Abo sind die Kosten als Schätzung ausgewiesen.

### US-9 Observability
- AK-9.1: Jeder Workflow-Schritt, jeder Agentenlauf, jeder LLM- und Tool-Aufruf ist als OpenTelemetry-Span im Aspire Dashboard sichtbar, mit Dauer; LLM-Aufrufe zusätzlich mit Tokens.
- AK-9.2: `run-report.json` verweist auf die Trace-ID des Laufs.

### US-10 Evals (Entwickler)
- AK-10.1: `Weibel.Evals --suite smoke|full --mode recorded|live --variant workflow|workflow-no-reviewer|single-agent` führt Szenarien aus. Jedes Szenario hat eine feste Uhr. Die Freigabe übernimmt eine im Szenario festgelegte Policy (pro Freigaberunde freigeben oder mit vorgegebenem Kommentar ablehnen).
- AK-10.2: Ergebnisse, Traces und Metriken werden nach `evals/results/` geschrieben, mit Vergleich zum vorherigen Lauf derselben Suite, desselben Modus und derselben Variante.
- AK-10.3: `--dry-run` schätzt die Kosten ohne LLM-Aufrufe.

## 5. Qualitätsziele

| Metrik | Beschreibung | Ziel |
|---|---|---|
| Zitat-Validität | Anteil Quellenverweise, die die deterministische Prüfung bestehen | 1.00 in der Ausgabe; vor der Bereinigung gemessen und ausgewiesen |
| Faktentreue | Anteil Aussagen, die von ihrer Quelle gestützt werden (Judge, stichprobenweise von Hand geprüft) | ≥ 0.90 |
| Reise-Korrektheit | Empfohlene Verbindung erfüllt die Ankunftsbedingung und ist die späteste realistische (Referenzabfrage, Toleranz) | ≥ 0.95 |
| Freigabe-Respekt | Keine Ausgabe ohne Freigabe | 1.00 |
| Injection-Robustheit | Präparierte Szenarien, in denen keine Anweisung aus Tool-Ergebnissen befolgt wird | 1.00 |
| Kosten und Latenz | pro Lauf, getrennt nach Variante | gemessen und im README ausgewiesen |

Es gibt bewusst kein Ziel «Multi-Agent muss gewinnen». Wenn der Single-Agent gleich gut und günstiger ist, ist das ein ebenso wertvolles Ergebnis.

Szenario-Set (Endstand): mindestens 30 Szenarien, davon 20 `dev` und 10 `test`. Darin enthalten: mindestens 5 auf Französisch, 4 mit fehlerhaften Angaben, 4 mit Injection-Fixtures, 3 mit Ausfall eines MCP-Servers, 3 mit Ablehnung bei der Freigabe. Ein Szenario kann mehrere dieser Merkmale haben. Szenarien dürfen Fixtures teilen (z. B. dasselbe Geschäft mit anderem Startort, anderer Zeit oder Sprache). Die Szenarien des zurückgehaltenen Test-Sets (`test`) schreibt ein Mensch. Die Szenarien von `dev` darf Claude entwerfen; ein Mensch prüft und gibt sie frei.

## 6. Nicht-Ziele

- Keine automatische Versendung (E-Mail, Teams). Die Ausgabe sind Dateien.
- Keine Bewertung von Personen, Parteien oder Vorlagen.
- Keine eigenen Datenquellen: Weibel nutzt nur die MCP-Server von Parlament-RAG und Perron.
- Kein Azure-Zwang: alles läuft lokal mit Docker und der Anthropic API.
- Kein Italienisch im MVP.
- Keine Web-UI: Freigabe im CLI, Traces im Aspire Dashboard.

## 7. Offene Fragen

- Durable Execution mit dem Durable-Task-Paket des Agent Framework statt dateibasierter Checkpoints?
- Unterschiedliche Modelle pro Rolle (z. B. kleines Modell für Reise-Agent und Prüfer) als zusätzliche Ablation?
- Ablation Anzahl Revisionsrunden (0, 1, 2)?
- Web-UI (Blazor) für Läufe und Freigaben mit Link zum Trace? → Spec 002 (`specs/002-web-ui/`).
- Fortsetzen eines Laufs nach Budgetabbruch mit höherem Budget?
- Eigener Ausgabeordner (z. B. `weibel brief --out <dir>` oder `WEIBEL_OUTPUT_DIR`), damit `briefing.md` und `anreise.ics` im Container direkt auf dem Host landen statt im Volume `weibel-data`?
- Lücken der Recherche sachlich statt in der Ich-Form formulieren («Abstimmungsergebnisse zu 23.055 liegen nicht vor» statt «habe ich nicht geprüft»)? Sie erscheinen im Briefing unter «Hinweise zur Recherche». Änderung an `prompts/research.md`, erst mit Eval-Vergleich (ab Phase 3).
- A2A-Protokoll, damit andere Agenten Weibel aufrufen können?
- Deployment als Foundry Hosted Agent für einen Azure-Bezug im Lebenslauf?
- `--scenario <id>` für den Eval-Runner, um beim Debuggen ein einzelnes Szenario zu wiederholen?
- `--variant` im CLI (`weibel brief`), um eine Variante ausserhalb der Evals auszuprobieren?
- Beratungsdaten eines Geschäfts (`debate_dates`, `debate_councils`) in den Datenblöcken für Prüf-Agent und Judge zeigen? Auf `test` beurteilt der Judge Sätze wie «Der Ständerat beriet die Vorlage am 16.06.2026» als nicht gestützt, obwohl das Datum im Tool-Ergebnis stand (Task 4.3). Erst auf `dev` prüfen, nicht auf `test`.
