# Tasks 004 – Benutzerkonten (IAM), eigener API-Schlüssel und Modellwahl

Immer nur einen Task gleichzeitig bearbeiten. Ein Task ist erst erledigt, wenn die Definition of Done in `CLAUDE.md` erfüllt ist. Branches heissen `task/004-<nr>-<kurzname>`, z. B. `task/004-1.1-schluessel`.

## Phase 0 – Grundlagen

- [x] 0.1 Modellvergleich: Smoke-Eval `recorded`, Variante `workflow`, mit Haiku 5.5, Sonnet 5.5 und Opus 5.5 über das Abo, Kosten vorher mit `--dry-run` schätzen und bestätigen lassen; Ergebnis in `evals/results/` und `docs/modellvergleich-004.md`, Texte zur Modellwahl, Entscheid zu Haiku im Entscheidungsprotokoll (AK-4.2; plan.md, Abschnitt 8)
- [x] 0.2 Betriebsarten und Datenhaltung: `WEIBEL_WEB_AUTH` (`local`, `accounts`), Prüfung beim Start, `/health` pro Betriebsart; EF Core mit SQLite, `WeibelUser`, Rollen, Migrationen beim Start, Data Protection mit Schlüsselring im Datenordner; Pakete, `.env.example`, `docker-compose.yml`, CI-Smoke-Test (AK-7.1, AK-7.2; plan.md, Abschnitt 2, 3 und 11)
- [x] 0.3 Anmeldung: Ersteinrichtung, Anmelden, Abmelden, Passwort festlegen und ändern, Cookie, Sperre nach Fehlversuchen, Rate-Limit, Fallback-Policy, Kopf mit Konto; Spans (AK-1.1 bis AK-1.6, AK-9.4)
- [x] 0.4 Verwaltung: Konten auflisten, anlegen mit Einmal-Passwort, Rolle, sperren, entsperren, Einmal-Passwort erneuern, löschen, Schutz des letzten Administrators; Spans (AK-2.1 bis AK-2.7, AK-9.4)
- [x] 0.5 Zwei-Faktor-Anmeldung: einrichten mit QR-Code (QRCoder), Wiederherstellungscodes, Code bei der Anmeldung, ausschalten, neue Codes, Zurücksetzen durch Administratoren, Anzeige in der Verwaltung, Authenticator-Schlüssel verschlüsselt; Spans (AK-8.1 bis AK-8.6, AK-9.4)

## Phase 1 – Schlüssel, Modell und Briefings

- [x] 1.1 API-Schlüssel im Konto: Prüfung über die Liste der Modelle (Fake in Tests), verschlüsselt speichern, maskiert anzeigen, ersetzen, löschen, Filter für Logs und Spans, Test gegen Klartext (AK-3.1 bis AK-3.6)
- [ ] 1.2 Modell und Kostenlimit im Konto: Auswahl mit Texten aus Task 0.1, Standard Sonnet 5.5, Kostenlimit mit Grenzen, mit Opus mindestens 3 USD; Auswahl im Formular «Neues Briefing» (AK-4.1 bis AK-4.3, AK-4.6)
- [ ] 1.3 Briefings mit eigenem Schlüssel und Modell: abgeleitete Konfiguration pro Briefing, `owner` und `model` in `run.json`, Fortsetzen mit Modell aus `run.json`, Startbereitschaft pro Person, Fehler von Anthropic in Alltagssprache, ein Briefing pro Person in Arbeit, Sperren eines Kontos bricht seine laufenden Briefings ab (AK-2.3, AK-4.4, AK-4.5, AK-5.1 bis AK-5.4)
- [ ] 1.4 Nur eigene Briefings: Filter in Übersicht, Zähler, letzten Briefings, Seite, Aktionen und Downloads; 404 für fremde; Löschen eines Kontos löscht seine Briefings (AK-2.5, AK-6.1 bis AK-6.3)

## Phase 2 – Qualität

- [ ] 2.1 Sicherheitsprüfung nach der Prüfliste in plan.md, Abschnitt 9, mit Tests; Befunde behoben oder begründet (AK-9.1)
- [ ] 2.2 Barrierefreiheit und Browser-Durchgang der neuen Seiten mit axe auf 1280 und 360 Pixeln; Bildschirmfotos zur Abnahme durch Sandro (AK-9.2)

## Phase 3 – Portfolio

- [ ] 3.1 README: Abschnitt «Konten und eigener Schlüssel» mit Bildern, Betriebsarten, Sicherung des Datenordners, Modellvergleich; `CLAUDE.md` (Spec 004 abgeschlossen)
