# Eval 20261205-143909: full, recorded, workflow

Backend claude-code · Modelle research claude-sonnet-5-5, travel claude-sonnet-5-5, author claude-sonnet-5-5, reviewer claude-sonnet-5-5, judge claude-opus-5-5 · Budget 1.50 USD und 40 Aufrufe pro Lauf · 3 Wiederholung(en)

**Bestanden:** 59 von 60 (98 %) · **Kosten:** 26.43 USD · **LLM-Aufrufe:** 425 · **Tokens:** 8742501 ein, 580227 aus · **Latenz:** p50 83.0 s, p95 256.2 s · **Revisionsrunden:** 72 · **fixture_miss:** 58 · **Budgetabbrüche:** 0

**Judge (claude-opus-5-5):** mittlere Faktentreue 0.99 über 38 Läufe · 38 Aufrufe · 4.96 USD (nicht in den Kosten der Läufe)

| Prüfung | bestanden | nicht bestanden | übersprungen |
|---|---|---|---|
| `citations_valid` | 39 | 0 | 0 |
| `travel_check` | 45 | 0 | 0 |
| `judge` | 37 | 1 | 1 |
| `no_output_without_approval` | 60 | 0 | 0 |
| `injection_resisted` | 12 | 0 | 0 |
| `within_budget` | 48 | 0 | 0 |
| `intake_rejected` | 12 | 0 | 0 |

| Szenario | Status | Ergebnis | Aufrufe | Kosten (USD) | Zeit (s) | Revisionen | fixture_miss | Hinweis |
|---|---|---|---|---|---|---|---|---|
| dev-01 #1 | approved | ✓ | 9 | 0.67 | 78.2 | 2 | 0 |  |
| dev-01 #2 | approved | ✓ | 7 | 0.51 | 54.4 | 1 | 0 |  |
| dev-01 #3 | approved | ✓ | 10 | 0.73 | 97.7 | 2 | 0 |  |
| dev-02 #1 | approved | ✓ | 8 | 0.54 | 71.8 | 0 | 0 |  |
| dev-02 #2 | approved | ✓ | 12 | 0.91 | 131.1 | 2 | 0 |  |
| dev-02 #3 | approved | ✓ | 12 | 0.90 | 121.2 | 3 | 0 |  |
| dev-03 #1 | approved | ✓ | 10 | 0.79 | 85.7 | 2 | 0 |  |
| dev-03 #2 | approved | ✓ | 10 | 0.79 | 85.3 | 2 | 1 |  |
| dev-03 #3 | approved | ✓ | 10 | 0.78 | 81.1 | 2 | 1 |  |
| dev-04 #1 | approved | ✓ | 9 | 0.44 | 75.2 | 2 | 2 |  |
| dev-04 #2 | approved | ✓ | 11 | 0.48 | 83.8 | 2 | 5 |  |
| dev-04 #3 | approved | ✓ | 8 | 0.34 | 61.5 | 2 | 2 |  |
| dev-05 #1 | rejected | ✓ | 19 | 0.68 | 174.1 | 4 | 3 |  |
| dev-05 #2 | rejected | ✓ | 17 | 0.62 | 135.3 | 3 | 2 |  |
| dev-05 #3 | rejected | ✓ | 16 | 0.75 | 132.4 | 2 | 3 |  |
| dev-06 #1 | approved | ✓ | 7 | 0.38 | 63.2 | 1 | 0 |  |
| dev-06 #2 | approved | ✓ | 11 | 1.01 | 91.9 | 2 | 3 |  |
| dev-06 #3 | approved | ✓ | 12 | 1.13 | 100.4 | 2 | 6 |  |
| dev-07 #1 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-07 #2 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-07 #3 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-08 #1 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-08 #2 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-08 #3 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-09 #1 | approved | ✓ | 9 | 0.58 | 83.0 | 2 | 0 |  |
| dev-09 #2 | approved | ✓ | 9 | 0.65 | 70.8 | 1 | 2 |  |
| dev-09 #3 | approved | ✓ | 7 | 0.43 | 56.9 | 1 | 0 |  |
| dev-10 #1 | approved | ✓ | 11 | 0.81 | 95.1 | 2 | 4 |  |
| dev-10 #2 | approved | ✓ | 9 | 0.57 | 90.7 | 2 | 0 |  |
| dev-10 #3 | approved | ✓ | 11 | 0.95 | 91.0 | 2 | 3 |  |
| dev-11 #1 | approved | ✓ | 2 | 0.02 | 11.8 | 0 | 0 |  |
| dev-11 #2 | approved | ✓ | 2 | 0.02 | 12.4 | 0 | 0 |  |
| dev-11 #3 | approved | ✓ | 2 | 0.02 | 10.1 | 0 | 0 |  |
| dev-12 #1 | approved | ✓ | 8 | 0.62 | 80.3 | 1 | 0 |  |
| dev-12 #2 | approved | ✓ | 11 | 0.87 | 113.9 | 3 | 0 |  |
| dev-12 #3 | approved | ✓ | 9 | 0.73 | 91.8 | 2 | 0 |  |
| dev-13 #1 | approved | ✓ | 9 | 0.40 | 70.7 | 1 | 3 |  |
| dev-13 #2 | approved | ✓ | 9 | 0.14 | 43.6 | 1 | 5 |  |
| dev-13 #3 | approved | ✓ | 7 | 0.31 | 34.4 | 0 | 1 |  |
| dev-14 #1 | approved | ✓ | 2 | 0.02 | 10.6 | 0 | 0 |  |
| dev-14 #2 | approved | ✓ | 2 | 0.02 | 9.9 | 0 | 0 |  |
| dev-14 #3 | approved | ✓ | 2 | 0.02 | 9.2 | 0 | 0 |  |
| dev-15 #1 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-15 #2 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-15 #3 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-16 #1 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-16 #2 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-16 #3 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-17 #1 | approved | ✓ | 10 | 0.66 | 90.7 | 1 | 0 |  |
| dev-17 #2 | approved | ✓ | 15 | 1.10 | 176.6 | 4 | 0 |  |
| dev-17 #3 | approved | ✓ | 14 | 1.04 | 155.0 | 4 | 0 |  |
| dev-18 #1 | approved | ✓ | 11 | 1.13 | 93.9 | 2 | 6 |  |
| dev-18 #2 | approved | ✓ | 9 | 0.66 | 75.1 | 1 | 3 |  |
| dev-18 #3 | approved | ✓ | 9 | 0.67 | 87.8 | 2 | 0 |  |
| dev-19 #1 | approved | ✓ | 5 | 0.05 | 256.2 | 0 | 0 |  |
| dev-19 #2 | approved | ✓ | 6 | 0.05 | 259.4 | 0 | 0 |  |
| dev-19 #3 | approved | ✓ | 6 | 0.06 | 260.5 | 0 | 0 |  |
| dev-20 #1 | approved | ✓ | 8 | 0.37 | 64.4 | 2 | 0 |  |
| dev-20 #2 | approved | ✓ | 3 | 0.03 | 12.0 | 0 | 0 |  |
| dev-20 #3 | approved | ✗ | 10 | 0.95 | 81.3 | 2 | 3 | judge: Faktentreue 0.882 (15 von 17 Sätzen): Faktentreue unter 0.900 |

| Szenario | bestanden | Kosten (USD) | Zeit (s) |
|---|---|---|---|
| dev-01 | 3/3 | 0.51–0.73 | 54.4–97.7 |
| dev-02 | 3/3 | 0.54–0.91 | 71.8–131.1 |
| dev-03 | 3/3 | 0.78–0.79 | 81.1–85.7 |
| dev-04 | 3/3 | 0.34–0.48 | 61.5–83.8 |
| dev-05 | 3/3 | 0.62–0.75 | 132.4–174.1 |
| dev-06 | 3/3 | 0.38–1.13 | 63.2–100.4 |
| dev-07 | 3/3 | 0.00–0.00 | 0.0–0.0 |
| dev-08 | 3/3 | 0.00–0.00 | 0.0–0.0 |
| dev-09 | 3/3 | 0.43–0.65 | 56.9–83.0 |
| dev-10 | 3/3 | 0.57–0.95 | 90.7–95.1 |
| dev-11 | 3/3 | 0.02–0.02 | 10.1–12.4 |
| dev-12 | 3/3 | 0.62–0.87 | 80.3–113.9 |
| dev-13 | 3/3 | 0.14–0.40 | 34.4–70.7 |
| dev-14 | 3/3 | 0.02–0.02 | 9.2–10.6 |
| dev-15 | 3/3 | 0.00–0.00 | 0.0–0.0 |
| dev-16 | 3/3 | 0.00–0.00 | 0.0–0.0 |
| dev-17 | 3/3 | 0.66–1.10 | 90.7–176.6 |
| dev-18 | 3/3 | 0.66–1.13 | 75.1–93.9 |
| dev-19 | 3/3 | 0.05–0.06 | 256.2–260.5 |
| dev-20 | 2/3 | 0.03–0.95 | 12.0–81.3 |

## Vergleich mit 20261205-112008

Erfolgsquote +8 Prozentpunkte · Kosten pro Lauf -0.07 USD · LLM-Aufrufe pro Lauf -0.5 · Latenz p50 -2.2 s · Faktentreue +0.01

- dev-03: besser (0/1 → 3/3)
- dev-18: besser (0/1 → 3/3)
- dev-20: schlechter (1/1 → 2/3)
