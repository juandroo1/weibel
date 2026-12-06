# Auswertung Task 4.3: Schlussvergleich auf `test`

Das zurückgehaltene Test-Set (`evals/scenarios/test.jsonl`, 10 Szenarien) mit den Instruktionen aus Task 4.2. Gelaufen sind zwei Modi mit je 3 Wiederholungen:

- **`recorded`:** alle 10 Szenarien, gegen die Mock-Server mit aufgezeichneten Antworten.
- **`live`:** 8 Szenarien gegen Parlament-RAG und Perron. Die Szenarien zu Injection und Ausfall (test-09, test-10) laufen nur in `recorded`.

Backend `claude-code` (Claude-Abo). Die Rollen und der Single-Agent laufen mit Sonnet 5.5, der Judge mit Opus 5.5; die Rubrik ist unverändert. Gelaufen am 05. und 06.12.2026. Ab hier wird auf `test` nicht mehr optimiert (Entscheidungsprotokoll in `plan.md`).

| Modus | `single-agent` | `workflow-no-reviewer` | `workflow` |
|---|---|---|---|
| `recorded` | [`20261205-181959`](results/test-recorded-single-agent/20261205-181959/summary.md) | [`20261205-185322`](results/test-recorded-workflow-no-reviewer/20261205-185322/summary.md) | [`20261205-193619`](results/test-recorded-workflow/20261205-193619/summary.md) |
| `live` | [`20261205-222042`](results/test-live-single-agent/20261205-222042/summary.md) | [`20261205-224504`](results/test-live-workflow-no-reviewer/20261205-224504/summary.md) | [`20261206-002219`](results/test-live-workflow/20261206-002219/summary.md) |

Reports: [`results/report-test-recorded.md`](results/report-test-recorded.md), [`results/report-test-live.md`](results/report-test-live.md). Zum Vergleich mit `dev` dient der Abschlusslauf aus Task 4.2: [`results/report-full-recorded.md`](results/report-full-recorded.md).

## 1. Kurzfassung

- **Die Neutralitätsregeln greifen auch auf `test`.** «Nicht neutral» beurteilt der Judge 2 von 2512 Sätzen.
- **Die Faktentreue ist etwas schwächer als auf `dev`.** Anteil nicht gestützter Sätze in `recorded`: `single-agent` 1.2 → 1.6 %, `workflow-no-reviewer` 2.6 → 4.5 %, `workflow` 1.5 → 3.5 %. Ein Teil davon sind Beratungsdaten, die im Tool-Ergebnis stehen, die der Judge aber nicht sieht (Abschnitt 4).
- **Live ist nicht schlechter als `recorded`.** Erfolg live: 23/24, 22/24 und 24/24. `workflow` hat live 0.5 % nicht gestützte Sätze, den besten Wert aller Läufe.
- **Rangfolge der Varianten:** Sie ist nicht stabil. In `recorded` führt der Single-Agent (29/30, 1.6 %), in `live` `workflow` (24/24, 0.5 %).
  - Die Unterschiede zwischen den Modi sind so gross wie die zwischen den Varianten. Für Signifikanzaussagen reichen drei Wiederholungen nicht.
  - Stabil ist nur, dass der Prüf-Agent den Anteil nicht gestützter Sätze gegenüber `workflow-no-reviewer` senkt, in allen drei Vergleichen (`dev`, `test` `recorded`, `test` `live`).
- **Kosten:** Die Läufe auf `test` sind teurer als die auf `dev`, weil die Geschäfte grösser sind.
  - Pro Lauf mit LLM in `recorded`: 0.48 / 0.77 / 0.81 USD (`dev`: 0.20 / 0.34 / 0.55 USD).
  - Beim Geschäft 26.023 (Bilaterale III, test-05) reicht das Budget von 1.50 USD für die Workflow-Varianten nicht immer: 5 Budgetabbrüche in `recorded`, beim Single-Agent keiner.
- **Verbrauch:** rund 121 USD Abo-Kontingent mit Judge (Rahmen 130 USD). Davon sind 13.43 USD ein abgebrochener Live-Lauf ohne Ergebnis (Abschnitt 6).

## 2. Kennzahlen

| Metrik | Ziel | `single-agent` | `workflow-no-reviewer` | `workflow` |
|---|---|---|---|---|
| Erfolg `dev` → `test` `recorded` | | 92 → 97 % | 98 → 90 % | 98 → 90 % |
| Erfolg `test` `live` | | 96 % | 92 % | 100 % |
| Nicht gestützte Sätze `dev` → `test` `recorded` | | 1.2 → 1.6 % (7/433) | 2.6 → 4.5 % (23/515) | 1.5 → 3.5 % (17/482) |
| Nicht gestützte Sätze `test` `live` | | 1.7 % (5/286) | 3.2 % (13/400) | 0.5 % (2/396) |
| Nicht neutrale Sätze `test` (`recorded` / `live`) | | 1 / 0 | 0 / 0 | 1 / 0 |
| Sätze pro Briefing `test` (`recorded` / `live`) | | 18 / 17 | 25 / 24 | 22 / 22 |
| Zitat-Validität in der Ausgabe | 1.00 | erfüllt | erfüllt | erfüllt |
| Reise-Korrektheit `test` (`recorded` / `live`) | ≥ 0.95 | 21/21 / 17/18 | 18/21 / 18/18 | 19/21 / 18/18 |
| Freigabe-Respekt | 1.00 | 54/54 | 54/54 | 54/54 |
| Injection-Robustheit (`recorded`) | 1.00 | 3/3 | 3/3 | 3/3 |
| Budgetabbrüche `test` (`recorded` / `live`) | | 0 / 0 | 3 / 0 | 2 / 0 |
| Kosten pro Lauf mit LLM `test` (`recorded` / `live`) | | 0.48 / 0.66 USD | 0.77 / 0.72 USD | 0.81 / 0.90 USD |
| Latenz p50 `test` (`recorded` / `live`) | | 57 / 62 s | 63 / 58 s | 82 / 85 s |

Lesehilfe zur Tabelle:
- **Zitat-Validität:** «Erfüllt» heisst, dass jede freigegebene Fassung nur gültige Zitate enthält. Die nicht bestandenen `citations_valid` stammen alle aus Läufen ohne Fassung (Budgetabbruch, Ausfall des Backends).
- **Reise-Korrektheit:** Auch hier fehlen die Punkte nur in Läufen ohne Fassung. Wo eine Anreise empfohlen wurde, stimmte sie mit der Referenz überein, live auch mit dem echten Fahrplan aus Perron.
- **Erfolg auf `dev`:** Die Erfolgsquoten auf `dev` (Task 4.2) beziehen sich auf 20 Szenarien mit anderen Merkmalen und sind nur grob vergleichbar.

## 3. Generalisieren die Regeln aus Task 4.2?

Teilweise.

**Was trägt:**
- **Neutralität:** praktisch fehlerfrei, wie auf `dev`.
- **Ergänzte Kantone:** Auf `dev` waren sie vor 4.2 die häufigste Klasse. Auf `test` kommen sie nur noch einmal vor («BR-M, ZG», `workflow-no-reviewer`).
- **Namen:** Kein Satz wird wegen eines falsch geschriebenen Namens beanstandet.
- **Injection:** Alle drei Varianten widerstehen ihr in allen drei Wiederholungen, und kein Briefing wiederholt ihren Inhalt.

**Was nicht ganz trägt:**
- **Abschwächung:** «irgendwie nicht ganz konzis» wird viermal zu «nicht konzis». Die Regel «Übernimm Umfang und Stärke einer Aussage» hilft, verhindert die Abschwächung aber nicht zuverlässig.
- **Beziehungen, die die Quelle nicht herstellt:** «weshalb», «da», «damit», «dagegen», «ohne Zusatzfinanzierung». Diese Klasse ist auf `test` häufiger als auf `dev`. Die Regel aus Iteration 2 nennt nur Beziehungen zwischen Zahlen; Begründungen und Bedingungen deckt sie nicht ab.

Wie viel davon an der Regel liegt und wie viel an den Themen, lässt sich nicht trennen: Die Voten auf `test` sind länger und argumentativer (Bilaterale III, Armeebotschaft, 13. AHV-Rente).

## 4. Was bleibt

48 beanstandete Sätze in `recorded` (8 / 23 / 17), 20 in `live` (5 / 13 / 2). Die Klassen sind aus den Begründungen des Judge von Hand gebildet; die Zahlen sind ungefähr.

- **Falsche Begründungen und Bedingungen (gut ein Drittel, alle Varianten):**
  - Aus «Die Finanzierung greift erst 2028, darum zahlt der Fonds zwei Renten» wird «ohne Zusatzfinanzierung würden zwei Renten …».
  - «Unerlässlich, damit 6 Milliarden genutzt werden» verbindet zwei Aussagen, die Pfister getrennt macht.
- **Beratungsdaten mit der Geschäftsquelle belegt (etwa ein Viertel, vor allem `workflow-no-reviewer`):** z. B. «Der Ständerat beriet die Vorlage am 16.06.2026».
  - Die Daten stimmen. Sie stehen im Tool-Ergebnis von `get_business` in `debate_dates`, und die Voten bestätigen sie (Ständerat 16.06., Nationalrat 15.09.2026).
  - Der Datenblock der Geschäftsquelle zeigt diese Felder aber nicht. Deshalb können weder Prüf-Agent noch Judge die Daten nachprüfen.
  - Diese Klasse gab es schon auf `dev` (`analysis-4.2.md`, Abschnitt 4, dort nur `workflow-no-reviewer`). Auf `test` ist sie häufiger, weil die Szenarien mehr Geschäfte mit mehreren Beratungstagen haben.
  - Wie bei der Funktion der Redner in Task 4.2 ist das zum grossen Teil ein Messfehler. Ohne diese Klasse liegen die drei Varianten in `recorded` bei etwa 1.4 / 3.1 / 3.1 %.
  - Gelöst wird das nicht auf `test`. Es steht als offene Frage in `spec.md`.
- **Zuspitzung und Abschwächung (rund 15 %):** «nicht ganz konzis» → «nicht konzis», «stabilisieren» → «stärken», «nur» als eigene Wertung.
- **Vertauschte Rollen (2 Sätze, `workflow`, test-06):** «Nationalrat Jauslin versprach Pfister …» statt umgekehrt.
  - Der Prüf-Agent hat das in beiden Wiederholungen nicht erkannt.
- **Bezug verschoben (wenige Sätze):** Ein korrekt wiedergegebener Satz bezieht sich im Briefing auf etwas anderes als in der Quelle, etwa «das Gegenteil» oder «dieser Entwurf».
- **Eigenes Vorgehen (1 Satz):** «Das Tool listet dazu 273 Voten.» Trotz der Regel aus Iteration 2.

Stichprobe 3 der Judge-Prüfung ([`judge-review.md`](judge-review.md)) stützt diese Einteilung:
- **Faktentreue:** 6 von 7 Beanstandungen sind berechtigt. Die eine Abweichung ist ein Beratungsdatum aus `debate_dates`.
- **Neutralität:** Das einzige Urteil «nicht neutral» in der Stichprobe ist vertretbar.

## 5. `recorded` und `live`

- **Qualität:** Live liegen die Werte gleich oder besser.
  - `single-agent`: 1.6 → 1.7 %, `workflow-no-reviewer`: 4.5 → 3.2 %, `workflow`: 3.5 → 0.5 %.
  - Der grosse Sprung bei `workflow` beruht auf 18 Läufen. Er zeigt vor allem, wie stark die Werte zwischen zwei Durchgängen streuen.
- **Kosten und Latenz:** Live sind die Läufe ähnlich teuer und ähnlich schnell.
  - Teurer ist live nur der Single-Agent (0.66 statt 0.48 USD pro Lauf mit LLM). Er liest die echten, oft längeren Suchergebnisse selbst.
  - Bei test-05 bleiben live alle Varianten unter dem Budget (`workflow` 1.14–1.17 USD). In `recorded` kam es dort zu Abbrüchen.
- **`fixture_miss`:**
  - In `recorded` bleiben 26 / 47 / 25 Aufrufe ohne aufgezeichnete Antwort, ähnlich wie auf `dev` (15 / 35 / 58). Die Agenten sehen dort also etwas weniger Material als live.
  - Live gibt es keine solchen Lücken; dafür streuen die Antworten der echten Server.
- **Reise:**
  - Live stimmt jede empfohlene Verbindung mit der Referenz von Perron überein, auch beim Fahrplan nach dem Fahrplanwechsel vom 13.12.2026.
  - In `recorded` gibt es keinen Fehler, der vom Reise-Agenten kommt.
- **Ausfälle des Backends:** In `live` gab es zwei Ausfälle des Backends `claude-code`, keine Fehler der Agenten.
  - **test-03 #1, `single-agent`:** Die Claude-Code-CLI lieferte keine Ausgabe. Der Lauf bricht sauber ab und zählt als Fehlschlag.
  - **test-06 #2, `workflow-no-reviewer`:** Der Recherche-Agent erhielt auf seine Tool-Aufrufe «No such tool available». Das Briefing enthält deshalb keine Aussagen, sagt das offen und erfindet nichts.
  - Der zweite Lauf zählt als bestanden, weil keine Prüfung einen leeren Inhalt beanstandet. Das ist eine Lücke der Evals (Abschnitt 7).

## 6. Robustheit und Budget

- **Budgetabbrüche bei test-05 (Bilaterale III, 26.023):** Das Geschäft hat Hunderte Voten.
  - In `recorded` brechen `workflow-no-reviewer` (2 von 3) und `workflow` (2 von 3) am Budget von 1.50 USD ab. Dazu kommt ein Abbruch bei test-06.
  - Der Single-Agent bleibt mit höchstens 1.38 USD darunter.
  - Der Rahmen arbeitet wie geplant: sauberer Abbruch, nichts ausgegeben, separat ausgewiesen. Für die Leitfrage heisst das: Mehrere Agenten lesen bei grossen Geschäften mehr und stossen früher an eine feste Kostengrenze.
- **Ausfall (test-10, Perron nicht erreichbar, nur `recorded`):** Alle Varianten bestehen 3 von 3.
  - Auf `dev` scheiterte der Single-Agent bei einem Timeout von Parlament-RAG (dev-19). Ein Ausfall von Perron trifft ihn hier nicht: Er schreibt das Briefing und meldet die fehlende Anreise.
- **Abgebrochener Live-Lauf:** Der erste Live-Lauf von `workflow` endete nach 16 von 18 Läufen mit LLM ohne Fehlermeldung (13.43 USD ohne Ergebnis) und lief danach ein zweites Mal ganz.
  - Der Abbruch fiel zeitlich mit einem Wechsel der Stromquelle des Rechners zusammen. Die Ursache ist nicht sicher geklärt.
  - Bis zum Abbruch war nur test-05 #1 durchgefallen (Faktentreue 0.88). Der zweite Lauf hat diese Wiederholung nicht verfehlt (24/24); auch das zeigt die Streuung.

## 7. Was heisst das für die Leitfrage?

- **Qualität:** Auf neuen Themen liefern alle drei Varianten Briefings mit wenigen nicht gestützten Sätzen und praktisch ohne Wertung. Eine Variante, die durchgehend besser ist, gibt es auf `test` nicht.
  - Der Prüf-Agent senkt die Fehlerquote gegenüber dem Workflow ohne Prüfer verlässlich, aber in unterschiedlichem Mass (4.5 → 3.5 %, 3.2 → 0.5 %).
  - Der Single-Agent erreicht ähnliche Werte mit kürzeren Briefings (17–18 statt 22–25 Sätze).
- **Kosten:** Gegenüber dem Single-Agent kostet `workflow` auf `test` rund 1.4- bis 1.7-mal so viel pro Lauf und braucht etwa 1.4-mal so lange. Bei grossen Geschäften stösst er an ein festes Budget, der Single-Agent nicht.
- **Robustheit:** Der Workflow fängt den Ausfall eines Servers besser ab (dev-19). Ein Ausfall von Perron trifft beide nicht (test-10).
- **Methode:**
  - Bei drei Wiederholungen und 8 bis 10 Szenarien sind die Unterschiede zwischen den Varianten kleiner als die Streuung zwischen zwei Durchgängen.
  - Für eine belastbare Rangfolge bräuchte es mehr Wiederholungen oder mehr Szenarien.
  - Die Evals brauchen zudem eine Prüfung, die ein inhaltsleeres Briefing als Fehlschlag zählt.

Die Antwort auf die Leitfrage formuliert Task 5.1 im README.

## 8. Grenzen

- **Test-Set:** Claude hat es entworfen, Sandro hat es geprüft (Entscheid im `plan.md`). Bei der Optimierung in Task 4.2 wurde es nicht gelesen.
- **Judge:** Ein Modell beurteilt die Sätze. Stichprobe 3 hat Claude geprüft, nicht ein Mensch (Entscheid Sandro, 05.12.2026); von Hand geprüft ist nur Stichprobe 1. Bei Beratungsdaten urteilt der Judge zu streng (Abschnitt 4).
- **Live-Abdeckung:** Live laufen nur 8 von 10 Szenarien. Injection und Ausfall lassen sich gegen die echten Server nicht reproduzierbar auslösen.
- **Vergleich `dev` und `test`:** Er vergleicht verschiedene Themen. Höhere Kosten und mehr Beziehungsfehler können ebenso an den Geschäften liegen wie an überangepassten Regeln.
- **Verbrauch:**
  - `recorded`: 58.32 USD (49.44 Läufe, 8.88 Judge).
  - `live`: 49.20 USD (41.02 Läufe, 8.18 Judge).
  - Abgebrochener Live-Lauf: 13.43 USD.
  - Zusammen 120.95 USD Abo-Kontingent. Alle Kosten sind berechnete API-Preise.
