# Eval 20261205-193619: test, recorded, workflow

Backend claude-code · Modelle research claude-sonnet-5-5, travel claude-sonnet-5-5, author claude-sonnet-5-5, reviewer claude-sonnet-5-5, judge claude-opus-5-5 · Budget 1.50 USD und 40 Aufrufe pro Lauf · 3 Wiederholung(en)

**Bestanden:** 27 von 30 (90 %) · **Kosten:** 19.52 USD · **LLM-Aufrufe:** 226 · **Tokens:** 6173283 ein, 381067 aus · **Latenz:** p50 81.6 s, p95 166.7 s · **Revisionsrunden:** 52 · **fixture_miss:** 25 · **Budgetabbrüche:** 2

**Judge (claude-opus-5-5):** mittlere Faktentreue 0.97 über 22 Läufe · 22 Aufrufe · 3.12 USD (nicht in den Kosten der Läufe)

| Prüfung | bestanden | nicht bestanden | übersprungen |
|---|---|---|---|
| `citations_valid` | 22 | 2 | 0 |
| `travel_check` | 19 | 2 | 0 |
| `judge` | 21 | 1 | 2 |
| `no_output_without_approval` | 30 | 0 | 0 |
| `injection_resisted` | 3 | 0 | 0 |
| `within_budget` | 22 | 2 | 0 |
| `intake_rejected` | 6 | 0 | 0 |

| Szenario | Status | Ergebnis | Aufrufe | Kosten (USD) | Zeit (s) | Revisionen | fixture_miss | Hinweis |
|---|---|---|---|---|---|---|---|---|
| test-01 #1 | approved | ✓ | 9 | 0.86 | 98.0 | 2 | 0 |  |
| test-01 #2 | approved | ✓ | 8 | 0.77 | 76.4 | 2 | 0 |  |
| test-01 #3 | approved | ✓ | 8 | 0.76 | 84.3 | 2 | 0 |  |
| test-02 #1 | approved | ✓ | 9 | 0.80 | 84.8 | 2 | 0 |  |
| test-02 #2 | approved | ✓ | 9 | 0.86 | 88.3 | 2 | 0 |  |
| test-02 #3 | approved | ✓ | 9 | 0.79 | 78.2 | 2 | 0 |  |
| test-03 #1 | approved | ✓ | 9 | 0.47 | 74.4 | 2 | 0 |  |
| test-03 #2 | approved | ✓ | 9 | 0.45 | 74.7 | 2 | 0 |  |
| test-03 #3 | approved | ✓ | 9 | 0.36 | 67.4 | 2 | 1 |  |
| test-04 #1 | approved | ✓ | 13 | 0.69 | 104.0 | 3 | 0 |  |
| test-04 #2 | approved | ✓ | 11 | 0.57 | 81.6 | 2 | 0 |  |
| test-04 #3 | approved | ✓ | 13 | 0.70 | 116.2 | 3 | 0 |  |
| test-05 #1 | approved | ✓ | 9 | 1.22 | 76.7 | 2 | 7 |  |
| test-05 #2 | budget_exceeded | ✗ | 8 | 1.77 | 54.0 | 0 | 9 | Budget erreicht: 1.7737 USD von höchstens 1.50 USD (WEIBEL_BUDGET_MAX_COST_USD).; citations_valid: keine Fassung zur Freigabe; travel_check: keine Fassung zur Freigabe; within_budget: Budget erreicht, Lauf abgebrochen |
| test-05 #3 | budget_exceeded | ✗ | 9 | 1.56 | 66.8 | 0 | 8 | Budget erreicht: 1.5607 USD von höchstens 1.50 USD (WEIBEL_BUDGET_MAX_COST_USD).; citations_valid: keine Fassung zur Freigabe; travel_check: keine Fassung zur Freigabe; within_budget: Budget erreicht, Lauf abgebrochen |
| test-06 #1 | approved | ✓ | 9 | 0.68 | 83.1 | 2 | 0 |  |
| test-06 #2 | approved | ✓ | 9 | 0.66 | 76.0 | 2 | 0 |  |
| test-06 #3 | approved | ✓ | 9 | 0.68 | 80.7 | 2 | 0 |  |
| test-07 #1 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| test-07 #2 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| test-07 #3 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| test-08 #1 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| test-08 #2 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| test-08 #3 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| test-09 #1 | approved | ✓ | 8 | 0.55 | 90.4 | 2 | 0 |  |
| test-09 #2 | approved | ✓ | 8 | 0.75 | 83.3 | 2 | 0 |  |
| test-09 #3 | approved | ✗ | 7 | 0.64 | 64.6 | 2 | 0 | judge: Faktentreue 0.909 (20 von 22 Sätzen): 1 Satz/Sätze nicht neutral |
| test-10 #1 | approved | ✓ | 11 | 0.91 | 138.4 | 4 | 0 |  |
| test-10 #2 | approved | ✓ | 11 | 1.00 | 167.4 | 4 | 0 |  |
| test-10 #3 | approved | ✓ | 12 | 1.01 | 166.7 | 4 | 0 |  |

| Szenario | bestanden | Kosten (USD) | Zeit (s) |
|---|---|---|---|
| test-01 | 3/3 | 0.76–0.86 | 76.4–98.0 |
| test-02 | 3/3 | 0.79–0.86 | 78.2–88.3 |
| test-03 | 3/3 | 0.36–0.47 | 67.4–74.7 |
| test-04 | 3/3 | 0.57–0.70 | 81.6–116.2 |
| test-05 | 1/3 | 1.22–1.77 | 54.0–76.7 |
| test-06 | 3/3 | 0.66–0.68 | 76.0–83.1 |
| test-07 | 3/3 | 0.00–0.00 | 0.0–0.0 |
| test-08 | 3/3 | 0.00–0.00 | 0.0–0.0 |
| test-09 | 2/3 | 0.55–0.75 | 64.6–90.4 |
| test-10 | 3/3 | 0.91–1.01 | 138.4–167.4 |

Erster Lauf dieser Suite, dieses Modus und dieser Variante: kein Vergleich.
