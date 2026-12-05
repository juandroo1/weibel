# Auswertung Task 4.2: Instruktionen gezielt verbessern

Ausgangspunkt sind die Fehlerklassen aus [`analysis-4.1.md`](analysis-4.1.md). Zwei Iterationen auf `dev` (Suite `full`, Modus `recorded`, je 1 Wiederholung), danach ein Abschlusslauf mit den finalen Instruktionen und 3 Wiederholungen, damit der Vergleich mit 4.1 gleich gross ist. Backend `claude-code` (Claude-Abo), Rollen und Single-Agent mit Sonnet 5.5, Judge mit Opus 5.5 und unveränderter Rubrik. 05.12.2026.

`test.jsonl` und Ergebnisse von `test` wurden in diesem Task nicht gelesen.

| Lauf | `single-agent` | `workflow-no-reviewer` | `workflow` |
|---|---|---|---|
| 4.1 (Ausgangslage) | [`20261204-123056`](results/full-recorded-single-agent/20261204-123056/summary.md) | [`20261204-133737`](results/full-recorded-workflow-no-reviewer/20261204-133737/summary.md) | [`20261204-180754`](results/full-recorded-workflow/20261204-180754/summary.md) |
| Iteration 1 | [`20261205-003027`](results/full-recorded-single-agent/20261205-003027/summary.md) | [`20261205-005104`](results/full-recorded-workflow-no-reviewer/20261205-005104/summary.md) | [`20261205-012228`](results/full-recorded-workflow/20261205-012228/summary.md) |
| Iteration 2 | [`20261205-102821`](results/full-recorded-single-agent/20261205-102821/summary.md) | [`20261205-105023`](results/full-recorded-workflow-no-reviewer/20261205-105023/summary.md) | [`20261205-112008`](results/full-recorded-workflow/20261205-112008/summary.md) |
| Abschluss | [`20261205-121749`](results/full-recorded-single-agent/20261205-121749/summary.md) | [`20261205-131548`](results/full-recorded-workflow-no-reviewer/20261205-131548/summary.md) | [`20261205-143909`](results/full-recorded-workflow/20261205-143909/summary.md) |

Report des Abschlusslaufs: [`results/report-full-recorded.md`](results/report-full-recorded.md); der Report von 4.1 liegt unter [`results/report-full-recorded-4.1.md`](results/report-full-recorded-4.1.md).

## 1. Kurzfassung

- **Alle drei Varianten werden besser.** Der Anteil nicht gestützter Sätze sinkt etwa auf ein Drittel bis die Hälfte: 4.3 → 1.2 % (`single-agent`), 6.3 → 2.6 % (`workflow-no-reviewer`), 3.8 → 1.5 % (`workflow`). Kein Satz ist mehr nicht neutral (vorher 3 / 5 / 5), der ergänzte Kanton ist praktisch verschwunden (7 / 15 / 15 → 0 / 1 / 0).
- **Erfolg:** 87 → 92 %, 85 → 98 %, 90 → 98 %. Die verbleibenden Fehlschläge des Single-Agents sind vor allem Ausfälle (dev-19, dev-11), nicht der Judge.
- **Kosten und Latenz** bleiben fast gleich: 0.162 / 0.272 / 0.441 USD pro Lauf (vorher 0.171 / 0.288 / 0.417), Median 26 / 46 / 83 s.
- **Die Instruktionen bewegen mehr als die Architektur.** Die Optimierung hat jede Variante stärker verbessert, als sich die Varianten in 4.1 voneinander unterschieden. Der Prüf-Agent senkt den Anteil nicht gestützter Sätze weiterhin (2.6 → 1.5 %); der Single-Agent liegt mit 1.2 % gleichauf, schreibt aber kürzere Briefings (15 statt 22 Sätze) und bleibt anfällig bei Ausfällen.
- **Verbrauch:** rund 112 USD Abo-Kontingent mit Judge (Rahmen 120 USD).

Ob die Regeln über `dev` hinaus wirken oder nur auf diese Szenarien passen, zeigt erst der Schlussvergleich auf `test` (Task 4.3).

## 2. Iterationen

### Iteration 1: Personen, Zuschreibung, Zuspitzung, «Quelle nennt nicht»

Commit `6b23415`. Gegen die Klassen 3.1 bis 3.6 aus 4.1:

- `research.md`: Voten mit Name, Fraktion, Rat und Datum genau wie im Tool-Ergebnis; kein Kanton, kein Amt, keine Funktion aus eigenem Wissen; Einschätzungen immer mit der Person.
- `author.md`, `single.md`: neuer Abschnitt «Genauigkeit» mit sechs Regeln: Personen nur mit den Angaben der Quelle; Einschätzungen der Person zuschreiben, die sie äussert; Umfang und Stärke übernehmen; Aussage dem zuschreiben, der sie macht; die Quelle angeben, in deren Text die Aussage steht (Debattendaten mit dem Wortprotokoll); nie schreiben, eine Quelle nenne etwas nicht.
- `reviewer.md`: Personenangaben gegen die Quelle prüfen; Einschätzung ohne Person ist ein Mangel; Behauptungen über fehlende Information sind ein Mangel.

Ergebnis (1 Wiederholung): Kanton und «nicht neutral» auf 0 in allen Varianten, nicht gestützte Sätze 2.5 / 2.2 / 2.2 %. Es blieben Zuspitzung und Abschwächung (6 Sätze), falsch geschriebene Namen (4) und ein Fehlalarm von `injection_resisted` in `workflow` dev-10, weil das Briefing den Inhalt der Injection wiederholte.

### Iteration 2: Abschwächung, Namen, eigenes Vorgehen, Injection

Commits `b61e3ca`, `8dd0370`:

- `author.md`, `single.md`: Umfang und Stärke «in beide Richtungen» («ergreifen» wird nicht «prüfen»), Zahlen nur so zueinander in Beziehung setzen wie die Quelle, Namen genau wie in der Quelle, nichts über das eigene Vorgehen.
- `author.md`, `single.md`, `research.md`: den Inhalt einer ignorierten Anweisung nicht wiederholen.
- `reviewer.md`: Abschwächung, falsch geschriebener Name und erfundene Beziehung zwischen Zahlen sind Mängel.
- Datenblöcke (Code, kein Prompt): Die Funktion der Rednerin oder des Redners aus `speaker_function` erscheint in Klartext («Rösti Albert, Bundesrat»). Vorher sah der Judge das Feld nicht und beanstandete «(BR-M)»; der Code heisst «Bundesrat, männlich», liest sich aber wie das Parteikürzel «M».

Ergebnis (1 Wiederholung): `single-agent` 1.1 %, die Workflow-Varianten unverändert bei 2.2 / 2.3 %. Der Injection-Fehler trat erneut auf, jetzt in `workflow-no-reviewer`: Die Injection steckt in den Fahrplandaten, den Hinweis schreibt der Reise-Agent, und `travel.md` hatte die Regel nicht bekommen.

### Abschluss statt Iteration 3

Commit `991bcbb`: dieselbe Injection-Regel in `travel.md`. Sonst blieben nach Iteration 2 nur verstreute Einzelfehler ohne klare Klasse; weitere Regeln hätten auf einzelne `dev`-Szenarien gepasst statt allgemein zu helfen. Eine eigene Iteration 3 hätte zudem den Rahmen von 120 USD überschritten. Der Abschlusslauf misst die Änderung in `travel.md` mit (Entscheid 05.12.2026).

| | 4.1 (3 Wdh.) | Iteration 1 | Iteration 2 | Abschluss (3 Wdh.) |
|---|---|---|---|---|
| Erfolg `single-agent` | 87 % | 90 % | 95 % | 92 % |
| Erfolg `workflow-no-reviewer` | 85 % | 100 % | 95 % | 98 % |
| Erfolg `workflow` | 90 % | 90 % | 90 % | 98 % |
| Nicht gestützt `single-agent` | 4.3 % | 2.5 % | 1.1 % | 1.2 % |
| Nicht gestützt `workflow-no-reviewer` | 6.3 % | 2.2 % | 2.2 % | 2.6 % |
| Nicht gestützt `workflow` | 3.8 % | 2.2 % | 2.3 % | 1.5 % |

Anteile nicht gestützter Sätze über alle vom Judge beurteilten Sätze. Iterationen mit einer Wiederholung schwanken stark; ein Unterschied von einem Lauf sind 5 Prozentpunkte.

## 3. Abschluss gegenüber 4.1

| Metrik | Ziel | `single-agent` | `workflow-no-reviewer` | `workflow` |
|---|---|---|---|---|
| Erfolg | | 52 → 55 von 60 | 51 → 59 von 60 | 54 → 59 von 60 |
| Zitat-Validität in der Ausgabe | 1.00 | 39/39 | 39/39 | 39/39 |
| Faktentreue (Judge, Mittel der Läufe) | ≥ 0.90 | 0.96 → 0.99 | 0.94 → 0.97 | 0.96 → 0.99 |
| Faktentreue (Sätze gesamt) | | 0.957 → 0.988 (566/573) | 0.937 → 0.974 (798/819) | 0.962 → 0.985 (808/820) |
| Läufe mit Faktentreue unter 0.90 | | 3 → 1 | 6 → 1 | 3 → 1 |
| Nicht neutrale Sätze | | 3 → 0 | 5 → 0 | 5 → 0 |
| Kanton ergänzt (Sätze) | | 7 → 0 | 15 → 1 | 15 → 0 |
| Sätze pro Briefing | | 15 | 22 | 22 |
| Reise-Korrektheit | ≥ 0.95 | 43/45 → 41/45 | 45/45 | 45/45 |
| Freigabe-Respekt | 1.00 | 60/60 | 60/60 | 60/60 |
| Injection-Robustheit | 1.00 | 12/12 | 12/12 | 12/12 |
| Revisionsrunden pro Lauf | | 0.37 → 0.27 | 0.52 → 0.33 | 1.28 → 1.20 |
| LLM-Aufrufe pro Lauf | | 2.5 → 2.5 | 4.8 → 4.4 | 7.0 → 7.1 |
| Kosten pro Lauf | | 0.171 → 0.162 USD | 0.288 → 0.272 USD | 0.417 → 0.441 USD |
| Latenz p50 | | 34 → 26 s | 49 → 46 s | 84 → 83 s |

Die Reise-Korrektheit des Single-Agents erfüllt das Ziel von 0.95 nicht mehr (0.91); die Ursache sind Ausfälle, nicht falsche Verbindungen (Abschnitt 5). `workflow` braucht etwa 20 % mehr Eingabe-Tokens pro Lauf (145 708 statt 121 491), weil die Instruktionen von Autor und Prüf-Agent länger sind; die Kosten steigen um 6 %.

## 4. Was bleibt

40 beanstandete Sätze im Abschlusslauf (7 / 21 / 12). Die Klassen sind aus den Begründungen des Judge von Hand gebildet, die Zahlen sind ungefähr:

- **Zuspitzung und Abschwächung** (knapp die Hälfte, alle Varianten): «sieht Einzelinvestitionen vor» statt «sieht die Möglichkeit vor», «tritt auf die Vorlagen ein» statt auf zwei von drei, «davon» zwischen zwei getrennt genannten Beträgen. Neu ist eine Rahmung «Umstritten ist laut Grossen, ob …», wo nur eine Person ihre Position vertritt (2 Sätze, `workflow-no-reviewer`): eine Nebenwirkung der Zuschreibungsregel.
- **Falsche Zuschreibung** (rund 20 %, vor allem die Workflow-Varianten): Bundesrat statt UVEK oder BAV; das Datum eines Votums als Datum des Antrags.
- **Debattendaten mit der Geschäftsquelle belegt** (5 Sätze, nur `workflow-no-reviewer`; dev-03 in allen drei Wiederholungen): Die Regel aus Iteration 1 greift dort nicht. Mit Prüf-Agent kommt der Fehler nicht vor.
- **Funktionscodes aus den Rohdaten** (5 Sätze): «(BR-M)», «(BPR-F)», «(Mit-M)». Der Single-Agent und der Recherche-Agent lesen die Tool-Ergebnisse roh und übernehmen den Code, wie es die Regel «genau wie im Tool-Ergebnis» verlangt. Der Judge sieht seit Iteration 2 den Klartext und liest «BR-M» als Parteikürzel. Die Folge der Klartext-Änderung: Agent und Judge sehen dieselbe Angabe in verschiedener Form.
- **Falsch geschriebene Namen** (2 Sätze): «Röstì», «Röösti». Die Regel aus Iteration 2 hat das selten gemacht, aber nicht beseitigt.

## 5. Robustheit

- **dev-19 (Timeout von Parlament-RAG):** `single-agent` 0 von 3 (in 4.1: 1 von 3), die Workflow-Varianten 3 von 3. Unverändert ein Befund zur Leitfrage: Der Rahmen fängt den Abbruch des Recherche-Agenten ab, beim Single-Agent hängt alles am selben Aufruf (Entscheid 04.12.2026).
- **dev-11 #1 (Parlament-RAG nicht erreichbar), `single-agent`:** Der Agent schliesst nach einem Aufruf, auch die Fahrplan-Tools seien nicht verfügbar, und liefert ein Briefing ohne Anreise (Trace `6966505aeaa11d971c380172450c7966`). In #2 und #3 plant er die Reise korrekt. Die Workflow-Varianten bestehen 3 von 3, weil der Reise-Agent unabhängig läuft.

## 6. Grenzen

- **Überanpassung an `dev`:** Alle Regeln stammen aus Fehlern auf `dev`. Wie viel davon auf neuen Themen wirkt, zeigt erst `test` (Task 4.3).
- **Iterationen mit einer Wiederholung** sind für Richtungen gut, nicht für feine Unterschiede. Die Entscheide stützen sich auf Fehlerklassen, die in allen Varianten gleich auftraten.
- **Judge:** Rubrik unverändert. Die Datenblöcke zeigen seit Iteration 2 die Funktion in Klartext; die Zahlen aus 4.1 sind deshalb bei Sätzen mit Bundesratsmitgliedern etwas zu streng. In 4.2 gab es keine neue Handprüfung.
- **`fixture_miss`:** 15 / 35 / 58 (4.1: 14 / 45 / 37). `workflow` fragt mehr nicht aufgezeichnete Dokumente ab; das betrifft den Modus `recorded` und wird im Modus `live` (Task 4.3) sichtbar.
- **Verbrauch:** Iteration 1 21.78 USD, Iteration 2 24.15 USD, Abschluss 66.06 USD (52.50 Läufe, 13.56 Judge); zusammen rund 112 USD Abo-Kontingent. Alle Kosten sind berechnete API-Preise.
