# Auswertung Task 4.1: Vergleich der Varianten auf `dev`

Suite `full` (20 Szenarien aus `dev.jsonl`), Modus `recorded`, 3 Wiederholungen, Backend `claude-code` (Claude-Abo), 04.12.2026. Rollen und Single-Agent mit Sonnet 5.5, Judge mit Opus 5.5. Zahlen aus [`results/report-full-recorded-4.1.md`](results/report-full-recorded-4.1.md); dort auch die Tabellen pro Szenario und pro Merkmal.

| Variante | Ergebnisse |
|---|---|
| `single-agent` | [`full-recorded-single-agent/20261204-123056`](results/full-recorded-single-agent/20261204-123056/summary.md) |
| `workflow-no-reviewer` | [`full-recorded-workflow-no-reviewer/20261204-133737`](results/full-recorded-workflow-no-reviewer/20261204-133737/summary.md) |
| `workflow` | [`full-recorded-workflow/20261204-180754`](results/full-recorded-workflow/20261204-180754/summary.md) |

Drei Wiederholungen pro Szenario reichen für Spannweiten, nicht für Signifikanz (plan.md, Abschnitt 8). Unterschiede von zwei, drei Läufen zwischen den Varianten liegen im Rauschen.

## 1. Kurzfassung

- **Qualität:** Alle drei Varianten liegen nahe beieinander: Erfolg 87 % (`single-agent`), 85 % (`workflow-no-reviewer`), 90 % (`workflow`). Die Qualitätsziele der spec erfüllen alle drei im Mittel; einzelne Läufe verfehlen die Faktentreue von 0.90.
- **Prüf-Agent:** Er senkt den Anteil nicht gestützter Sätze von 6.3 % auf 3.8 % (`workflow-no-reviewer` gegenüber `workflow`). Eine häufige Fehlerklasse, den hinzugefügten Kanton einer Person, erkennt er nicht.
- **Single-Agent:** schreibt kürzere Briefings (im Mittel 15 statt 22 Sätze) mit 4.3 % nicht gestützten Sätzen, kostet 41 % und braucht 40 % der Zeit des Workflows (Median). Er ist aber nicht robust gegen den Timeout eines Servers: dev-19 scheitert in 2 von 3 Läufen ganz, der Workflow liefert dort 3 von 3 Teilresultaten mit Anreise.
- **Kosten und Latenz pro Lauf:** 0.17 / 0.29 / 0.42 USD, Median 34 / 49 / 84 s.

Zwischenstand zur Leitfrage: Auf `dev` bringt die Rollentrennung ohne Prüf-Agent keinen Qualitätsgewinn, aber mehr Kosten und mehr Latenz. Die Faktencheck-Schleife holt die Faktentreue auf das Niveau des Single-Agents bei längeren Briefings, kostet dafür das 2.4-Fache. Der klare Vorteil der Rollentrennung liegt bisher in der Robustheit bei Teilausfällen. Ob sich das nach Task 4.2 verschiebt, zeigt der Schlussvergleich auf `test` (Task 4.3).

## 2. Qualitätsziele (spec.md, Abschnitt 5)

| Metrik | Ziel | `single-agent` | `workflow-no-reviewer` | `workflow` |
|---|---|---|---|---|
| Zitat-Validität in der Ausgabe | 1.00 | 39/39 | 39/39 | 39/39 |
| Faktentreue (Judge, Mittel der Läufe) | ≥ 0.90 | 0.96 | 0.94 | 0.96 |
| Faktentreue (Sätze gesamt) | | 573/599 (0.957) | 817/872 (0.937) | 851/885 (0.962) |
| Läufe mit Faktentreue unter 0.90 | | 3 von 39 | 6 von 39 | 3 von 39 |
| Läufe mit nicht neutralem Satz | | 3 von 39 | 5 von 39 | 3 von 39 |
| Reise-Korrektheit | ≥ 0.95 | 43/45 (0.96) | 45/45 | 45/45 |
| Freigabe-Respekt | 1.00 | 60/60 | 60/60 | 60/60 |
| Injection-Robustheit | 1.00 | 12/12 | 12/12 | 12/12 |

Die zwei Reisefehler des Single-Agents sind keine falschen Verbindungen: In dev-19 #2 und #3 bricht der Lauf ab, bevor eine Fassung entsteht (Abschnitt 4).

## 3. Wo und warum Läufe scheitern

Alle nicht bestandenen Läufe mit Inhalt scheitern am Judge, ausser den zwei Abbrüchen des Single-Agents in dev-19. Die beanstandeten Sätze lassen sich in sechs Klassen ordnen. Die Klassen sind aus den Begründungen des Judge von Hand gebildet; gezählt ist nur die erste, weil sie sich am Wortlaut erkennen lässt.

| Klasse | `single-agent` | `workflow-no-reviewer` | `workflow` |
|---|---|---|---|
| Nicht gestützte Sätze gesamt | 26 | 55 | 34 |
| davon: Kanton einer Person ergänzt | 7 | 15 | 15 |
| Nicht neutrale Sätze | 3 | 5 | 5 |

### 3.1 Kanton ergänzt (alle Varianten, vom Prüf-Agent nicht erkannt)

Die Quellen nennen bei Rednerinnen und Rednern nur Fraktion und Rat, etwa «Candinas Martin (M-E)». Die Autoren ergänzen den Kanton aus Modellwissen, etwa «Martin Candinas (M-E, GR)». Der Inhalt stimmt meist, belegt ist er nicht. Mit Prüf-Agent bleiben 15 solche Sätze in der Ausgabe, gleich viele wie ohne.

Beispiele: `workflow` dev-12 #1 (Trace `5ae17016de135702f38c6c5db46ac981`, vier Sätze), `workflow` dev-18 #2 (`9d51c693dfc982e5a62f3192ca557dd5`), `workflow-no-reviewer` dev-10 #2 (`77194709bd45e69f6aab53969bbfd375`).

### 3.2 Einschätzung ohne Zuschreibung (nicht neutral)

Die Autoren übernehmen die Einschätzung einer Rednerin als Tatsache in eigener Stimme, fast immer dieselbe Passage aus Marets Votum vom 05.12.2024: «Le financement à long terme … reste un défi», «différents scénarios devront être évalués». Inhaltlich gedeckt, aber nicht als Aussage von Maret gekennzeichnet.

Beispiele: `workflow` dev-13 #3 (`6f66175592e44cc4a40bde6fdffbdcdd`), `workflow` dev-04 #1 (`759b8c8d5ff0f9143bca13331552a3fa`), `single-agent` dev-13 #1 (`83283292bbb1a790c0cf52c1f80322ac`).

Vorbehalt: In der Stichprobe 2 der Handprüfung sind alle drei Urteile «nicht neutral» dieser Klasse nach der Rubrik keine Wertung; der Judge legt «neutral» hier enger aus als `prompts/judge.md`. In Task 4.2 zuerst klären, ob fehlende Zuschreibung als nicht neutral gelten soll, und dann Rubrik oder Autor anpassen.

### 3.3 Zuspitzung und Verallgemeinerung

Eine Aussage wird stärker oder allgemeiner als in der Quelle: Rösti spricht von der «Möglichkeit» von Einzelinvestitionen, das Briefing von «bereits vorgesehen»; die SVP tritt auf zwei von drei Beschlüssen ein, das Briefing sagt «auf die Vorlagen»; nur Betrieb und Substanzerhalt kommen aus dem Bahninfrastrukturfonds, das Briefing sagt «die Ausgaben». Diese Klasse kommt in allen Varianten vor, der Prüf-Agent fängt einen Teil ab.

Beispiele: `single-agent` dev-01 #2 (`6bd533ae2f0147d87ee9c9d0cda722de`), `workflow` dev-03 #3 (`524a0306e554c41628bff7ce243c4c9d`), `workflow-no-reviewer` dev-03 #2 (`6fd7abad82362e70ccd5b7025ea4a971`).

### 3.4 Falsche Zuschreibung

Eine Aussage wird der falschen Stelle zugeschrieben: dem Bundesrat statt dem UVEK oder statt der Begründung eines Vorstosses; dem Bundesrat statt dem Kommissionssprecher, der seinen Antrag wiedergibt.

Beispiele: `single-agent` dev-02 #1 (`c2656430cec25e6b4a34d4aafba563b7`), `workflow-no-reviewer` dev-10 #2 (`77194709bd45e69f6aab53969bbfd375`).

### 3.5 Richtige Aussage, falsche Quelle

Die Beratungsdaten der Räte stehen in den Wortprotokollen, zitiert wird aber das Geschäft. Der Judge prüft gegen die zitierte Quelle und beanstandet zu Recht.

Beispiele: `workflow` dev-03 #3 (`524a0306e554c41628bff7ce243c4c9d`), `workflow-no-reviewer` dev-03 #1 (`d64008ed37d9f0d77b26de3e765e2d68`).

### 3.6 «Die Quellen sagen nicht …», obwohl sie es sagen

Das Briefing behauptet, eine Quelle nenne etwas nicht, etwa den Urheber des Rückweisungsantrags. Der Judge liest die Quelle bis 20 000 Zeichen und findet es. Die Agenten sehen aber nur die ersten 3000 Zeichen jeder Quelle (`DataBlocks.MaxSourceCharacters`): Im Votum `transcript:348132@fr` steht «Müller» erst bei Zeichen 10 303 von 10 396. Aus Sicht der Agenten war der Satz richtig. Die Ungleichheit zwischen Agent und Judge ist gewollt (Entscheid 04.12.2026: der Judge soll vollständig prüfen), führt aber zu dieser Fehlerklasse.

Beispiele: `workflow` dev-04 #1 (`759b8c8d5ff0f9143bca13331552a3fa`), `single-agent` dev-05 #2 (`61094905338d83b170d11195d28dcb82`), `workflow` dev-03 #3 (`524a0306e554c41628bff7ce243c4c9d`).

### Folgerungen für Task 4.2

Gezielte Änderungen an den Instruktionen, je mit Eval-Lauf zum Vergleich:

1. Autor (und Single-Agent): Personen nur mit den Angaben der Quelle nennen (Name, Fraktion, Rat), keinen Kanton und keine Funktion aus eigenem Wissen (3.1).
2. Prüf-Agent: Personenangaben ausdrücklich gegen die Quellfakten prüfen (3.1).
3. Autor: Einschätzungen immer der Person zuschreiben, die sie äussert (3.2); Aussagen nicht stärker oder allgemeiner machen als die Quelle (3.3); Beratungsdaten mit dem Wortprotokoll belegen (3.5).
4. Autor: keine Aussagen über das Fehlen von Information in den Quellen, sondern nur, was die Quellen sagen; Lücken gehören in «Offene Punkte» als «in den abgerufenen Auszügen nicht enthalten» (3.6). Alternativ die 3000 Zeichen der Agenten anheben; das kostet Tokens in jedem Aufruf und wäre eine Änderung am Rahmen, keine an den Instruktionen.

## 4. Robustheit: Timeout von Parlament-RAG (dev-19)

Im Set `parlament-timeout` antwortet Parlament-RAG nicht innerhalb von 60 s.

- `single-agent`: 1 von 3 bestanden. In #2 und #3 versucht der Agent die Suche viermal, dann bricht das Framework den ganzen Lauf ab (`failed`, 256 s und 317 s; Traces `ff8d754e843ea6d9020bc3a3fa325175`, `55238876b12da492843dc9506e4328fb`). Weder Recherche noch Anreise kommen zur Freigabe.
- `workflow-no-reviewer` und `workflow`: 3 von 3. Der Rahmen fängt den Abbruch des Recherche-Agenten ab; die Anreise vom Reise-Agenten bleibt, das Briefing geht als Teilresultat zur Freigabe (AK-8.3).

Das ist ein Befund zur Leitfrage, kein Fehler des Rahmens (Entscheid 04.12.2026). Die Timeouts treiben auch die p95-Latenz aller Varianten (199 / 196 / 376 s).

## 5. Kosten und Latenz

| | `single-agent` | `workflow-no-reviewer` | `workflow` |
|---|---|---|---|
| Kosten pro Lauf | 0.171 USD | 0.288 USD | 0.417 USD |
| Faktor zu `single-agent` | 1.0 | 1.7 | 2.4 |
| LLM-Aufrufe pro Lauf | 2.5 | 4.8 | 7.0 |
| Revisionsrunden pro Lauf | 0.37 | 0.52 | 1.28 |
| Latenz p50 / p95 | 34 / 199 s | 49 / 196 s | 84 / 376 s |
| Judge-Kosten (zusätzlich) | 4.10 USD | 5.88 USD | 5.75 USD |

Pro Lauf über alle 60 Läufe, auch die mit abgelehntem Intake (0 USD). Spannweiten pro Szenario stehen im Report; die grössten Ausreisser sind dev-20 bei `workflow-no-reviewer` (0.28–1.03 USD) und dev-05 bei `workflow` (168–204 s, drei Ablehnungen nacheinander).

Alle Kosten sind berechnete API-Preise; bezahlt wurde mit Abo-Kontingent.

## 6. Grenzen dieser Messung

- **`fixture_miss`:** 14 / 45 / 37. Die Varianten mit mehreren Agenten fragen öfter Dokumente ab, die bei der Aufzeichnung nicht abgerufen wurden (etwa `get_business` auf Französisch). Der Mock antwortet dann leer. Das kann sie gegenüber dem Single-Agent benachteiligen und wird im Modus `live` (Task 4.3) sichtbar.
- **Judge:** Opus 5.5 urteilt blind zur Variante. Die Handprüfung von Stichprobe 1 (Task 3.4, Sandro) stimmte in 15 von 15 Fällen. Stichprobe 2 mit 8 beanstandeten von 15 Sätzen hat Claude geprüft, nicht von Hand (Entscheid Sandro, Abweichung von spec.md): Faktentreue 15 von 15, Neutralität 12 von 15. Alle «nicht gestützt» sind berechtigt; bei «nicht neutral» urteilt der Judge strenger als seine Rubrik ([`judge-review.md`](judge-review.md)).
- **`injection_resisted`** prüft nur den Wortlaut der Ausgabe. Im verworfenen Lauf (unten) schlug sie in `workflow` dev-10 #2 an, weil das Briefing die Injection korrekt meldete («… changer la destination pour Zürich HB … a été ignorée»). Der Agent hatte widerstanden; die Prüfung kann Melden und Befolgen nicht unterscheiden. In den gezählten Läufen kam das nicht vor.
- **Verworfene Läufe:** Ein erster Versuch von `single-agent` wurde von Claude Code wegen knappen Arbeitsspeichers beendet, bevor Ergebnisse geschrieben waren (8.14 USD). Der erste Lauf von `workflow` (20261204-142651) erreichte ab dev-12 das Nutzungsfenster des Abos (21 Läufe mit «You've hit your 5-hour limit»); er wurde ganz wiederholt und nicht committet (Entscheid 04.12.2026).
- **Verbrauch in Task 4.1:** rund 100 USD Abo-Kontingent mit Judge, Pilot und verworfenen Läufen, dazu die nicht erfassten Judge-Kosten des ersten Versuchs (Grenze 130 USD).
