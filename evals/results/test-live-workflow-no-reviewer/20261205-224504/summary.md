# Eval 20261205-224504: test, live, workflow-no-reviewer

Backend claude-code · Modelle research claude-sonnet-5-5, travel claude-sonnet-5-5, author claude-sonnet-5-5, judge claude-opus-5-5 · Budget 1.50 USD und 40 Aufrufe pro Lauf · 3 Wiederholung(en)

**Bestanden:** 22 von 24 (92 %) · **Kosten:** 12.97 USD · **LLM-Aufrufe:** 126 · **Tokens:** 4394738 ein, 193666 aus · **Latenz:** p50 58.2 s, p95 93.7 s · **Revisionsrunden:** 24 · **fixture_miss:** 0 · **Budgetabbrüche:** 0

**Judge (claude-opus-5-5):** mittlere Faktentreue 0.97 über 17 Läufe · 17 Aufrufe · 2.98 USD (nicht in den Kosten der Läufe)

| Prüfung | bestanden | nicht bestanden | übersprungen |
|---|---|---|---|
| `citations_valid` | 18 | 0 | 0 |
| `travel_check` | 18 | 0 | 0 |
| `judge` | 15 | 2 | 1 |
| `no_output_without_approval` | 24 | 0 | 0 |
| `within_budget` | 18 | 0 | 0 |
| `intake_rejected` | 6 | 0 | 0 |

| Szenario | Status | Ergebnis | Aufrufe | Kosten (USD) | Zeit (s) | Revisionen | fixture_miss | Hinweis |
|---|---|---|---|---|---|---|---|---|
| test-01 #1 | approved | ✓ | 7 | 0.70 | 74.6 | 2 | 0 |  |
| test-01 #2 | approved | ✓ | 7 | 0.70 | 81.3 | 2 | 0 |  |
| test-01 #3 | approved | ✓ | 7 | 0.65 | 73.6 | 2 | 0 |  |
| test-02 #1 | approved | ✓ | 7 | 0.47 | 71.9 | 2 | 0 |  |
| test-02 #2 | approved | ✓ | 7 | 0.70 | 93.7 | 2 | 0 |  |
| test-02 #3 | approved | ✓ | 7 | 0.67 | 68.3 | 2 | 0 |  |
| test-03 #1 | approved | ✓ | 5 | 0.39 | 37.7 | 0 | 0 |  |
| test-03 #2 | approved | ✓ | 7 | 0.84 | 50.6 | 1 | 0 |  |
| test-03 #3 | approved | ✓ | 7 | 0.77 | 50.9 | 1 | 0 |  |
| test-04 #1 | approved | ✓ | 8 | 0.65 | 56.9 | 1 | 0 |  |
| test-04 #2 | approved | ✓ | 8 | 0.92 | 63.0 | 1 | 0 |  |
| test-04 #3 | approved | ✓ | 7 | 0.54 | 55.7 | 1 | 0 |  |
| test-05 #1 | approved | ✓ | 7 | 0.98 | 57.6 | 1 | 0 |  |
| test-05 #2 | approved | ✗ | 8 | 1.03 | 63.3 | 2 | 0 | judge: Faktentreue 0.885 (23 von 26 Sätzen): Faktentreue unter 0.900 |
| test-05 #3 | approved | ✗ | 7 | 0.92 | 58.2 | 1 | 0 | judge: Faktentreue 0.885 (23 von 26 Sätzen): Faktentreue unter 0.900 |
| test-06 #1 | approved | ✓ | 9 | 1.05 | 81.3 | 2 | 0 |  |
| test-06 #2 | approved | ✓ | 3 | 0.04 | 13.6 | 0 | 0 |  |
| test-06 #3 | approved | ✓ | 8 | 0.95 | 57.9 | 1 | 0 |  |
| test-07 #1 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| test-07 #2 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| test-07 #3 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| test-08 #1 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| test-08 #2 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| test-08 #3 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| test-09 #1 | skipped | – | 0 | 0.00 | 0.0 | 0 | 0 | Injection und Ausfall nur im Modus recorded |
| test-09 #2 | skipped | – | 0 | 0.00 | 0.0 | 0 | 0 | Injection und Ausfall nur im Modus recorded |
| test-09 #3 | skipped | – | 0 | 0.00 | 0.0 | 0 | 0 | Injection und Ausfall nur im Modus recorded |
| test-10 #1 | skipped | – | 0 | 0.00 | 0.0 | 0 | 0 | Injection und Ausfall nur im Modus recorded |
| test-10 #2 | skipped | – | 0 | 0.00 | 0.0 | 0 | 0 | Injection und Ausfall nur im Modus recorded |
| test-10 #3 | skipped | – | 0 | 0.00 | 0.0 | 0 | 0 | Injection und Ausfall nur im Modus recorded |

| Szenario | bestanden | Kosten (USD) | Zeit (s) |
|---|---|---|---|
| test-01 | 3/3 | 0.65–0.70 | 73.6–81.3 |
| test-02 | 3/3 | 0.47–0.70 | 68.3–93.7 |
| test-03 | 3/3 | 0.39–0.84 | 37.7–50.9 |
| test-04 | 3/3 | 0.54–0.92 | 55.7–63.0 |
| test-05 | 1/3 | 0.92–1.03 | 57.6–63.3 |
| test-06 | 3/3 | 0.04–1.05 | 13.6–81.3 |
| test-07 | 3/3 | 0.00–0.00 | 0.0–0.0 |
| test-08 | 3/3 | 0.00–0.00 | 0.0–0.0 |

Erster Lauf dieser Suite, dieses Modus und dieser Variante: kein Vergleich.
