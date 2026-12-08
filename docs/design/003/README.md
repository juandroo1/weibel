# Gestaltungsentwürfe für die Web-UI (Spec 003, Task 0.2)

Zwei Richtungen als statische Seiten, bevor an der Web-UI etwas gebaut wird (AK-1.1). Inhalt aus dem echten Beispiel-Briefing «Armeebotschaft 2026» ([`docs/beispiel-briefing.md`](../../beispiel-briefing.md)), gekürzt. Der offene Mangel auf der Freigabeseite ist zur Veranschaulichung erfunden; im echten Briefing ist der Satz belegt.

Die Seiten öffnen sich direkt im Browser ([`index.html`](index.html)), ohne Build. Sie zeigen Zustände statisch: Startbereitschaft «bereit», erkannte Geschäftsnummer, ein Briefing wartet auf Freigabe, eines ist in Arbeit, eines hat einen Fehler.

## A «Dossier»

Ruhig wie ein gut gesetztes Dossier; der Inhalt steht im Vordergrund. Papierweiss, Trennlinien statt Kästen, Source Serif 4 für Titel und Briefing, Source Sans 3 für die Bedienung, gedecktes Petrol als Akzent. Eine schmale Spalte; die Startbereitschaft als Zeile über dem Formular; die Aktionen stehen nach dem Briefing.

| | 1280 Pixel | 360 Pixel |
|---|---|---|
| Neues Briefing | ![A, Neues Briefing, 1280](bilder/a-dossier-neues-briefing-1280.png) | ![A, Neues Briefing, 360](bilder/a-dossier-neues-briefing-360.png) |
| Freigabe | ![A, Freigabe, 1280](bilder/a-dossier-freigabe-1280.png) | ![A, Freigabe, 360](bilder/a-dossier-freigabe-360.png) |
| Briefings | ![A, Briefings, 1280](bilder/a-dossier-briefings-1280.png) | ![A, Briefings, 360](bilder/a-dossier-briefings-360.png) |

## B «Arbeitsplatz»

Klare App-Oberfläche mit deutlicher Führung. Weisse Karten auf hellem Grau, durchgehend Inter, kräftiges Blau als Akzent, stärkere Statusfarben («wartet auf dich» in Orange), nummerierte Schritte im Formular. Ab 1024 Pixeln zwei Spalten: rechts Startbereitschaft, Prüfergebnis und Entscheidung; die Übersicht als Tabelle mit Kosten, auf dem Telefon als Karten.

| | 1280 Pixel | 360 Pixel |
|---|---|---|
| Neues Briefing | ![B, Neues Briefing, 1280](bilder/b-arbeitsplatz-neues-briefing-1280.png) | ![B, Neues Briefing, 360](bilder/b-arbeitsplatz-neues-briefing-360.png) |
| Freigabe | ![B, Freigabe, 1280](bilder/b-arbeitsplatz-freigabe-1280.png) | ![B, Freigabe, 360](bilder/b-arbeitsplatz-freigabe-360.png) |
| Briefings | ![B, Briefings, 1280](bilder/b-arbeitsplatz-briefings-1280.png) | ![B, Briefings, 360](bilder/b-arbeitsplatz-briefings-360.png) |

## Gemeinsam

- Begriffe nach dem Glossar in `specs/003-gestaltung/plan.md`, Abschnitt 4: «Neues Briefing», «Briefings», «Briefing erstellen», «wartet auf dich», «in Arbeit», «Parlamentsdaten», «Fahrplan», «Sprachmodell». Kosten, Modellaufrufe und Namen der Dienste nur unter «Technische Angaben».
- Ein Feld «Thema oder Geschäftsnummer» mit Anzeige, was erkannt wurde (AK-3.4): in A als Zeile unter dem Feld, in B als Abzeichen im Feld.
- Kein Rot als Akzent, kein Schweizerkreuz, kein Wappen (AK-1.3). Rot nur für Fehler und für den Schweregrad «schwer» (B).
- Nicht im Bild: In der Web-UI bleibt die Leiste mit «Freigeben» auf dem Telefon unten sichtbar (Spec 002). In den ganzseitigen Bildschirmfotos steht sie darum am Ende.
- Datum und Uhrzeit sind hier Textfelder; die Web-UI zeigt sie im Format des Browsers.

## Entscheid (08.12.2026)

Gewählt ist **B «Arbeitsplatz»** in allen Punkten: Erkennung als Abzeichen im Feld, Kosten als Spalte der Übersicht ab 1024 Pixeln, «wartet auf dich» in Orange, Filter «Nicht abgeschlossen» für Fehler, abgelehnt und abgebrochen.

Ergänzt (AK-2.5): Die Abschnitte des Briefings lassen sich auf- und zuklappen, mit «Alle aufklappen». Offen sind «Worum es geht» und jeder Abschnitt mit einem markierten Satz. Ab 1024 Pixeln bleibt die Spalte mit Prüfergebnis und Entscheidung beim Scrollen stehen; auf dem Telefon folgt die Entscheidung nach dem Briefing (in der Web-UI als Leiste unten). Die Freigabeseite von B zeigt das bereits; A bleibt als Vergleich unverändert.

## Schriften

Alle unter der SIL Open Font License 1.1, Lizenzen in [`fonts/`](fonts/). Variable Schnitte als `woff2`, ohne externe Server.

| Schrift | Version | Quelle |
|---|---|---|
| Source Serif 4 | 4.005 | https://github.com/adobe-fonts/source-serif/releases/tag/4.005R |
| Source Sans 3 | 3.052 | https://github.com/adobe-fonts/source-sans/releases/tag/3.052R |
| Inter | 4.1 | https://github.com/rsms/inter/releases/tag/v4.1 |

In Task 0.3 zieht nur die gewählte Schrift nach `src/Weibel.Web/wwwroot/fonts/`.

## Neu erzeugen

```powershell
dotnet build src/Weibel.Web; dotnet build tests/Weibel.Browser.Tests   # Tailwind-CLI und Playwright mit Chromium
powershell -File docs/design/003/build.ps1                               # CSS und Bilder; -CssOnly nur CSS
```

Das erzeugte `style.css` ist eingecheckt, damit sich die Seiten ohne Build öffnen lassen.
