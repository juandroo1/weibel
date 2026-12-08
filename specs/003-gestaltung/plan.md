# Plan 003 – Gestaltung und Bedienung der Web-UI

Bezieht sich auf: `spec.md` Version 0.1 (dieser Ordner), Spec 002 Version 0.1 (`specs/002-web-ui/`) und Spec 001 Version 0.2 (`specs/001-weibel/`).

## 1. Vorgehen

Erst entwerfen, dann bauen:

1. **Startbereitschaft zuerst** (Task 0.1). Der Fehler mit der fehlenden Claude-Code-CLI ist unabhängig von der Gestaltung und wird sofort behoben.
2. **Zwei Entwürfe** (Task 0.2) als statische HTML-Seiten, ohne Änderung an der Anwendung. Sandro wählt.
3. **Gestaltungsgrundlage** (Task 0.3): Farben, Schrift, Komponenten und Layout in der Anwendung, dazu die Prüfung der Fachbegriffe.
4. **Seite um Seite** (Phase 1) in der gewählten Gestaltung und mit den neuen Begriffen. Funktionen und Logik bleiben; geändert werden Markup, Texte und Komponenten.
5. **Abnahme und Usability-Test** (Phase 2), dann README (Phase 3).

Die Architektur aus Spec 002 bleibt unverändert: `RunCoordinator`, `RunLauncher`, `RunStore`, Endpunkte, Sicherheit, Tests ohne Kosten.

## 2. Startbereitschaft und lokaler Start (US-6)

### Prüfung des Sprachmodells

- Neu in Weibel.Core (`Llm/LlmReadiness.cs`): eine Prüfung ohne Modellaufruf.
  - Backend `claude-code`: Die ausführbare Datei aus `ClaudeCodeOptions.Executable` mit `--version` starten, Zeitlimit 5 Sekunden. Ergebnis «bereit» mit Version oder «nicht bereit» mit Grund: nicht gefunden, Zeitlimit, Exit-Code.
  - Backend `api`: Schlüssel gesetzt (nicht leer). Der Schlüssel wird nicht geprüft und nie angezeigt.
  - Rückgabe: Zustand, Text für die Nutzerin (Alltagssprache, mit Handlungsanweisung) und technischer Text (für «Technische Angaben» und `/health`).
- Ob die CLI angemeldet ist, prüft sie nicht. Bietet die Claude-Code-CLI dafür einen Befehl ohne Modellaufruf, wird das im Task anhand der aktuellen Doku geprüft und als Abweichung festgehalten, sonst bleibt es eine offene Frage.
- Web-UI: Das Ergebnis wird wie der Status der MCP-Server 30 Sekunden zwischengespeichert und nach dem Interaktivwerden der Seite geladen. «Briefing erstellen» ist gesperrt, solange das Sprachmodell nicht bereit ist; der `RunCoordinator` prüft vor dem Start zusätzlich und lehnt ab (zweite Absicherung, Test).
- `/health`: dritte Prüfung `llm`; nicht bereit ergibt `Degraded` (HTTP 200), wie bei einem MCP-Server (Entscheid aus Spec 002, Task 0.3).
- Das CLI bleibt unverändert.
- Umsetzung (Task 0.1): `LlmReadiness` in `Weibel.Core/Llm/LlmReadiness.cs` mit `LlmReadinessResult(IsReady, Message, Detail)`; `claude-code` startet `<WEIBEL_CLAUDE_EXECUTABLE> --version` über `IProcessRunner` mit derselben bereinigten Umgebung wie die echten Aufrufe, Zeitlimit 5 Sekunden. Texte für die Nutzerin: im Container «Im Container gibt es das Claude-Abo nicht. …» (AK-6.2), lokal «Die Claude-Code-CLI wurde nicht gefunden. Installiere sie und melde dich an, oder setze WEIBEL_CLAUDE_EXECUTABLE.», bei Exit-Code oder Zeitlimit «Die Claude-Code-CLI startet nicht …» bzw. «… antwortet nicht …». Der Container wird wie in `LoopbackGuard` an `DOTNET_RUNNING_IN_CONTAINER` erkannt. In der Web-UI hält `LlmStatus` das Ergebnis 30 Sekunden; das Formular lädt es nach dem Interaktivwerden zusammen mit den Servern, zeigt es unter «LLM» in «Vor dem Start» und sperrt «Lauf starten» mit der Meldung beim Knopf. `RunCoordinator.StartAsync` prüft nach dem Intake und vor der Reservation (`StartOutcome.NoModel` mit `Message`, kein Eintrag in `runs`). Befehle in Backticks erscheinen als Code (`CodeText`). `/health` hat die dritte Prüfung `llm`; das JSON behält `servers` (nur die MCP-Server) und hat zusätzlich `llm` mit `status` und `description` (technischer Text). Tests verwenden nie die echte CLI (`FakeModelReadiness`).

### Lokaler Start

- `src/Weibel.Web/Properties/launchSettings.json` setzt für `dotnet run` den Datenordner auf `data/` im Hauptordner des Repos und `OTEL_EXPORTER_OTLP_ENDPOINT` auf `http://127.0.0.1:4317`.
- Gesetzte Umgebungsvariablen haben Vorrang (AK-6.4). Ob `dotnet run` Werte aus `launchSettings.json` über gesetzte Variablen legt, wird im Task geprüft. Wenn ja, setzt stattdessen die Web-UI diese Standardwerte selbst, nur in der Umgebung `Development`.
- `.gitignore`: zusätzlich `src/Weibel.Web/data/`, falls dort aus früheren Starts Daten liegen.
- Umsetzung (Task 0.1): Geprüft: `dotnet run` legt Werte aus `launchSettings.json` über gesetzte Umgebungsvariablen. Darum setzt das Startprofil nur `WEIBEL_WEB_LOCAL_DEFAULTS=true`; `LocalDefaults` sucht von der Content Root aufwärts den Hauptordner (`Weibel.slnx`) und fügt `WEIBEL_DATA_DIR=<Hauptordner>/data` und `OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317` als unterste Konfigurationsquelle ein. Gesetzte Variablen (auch leere) gewinnen. Ohne das Signal (Tests, Container, veröffentlichte Anwendung) ändert sich nichts.

## 3. Gestaltung

### Entwürfe (Task 0.2)

- Statische HTML-Seiten in `docs/design/003/`, erzeugt mit derselben Tailwind-CLI (Version aus `tailwind.json`) aus einer eigenen Eingabedatei. Inhalt aus einem echten Lauf (Briefing «Armeebotschaft 2026» aus `docs/beispiel-briefing.md`).
- Pro Richtung drei Seiten («Neues Briefing», Briefing zur Freigabe mit einem offenen Mangel, Übersicht), dazu Bildschirmfotos auf 1280 und 360 Pixeln (`docs/design/003/<richtung>-<seite>-<breite>.png`).
- Die Entwürfe zeigen bereits die neuen Begriffe (Abschnitt 4) und die Startbereitschaft (Abschnitt 2).
- Zwei Richtungen als Ausgangspunkt, im Task ausgearbeitet:

| | A «Dossier» | B «Arbeitsplatz» |
|---|---|---|
| Idee | Ruhig wie ein gut gesetztes Dossier; der Inhalt steht im Vordergrund | Klare App-Oberfläche mit deutlicher Führung |
| Grund | Warmes Papierweiss, dunkle Tinte, Trennlinien statt Kästen | Weisse Karten auf hellem Grau, deutliche Flächen |
| Schrift | Serifenschrift für Titel und Briefing, serifenlose für die Bedienung | Durchgehend serifenlos |
| Akzent | Eine gedeckte Akzentfarbe | Eine kräftige Akzentfarbe, Statusfarben stärker |
| Fortschritt | Senkrechte Zeitleiste | Schrittanzeige mit Gruppen |
| Layout | Eine schmale Spalte, Startbereitschaft als Zeile über dem Formular | Zwei Spalten ab 1024 Pixeln, Startbereitschaft als kompakte Karte |

- Für beide gilt AK-1.3: keine Elemente des Corporate Designs von Bund oder Parlament, kein Schweizerkreuz, kein Wappen. Rot als Akzent nur, wenn es nicht als amtliches Bundesrot wirkt.
- Umsetzung (Task 0.2): Entwürfe in `docs/design/003/` (`index.html`, `README.md`, `build.ps1`, Bilder in `bilder/`, Schriften mit Lizenz in `fonts/`). Gewählt: **B «Arbeitsplatz»** in allen Punkten (Entscheidungsprotokoll), ergänzt um aufklappbare Abschnitte des Briefings (AK-2.5) und eine Entscheidungsspalte, die beim Scrollen stehen bleibt. Massgebend für Task 0.3 und Phase 1 sind die Seiten von B: Inter, Farben aus `b-arbeitsplatz/style.input.css`, Karten, nummerierte Schritte im Formular, Erkennung als Abzeichen im Feld, Übersicht als Tabelle mit Kosten ab 1024 Pixeln und als Karten darunter, «wartet auf dich» in Orange, Filter «Nicht abgeschlossen» für Fehler, abgelehnt und abgebrochen.

### Gestaltungsgrundlage (Task 0.3)

- `docs/gestaltung-003.md`: Farben mit Kontrastwerten (jedes verwendete Paar Text/Grund, Bedienelement/Grund, Fokusrahmen), Schrift mit Lizenz und Herkunft, Abstände, Radien, Komponenten mit Zuständen, Symbole, Ton der Sprache, Glossar (Abschnitt 4).
- `Styles/app.css`: Farben, Schrift, Radien und Schatten in `@theme`. Wiederkehrende Grundformen als Klassen in `@layer components` (z. B. Schaltfläche primär, sekundär und gefährlich; Feld; Abzeichen).
- Razor-Komponenten für Strukturen in `Components/Ui/`, zum Beispiel:
  - `Button`
  - `Card`
  - `Notice` (Info, Erfolg, Warnung, Fehler)
  - `StatusBadge`, umgezogen
  - `TechnicalDetails`, aufklappbar, `data-technisch`
  - `Stepper` für den Ablauf
  - `ReadinessLine` für die Startbereitschaft
- Weiterhin keine zusammengesetzten Klassennamen; Zustände über feste Zuordnungen (Spec 002, Abschnitt 2).
- Schrift: Dateien `woff2` mit offener Lizenz (z. B. SIL Open Font License) in `wwwroot/fonts/`, mit Lizenzdatei. Eingecheckt, weil klein und unveränderlich. Version und Quelle stehen in `docs/gestaltung-003.md`. Kein Laden von externen Servern; die CSP (`font-src 'self'`) wird im Task geprüft und nur falls nötig ergänzt.
- Symbole: einfache Inline-SVGs in einer Komponente (`Icon`), keine Symbolschrift und kein Paket.
- Umsetzung (Task 1.2): Seite des Briefings in Arbeit nach Entwurf B: Kopf mit Thema, Termin, `StatusBadge` (neu auch mit Status statt Listeneintrag) und «Seit» bzw. «Dauer»; Karte «Ablauf» mit `Stepper` (Schritte neu mit eigener Zustandsbezeichnung wie «wartet auf dich» oder «abgebrochen» und `data-step`), erste Stufe «Parlament durchsuchen» und «Anreise planen» gleichzeitig; «Abbrechen» mit Rückfrage in der Karte; «Technische Angaben» rechts bzw. darunter mit Kosten, LLM-Aufrufen, Lauf-ID, Trace-Links, Ausfällen und der technischen Meldung. Texte in `RunPageText` (Schrittnamen, Einzelheiten wie «nach deinem Kommentar 1», Endmeldungen als `Notice` mit Link «Neues Briefing»). Freigabe und Ergebnis unverändert unter dem Ablauf (Task 1.3). Tests: `RunPageTextTests`, `RunPageTests` neu mit Sperrliste in sieben Zuständen.
- Umsetzung (Task 1.3): `BriefingRenderer` liefert neben dem ganzen HTML die Einleitung (ohne Überschrift erster Ebene) und die Abschnitte ab jeder Überschrift zweiter Ebene mit Zahl der Marken und Kurzangabe («ab 09:16, an 09:29» aus der Zeile «Empfehlung», «2 Quellen»); Marken in `bg-mark`. Neuer Baustein `BriefingReader`: Karte mit Übersicht «7 Abschnitte · 1 markierter Satz», «Alle aufklappen», jeder Abschnitt als `details`/`summary` mit der Überschrift als `h2`, offen der erste und jeder mit Marke, Text in `prose max-w-[68ch]`. `wwwroot/js/lesesicht.js` (vom eigenen Server, CSP unverändert) schaltet alle Abschnitte und führt einen Quellenverweis zur Quelle: «Quellen» öffnen, hinscrollen, Fokus auf die Quelle, Adresse bleibt. `ApprovalPanel` nach Entwurf B: links Kommentar zur letzten Ablehnung und Lesesicht, rechts eine Spalte (`lg:sticky`) mit «Bitte lies das Briefing und entscheide.» (Prüfergebnis in Sätzen, jeder Mangel mit Abzeichen «schwer»/«leicht»), «Deine Entscheidung» (Rückfrage und Kommentarfeld in der Karte) und «Technische Angaben»; auf dem Telefon Reihenfolge Hinweis, Briefing, Entscheidung, Technisches und eine feste Leiste mit «Freigeben» und «Ablehnen». `RunResultView`: Karte «Ergebnis» mit den beiden Downloads als `knopf-haupt`, Zusammenfassung rechts, Lesesicht darunter; `run-report.json` unter «Technische Angaben». `Run.razor` zeigt bei «wartet auf dich» und «freigegeben» statt des Ablaufs diese Ansichten; die «Technischen Angaben» sind ein `RenderFragment`, das jede Ansicht in ihre Spalte setzt. Tests: Abschnitte und Kurzangaben im Renderer, Zustände der Abschnitte, Prüfergebnis, Aktionsleiste, Downloads und Sperrliste in bUnit; im Browser «Alle aufklappen», Sprung zur Quelle, stehende Spalte und Aktionsleiste, axe auf 360 und 1280 Pixeln.
- Umsetzung (Task 1.4): Übersicht nach Entwurf B: Kopf mit «+ Neues Briefing» als Hauptaktion; Filter als Links in einer Reihe von Abzeichen mit Zahl und `aria-current` (`RunFilter.Shown`: «Wartet auf dich», «In Arbeit», «Freigegeben», neu «Nicht abgeschlossen» mit Fehler, abgelehnt, abgebrochen und unterbrochen); die Werte aus Spec 002 gelten in der Adresse weiter und erscheinen dann als eigenes Abzeichen. Ab 1024 Pixeln Tabelle in einer Karte (Status, Thema, Termin, «Zuletzt geändert», Kosten als `data-technisch`), darunter Karten als ganze Links; was wartet, hat einen orangen Rand und «Lesen und entscheiden →». Briefings ohne Ergebnis zeigen unter dem Thema den Titel ihrer Endmeldung (`RunListItem.Note`, aus `RunPageText`). «Zuletzt geändert» als «heute», «gestern» oder Datum (`RunListItem.When`). Leere Zustände als Karte. Tests: Spalten, Reihenfolge, Hervorhebung, Endmeldung, Zeiten, Abzeichen mit Zahlen und Adressen, alte Filterwerte, beide leeren Zustände und Sperrliste in bUnit; im Browser Filter per Klick.
- Umsetzung (Task 2.1): `ScreenshotTests` (nur mit `WEIBEL_SCREENS=1`) fotografiert 31 Zustände auf 1280 und 360 Pixeln, lange Seiten zusätzlich im Fenster, nach `TestResults/screens/`, und prüft jeden Zustand mit axe und auf waagrechtes Scrollen. Dafür kennt `WebUiServer` Optionen für ein fehlendes Sprachmodell, nicht erreichbare Parlamentsdaten und einen Autor, der nie antwortet; Chromium läuft auf Deutsch (Schweiz), damit Datum und Uhrzeit wie bei der Nutzerin erscheinen. Zehn Befunde der Durchsicht, alle umgesetzt: Abzeichen «abgelehnt» und «abgebrochen» weiss mit Rand statt grau auf grau; gesperrte Hauptschaltfläche hellgrau mit grauer Schrift; in der leeren Übersicht nur eine Hauptaktion; die Rückfrage vor einer Entscheidung wird mittig ins Fenster gerollt (`lesesicht.js`); «Weitere Angaben» mit demselben Pfeil wie alle aufklappbaren Teile; «nicht bereit» in Orange, wenn ein Briefing trotzdem möglich ist (`ReadinessItem.Blocking`); ein abgebrochener Schritt grau statt als Fehler (`StepperState.Stopped`); Downloads auf dem Telefon gleich breit; Spalte der Abzeichen unter «Letzte Briefings» breiter; in der Zusammenfassung «Erstellt» mit Zeit aus `run.json`, Ort von Start und Entscheidung in eigenen Zeilen. Gestaltungsgrundlage und Kontrasttabelle nachgeführt (`muted` auf `line` 6.03:1). Abnahme: Sandro hat die Gestaltung am 08.12.2026 anhand der korrigierten Bildschirmfotos abgenommen (PR #44).
- Umsetzung (Task 2.2): Durchgang mit Claude als Andrea (Entscheid Sandro) gegen die echten Server, Briefing `20261208-221834-6a41`, 1.03 USD Abo-Kontingent; alle fünf Aufgaben ohne Hilfe gelöst, Protokoll in `docs/usability-003.md`. Korrigiert in einer Iteration: Text zu entfernten Sätzen ohne «ohne Beleg», Prüfvermerk dann aufgeklappt (`BriefingReader.OpenNote`, `BriefingMarkdown.NoteHeadings`), «nicht bestanden» nur ohne Entfernung (U1); «Deine Freigabe» nach einer Ablehnung ausstehend statt erledigt (U3); Dauer im Kopf gerundet wie in der Zusammenfassung (U4); «Nach Prüfung überarbeitet» statt «Überarbeitungen» (U5). Sprache des Prüfvermerks (U2) unter «Offene Fragen».
- Umsetzung (Task 3.1): Ein echtes Briefing über das Abo gegen Parlament-RAG und Perron (`20261208-223610-6a8c`, 0.96 USD, 12 LLM-Aufrufe, eine Ablehnung «Bitte die Abkürzungen ausschreiben.»), aufgenommen im ersten Versuch mit Playwright in Chromium (1280 × 800, `de-CH`), Aufnahmeprogramm wie in Spec 002 ausserhalb des Repos. `docs/images/web-demo.gif` (52 s, 7.6 MB, Wartezeiten mit ffmpeg herausgeschnitten) und fünf Bilder aus demselben Lauf: `web-formular`, `web-fortschritt`, `web-freigabe` (neue Fassung mit Kommentar), neu `web-ergebnis` und `web-briefings` (Übersicht, im Datenordner der Aufnahme mit vier früheren Briefings). Datenordner `data/demo-003/`, Budget 2.50 USD nur für die Sitzung. README: Statuszeile mit Spec 003, Abschnitt «Web-UI» mit den Begriffen des Glossars und Verweis auf Gestaltungsgrundlage und Spec 003; «Lauf» bleibt dort, wo CLI, Evals und `run.json` gemeint sind. Kein Mangel im Bild: Die Prüfung liess keinen offen (wie in Spec 002 vereinbart, kein weiterer Versuch).
- Umsetzung (Task 1.1): «Neues Briefing» aus den Bausteinen: Formular als Karte mit den Gruppen 1 «Wann», 2 «Woher», 3 «Worum es geht»; `NewRunForm.Subject` mit `Detect` (Format von `Intake.IsBusinessNumber`, neu öffentlich) ersetzt Thema und Geschäftsnummer, `ToInput` liefert die Eingabe und die Fehler des Formulars (Puffer, falsches Format), deren Felder der Intake nicht noch einmal meldet. Erkennung beim Tippen (`oninput`), geprüft weiterhin beim Verlassen des Felds. `StartReadiness` mit den Texten in Alltagssprache, `StartConditions` als Karte «Bereit für ein Briefing», `StartTechnicalDetails` mit Budget, Backend und den Meldungen der Prüfungen. Gesperrter Start als `Notice` bei der Hauptaktion. `RecentRuns` als Karte «Letzte Briefings». Statusnamen der Web-UI in `WebStatusText` («in Arbeit», «wartet auf dich»), auch im Filter der Übersicht; CLI und `run.json` unverändert. Tests: `NewRunFormTests` (Erkennung), `NewRunPageTests` neu mit Sperrliste in fünf Zuständen.
- Umsetzung (Task 0.3): `docs/gestaltung-003.md` mit Farben, Kontrasttabelle (32 Paare), Schrift, Abständen, Bausteinen, Symbolen, Ton und Glossar. `@theme` mit den Farben von B, Inter in `wwwroot/fonts/` (`@font-face`, CSP unverändert), Grundformen `karte`, `feld`, `knopf-haupt`, `knopf-neben`, `knopf-gefahr`, `knopf-link`, `abzeichen`. Bausteine `Button`, `Card`, `Notice`, `StatusBadge` (aus `Components/Runs/`), `TechnicalDetails`, `Stepper` (Zustand `StepperState`, weil `StepState` im Workflow schon belegt ist), `ReadinessLine`, `Icon`. `MainLayout` mit Kopf, Navigation «Neues Briefing» / «Briefings», Zähler «wartet auf dich» und Fusszeile; Seitentitel und Hauptüberschriften nach dem Glossar. Das Bundesrot `accent-50` bis `accent-800` ist in allen Seiten mechanisch durch `accent-soft`, `accent` und `accent-strong` ersetzt; die übrigen Tailwind-Farben der Seiten fallen mit Phase 1. Tests: `ContrastTests` (Tabelle gegen `@theme`, kein `accent-<zahl>` mehr), `Blocklist` mit Test für den Rahmen, `UiComponentTests`, Schrift und CSS in `WebHostTests`; Browser-Durchgang mit axe grün.

## 4. Sprache

### Glossar

| Bisher in der Web-UI | Neu |
|---|---|
| Neuer Lauf | Neues Briefing |
| Läufe | Briefings |
| Lauf starten | Briefing erstellen |
| Lauf abbrechen | Abbrechen |
| Recherche | Parlament durchsuchen |
| Reise | Anreise planen |
| Autor (Entwurf / nach Ablehnung) | Briefing schreiben / Briefing überarbeiten |
| Faktencheck | Belege prüfen |
| Prüf-Agent | Inhalt prüfen |
| Bereinigung | Unbelegtes entfernen |
| Freigabe | Deine Freigabe |
| Ausgabe | Dateien erstellen |
| Status «läuft» | «in Arbeit» |
| Status «wartet auf Freigabe» | «wartet auf dich» |
| Parlament-RAG / Perron | Parlamentsdaten / Fahrplan (Namen der Dienste nur unter «Technische Angaben») |
| LLM-Backend, Claude-Code-CLI | Sprachmodell (Einzelheiten unter «Technische Angaben») |
| Kosten, LLM-Aufrufe, Trace, Lauf-ID | nur unter «Technische Angaben» |

- Die Werte im Filter der Adresse (`/runs?status=wartet`) und die Pfade bleiben, damit Links aus Spec 002 gültig bleiben.
- Statuswerte in `run.json`, im CLI und in den Evals bleiben (AK-5.3).
- Der endgültige Wortlaut wird in Task 0.2 mit den Entwürfen vorgelegt und in Task 0.3 festgehalten.

### Sperrliste und Test

- Sperrliste (als Wörter, ohne Gross-/Kleinschreibung): `LLM`, `Trace`, `Tool`, `Tools`, `Agent`, `CLI`, `Backend`, `MCP`, `Token`, `Lauf`, `Läufe`, `Run`.
- Test (bUnit, pro Seite und Zustand): Text der gerenderten Seite ohne die Bereiche mit `data-technisch` und ohne das Briefing selbst (der Inhalt stammt von den Agenten). Kein Wort der Sperrliste darf vorkommen. Ab Task 0.3 für das Layout, danach in jedem Task für die bearbeitete Seite.

## 5. Seiten

| Seite | Was sich ändert |
|---|---|
| Kopf und Navigation | Wortmarke «Weibel» mit kurzer Unterzeile, Navigation «Neues Briefing», «Briefings» mit Zähler «wartet auf dich», einheitliche Breite, Fusszeile mit dem Hinweis «Nur öffentliche Daten» und einem Link auf das Repo |
| `/` Neues Briefing | Gruppen «Wann», «Woher», «Worum es geht»; ein Feld «Thema oder Geschäftsnummer» mit Anzeige, was erkannt wurde (AK-3.4); Startbereitschaft als kompakte Zeile oder Karte; «Technische Angaben» (Budget, Sprachmodell) eingeklappt; letzte Briefings als Liste in der neuen Gestaltung |
| `/runs/{id}` in Arbeit | Kopf mit Thema, Termin, Status und Zeit; Ablauf mit verständlichen Schritten, Recherche und Anreise parallel; Hinweis zur Wartezeit; «Technische Angaben» mit Kosten, Modellaufrufen, Lauf-ID und Trace-Links; Meldungen in Alltagssprache |
| `/runs/{id}` zur Freigabe | Satz «Bitte lies das Briefing und entscheide.» mit dem Prüfergebnis; Kommentar zur letzten Ablehnung; Briefing in der Lesesicht mit aufklappbaren Abschnitten (AK-2.5; `BriefingRenderer` fasst jeden Abschnitt ab einer Überschrift zweiter Ebene in `details`/`summary`); ab 1024 Pixeln Entscheidungsspalte, die stehen bleibt; auf dem Telefon Aktionsleiste unten |
| `/runs/{id}` Ergebnis | Downloads als Hauptaktion, Briefing in der Lesesicht, Zusammenfassung; Kosten und Trace unter «Technische Angaben» |
| `/runs` Briefings | Liste mit Status, Thema, Termin und letzter Änderung; Filter; Hervorhebung von «wartet auf dich»; Kosten und Herkunft unter «Technische Angaben» pro Eintrag oder als Spalte erst ab 1024 Pixeln (im Entwurf entschieden) |

## 6. Tests

- Alle bestehenden Tests bleiben inhaltlich erhalten. Wo sie Texte prüfen, werden sie auf die neuen Begriffe umgestellt, im selben Task wie die Seite. Bevorzugt werden Rollen, Labels und `data-testid`, damit spätere Textänderungen weniger Tests berühren.
- Neu:
  - `LlmReadinessTests`: Datei fehlt, Zeitlimit, Exit-Code ungleich 0, Erfolg; `api` mit und ohne Schlüssel. Ausführbare Dateien für die Tests als kleine Skripte bzw. Pfad auf eine nicht vorhandene Datei, ohne die echte CLI.
  - Formular: Start gesperrt, Meldung, `RunCoordinator` lehnt ohne bereites Sprachmodell ab; `/health` mit drittem Eintrag.
  - Gemeinsames Feld (AK-3.4): Thema, Geschäftsnummer (auch mit Leerzeichen), Grenzfälle `1234` und `24.12` mit Meldung, Anzeige des Erkannten, Meldungen des Intake beim Feld; die Erkennung verwendet dasselbe Format wie der Intake (ein Test vergleicht beide).
  - Sperrliste (Abschnitt 4).
  - Kontrast: ein Test, der die Farbpaare aus `@theme` gegen die Kontrastwerte aus `docs/gestaltung-003.md` rechnet; axe prüft zusätzlich im Browser.
- `PersonaTests` (Playwright, axe, 1280 und 360 Pixel) laufen nach jedem Task der Phase 1 grün, mit den neuen Texten.
- Bildschirmfotos für die Abnahme (Task 2.1) erzeugt ein eigener Test, nur auf Wunsch (Umgebungsvariable), in `TestResults/screens/`, nicht eingecheckt.
- Tests verursachen keine Kosten.

## 7. Usability-Test (Task 2.2)

- Gleiche fünf Aufgaben wie in Spec 002, mit den neuen Begriffen, mit einem echten Lauf über das Abo (etwa 1 USD pro Durchgang, vorher Rückfrage).
- Testperson: eine Person ohne Kenntnis des Projekts, organisiert von Sandro. Sandro beobachtet und notiert, Claude bereitet Umgebung und Protokoll vor und wertet aus.
- Protokoll in `docs/usability-003.md`, Befunde in höchstens einer Iteration behoben.
- Findet sich keine Testperson, entscheidet Sandro, ob der Task entfällt (Entscheidungsprotokoll).

## 8. Docker, CI und Konfiguration

- Docker: keine neuen Services. Im Container meldet die Web-UI mit `claude-code` das Sprachmodell als nicht bereit und sperrt den Start (gewolltes Verhalten, AK-6.2). Der Smoke-Test der CI erwartet für `/health` darum `Degraded`: beide Server `Healthy`, `llm` `Degraded` (Entscheid in Task 0.1; prüft genau den Fall des Containers, ohne Schlüssel in der CI).
- `.env.example`: keine neuen Variablen geplant.
- Schriftdateien werden mit dem Projekt veröffentlicht (`wwwroot`), auch im Image.

## 9. Risiken

| Risiko | Massnahme |
|---|---|
| Gestaltung ist Geschmackssache, Umbau nach der Umsetzung teuer | Entwürfe mit Bildschirmfotos vor dem Bau, Wahl durch Sandro |
| Neue Begriffe brechen viele Tests | Seite für Seite; Tests auf Rollen, Labels und `data-testid` umstellen |
| Barrierefreiheit leidet unter der neuen Gestaltung (Kontraste, Fokus, Zielgrössen) | Kontrastwerte in der Gestaltungsgrundlage, Kontrast-Test, axe in jedem Task |
| Schriftlizenz unklar | Nur Schriften mit offener Lizenz, Lizenzdatei im Repo, Quelle und Version dokumentiert |
| Prüfung der CLI ist langsam oder hängt | Zeitlimit 5 Sekunden, Zwischenspeicher 30 Sekunden, Laden erst nach dem Interaktivwerden |
| Eindruck eines amtlichen Angebots | AK-1.3, Prüfung beim Entwurf |
| Zu viel Umfang (neue Funktionen «nebenbei») | Nicht-Ziele, Ideen unter «Offene Fragen» |

## 10. Entscheidungsprotokoll

| Datum | Entscheidung | Grund |
|---|---|---|
| 2026-12-07 | Spec 003 für Gestaltung, Sprache und Startbereitschaft der Web-UI (Entscheid Sandro) | Erster echter Gebrauch: Oberfläche «ziemlich hässlich», Lauf im Container sicher gescheitert, Fachbegriffe offen aus Spec 002 |
| 2026-12-07 | Zwei Entwürfe als statische Seiten vor der Umsetzung; Sandro wählt | Gestaltung ist Geschmackssache; Änderungen an Entwürfen kosten wenig |
| 2026-12-07 | Tailwind CSS v4 bleibt, keine Komponentenbibliothek | Entscheid Sandro aus Spec 002; eigene Razor-Komponenten genügen |
| 2026-12-07 | Neue Begriffe nur in der Web-UI; CLI, Datenordner und Evals behalten ihre Begriffe | Kein Umbau ausserhalb der Oberfläche; Adressen und Dateien aus Spec 002 bleiben gültig |
| 2026-12-07 | Startbereitschaft des Sprachmodells ohne Modellaufruf (`--version` bzw. Schlüssel gesetzt) | Keine Kosten bei jedem Seitenaufruf; deckt den häufigsten Fehler (Container ohne CLI) ab |
| 2026-12-08 | Task 0.1: Standardwerte für `dotnet run` nicht in `launchSettings.json`, sondern über das Signal `WEIBEL_WEB_LOCAL_DEFAULTS` als unterste Konfigurationsquelle | Geprüft: `dotnet run` legt Werte aus `launchSettings.json` über gesetzte Variablen; AK-6.4 verlangt den Vorrang gesetzter Variablen |
| 2026-12-08 | Task 0.1: CI-Smoke-Test erwartet `Degraded` (Server `Healthy`, `llm` `Degraded`) statt `api` mit Platzhalter-Schlüssel (Entscheid Sandro) | Prüft den gesperrten Start im Container; keine Schlüssel, auch keine Platzhalter, in der CI |
| 2026-12-08 | Ein Feld «Thema oder Geschäftsnummer» mit automatischer Erkennung statt zwei Feldern (AK-3.4, Entscheid Sandro) | Usability: Man muss vorher nicht wissen, was man hat; die Regel «Geschäftsnummer hat Vorrang» fällt weg. Eingaben, die wie eine Nummer aussehen, aber das Format verfehlen, ergeben eine Meldung statt stillschweigend ein Thema. Nur das Formular ändert sich |
| 2026-12-08 | Task 2.1: Bildschirmfotos als Dateien in `TestResults/screens/`, Abnahme über den Chat (Entscheid Sandro) | Sandro schaut sie unterwegs auf dem Handy an; eine Übersichtsseite ist dafür nicht nötig |
| 2026-12-08 | Task 3.1: Fünf Bilder statt drei (zusätzlich Ergebnis und Übersicht), alle auf 1280 Pixeln; ein Versuch, kein Mangel im Bild (Entscheid Sandro) | Ergebnis und Übersicht sind in Spec 003 neu gestaltet; ein Mangel lässt sich nicht erzwingen |
| 2026-12-08 | Task 2.2: Prüfvermerk bleibt unverändert, obwohl er Entwicklersprache enthält (U2) | Er ist Teil von `briefing.md` und kommt aus dem Workflow; Spec 003 ändert nur die Web-UI (AK-5.3). Offene Frage in `spec.md` |
| 2026-12-08 | Task 2.2: `BriefingMarkdown.NoteHeadings` öffentlich, damit die Web-UI den Prüfvermerk findet und aufklappt (U1) | Nur ein Zugriff auf bestehende Überschriften, kein neues Verhalten des Workflows |
| 2026-12-08 | Task 2.2: Claude spielt die Persona Andrea statt einer Person ohne Projektkenntnis (Entscheid Sandro, Variante A) | Keine Testperson verfügbar; das Protokoll sagt das offen, das Qualitätsziel «Erste Bedienung» durch eine Person ohne Projektkenntnis bleibt unbelegt und offen. Budget 2.50 USD nur für die Sitzung |
| 2026-12-08 | Task 2.1: Gestaltung abgenommen (Entscheid Sandro) | Nach der einen Korrekturrunde keine weiteren Punkte; Qualitätsziel «Gestaltung» erfüllt |
| 2026-12-08 | Task 2.1: Alle zehn Befunde der eigenen Durchsicht umgesetzt (Entscheid Sandro) | Eine Iteration nach plan.md; die Gestaltungsgrundlage beschreibt die neuen Zustände |
| 2026-12-08 | Task 1.4: Kein Startort unter dem Thema, anders als im Entwurf (Entscheid Sandro) | Der Startort steht nicht in `run.json`; ihn aufzunehmen hiesse den Workflow ändern, Spec 003 ändert nur die Web-UI (AK-5.3) |
| 2026-12-08 | Task 1.4: Spalte «Herkunft» entfällt (Entscheid Sandro) | Nicht im Entwurf B, und «CLI» steht auf der Sperrliste; die Herkunft steht weiter in der Zusammenfassung eines freigegebenen Briefings («im Terminal», «im Browser») |
| 2026-12-08 | Task 1.4: Filter als Links statt Auswahlliste; «Nicht abgeschlossen» neu, die übrigen Werte aus Spec 002 nur noch über die Adresse | So im Entwurf B (Task 0.2); Links aus Spec 002 bleiben gültig |
| 2026-12-08 | Task 1.3: Ablauf ausgeblendet, solange das Briefing auf dich wartet oder freigegeben ist; die Lesesicht ohne die Überschrift «Briefing: Thema»; ein Skript öffnet «Quellen» beim Klick auf einen Verweis (Entscheid Sandro) | Wie im Plan des Tasks vorgeschlagen; der Kopf der Seite nennt das Thema schon, `briefing.md` bleibt unverändert |
| 2026-12-08 | Task 1.3: Das Skript führt den Sprung zur Quelle selbst aus (öffnen, scrollen, Fokus) und lässt die Adresse unverändert | Gefunden im Browser-Test: Mit `<base href="/">` löst der Browser «#quelle-1» gegen die Wurzel auf, der Klick führte auf die Startseite. Der Fehler bestand seit Spec 002 |
| 2026-12-08 | Task 1.3: `run-report.json` nicht mehr als Download neben Briefing und Kalenderdatei, sondern unter «Technische Angaben»; der Hinweis «Nicht vorhanden» nennt nur die beiden Dateien | AK-4.4: die zwei Dateien sind die Hauptaktion; der Bericht ist technisch, ohne ihn steht «keine Zusammenfassung» |
| 2026-12-08 | Task 1.3: Testhilfe `KeyboardReachesEverythingAsync` erkennt Elemente an einer Marke statt an den ersten 80 Zeichen ihres HTML | Die Köpfe der Abschnitte beginnen gleich; die Hilfe hielt den zweiten für schon besucht und brach ab |
| 2026-12-08 | Task 1.2: «Belege prüfen» erscheint als Schritt zwischen «Briefing schreiben» und «Inhalt prüfen»: ausstehend, solange der Autor schreibt, erledigt, sobald die Prüfung oder die Bereinigung läuft | Der Workflow meldet den Faktencheck als Klammer um Autor, Prüfer und Bereinigung; so wären zwei Schritte gleichzeitig «in Arbeit». Workflow und Meldungen unverändert |
| 2026-12-08 | Task 1.2: Browser-Durchgang wartet auf Adressen mit `Expect(page).ToHaveURLAsync` statt `WaitForURLAsync` | In der CI blieb `WaitForURLAsync` nach dem Filter hängen: Es wartet auf ein «Load», das eine Navigation innerhalb von Blazor nicht auslöst |
| 2026-12-08 | Task 1.2: Texte der Endmeldungen und Schritt «Recherche und Anreise» der Variante `single-agent` (Entscheid Sandro) | Wie im Plan des Tasks vorgeschlagen |
| 2026-12-08 | Task 1.1: Erkennung als Abzeichen im Feld mit «Geschäftsnummer erkannt» / «Thema erkannt»; der volle Satz «Erkannt: Geschäftsnummer 24.012» nur für Screenreader; AK-3.4 angepasst (Entscheid Sandro) | Gewählt ist Entwurf B mit dem Abzeichen im Feld; der volle Satz ist dort auf 360 Pixeln zu breit |
| 2026-12-08 | Task 1.1: Statusnamen «in Arbeit» und «wartet auf dich» in der ganzen Web-UI, auch auf den Seiten der Tasks 1.2 bis 1.4 und im Filter der Übersicht (Entscheid Sandro) | Sonst hiesse derselbe Status auf zwei Seiten verschieden; Werte in `run.json`, im CLI und im Filter der Adresse bleiben |
| 2026-12-08 | Task 1.1: Hinweis im Container ohne den Befehl `dotnet run`; der Befehl steht in der vollen Meldung unter «Technische Angaben» | «run» steht auf der Sperrliste (AK-5.1) |
| 2026-12-08 | Task 0.3: Rand von Feldern und Nebenschaltflächen `edge` (`#80899a`) statt `#c5ccd6` aus Entwurf B | Der Entwurf erreichte auf Weiss nur 1.62:1; WCAG 1.4.11 verlangt 3:1 für Ränder, an denen man ein Bedienelement erkennt. `edge` hat 3.52:1 auf Weiss und 3.20:1 auf dem Hintergrund |
| 2026-12-08 | Task 0.3: Seitentitel und Hauptüberschriften schon jetzt nach dem Glossar, die übrigen Texte der Seiten in Phase 1; Rot mechanisch ersetzt (Entscheid Sandro) | Sonst stünde oben «Briefings» und darunter «Läufe», und die Seiten blieben bis Phase 1 rot |
| 2026-12-08 | Task 0.2: Gestaltung B «Arbeitsplatz» in allen Punkten: Inter, Karten, kräftiges Blau, Erkennung als Abzeichen im Feld, Kosten als Spalte der Übersicht ab 1024 Pixeln, «wartet auf dich» in Orange (Entscheid Sandro) | «gefällt mir durchgängig»; Schrift Inter, Source Serif 4 und Source Sans 3 entfallen in Task 0.3 |
| 2026-12-08 | Task 0.2: Abschnitte des Briefings auf- und zuklappbar, Entscheidung in einer stehenden Spalte (AK-2.5, Entscheid Sandro) | Sonst «muss man ewig scrollen, bis man beim Freigeben ist». Offen bleiben «Worum es geht» und Abschnitte mit markierten Sätzen, damit ein Mangel nicht verborgen wird |
| 2026-12-08 | Task 0.1: Anmeldung der CLI wird nicht geprüft, obwohl `claude auth status --json` sie ohne Modellaufruf meldet | So mit Sandro vereinbart; die Ausgabe enthält persönliche Angaben (E-Mail, Organisation) und dürfte nie angezeigt oder protokolliert werden. Bleibt offene Frage in spec.md |
