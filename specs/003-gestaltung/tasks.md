# Tasks 003 – Gestaltung und Bedienung der Web-UI

Immer nur einen Task gleichzeitig bearbeiten. Ein Task ist erst erledigt, wenn die Definition of Done in `CLAUDE.md` erfüllt ist. Branches heissen `task/003-<nr>-<kurzname>`, z. B. `task/003-1.1-formular`.

## Phase 0 – Grundlagen

- [x] 0.1 Startbereitschaft und lokaler Start: Prüfung des Sprachmodells ohne Modellaufruf (`LlmReadiness`), Anzeige beim Formular, Start gesperrt und im `RunCoordinator` abgelehnt, dritte Prüfung in `/health`, CI-Smoke-Test angepasst; `dotnet run` nutzt `data/` im Hauptordner und das lokale Aspire Dashboard; `.gitignore`, README (AK-6.1 bis AK-6.4; plan.md, Abschnitt 2 und 8)
- [x] 0.2 Zwei Gestaltungsentwürfe als statische Seiten in `docs/design/003/` mit Bildschirmfotos auf 1280 und 360 Pixeln, mit den neuen Begriffen und dem gemeinsamen Feld für Thema und Geschäftsnummer; Wahl durch Sandro im Entscheidungsprotokoll (AK-1.1, AK-1.3; plan.md, Abschnitt 3 und 4)
- [x] 0.3 Gestaltungsgrundlage in der Anwendung: `docs/gestaltung-003.md`, `@theme`, Schrift lokal mit Lizenz, Komponenten in `Components/Ui/`, Kopf, Navigation und Fusszeile, Glossar festgehalten, Test der Sperrliste und Kontrast-Test (AK-1.2, AK-2.1 bis AK-2.3, AK-5.1)

## Phase 1 – Seiten

- [x] 1.1 «Neues Briefing»: Gruppen, ein Feld «Thema oder Geschäftsnummer» mit Erkennung, Startbereitschaft kompakt, «Technische Angaben», letzte Briefings, neue Begriffe (AK-3.1 bis AK-3.4, AK-5.1)
- [x] 1.2 Briefing in Arbeit: Ablauf mit verständlichen Schritten, «Technische Angaben», Meldungen bei Fehler, Abbruch und Budget in Alltagssprache (AK-4.1, AK-4.2, AK-5.2)
- [x] 1.3 Freigabe und Ergebnis: Lesesicht des Briefings mit aufklappbaren Abschnitten, Hinweis mit Prüfergebnis, Entscheidungsspalte bzw. Aktionsleiste, Downloads als Hauptaktion (AK-2.4, AK-2.5, AK-4.3, AK-4.4)
- [ ] 1.4 Übersicht «Briefings»: Liste, Filter, Hervorhebung, Zähler in der Navigation, leere Zustände (AK-2.2, AK-5.1)

## Phase 2 – Qualität

- [ ] 2.1 Abnahme der Gestaltung: Bildschirmfotos aller Seiten und Zustände auf 1280 und 360 Pixeln (Fake-Modell, keine Kosten), Prüfung gegen die Gestaltungsgrundlage, Abnahme durch Sandro, Korrekturen in höchstens einer Iteration; Browser-Durchgang mit axe grün (AK-7.1, AK-7.2, Qualitätsziel «Gestaltung»)
- [ ] 2.2 Usability-Test mit einer Person ohne Projektkenntnis nach plan.md, Abschnitt 7, mit echtem Lauf über das Abo (Kosten vorher bestätigen lassen), Protokoll in `docs/usability-003.md`

## Phase 3 – Portfolio

- [ ] 3.1 README: Abschnitt «Web-UI» mit neuen Bildschirmfotos und GIF eines echten Laufs (Kosten vorher bestätigen lassen), Begriffe nachgeführt, Hinweis auf Spec 003
