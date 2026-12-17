# Spec 003 – Gestaltung und Bedienung der Web-UI

Status: Abgeschlossen · Version 0.1

Baut auf Spec 001 (`specs/001-weibel/`) und Spec 002 (`specs/002-web-ui/`) auf. Agenten, Workflow, Freigabe, Budget und die Funktionen der Web-UI bleiben, wie sie dort beschrieben sind. Diese Spec ändert, wie die Web-UI aussieht, wie sie spricht und wie sie sich vor dem Start verhält.

## 1. Problem

Die Web-UI aus Spec 002 funktioniert, ist barrierefrei geprüft und deckt den Weg der Persona ab. Im ersten echten Gebrauch durch Sandro (07.12.2026) zeigten sich drei Probleme:

- **Sie wirkt unfertig.** Es ist Tailwind mit Standardwerten, ohne eigene Gestaltung: grosse, ungruppierte Felder, eine zur Hälfte leere Spalte «Vor dem Start», acht gleich aussehende Kästen für die Schritte, technische Kennzahlen (Kosten, LLM-Aufrufe, Trace) gleich prominent wie das, was die Nutzerin wirklich wissen will. Sandros Urteil: «ziemlich hässlich».
- **Sie lässt einen Lauf starten, der sicher scheitert.** Im Container gibt es keine Claude-Code-CLI. Das Formular zeigt trotzdem «Claude-Abo über die Claude-Code-CLI», der Lauf startet und endet beim ersten LLM-Aufruf mit «Claude Code CLI ('claude') nicht gefunden». Dasselbe gilt sinngemäss für das Backend `api` ohne Schlüssel.
- **Sie spricht Entwicklersprache.** «Lauf», «LLM-Aufrufe», «Prüf-Agent», «Bereinigung», «Trace», «Claude-Code-CLI» sind für Andrea unverständlich (Usability-Durchgang, `docs/usability-002.md`, Befund B4).

Dazu kommt ein Stolperstein beim lokalen Start: `dotnet run --project src/Weibel.Web` ohne weitere Variablen legt die Läufe in `src/Weibel.Web/data/` ab (nicht in `.gitignore`, nicht derselbe Ordner wie das CLI) und schickt keine Traces ans Aspire Dashboard.

## 2. Ziel

Die Web-UI sieht eigenständig, ruhig und vertrauenswürdig aus und ist ohne Fachbegriffe bedienbar. Wer sie öffnet, sieht auf einen Blick, was zu tun ist, und kann keinen Lauf starten, der aus bekannten Gründen sicher scheitert.

Nebenziel: Das Portfolio zeigt eine Oberfläche, die man jemandem ohne Erklärung zeigen kann.

## 3. Zielgruppe

Unverändert aus Spec 002: lokal eine Person (Sandro), gestaltet für die Persona Andrea (34, Verkehrsverband, keine Entwicklerin).

## 4. User Stories und Akzeptanzkriterien

### US-1 Gestaltung festlegen, bevor gebaut wird
Als Auftraggeber will ich die Gestaltung sehen und wählen, bevor sie umgesetzt wird.

- AK-1.1: Es gibt zwei unterschiedliche Gestaltungsrichtungen als statische Entwürfe der drei Hauptseiten («Neues Briefing», Briefing in Arbeit bzw. zur Freigabe, Übersicht), jeweils auf 1280 und 360 Pixeln. Sandro wählt eine Richtung oder eine Mischung; die Wahl steht im Entscheidungsprotokoll.
- AK-1.2: Die gewählte Gestaltung ist als Gestaltungsgrundlage festgehalten (`docs/gestaltung-003.md`): Farben mit Kontrastwerten, Schrift, Abstände, Komponenten (Schaltflächen, Felder, Statusabzeichen, Karten, Hinweise), Symbole, Ton der Sprache.
- AK-1.3: Die Gestaltung ist eigenständig. Sie übernimmt weder Logo, Wappen, Schweizerkreuz noch das Corporate Design der Bundesverwaltung oder des Parlaments und erweckt nicht den Eindruck eines amtlichen Angebots.

### US-2 Eine einheitliche, ruhige Oberfläche
Als Nutzerin will ich eine Oberfläche, die aufgeräumt wirkt und mich führt.

- AK-2.1: Alle Seiten nutzen die Gestaltungsgrundlage aus AK-1.2: dieselben Farben, Schrift, Abstände und Komponenten. Farben und Schrift stehen an einer Stelle (`@theme` in `Styles/app.css`), Komponenten wiederholen sich nicht als lange Klassenlisten in den Seiten.
- AK-2.2: Jede Seite hat eine klare Hauptaktion, die sich optisch von den Nebenaktionen abhebt.
- AK-2.3: Die Schrift ist lokal ausgeliefert (keine externen Schriftdienste, die CSP bleibt unverändert streng); Lizenz und Herkunft stehen in `docs/gestaltung-003.md`.
- AK-2.4: Das Briefing hat eine eigene Lesesicht mit angenehmer Zeilenlänge (höchstens etwa 75 Zeichen), klarer Gliederung der Abschnitte und gut erkennbaren Quellenverweisen.
- AK-2.5: In der Lesesicht lässt sich jeder Abschnitt des Briefings (Überschrift zweiter Ebene) einzeln auf- und zuklappen, mit der Tastatur bedienbar; «Alle aufklappen» bzw. «Alle zuklappen» schaltet alle um. Offen sind zu Beginn «Worum es geht» und jeder Abschnitt mit einem markierten Satz (ein Mangel wird nie verborgen); zugeklappte Abschnitte zeigen in der Kopfzeile, was sie enthalten, wo es sich anbietet (z. B. Abfahrt und Ankunft, Zahl der Quellen). Die Dateien zum Herunterladen bleiben unverändert.

### US-3 Neues Briefing anfordern
Als Nutzerin will ich auf einen Blick sehen, was ich angeben muss und ob alles bereit ist.

- AK-3.1: Das Formular gruppiert die Angaben in «Wann», «Woher» und «Worum es geht»; optionale Angaben bleiben aufklappbar. Funktionen und Prüfregeln aus Spec 002 (AK-1.1 bis AK-1.5) bleiben unverändert, ausser dem gemeinsamen Feld für Thema und Geschäftsnummer (AK-3.4).
- AK-3.2: Die Startbereitschaft (Parlament-RAG, Perron, Sprachmodell; siehe US-6) steht kompakt beim Formular, nicht als halb leere Spalte. Budget und Angaben zum Sprachmodell stehen unter «Technische Angaben», eingeklappt.
- AK-3.3: Die letzten Briefings unter dem Formular zeigen Status, Thema und Termin in der neuen Gestaltung.
- AK-3.4: Thema und Geschäftsnummer stehen in einem Feld «Thema oder Geschäftsnummer».
  - Besteht die Eingabe nur aus einer Nummer im Format der Geschäftsnummern (zwei Ziffern, Punkt, drei oder vier Ziffern, z. B. `24.012`), gilt sie als Geschäftsnummer, sonst als Thema. Leerzeichen am Anfang und Ende zählen nicht.
  - Beim Tippen zeigt ein Abzeichen im Feld, was erkannt wurde («Geschäftsnummer erkannt» bzw. «Thema erkannt»; auf dem Telefon unter dem Feld). Screenreader lesen mit dem Feld «Erkannt: Geschäftsnummer 24.012» bzw. «Erkannt: Thema» (Entscheidungsprotokoll, Task 1.1).
  - Besteht die Eingabe nur aus Ziffern und Punkten, ohne das Format zu treffen (z. B. `1234`, `24.12`), erscheint beim Feld die Meldung «Geschäftsnummern haben die Form 24.012.»; sie wird nicht als Thema verwendet.
  - Meldungen des Intake zu Thema oder Geschäftsnummer stehen bei diesem Feld. Intake, CLI (`--topic`, `--business`) und die Daten der Läufe bleiben unverändert.

### US-4 Verfolgen und freigeben
Als Nutzerin will ich verstehen, was gerade passiert und was ich entscheiden soll.

- AK-4.1: Der Fortschritt erscheint als Ablauf (Zeitleiste oder Schrittanzeige) mit verständlichen Schrittnamen (US-5), nicht als Liste gleicher Kästen. Recherche und Reise sind als gleichzeitige Schritte erkennbar.
- AK-4.2: Kosten, Anzahl Modellaufrufe, Lauf-ID und Links zum Trace stehen unter «Technische Angaben», eingeklappt. Sichtbar bleiben Status, Termin, Thema und die verstrichene Zeit.
- AK-4.3: Wartet ein Briefing auf Freigabe, steht oben in einem Satz, was zu tun ist, und das Ergebnis der Prüfung (bestanden oder Anzahl offener Mängel). Das Briefing folgt in der Lesesicht (AK-2.4, AK-2.5), die Aktionen in einer Leiste, die beim Lesen erreichbar bleibt (AK-7.3 von Spec 002 gilt weiter); ab 1024 Pixeln steht die Entscheidung in einer Spalte neben dem Briefing, die beim Scrollen stehen bleibt.
- AK-4.4: Das Ergebnis nach der Freigabe stellt die beiden Downloads (Briefing, Kalenderdatei) als Hauptaktion dar.

### US-5 Verständliche Sprache
Als Nutzerin will ich die Oberfläche ohne Fachwissen über Sprachmodelle verstehen.

- AK-5.1: Die Oberfläche verwendet die Begriffe aus dem Glossar in `plan.md` (Abschnitt 4), zum Beispiel «Briefing» statt «Lauf» und Schrittnamen wie «Fakten prüfen» statt «Faktencheck» oder «Prüf-Agent». Fachbegriffe («LLM», «Trace», «Tools», «Agent», «CLI», «Backend») erscheinen nur unter «Technische Angaben».
- AK-5.2: Meldungen bei Fehlern, Abbruch und Budget sagen in Alltagssprache, was passiert ist und was die Nutzerin tun kann. Die technische Meldung bleibt unter «Technische Angaben» verfügbar.
- AK-5.3: Das CLI, die Dateien im Datenordner (`run.json`, `run-report.json`) und die Evals behalten ihre Begriffe. Die Änderung betrifft nur Texte der Web-UI.

### US-6 Startbereitschaft und lokaler Start
Als Nutzerin will ich keinen Lauf starten können, der aus bekannten Gründen sicher scheitert.

- AK-6.1: Vor dem Start prüft die Web-UI ohne Modellaufruf, ob das Sprachmodell erreichbar sein kann: beim Abo-Backend, ob die Claude-Code-CLI gefunden wird und startet; beim Backend `api`, ob ein Schlüssel gesetzt ist. Das Ergebnis steht bei der Startbereitschaft (AK-3.2).
- AK-6.2: Ist das Sprachmodell nicht bereit, ist «Briefing erstellen» gesperrt. Die Meldung sagt, warum, und was zu tun ist (z. B. «Im Container gibt es das Claude-Abo nicht. Starte die Web-UI lokal mit `dotnet run --project src/Weibel.Web` oder verwende das Backend `api`.»).
- AK-6.3: `/health` meldet das Sprachmodell als dritte Prüfung (ohne Modellaufruf); fehlt es, ist der Status `Degraded`, wie bei einem ausgefallenen MCP-Server.
- AK-6.4: `dotnet run --project src/Weibel.Web` ohne weitere Variablen nutzt den Datenordner `data/` im Hauptordner des Repos (wie das CLI mit `dotnet run`) und schickt Traces an das lokale Aspire Dashboard. Gesetzte Umgebungsvariablen haben Vorrang.

### US-7 Qualität bleibt erhalten
- AK-7.1: Alle Akzeptanzkriterien von Spec 002 zu Barrierefreiheit und kleinen Bildschirmen (AK-7.1 bis AK-7.4) gelten weiter: axe ohne Verstösse «serious» und «critical», Tastaturbedienung, kein waagrechtes Scrollen ab 360 Pixeln. Der Browser-Durchgang (`PersonaTests`) läuft mit den neuen Texten.
- AK-7.2: Sichere Darstellung des Briefings (AK-3.7 von Spec 002) und Freigabe-Respekt (AK-5.3 von Spec 002) bleiben unverändert und getestet.

## 5. Qualitätsziele

| Metrik | Beschreibung | Ziel |
|---|---|---|
| Barrierefreiheit | Verstösse «serious» und «critical» laut axe auf allen Seiten und Zuständen des Browser-Durchgangs | 0 |
| Kontrast | Text und Bedienelemente nach WCAG 2.2 AA (4.5:1 für Text, 3:1 für Bedienelemente und Fokusrahmen) | alle Farbpaare der Gestaltungsgrundlage |
| Fachbegriffe | Begriffe aus der Sperrliste (`plan.md`, Abschnitt 4) ausserhalb von «Technische Angaben» | 0 (Test) |
| Sicher scheiternde Läufe | Start ohne bereites Sprachmodell | nicht möglich (Test) |
| Erste Bedienung | Aufgaben des Usability-Tests durch eine Person ohne Projektkenntnis ohne Hilfe gelöst | alle 5, dokumentiert |
| Gestaltung | Abnahme der umgesetzten Seiten durch Sandro anhand von Bildschirmfotos | abgenommen, im PR festgehalten |

## 6. Nicht-Ziele

- Keine neuen Funktionen der Web-UI (Vorschläge beim Tippen, PDF, Löschen, Benachrichtigungen; siehe «Offene Fragen» von Spec 002).
- Keine Änderung an Agenten, Instruktionen, Workflow, Faktencheck, Budgetregeln oder am CLI. Ausnahme: die Prüfung der Bereitschaft des Sprachmodells (AK-6.1), die das CLI in `weibel check --no-model` mitbenutzen darf.
- Kein Dunkelmodus.
- Keine Komponentenbibliothek; Tailwind CSS v4 bleibt (Entscheid Sandro aus Spec 002).
- Keine französische Oberfläche.
- Kein Login, kein Hosting.
- Keine Nachbildung amtlicher Gestaltung (AK-1.3).

## 7. Offene Fragen

- Dunkelmodus nach Systemeinstellung?
- Eigenes Logo oder Wortmarke für Weibel?
- Prüfung der Anmeldung der Claude-Code-CLI (nicht nur, ob sie startet): `claude auth status --json` meldet sie ohne Modellaufruf (Feld `loggedIn`, geprüft mit Version 2.1.339 in Task 0.1). Die Ausgabe enthält persönliche Angaben; nur `loggedIn` dürfte gelesen werden.
- Sprache des Prüfvermerks in `briefing.md`: «deterministische Mängel», «Revisionsrunden», «mehrere Sätze in einem Eintrag» und «Prüfer» sind für die Persona unverständlich (Usability-Durchgang, `docs/usability-003.md`, U2). Der Prüfvermerk kommt aus dem Workflow; eine Änderung braucht eine eigene Spec und einen Eval-Lauf.
- Usability-Test mit einer Person ohne Projektkenntnis: Task 2.2 lief wie in Spec 002 mit Claude als Persona (Entscheid Sandro); der Test mit einem Menschen bleibt offen.
- Alle offenen Fragen aus Spec 002 bleiben offen, ausser «Sprache der Oberfläche» (US-5).
