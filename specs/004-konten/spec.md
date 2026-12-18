# Spec 004 – Benutzerkonten (IAM), eigener API-Schlüssel und Modellwahl

Status: Entwurf · Version 0.1

Baut auf Spec 001 (`specs/001-weibel/`), Spec 002 (`specs/002-web-ui/`) und Spec 003 (`specs/003-gestaltung/`) auf. Agenten, Workflow, Freigabe, Budget, die Funktionen der Web-UI und ihre Gestaltung bleiben, wie sie dort beschrieben sind. Diese Spec ergänzt die Web-UI um Benutzerkonten: Jede Person meldet sich an, hinterlegt ihren eigenen Claude-API-Schlüssel, wählt ihr Modell und sieht nur ihre eigenen Briefings.

## 1. Problem

Die Web-UI aus Spec 002 und 003 kennt nur eine Person, und sie braucht die Claude-Code-CLI mit Sandros Abo:

- **Nur eine Person.** Wer die Web-UI öffnet, sieht und entscheidet alle Briefings. Es gibt keine Anmeldung und keine Trennung zwischen Personen.
- **Nur Sandros Abo.** Lokal laufen alle Briefings über Sandros Claude-Abo. Im Container gibt es kein Abo, und das Backend `api` liest einen einzigen Schlüssel aus `.env`. Wer Weibel ausser Sandro nutzen will, müsste Sandros Kontingent oder Schlüssel verbrauchen.
- **Festes Modell.** Das Modell ist pro Rolle in `.env` festgelegt (`WEIBEL_MODEL_*`, Standard Sonnet 5.5). Wer ein günstigeres oder ein stärkeres Modell will, muss die Konfiguration des Servers ändern.

Spec 002 hat das unter «Offene Fragen» festgehalten: «Hosting für mehrere Personen: Login, Läufe pro Person, Budget pro Person, Backend `api` mit Schlüssel nur auf dem Server … Als eigene Spec, wenn es so weit ist.» Diese Spec setzt den Teil um, der ohne Betrieb im Internet auskommt.

## 2. Ziel

1. Personen melden sich mit einem eigenen Konto an. Konten legt eine Administratorin oder ein Administrator an.
2. Jede Person hinterlegt im Konto ihren eigenen Claude-API-Schlüssel. Weibel verwendet ihn für sämtliche Anfragen an Claude, die für ihre Briefings nötig sind, und für nichts anderes.
3. Jede Person wählt ihr Modell: Haiku 5.5, Sonnet 5.5 oder Opus 5.5. Standard ist Sonnet 5.5. Die Wahl gilt für alle Rollen eines Briefings und lässt sich pro Briefing ändern.
4. Jede Person sieht, startet, entscheidet und lädt nur ihre eigenen Briefings herunter.
5. Wer will, schützt sein Konto zusätzlich mit einer Authenticator-App (Zwei-Faktor-Anmeldung).
6. Der Schlüssel ist sicher aufbewahrt: verschlüsselt gespeichert, nach dem Speichern nie mehr im Klartext sichtbar, nie in Logs, Traces oder Dateien der Briefings.
7. Der lokale Betrieb ohne Anmeldung mit dem Abo aus Spec 003 bleibt für die Entwicklung erhalten.

## 3. Zielgruppe

- **Persona aus Spec 001 bis 003:** Andrea, Mitarbeiterin einer Nationalrätin, bereitet Termine im Bundeshaus vor. Neu hat sie ein eigenes Konto und einen eigenen API-Schlüssel ihres Büros.
- **Administratorin oder Administrator:** betreibt Weibel (zunächst Sandro), legt Konten an, sperrt und löscht sie. Sieht die Briefings anderer Personen nicht.
- **Entwicklung:** Sandro und Claude arbeiten lokal weiter ohne Anmeldung mit dem Abo (US-7).

## 4. User Stories und Akzeptanzkriterien

### US-1 Anmelden und abmelden

Als Person will ich mich mit meinem Konto anmelden, damit nur ich meine Briefings und meinen Schlüssel sehe.

- **AK-1.1** In der Betriebsart `accounts` (plan.md, Abschnitt 2) ist jede Seite der Web-UI ausser der Anmeldung, der Ersteinrichtung, `/health` und den statischen Dateien nur angemeldet erreichbar. Wer nicht angemeldet ist, landet auf «Anmelden» und nach der Anmeldung auf der ursprünglich gewünschten Seite (nur Adressen derselben Web-UI).
- **AK-1.2** Anmelden mit E-Mail-Adresse und Passwort. Eine falsche Kombination ergibt immer dieselbe Meldung, ohne zu verraten, ob es das Konto gibt. Nach 5 Fehlversuchen ist das Konto 15 Minuten gesperrt; die Meldung sagt das.
- **AK-1.3** «Abmelden» im Kopf beendet die Sitzung auf dem Server; laufende Briefings laufen weiter.
- **AK-1.4** Gibt es noch kein Konto, führt die Web-UI auf «Ersteinrichtung»: Dort entsteht das erste Konto mit der Rolle Administrator. Sobald ein Konto existiert, ist die Ersteinrichtung nicht mehr erreichbar (404).
- **AK-1.5** Passwörter: mindestens 12 Zeichen, gespeichert nur als Hash (ASP.NET Core Identity). Jede Person kann ihr Passwort im Konto ändern; dafür braucht es das bisherige Passwort.
- **AK-1.6** Der Kopf zeigt, wer angemeldet ist, mit dem Link «Konto». Administratoren sehen zusätzlich «Verwaltung».

### US-2 Konten verwalten

Als Administratorin will ich Konten anlegen und sperren, damit nur berechtigte Personen Weibel nutzen.

- **AK-2.1** Die Seite «Verwaltung» listet alle Konten mit E-Mail-Adresse, Rolle, Status (aktiv, gesperrt), «API-Schlüssel hinterlegt» (ja/nein) und letzter Anmeldung. Inhalte von Briefings, Schlüssel und Kosten anderer Personen zeigt sie nicht.
- **AK-2.2** Ein neues Konto entsteht mit E-Mail-Adresse und Rolle (Benutzer oder Administrator). Weibel erzeugt ein Einmal-Passwort und zeigt es genau einmal an; bei der ersten Anmeldung muss die Person ein eigenes Passwort setzen. Es wird keine E-Mail verschickt.
- **AK-2.3** Ein Konto lässt sich sperren und entsperren. Ein gesperrtes Konto kann sich nicht anmelden; bestehende Sitzungen enden spätestens beim nächsten Seitenaufruf. Seine laufenden Briefings werden abgebrochen.
- **AK-2.4** Für ein Konto lässt sich ein neues Einmal-Passwort erzeugen (Passwort vergessen).
- **AK-2.5** Ein Konto lässt sich löschen: Mit ihm werden sein Schlüssel und seine Briefings gelöscht. Vorher fragt die Web-UI nach.
- **AK-2.6** Das letzte aktive Administratorkonto lässt sich weder sperren, löschen noch zur Rolle Benutzer ändern.
- **AK-2.7** Nur Administratoren erreichen «Verwaltung»; andere erhalten 404.

### US-3 Eigener API-Schlüssel

Als Person will ich meinen eigenen Claude-API-Schlüssel hinterlegen, damit meine Briefings über mein Konto bei Anthropic laufen.

- **AK-3.1** Im Konto gibt es den Bereich «API-Schlüssel». Ein eingefügter Schlüssel wird vor dem Speichern geprüft, ohne Kosten: Weibel fragt mit ihm die Liste der Modelle bei Anthropic ab (`GET /v1/models`). Nur ein gültiger Schlüssel wird gespeichert.
- **AK-3.2** Meldungen der Prüfung in Alltagssprache: Schlüssel ungültig, keine Berechtigung, eines der drei Modelle nicht verfügbar (welches), Anthropic nicht erreichbar («Später erneut versuchen»). Bei «nicht erreichbar» wird nichts gespeichert.
- **AK-3.3** Gespeichert wird der Schlüssel nur verschlüsselt (ASP.NET Core Data Protection, plan.md, Abschnitt 4). Nach dem Speichern zeigt die Web-UI ihn nie mehr im Klartext, nur maskiert mit den letzten vier Zeichen, dazu das Datum der letzten Prüfung.
- **AK-3.4** Der Schlüssel lässt sich ersetzen (mit erneuter Prüfung) und löschen. Nach dem Löschen kann die Person kein Briefing starten und keines fortsetzen.
- **AK-3.5** Der Schlüssel erscheint nie im Klartext in Logs, Traces, `run.json`, `run-report.json`, Checkpoints, Fehlermeldungen, der Datenbank oder in Antworten der Web-UI. Tests prüfen das.
- **AK-3.6** Weibel verwendet den Schlüssel einer Person ausschliesslich für Anfragen ihrer eigenen Briefings und für die Prüfung nach AK-3.1.

### US-4 Modell wählen

Als Person will ich das Modell wählen, damit ich zwischen Kosten und Qualität abwägen kann.

- **AK-4.1** Im Konto gibt es die Einstellung «Modell» mit Haiku 5.5, Sonnet 5.5 und Opus 5.5 (`claude-haiku-5-5`, `claude-sonnet-5-5`, `claude-opus-5-5`). Standard für neue Konten ist Sonnet 5.5.
- **AK-4.2** Zu jedem Modell steht ein Satz zu Qualität und typischen Kosten eines Briefings, gestützt auf den Modellvergleich aus Task 0.1 (plan.md, Abschnitt 8).
- **AK-4.3** Das Formular «Neues Briefing» zeigt unter «Weitere Angaben» das Modell, vorbelegt mit der Einstellung im Konto. Eine Änderung dort gilt nur für dieses Briefing.
- **AK-4.4** Das gewählte Modell gilt für alle Rollen des Briefings (Recherche, Reise, Autor, Prüfung). Es steht in `run.json` und `run-report.json`, in der Zusammenfassung des Ergebnisses und als Attribut der Spans.
- **AK-4.5** Fortsetzen nach einer Freigabe oder Ablehnung verwendet das Modell, mit dem das Briefing gestartet wurde, auch wenn die Einstellung im Konto inzwischen anders ist.
- **AK-4.6** Im Konto gibt es das «Kostenlimit pro Briefing» in USD, vorbelegt mit `WEIBEL_BUDGET_MAX_COST_USD` und begrenzt durch `WEIBEL_WEB_MAX_COST_USD_LIMIT`. Es ersetzt für Briefings dieser Person das Kostenlimit des Servers; die Höchstzahl der LLM-Aufrufe bleibt die des Servers. Mit Opus 5.5 beträgt es mindestens 3 USD: Bei der Wahl von Opus wird 3 USD vorgeschlagen, ein tieferer Wert wird nicht gespeichert und kein Briefing damit gestartet (Entscheid Task 0.1).

### US-5 Briefings mit dem eigenen Schlüssel

Als Person will ich, dass meine Briefings meinen Schlüssel und mein Modell verwenden.

- **AK-5.1** In der Betriebsart `accounts` verwendet jedes Briefing das Backend `api` mit dem Schlüssel der Person, die es gestartet hat, für sämtliche Anfragen an Claude, auch beim Fortsetzen. `WEIBEL_LLM_BACKEND`, `ANTHROPIC_API_KEY` und `WEIBEL_MODEL_*` des Servers gelten für die Web-UI dann nicht.
- **AK-5.2** Die Startbereitschaft beim Formular zeigt für die angemeldete Person: «Sprachmodell: bereit (Sonnet 5.5, dein Schlüssel)» oder «Kein API-Schlüssel hinterlegt» mit dem Link ins Konto. Ohne Schlüssel ist «Briefing erstellen» gesperrt, und der `RunCoordinator` lehnt den Start ab.
- **AK-5.3** Lehnt Anthropic während eines Briefings den Schlüssel ab, ist das Guthaben aufgebraucht, das Ratenlimit erreicht oder Anthropic überlastet, endet das Briefing mit einer Meldung in Alltagssprache und dem nächsten Schritt (Schlüssel prüfen, Guthaben aufladen, später erneut). Die Originalmeldung steht unter «Technische Angaben», ohne Schlüssel.
- **AK-5.4** Höchstens ein Briefing pro Person ist gleichzeitig in Arbeit; die Höchstzahl der ganzen Web-UI (`WEIBEL_WEB_MAX_ACTIVE_RUNS`) gilt zusätzlich.

### US-6 Nur eigene Briefings

Als Person will ich nur meine eigenen Briefings sehen, damit meine Termine und Notizen privat bleiben.

- **AK-6.1** Jedes in der Betriebsart `accounts` gestartete Briefing gehört der Person, die es gestartet hat (`owner` in `run.json`).
- **AK-6.2** Übersicht, «Letzte Briefings», der Zähler «wartet auf dich», die Seite eines Briefings, Freigabe, Ablehnung, Abbruch und Downloads zeigen und erlauben nur eigene Briefings. Ein fremdes oder unbekanntes Briefing ergibt dieselbe Antwort (404), auch für Administratoren.
- **AK-6.3** Briefings ohne Besitzer (aus dem CLI, den Evals oder der Betriebsart `local`) sind in der Betriebsart `accounts` nicht sichtbar.

### US-7 Lokaler Betrieb bleibt

Als Entwickler will ich lokal weiter ohne Anmeldung mit dem Abo arbeiten, damit Entwicklung und manuelle Prüfung kein API-Guthaben kosten.

- **AK-7.1** Die Betriebsart `local` verhält sich wie in Spec 003: keine Anmeldung, Backend und Modelle aus `.env`, alle Briefings sichtbar. Sie ist nur an `127.0.0.1` erlaubt; sonst startet die Web-UI nicht.
- **AK-7.2** `dotnet run --project src/Weibel.Web` startet in der Betriebsart `local`; der Container `weibel-web` in der Betriebsart `accounts`. `WEIBEL_WEB_AUTH` überschreibt beides.
- **AK-7.3** CLI und Evals bleiben unverändert: Sie kennen keine Konten und lesen Backend, Schlüssel und Modelle weiterhin aus `.env`.

### US-8 Zwei-Faktor-Anmeldung

Als Person will ich mein Konto mit einer Authenticator-App schützen, damit ein gestohlenes Passwort allein nicht reicht, um meinen kostenpflichtigen Schlüssel zu verwenden.

- **AK-8.1** Im Konto lässt sich die Zwei-Faktor-Anmeldung einschalten: Die Web-UI zeigt einen QR-Code und den Schlüssel als Text für eine Authenticator-App (TOTP nach RFC 6238, z. B. Microsoft Authenticator, Google Authenticator). Eingeschaltet ist sie erst, wenn ein Code aus der App bestätigt wurde.
- **AK-8.2** Beim Einschalten erzeugt Weibel 10 Wiederherstellungscodes und zeigt sie genau einmal an. Jeder Code gilt einmal und ersetzt einen Code aus der App.
- **AK-8.3** Ist sie eingeschaltet, verlangt die Anmeldung nach dem Passwort einen Code aus der App oder einen Wiederherstellungscode. Fehlversuche zählen zur Sperre nach AK-1.2.
- **AK-8.4** Die Person kann die Zwei-Faktor-Anmeldung ausschalten und neue Wiederherstellungscodes erzeugen; beides verlangt einen gültigen Code.
- **AK-8.5** Ein Administrator kann sie für ein Konto zurücksetzen (Telefon verloren); danach meldet sich die Person nur mit dem Passwort an und kann sie neu einrichten.
- **AK-8.6** Sie ist freiwillig, auch für Administratoren. Die Verwaltung zeigt pro Konto, ob sie eingeschaltet ist.

### US-9 Qualität und Sicherheit

- **AK-9.1** Die Prüfliste in plan.md, Abschnitt 9 (Auszug aus OWASP ASVS 5.0, Level 1, für Anmeldung, Sitzung, Zugriff und gespeicherte Geheimnisse) ist abgearbeitet; jeder Punkt hat einen Test oder eine Begründung.
- **AK-9.2** Die neuen Seiten (Anmelden, Code eingeben, Ersteinrichtung, Konto, Verwaltung) folgen der Gestaltungsgrundlage aus Spec 003 und dem Glossar, erfüllen WCAG 2.2 AA (axe ohne Verstösse «serious» oder «critical», Tastatur, 360 Pixel ohne waagrechtes Scrollen) und sind im Browser-Durchgang abgedeckt.
- **AK-9.3** Tests verursachen keine Kosten: Prüfung des Schlüssels und Anfragen an Claude laufen in Tests gegen Fakes.
- **AK-9.4** Anmeldung, Abmeldung, gescheiterte Anmeldung, Sperre, Ein- und Ausschalten der Zwei-Faktor-Anmeldung, Anlegen, Sperren und Löschen von Konten sowie Speichern und Löschen eines Schlüssels erscheinen als Spans im Aspire Dashboard, mit einer pseudonymen Kennung der Person, ohne E-Mail-Adresse, Passwort oder Schlüssel.

## 5. Qualitätsziele

| Ziel | Messung |
|---|---|
| Schlüssel bleibt geheim | Test durchsucht Logs, Traces, Datenbank und Dateien eines Briefings nach dem Schlüssel eines Testkontos: kein Treffer (AK-3.5) |
| Trennung der Personen | Tests mit zwei Konten: jede Seite und jeder Download eines fremden Briefings ergibt 404 (AK-6.2) |
| Keine Kosten in Tests | Kein Test ruft Anthropic auf (AK-9.3) |
| Barrierefreiheit | axe im Browser-Durchgang für alle neuen Seiten auf 1280 und 360 Pixeln (AK-9.2) |
| Modellwahl begründet | Modellvergleich mit Faktentreue und Kosten pro Briefing für alle drei Modelle (Task 0.1) |

## 6. Nicht-Ziele

- Betrieb im Internet: öffentliche Adresse, TLS, Reverse Proxy, Domain, Schutz vor Missbrauch aus dem Internet. Die Web-UI bleibt an `127.0.0.1` gebunden (eigene Spec).
- Anmeldung über einen externen Anbieter (OpenID Connect, Microsoft, Google), Single Sign-on.
- Selbstregistrierung, E-Mail-Versand (Einladung, Passwort zurücksetzen per Mail).
- Zwei-Faktor-Anmeldung per SMS, E-Mail oder Passkey; Pflicht zur Zwei-Faktor-Anmeldung.
- Bezahlung, Abrechnung oder Weiterverrechnung von Kosten. Die Kosten trägt das Konto bei Anthropic, dem der Schlüssel gehört; Weibel zeigt nur seine Schätzung.
- Modelle ausser Haiku 5.5, Sonnet 5.5 und Opus 5.5; ein Modell pro Rolle; Amazon Bedrock, Google Cloud oder andere Anbieter.
- Konten im CLI und in den Evals.
- Briefings mit anderen Personen teilen; Administratoren sehen fremde Briefings.
- Änderungen an Agenten, Instruktionen, Workflow-Graph oder Guardrails.

## 7. Offene Fragen

- Zwei-Faktor-Anmeldung als Pflicht für Administratoren; Passkeys.
- Betrieb im Internet (siehe Nicht-Ziele) als Spec 005, mit Rate-Limit pro Person und Tagesbudget.
- Anmeldung über OpenID Connect statt eigener Passwörter.
- Briefings im Team teilen.
- Schlüsselring der Data Protection mit einem Zertifikat ausserhalb des Datenordners verschlüsseln, für den Internetbetrieb; heute ist der Datenordner die Vertrauensgrenze (docs/sicherheit-004.md, Befund 2).
