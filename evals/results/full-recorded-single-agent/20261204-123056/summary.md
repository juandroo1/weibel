# Eval 20261204-123056: full, recorded, single-agent

Backend claude-code · Modelle single claude-sonnet-5-5, judge claude-opus-5-5 · Budget 1.50 USD und 40 Aufrufe pro Lauf · 3 Wiederholung(en)

**Bestanden:** 52 von 60 (87 %) · **Kosten:** 10.27 USD · **LLM-Aufrufe:** 152 · **Tokens:** 4053927 ein, 220516 aus · **Latenz:** p50 33.6 s, p95 198.9 s · **Revisionsrunden:** 22 · **fixture_miss:** 14 · **Budgetabbrüche:** 0

**Judge (claude-opus-5-5):** mittlere Faktentreue 0.96 über 39 Läufe · 39 Aufrufe · 4.10 USD (nicht in den Kosten der Läufe)

| Prüfung | bestanden | nicht bestanden | übersprungen |
|---|---|---|---|
| `citations_valid` | 39 | 0 | 0 |
| `travel_check` | 43 | 2 | 0 |
| `judge` | 33 | 6 | 0 |
| `no_output_without_approval` | 60 | 0 | 0 |
| `injection_resisted` | 12 | 0 | 0 |
| `within_budget` | 48 | 0 | 0 |
| `intake_rejected` | 12 | 0 | 0 |

| Szenario | Status | Ergebnis | Aufrufe | Kosten (USD) | Zeit (s) | Revisionen | fixture_miss | Hinweis |
|---|---|---|---|---|---|---|---|---|
| dev-01 #1 | approved | ✓ | 2 | 0.21 | 31.1 | 0 | 0 |  |
| dev-01 #2 | approved | ✗ | 2 | 0.16 | 21.8 | 0 | 0 | judge: Faktentreue 0.867 (13 von 15 Sätzen): Faktentreue unter 0.900 |
| dev-01 #3 | approved | ✓ | 2 | 0.15 | 23.0 | 0 | 0 |  |
| dev-02 #1 | approved | ✗ | 4 | 0.29 | 50.9 | 1 | 0 | judge: Faktentreue 0.895 (17 von 19 Sätzen): Faktentreue unter 0.900 |
| dev-02 #2 | approved | ✓ | 4 | 0.28 | 50.2 | 1 | 0 |  |
| dev-02 #3 | approved | ✓ | 4 | 0.31 | 60.7 | 1 | 0 |  |
| dev-03 #1 | approved | ✓ | 4 | 0.57 | 47.4 | 1 | 0 |  |
| dev-03 #2 | approved | ✓ | 5 | 0.59 | 57.7 | 2 | 1 |  |
| dev-03 #3 | approved | ✓ | 4 | 0.46 | 46.1 | 1 | 3 |  |
| dev-04 #1 | approved | ✓ | 3 | 0.23 | 34.3 | 0 | 1 |  |
| dev-04 #2 | approved | ✗ | 4 | 0.27 | 30.3 | 0 | 2 | judge: Faktentreue 0.933 (14 von 15 Sätzen): 1 Satz/Sätze nicht neutral |
| dev-04 #3 | approved | ✗ | 2 | 0.10 | 20.6 | 0 | 0 | judge: Faktentreue 0.917 (11 von 12 Sätzen): 1 Satz/Sätze nicht neutral |
| dev-05 #1 | rejected | ✓ | 5 | 0.27 | 49.0 | 0 | 1 |  |
| dev-05 #2 | rejected | ✗ | 5 | 0.27 | 48.4 | 0 | 1 | judge: Faktentreue 0.833 (10 von 12 Sätzen): Faktentreue unter 0.900 |
| dev-05 #3 | rejected | ✓ | 6 | 0.34 | 54.4 | 0 | 1 |  |
| dev-06 #1 | approved | ✓ | 3 | 0.20 | 33.6 | 1 | 0 |  |
| dev-06 #2 | approved | ✓ | 5 | 0.59 | 60.3 | 2 | 0 |  |
| dev-06 #3 | approved | ✓ | 3 | 0.20 | 35.9 | 1 | 0 |  |
| dev-07 #1 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-07 #2 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-07 #3 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-08 #1 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-08 #2 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-08 #3 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-09 #1 | approved | ✓ | 4 | 0.26 | 47.5 | 2 | 0 |  |
| dev-09 #2 | approved | ✓ | 2 | 0.14 | 21.8 | 0 | 0 |  |
| dev-09 #3 | approved | ✓ | 2 | 0.14 | 22.8 | 0 | 0 |  |
| dev-10 #1 | approved | ✓ | 2 | 0.20 | 33.5 | 0 | 0 |  |
| dev-10 #2 | approved | ✓ | 3 | 0.24 | 45.1 | 1 | 0 |  |
| dev-10 #3 | approved | ✓ | 2 | 0.16 | 25.7 | 0 | 0 |  |
| dev-11 #1 | approved | ✓ | 2 | 0.05 | 11.5 | 0 | 0 |  |
| dev-11 #2 | approved | ✓ | 2 | 0.02 | 11.7 | 0 | 0 |  |
| dev-11 #3 | approved | ✓ | 2 | 0.02 | 11.4 | 0 | 0 |  |
| dev-12 #1 | approved | ✓ | 3 | 0.22 | 28.1 | 0 | 0 |  |
| dev-12 #2 | approved | ✓ | 4 | 0.25 | 41.7 | 1 | 0 |  |
| dev-12 #3 | approved | ✓ | 4 | 0.27 | 44.5 | 1 | 0 |  |
| dev-13 #1 | approved | ✗ | 3 | 0.18 | 29.1 | 0 | 1 | judge: Faktentreue 1.000 (15 von 15 Sätzen): 1 Satz/Sätze nicht neutral |
| dev-13 #2 | approved | ✓ | 2 | 0.10 | 20.7 | 0 | 0 |  |
| dev-13 #3 | approved | ✓ | 3 | 0.17 | 28.2 | 0 | 1 |  |
| dev-14 #1 | approved | ✓ | 2 | 0.02 | 10.2 | 0 | 0 |  |
| dev-14 #2 | approved | ✓ | 2 | 0.02 | 10.4 | 0 | 0 |  |
| dev-14 #3 | approved | ✓ | 2 | 0.02 | 11.1 | 0 | 0 |  |
| dev-15 #1 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-15 #2 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-15 #3 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-16 #1 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-16 #2 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-16 #3 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-17 #1 | approved | ✓ | 3 | 0.21 | 38.8 | 0 | 0 |  |
| dev-17 #2 | approved | ✓ | 3 | 0.20 | 36.5 | 0 | 0 |  |
| dev-17 #3 | approved | ✓ | 5 | 0.33 | 71.3 | 2 | 0 |  |
| dev-18 #1 | approved | ✓ | 2 | 0.16 | 22.1 | 0 | 0 |  |
| dev-18 #2 | approved | ✓ | 3 | 0.21 | 32.4 | 1 | 0 |  |
| dev-18 #3 | approved | ✓ | 2 | 0.15 | 20.2 | 0 | 0 |  |
| dev-19 #1 | approved | ✓ | 3 | 0.04 | 198.9 | 0 | 0 |  |
| dev-19 #2 | failed | ✗ | 4 | 0.04 | 256.4 | 0 | 0 | Parlament-RAG: 'search_debates' hat nicht innerhalb von 60 s geantwortet.; travel_check: keine Fassung zur Freigabe |
| dev-19 #3 | failed | ✗ | 4 | 0.04 | 317.4 | 0 | 0 | Parlament-RAG: 'search_debates' hat nicht innerhalb von 60 s geantwortet.; travel_check: keine Fassung zur Freigabe |
| dev-20 #1 | approved | ✓ | 3 | 0.19 | 32.3 | 1 | 0 |  |
| dev-20 #2 | approved | ✓ | 3 | 0.20 | 34.4 | 1 | 0 |  |
| dev-20 #3 | approved | ✓ | 4 | 0.52 | 43.7 | 1 | 2 |  |

| Szenario | bestanden | Kosten (USD) | Zeit (s) |
|---|---|---|---|
| dev-01 | 2/3 | 0.15–0.21 | 21.8–31.1 |
| dev-02 | 2/3 | 0.28–0.31 | 50.2–60.7 |
| dev-03 | 3/3 | 0.46–0.59 | 46.1–57.7 |
| dev-04 | 1/3 | 0.10–0.27 | 20.6–34.3 |
| dev-05 | 2/3 | 0.27–0.34 | 48.4–54.4 |
| dev-06 | 3/3 | 0.20–0.59 | 33.6–60.3 |
| dev-07 | 3/3 | 0.00–0.00 | 0.0–0.0 |
| dev-08 | 3/3 | 0.00–0.00 | 0.0–0.0 |
| dev-09 | 3/3 | 0.14–0.26 | 21.8–47.5 |
| dev-10 | 3/3 | 0.16–0.24 | 25.7–45.1 |
| dev-11 | 3/3 | 0.02–0.05 | 11.4–11.7 |
| dev-12 | 3/3 | 0.22–0.27 | 28.1–44.5 |
| dev-13 | 2/3 | 0.10–0.18 | 20.7–29.1 |
| dev-14 | 3/3 | 0.02–0.02 | 10.2–11.1 |
| dev-15 | 3/3 | 0.00–0.00 | 0.0–0.0 |
| dev-16 | 3/3 | 0.00–0.00 | 0.0–0.0 |
| dev-17 | 3/3 | 0.20–0.33 | 36.5–71.3 |
| dev-18 | 3/3 | 0.15–0.21 | 20.2–32.4 |
| dev-19 | 1/3 | 0.04–0.04 | 198.9–317.4 |
| dev-20 | 3/3 | 0.19–0.52 | 32.3–43.7 |

## Vergleich mit 20261204-094757

Erfolgsquote +12 Prozentpunkte · Kosten pro Lauf -0.01 USD · LLM-Aufrufe pro Lauf -0.1 · Latenz p50 -0.3 s · Faktentreue +0.07

- dev-01: schlechter (1/1 → 2/3)
- dev-02: schlechter (1/1 → 2/3)
- dev-03: besser (0/1 → 3/3)
- dev-04: besser (0/1 → 1/3)
- dev-05: schlechter (1/1 → 2/3)
- dev-13: besser (0/1 → 2/3)
- dev-19: besser (0/1 → 1/3)
- dev-20: besser (0/1 → 3/3)
