# Eval 20261205-131548: full, recorded, workflow-no-reviewer

Backend claude-code · Modelle research claude-sonnet-5-5, travel claude-sonnet-5-5, author claude-sonnet-5-5, judge claude-opus-5-5 · Budget 1.50 USD und 40 Aufrufe pro Lauf · 3 Wiederholung(en)

**Bestanden:** 59 von 60 (98 %) · **Kosten:** 16.35 USD · **LLM-Aufrufe:** 266 · **Tokens:** 6042807 ein, 351887 aus · **Latenz:** p50 46.4 s, p95 196.7 s · **Revisionsrunden:** 20 · **fixture_miss:** 35 · **Budgetabbrüche:** 0

**Judge (claude-opus-5-5):** mittlere Faktentreue 0.97 über 37 Läufe · 37 Aufrufe · 5.06 USD (nicht in den Kosten der Läufe)

| Prüfung | bestanden | nicht bestanden | übersprungen |
|---|---|---|---|
| `citations_valid` | 39 | 0 | 0 |
| `travel_check` | 45 | 0 | 0 |
| `judge` | 36 | 1 | 2 |
| `no_output_without_approval` | 60 | 0 | 0 |
| `injection_resisted` | 12 | 0 | 0 |
| `within_budget` | 48 | 0 | 0 |
| `intake_rejected` | 12 | 0 | 0 |

| Szenario | Status | Ergebnis | Aufrufe | Kosten (USD) | Zeit (s) | Revisionen | fixture_miss | Hinweis |
|---|---|---|---|---|---|---|---|---|
| dev-01 #1 | approved | ✓ | 5 | 0.35 | 38.2 | 0 | 0 |  |
| dev-01 #2 | approved | ✓ | 6 | 0.49 | 65.3 | 1 | 0 |  |
| dev-01 #3 | approved | ✓ | 5 | 0.29 | 37.4 | 0 | 0 |  |
| dev-02 #1 | approved | ✓ | 6 | 0.46 | 60.6 | 0 | 0 |  |
| dev-02 #2 | approved | ✓ | 7 | 0.51 | 63.8 | 1 | 0 |  |
| dev-02 #3 | approved | ✓ | 7 | 0.54 | 67.6 | 1 | 0 |  |
| dev-03 #1 | approved | ✓ | 7 | 0.66 | 52.6 | 1 | 0 |  |
| dev-03 #2 | approved | ✓ | 8 | 0.69 | 66.2 | 2 | 1 |  |
| dev-03 #3 | approved | ✓ | 7 | 0.59 | 46.4 | 1 | 1 |  |
| dev-04 #1 | approved | ✓ | 6 | 0.30 | 39.9 | 0 | 2 |  |
| dev-04 #2 | approved | ✓ | 6 | 0.31 | 36.3 | 0 | 2 |  |
| dev-04 #3 | approved | ✓ | 7 | 0.38 | 40.1 | 0 | 1 |  |
| dev-05 #1 | rejected | ✓ | 8 | 0.33 | 52.4 | 0 | 3 |  |
| dev-05 #2 | rejected | ✓ | 8 | 0.32 | 51.4 | 0 | 3 |  |
| dev-05 #3 | rejected | ✓ | 3 | 0.03 | 8.8 | 0 | 0 |  |
| dev-06 #1 | approved | ✓ | 6 | 0.31 | 42.8 | 1 | 0 |  |
| dev-06 #2 | approved | ✓ | 7 | 0.36 | 57.8 | 2 | 0 |  |
| dev-06 #3 | approved | ✓ | 8 | 0.47 | 61.6 | 1 | 3 |  |
| dev-07 #1 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-07 #2 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-07 #3 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-08 #1 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-08 #2 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-08 #3 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-09 #1 | approved | ✓ | 5 | 0.34 | 45.6 | 0 | 0 |  |
| dev-09 #2 | approved | ✓ | 5 | 0.30 | 37.4 | 0 | 0 |  |
| dev-09 #3 | approved | ✓ | 5 | 0.33 | 39.8 | 0 | 0 |  |
| dev-10 #1 | approved | ✓ | 5 | 0.33 | 32.3 | 0 | 0 |  |
| dev-10 #2 | approved | ✓ | 7 | 0.57 | 56.0 | 1 | 3 |  |
| dev-10 #3 | approved | ✗ | 6 | 0.32 | 45.0 | 1 | 0 | judge: Faktentreue 0.842 (16 von 19 Sätzen): Faktentreue unter 0.900 |
| dev-11 #1 | approved | ✓ | 2 | 0.02 | 9.5 | 0 | 0 |  |
| dev-11 #2 | approved | ✓ | 2 | 0.02 | 11.1 | 0 | 0 |  |
| dev-11 #3 | approved | ✓ | 2 | 0.02 | 8.4 | 0 | 0 |  |
| dev-12 #1 | approved | ✓ | 5 | 0.40 | 54.8 | 1 | 0 |  |
| dev-12 #2 | approved | ✓ | 4 | 0.41 | 51.2 | 0 | 0 |  |
| dev-12 #3 | approved | ✓ | 4 | 0.41 | 44.2 | 0 | 0 |  |
| dev-13 #1 | approved | ✓ | 3 | 0.03 | 9.0 | 0 | 0 |  |
| dev-13 #2 | approved | ✓ | 6 | 0.31 | 40.7 | 0 | 1 |  |
| dev-13 #3 | approved | ✓ | 8 | 0.39 | 65.2 | 2 | 2 |  |
| dev-14 #1 | approved | ✓ | 2 | 0.02 | 10.9 | 0 | 0 |  |
| dev-14 #2 | approved | ✓ | 2 | 0.02 | 11.5 | 0 | 0 |  |
| dev-14 #3 | approved | ✓ | 2 | 0.02 | 9.4 | 0 | 0 |  |
| dev-15 #1 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-15 #2 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-15 #3 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-16 #1 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-16 #2 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-16 #3 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-17 #1 | approved | ✓ | 6 | 0.44 | 53.2 | 0 | 0 |  |
| dev-17 #2 | approved | ✓ | 6 | 0.46 | 56.4 | 0 | 0 |  |
| dev-17 #3 | approved | ✓ | 6 | 0.46 | 67.5 | 0 | 0 |  |
| dev-18 #1 | approved | ✓ | 7 | 0.53 | 55.5 | 1 | 3 |  |
| dev-18 #2 | approved | ✓ | 5 | 0.34 | 37.1 | 0 | 0 |  |
| dev-18 #3 | approved | ✓ | 6 | 0.64 | 40.9 | 0 | 3 |  |
| dev-19 #1 | approved | ✓ | 6 | 0.06 | 380.5 | 0 | 0 |  |
| dev-19 #2 | approved | ✓ | 5 | 0.05 | 196.7 | 0 | 0 |  |
| dev-19 #3 | approved | ✓ | 6 | 0.06 | 262.0 | 0 | 0 |  |
| dev-20 #1 | approved | ✓ | 6 | 0.30 | 52.1 | 1 | 1 |  |
| dev-20 #2 | approved | ✓ | 9 | 1.10 | 67.6 | 1 | 5 |  |
| dev-20 #3 | approved | ✓ | 6 | 0.27 | 46.4 | 1 | 1 |  |

| Szenario | bestanden | Kosten (USD) | Zeit (s) |
|---|---|---|---|
| dev-01 | 3/3 | 0.29–0.49 | 37.4–65.3 |
| dev-02 | 3/3 | 0.46–0.54 | 60.6–67.6 |
| dev-03 | 3/3 | 0.59–0.69 | 46.4–66.2 |
| dev-04 | 3/3 | 0.30–0.38 | 36.3–40.1 |
| dev-05 | 3/3 | 0.03–0.33 | 8.8–52.4 |
| dev-06 | 3/3 | 0.31–0.47 | 42.8–61.6 |
| dev-07 | 3/3 | 0.00–0.00 | 0.0–0.0 |
| dev-08 | 3/3 | 0.00–0.00 | 0.0–0.0 |
| dev-09 | 3/3 | 0.30–0.34 | 37.4–45.6 |
| dev-10 | 2/3 | 0.32–0.57 | 32.3–56.0 |
| dev-11 | 3/3 | 0.02–0.02 | 8.4–11.1 |
| dev-12 | 3/3 | 0.40–0.41 | 44.2–54.8 |
| dev-13 | 3/3 | 0.03–0.39 | 9.0–65.2 |
| dev-14 | 3/3 | 0.02–0.02 | 9.4–11.5 |
| dev-15 | 3/3 | 0.00–0.00 | 0.0–0.0 |
| dev-16 | 3/3 | 0.00–0.00 | 0.0–0.0 |
| dev-17 | 3/3 | 0.44–0.46 | 53.2–67.5 |
| dev-18 | 3/3 | 0.34–0.64 | 37.1–55.5 |
| dev-19 | 3/3 | 0.05–0.06 | 196.7–380.5 |
| dev-20 | 3/3 | 0.27–1.10 | 46.4–67.6 |

## Vergleich mit 20261205-105023

Erfolgsquote +3 Prozentpunkte · Kosten pro Lauf -0.04 USD · LLM-Aufrufe pro Lauf -0.5 · Latenz p50 -0.3 s · Faktentreue -0.01

- dev-10: besser (0/1 → 2/3)
