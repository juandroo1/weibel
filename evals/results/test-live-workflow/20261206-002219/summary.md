# Eval 20261206-002219: test, live, workflow

Backend claude-code · Modelle research claude-sonnet-5-5, travel claude-sonnet-5-5, author claude-sonnet-5-5, reviewer claude-sonnet-5-5, judge claude-opus-5-5 · Budget 1.50 USD und 40 Aufrufe pro Lauf · 3 Wiederholung(en)

**Bestanden:** 24 von 24 (100 %) · **Kosten:** 16.23 USD · **LLM-Aufrufe:** 177 · **Tokens:** 5216668 ein, 264093 aus · **Latenz:** p50 84.7 s, p95 109.2 s · **Revisionsrunden:** 35 · **fixture_miss:** 0 · **Budgetabbrüche:** 0

**Judge (claude-opus-5-5):** mittlere Faktentreue 1.00 über 18 Läufe · 18 Aufrufe · 3.02 USD (nicht in den Kosten der Läufe)

| Prüfung | bestanden | nicht bestanden | übersprungen |
|---|---|---|---|
| `citations_valid` | 18 | 0 | 0 |
| `travel_check` | 18 | 0 | 0 |
| `judge` | 18 | 0 | 0 |
| `no_output_without_approval` | 24 | 0 | 0 |
| `within_budget` | 18 | 0 | 0 |
| `intake_rejected` | 6 | 0 | 0 |

| Szenario | Status | Ergebnis | Aufrufe | Kosten (USD) | Zeit (s) | Revisionen | fixture_miss | Hinweis |
|---|---|---|---|---|---|---|---|---|
| test-01 #1 | approved | ✓ | 8 | 0.81 | 79.2 | 2 | 0 |  |
| test-01 #2 | approved | ✓ | 8 | 0.77 | 94.6 | 2 | 0 |  |
| test-01 #3 | approved | ✓ | 8 | 0.57 | 79.4 | 2 | 0 |  |
| test-02 #1 | approved | ✓ | 7 | 0.64 | 67.4 | 2 | 0 |  |
| test-02 #2 | approved | ✓ | 9 | 1.20 | 91.7 | 2 | 0 |  |
| test-02 #3 | approved | ✓ | 9 | 0.78 | 99.8 | 2 | 0 |  |
| test-03 #1 | approved | ✓ | 11 | 0.96 | 80.7 | 2 | 0 |  |
| test-03 #2 | approved | ✓ | 10 | 0.74 | 70.1 | 2 | 0 |  |
| test-03 #3 | approved | ✓ | 10 | 0.65 | 70.8 | 2 | 0 |  |
| test-04 #1 | approved | ✓ | 12 | 0.76 | 98.0 | 2 | 0 |  |
| test-04 #2 | approved | ✓ | 13 | 0.89 | 90.0 | 2 | 0 |  |
| test-04 #3 | approved | ✓ | 10 | 0.59 | 67.7 | 1 | 0 |  |
| test-05 #1 | approved | ✓ | 10 | 1.15 | 84.3 | 2 | 0 |  |
| test-05 #2 | approved | ✓ | 10 | 1.17 | 93.0 | 2 | 0 |  |
| test-05 #3 | approved | ✓ | 9 | 1.14 | 84.7 | 2 | 0 |  |
| test-06 #1 | approved | ✓ | 11 | 1.14 | 92.8 | 2 | 0 |  |
| test-06 #2 | approved | ✓ | 11 | 1.13 | 109.2 | 2 | 0 |  |
| test-06 #3 | approved | ✓ | 11 | 1.13 | 101.8 | 2 | 0 |  |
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
| test-01 | 3/3 | 0.57–0.81 | 79.2–94.6 |
| test-02 | 3/3 | 0.64–1.20 | 67.4–99.8 |
| test-03 | 3/3 | 0.65–0.96 | 70.1–80.7 |
| test-04 | 3/3 | 0.59–0.89 | 67.7–98.0 |
| test-05 | 3/3 | 1.14–1.17 | 84.3–93.0 |
| test-06 | 3/3 | 1.13–1.14 | 92.8–109.2 |
| test-07 | 3/3 | 0.00–0.00 | 0.0–0.0 |
| test-08 | 3/3 | 0.00–0.00 | 0.0–0.0 |

Erster Lauf dieser Suite, dieses Modus und dieser Variante: kein Vergleich.
