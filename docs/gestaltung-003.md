# Gestaltungsgrundlage der Web-UI (Spec 003)

Grundlage ist Entwurf B «Arbeitsplatz» aus Task 0.2 ([Entwürfe](design/003/README.md)), gewählt von Sandro am 08.12.2026: eine klare App-Oberfläche mit deutlicher Führung. Weisse Karten auf hellem Grau, eine Schrift (Inter), kräftiges Blau als Akzent, Statusfarben nur zusätzlich zum Text.

Umgesetzt in `src/Weibel.Web/Styles/app.css` (`@theme`, `@layer components`) und in den Bausteinen unter `src/Weibel.Web/Components/Ui/`. Seiten verwenden diese Bausteine und Farben und keine eigenen Farbwerte (AK-2.1).

## Farben

Namen wie in `@theme`; in Klassen als `bg-<name>`, `text-<name>`, `border-<name>`.

| Name | Wert | Verwendung |
|---|---|---|
| `canvas` | `#f2f4f7` | Hintergrund der Seite |
| `card` | `#ffffff` | Karten, Kopf, Fusszeile, Felder, Abzeichen «abgelehnt», «abgebrochen» (mit Rand `line`) |
| `ink` | `#111827` | Text |
| `muted` | `#4b5563` | Nebentext, Hinweise unter Feldern, Schrift der gesperrten Hauptschaltfläche, Marke eines abgebrochenen Schritts |
| `line` | `#e2e6ec` | Trennlinien und Rand von Karten (nur Schmuck, kein Bedienelement), Fläche der gesperrten Hauptschaltfläche |
| `edge` | `#80899a` | Rand von Feldern und Nebenschaltflächen, ausstehende Schritte |
| `accent` | `#2050c8` | Hauptschaltfläche, Links, Fokusrahmen, aktiver Schritt |
| `accent-strong` | `#193fa0` | Hauptschaltfläche beim Überfahren, Text auf `accent-soft` |
| `accent-soft` | `#e8eefc` | aktive Navigation, Hinweis Info, Abzeichen «in Arbeit» |
| `ok` / `ok-soft` | `#17703a` / `#dcf2e3` | «freigegeben», «bereit», erledigte Schritte, Hinweis Erfolg |
| `warn` / `warn-soft` | `#8f4700` / `#ffefd5` | «wartet auf dich», Zähler in der Navigation, Hinweis Warnung, «nicht bereit», wenn ein Briefing trotzdem möglich ist |
| `error` / `error-soft` | `#b42318` / `#fde6e3` | Fehler, «nicht bereit», wenn kein Briefing möglich ist, gefährliche Schaltfläche, Hinweis Fehler |
| `mark` | `#ffe08a` | markierter Satz mit offenem Mangel im Briefing |

Kein Rot als Akzent, kein Schweizerkreuz, kein Wappen, keine Elemente des Corporate Designs von Bund oder Parlament (AK-1.3). Rot nur für Fehler.

Der Rand von Feldern war im Entwurf `#c5ccd6` (1.62:1 auf Weiss) und ist hier auf `edge` dunkler gesetzt: WCAG 1.4.11 verlangt für Ränder, an denen man ein Bedienelement erkennt, mindestens 3:1.

### Kontraste

Jedes verwendete Paar, gerechnet nach WCAG 2.2. Mindestwerte: 4.5:1 für Text (1.4.3), 3:1 für Bedienelemente, Symbole und Fokusrahmen (1.4.11). `white` ist Weiss (`#ffffff`). `ContrastTests` rechnet die Tabelle aus den Werten in `@theme` nach; ein neues Paar kommt zuerst hierher.

| Vordergrund | Hintergrund | Verwendung | Kontrast | Mindestwert |
|---|---|---|---|---|
| `ink` | `card` | Text auf Karten | 17.74:1 | 4.5:1 |
| `ink` | `canvas` | Text auf dem Hintergrund | 16.10:1 | 4.5:1 |
| `muted` | `card` | Nebentext auf Karten, Abzeichen «abgelehnt», «abgebrochen» | 7.56:1 | 4.5:1 |
| `muted` | `canvas` | Nebentext auf dem Hintergrund | 6.86:1 | 4.5:1 |
| `accent` | `card` | Links, Linkschaltfläche | 6.90:1 | 4.5:1 |
| `accent` | `accent-soft` | Links auf getönter Fläche | 5.94:1 | 4.5:1 |
| `accent-strong` | `card` | betonter Text und Links | 9.29:1 | 4.5:1 |
| `accent-strong` | `accent-soft` | aktive Navigation, Abzeichen «in Arbeit» | 7.99:1 | 4.5:1 |
| `white` | `accent` | Hauptschaltfläche | 6.90:1 | 4.5:1 |
| `white` | `accent-strong` | Hauptschaltfläche beim Überfahren | 9.29:1 | 4.5:1 |
| `muted` | `line` | Hauptschaltfläche gesperrt | 6.03:1 | 4.5:1 |
| `white` | `muted` | Marke eines abgebrochenen Schritts | 7.56:1 | 3:1 |
| `error` | `card` | gefährliche Schaltfläche | 6.57:1 | 4.5:1 |
| `ok` | `ok-soft` | Abzeichen «freigegeben», «bereit» | 5.23:1 | 4.5:1 |
| `warn` | `warn-soft` | Abzeichen «wartet auf dich», Zähler, «nicht bereit» ohne Sperre | 6.05:1 | 4.5:1 |
| `error` | `error-soft` | Abzeichen «Fehler», «nicht bereit» | 5.51:1 | 4.5:1 |
| `ink` | `accent-soft` | Text im Hinweis Info | 15.26:1 | 4.5:1 |
| `ink` | `ok-soft` | Text im Hinweis Erfolg | 15.08:1 | 4.5:1 |
| `ink` | `warn-soft` | Text im Hinweis Warnung | 15.68:1 | 4.5:1 |
| `ink` | `error-soft` | Text im Hinweis Fehler | 14.87:1 | 4.5:1 |
| `ink` | `mark` | markierter Satz im Briefing | 13.75:1 | 4.5:1 |
| `edge` | `card` | Rand von Feldern und Nebenschaltflächen, ausstehender Schritt | 3.52:1 | 3:1 |
| `edge` | `canvas` | Rand von Feldern auf dem Hintergrund | 3.20:1 | 3:1 |
| `accent` | `card` | Fokusrahmen auf Karten, aktiver Schritt | 6.90:1 | 3:1 |
| `accent` | `canvas` | Fokusrahmen auf dem Hintergrund | 6.26:1 | 3:1 |
| `accent` | `accent-soft` | Fokusrahmen in der aktiven Navigation, Symbol im Hinweis Info | 5.94:1 | 3:1 |
| `ok` | `ok-soft` | Symbol im Hinweis Erfolg | 5.23:1 | 3:1 |
| `warn` | `warn-soft` | Symbol im Hinweis Warnung | 6.05:1 | 3:1 |
| `error` | `error-soft` | Symbol im Hinweis Fehler | 5.51:1 | 3:1 |
| `ok` | `card` | erledigter Schritt | 6.15:1 | 3:1 |
| `error` | `card` | fehlgeschlagener Schritt | 6.57:1 | 3:1 |
| `white` | `ok` | Häkchen im erledigten Schritt | 6.15:1 | 3:1 |
| `white` | `error` | Kreuz im fehlgeschlagenen Schritt | 6.57:1 | 3:1 |

Bis zum Umbau in Phase 1 verwenden die Seiten noch Grautöne und Statusfarben aus Tailwind (`slate`, `sky`, `emerald`, `amber`); sie sind dort mit axe geprüft (Spec 002, Task 2.1) und fallen mit dem Umbau weg.

## Schrift

| | |
|---|---|
| Schrift | Inter, variabler Schnitt (Gewicht 100 bis 900), `woff2` |
| Version | 4.1, https://github.com/rsms/inter/releases/tag/v4.1 |
| Lizenz | SIL Open Font License 1.1, `src/Weibel.Web/wwwroot/fonts/LICENSE-Inter.txt` |
| Auslieferung | `wwwroot/fonts/InterVariable.woff2`, eingebunden mit `@font-face` in `app.css`; kein externer Schriftdienst, die CSP (`font-src 'self'`) bleibt unverändert (AK-2.3) |
| Einstellungen | `font-feature-settings: "cv11", "ss01"` (einstöckiges a, offene Ziffern); `font-display: swap` |
| Ersatz | `system-ui`, `-apple-system`, `Segoe UI`, Arial |

Grössen: Text 16 Pixel; Seitentitel `text-2xl`/`sm:text-3xl` fett; Titel von Karten 16 Pixel halbfett; Navigation 15 Pixel; Nebentext und Hinweise 14 Pixel (`text-sm`); Abzeichen 13 Pixel halbfett. Das Briefing in der Lesesicht mit höchstens etwa 68 Zeichen pro Zeile (AK-2.4).

## Abstände, Radien, Schatten

- Raster von Tailwind (4 Pixel). Seitenrand 16 Pixel, ab 640 Pixeln 20 Pixel; Inhalt höchstens `max-w-6xl` (1152 Pixel).
- Karten: Innenabstand 20 Pixel, ab 640 Pixeln 24 Pixel; Abstand zwischen Karten 24 Pixel (`gap-6`).
- Radien: Karten und Hinweise `rounded-xl` (12 Pixel), Schaltflächen und Felder `rounded-lg` (8 Pixel), Abzeichen `rounded-md` (6 Pixel), Schrittmarken rund.
- Schatten: Karten `shadow-sm`, Felder und Nebenschaltflächen `shadow-xs`, sonst keine.
- Zielgrösse: Schaltflächen und Links der Navigation mindestens 44 Pixel hoch (`min-h-11`, WCAG 2.5.8 verlangt 24).
- Ab 1024 Pixeln zwei Spalten, wo eine Seite eine Nebenspalte hat (Startbereitschaft, Entscheidung); darunter eine Spalte in der Reihenfolge der Bedienung.

## Bausteine

Grundformen als Klassen in `@layer components`, Strukturen als Razor-Komponenten in `Components/Ui/`. Zustände sind fest zugeordnet; Klassennamen werden nie aus Teilen zusammengesetzt (Spec 002, plan.md, Abschnitt 2).

| Baustein | Form | Zustände |
|---|---|---|
| `Button` | `knopf-haupt`, `knopf-neben`, `knopf-gefahr`, `knopf-link` | normal, überfahren, Fokus, gesperrt (`disabled`, Hauptschaltfläche hellgrau mit grauer Schrift, ohne Schatten). Pro Seite genau eine Hauptschaltfläche (AK-2.2). |
| Feld | `feld`, `feld-hinweis` | normal, Fokus, ungültig (Meldung beim Feld, `aria-invalid`, `aria-describedby`; Spec 002) |
| `Card` | `karte`, `karte-titel` | mit Titel als `section` mit Überschrift, sonst `div` |
| `Notice` | Karte mit getöntem Grund und Symbol | Info, Erfolg, Warnung, Fehler; `Live` für Meldungen nach einer Aktion (`status`, bei Fehlern `alert`) |
| `StatusBadge` | `abzeichen` | wartet auf dich (Orange), in Arbeit (Blau), freigegeben (Grün), Fehler (Rot), unterbrochen (Orange), abgelehnt und abgebrochen (Weiss mit Rand, damit sie auch auf dem Hintergrund sichtbar sind) |
| `TechnicalDetails` | Karte mit `details`, «Technische Angaben» | eingeklappt, aufgeklappt; immer `data-technisch` |
| `Stepper` | geordnete Liste der Schritte, gleichzeitige Schritte nebeneinander | ausstehend, in Arbeit (`aria-current="step"`), erledigt, fehlgeschlagen (Rot), übersprungen, abgebrochen (graue Marke, kein Fehler); Zustand auch als Text für Screenreader |
| `ReadinessLine` | Liste mit Name und Abzeichen | wird geprüft, bereit, nicht bereit (mit Hinweis, was zu tun ist): Rot, wenn es den Start sperrt, Orange, wenn ein Briefing trotzdem möglich ist |
| `Icon` | Inline-SVG, 20 × 20, Strich 2 Pixel | immer `aria-hidden`; die Bedeutung steht im Text daneben |

Rahmen jeder Seite (`MainLayout`): Kopf mit «Weibel · Briefings für Termine im Bundeshaus», Navigation «Neues Briefing» und «Briefings» mit Zähler «wartet auf dich», Fusszeile «Nur öffentliche Daten aus dem Parlament und dem Fahrplan · Quellcode».

## Symbole

`Icon` kennt: Häkchen (erledigt, Erfolg), Kreuz (fehlgeschlagen), Warndreieck (Warnung, Fehler), Info, Pfeil nach unten (aufklappen), Pfeil nach links (zurück), Herunterladen, externer Link, Uhr. Keine Symbolschrift, kein Paket. Ein Symbol steht nie allein für eine Aussage.

## Ton der Sprache

- Du-Form, kurz und freundlich, Alltagssprache. Die Oberfläche spricht von Briefings, nicht von Läufen oder Agenten.
- Meldungen sagen, was passiert ist und was man tun kann (AK-5.2), z. B. «Die Parlamentsdaten sind nicht erreichbar. Starte Parlament-RAG oder versuche es später.» Die technische Meldung steht unter «Technische Angaben».
- Schweizer Rechtschreibung (ss statt ß), Zeiten als «14:30», Daten als «14.12.2026», Zeitzone «Schweizer Zeit».
- Politisch neutral; die Oberfläche bewertet keine Inhalte.

## Glossar

Endgültiger Wortlaut, festgehalten in Task 0.3 (plan.md von Spec 003, Abschnitt 4). Die Werte im Filter der Adresse (`/runs?status=wartet`), die Pfade, `run.json`, das CLI und die Evals behalten ihre Begriffe (AK-5.3).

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

Sperrliste ausserhalb von «Technische Angaben» (`data-technisch`) und ausserhalb des Briefings selbst, als ganze Wörter und ohne Gross-/Kleinschreibung: `LLM`, `Trace`, `Tool`, `Tools`, `Agent`, `CLI`, `Backend`, `MCP`, `Token`, `Lauf`, `Läufe`, `Run`. Geprüft mit bUnit (`Blocklist` in `tests/Weibel.Web.Tests`): ab Task 0.3 für den Rahmen der Seiten, danach in jedem Task für die bearbeitete Seite.
