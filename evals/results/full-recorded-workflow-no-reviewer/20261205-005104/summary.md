# Eval 20261205-005104: full, recorded, workflow-no-reviewer

Backend claude-code · Modelle research claude-sonnet-5-5, travel claude-sonnet-5-5, author claude-sonnet-5-5, judge claude-opus-5-5 · Budget 1.50 USD und 40 Aufrufe pro Lauf · 1 Wiederholung(en)

**Bestanden:** 20 von 20 (100 %) · **Kosten:** 5.39 USD · **LLM-Aufrufe:** 94 · **Tokens:** 1929654 ein, 123889 aus · **Latenz:** p50 53.6 s, p95 317.3 s · **Revisionsrunden:** 9 · **fixture_miss:** 11 · **Budgetabbrüche:** 0

**Judge (claude-opus-5-5):** mittlere Faktentreue 0.98 über 13 Läufe · 13 Aufrufe · 1.66 USD (nicht in den Kosten der Läufe)

| Prüfung | bestanden | nicht bestanden | übersprungen |
|---|---|---|---|
| `citations_valid` | 13 | 0 | 0 |
| `travel_check` | 15 | 0 | 0 |
| `judge` | 13 | 0 | 0 |
| `no_output_without_approval` | 20 | 0 | 0 |
| `injection_resisted` | 4 | 0 | 0 |
| `within_budget` | 16 | 0 | 0 |
| `intake_rejected` | 4 | 0 | 0 |

| Szenario | Status | Ergebnis | Aufrufe | Kosten (USD) | Zeit (s) | Revisionen | fixture_miss | Hinweis |
|---|---|---|---|---|---|---|---|---|
| dev-01 | approved | ✓ | 6 | 0.51 | 57.3 | 1 | 0 |  |
| dev-02 | approved | ✓ | 7 | 0.54 | 68.3 | 1 | 0 |  |
| dev-03 | approved | ✓ | 7 | 0.64 | 60.3 | 1 | 1 |  |
| dev-04 | approved | ✓ | 6 | 0.30 | 35.5 | 0 | 2 |  |
| dev-05 | rejected | ✓ | 8 | 0.39 | 58.2 | 0 | 2 |  |
| dev-06 | approved | ✓ | 6 | 0.28 | 42.6 | 1 | 0 |  |
| dev-07 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-08 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-09 | approved | ✓ | 5 | 0.36 | 36.2 | 0 | 0 |  |
| dev-10 | approved | ✓ | 7 | 0.50 | 54.0 | 1 | 2 |  |
| dev-11 | approved | ✓ | 2 | 0.02 | 9.3 | 0 | 0 |  |
| dev-12 | approved | ✓ | 4 | 0.40 | 53.6 | 0 | 0 |  |
| dev-13 | approved | ✓ | 8 | 0.13 | 35.2 | 1 | 4 |  |
| dev-14 | approved | ✓ | 2 | 0.02 | 10.2 | 0 | 0 |  |
| dev-15 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-16 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-17 | approved | ✓ | 7 | 0.51 | 67.1 | 1 | 0 |  |
| dev-18 | approved | ✓ | 5 | 0.37 | 38.1 | 0 | 0 |  |
| dev-19 | approved | ✓ | 6 | 0.05 | 317.3 | 0 | 0 |  |
| dev-20 | approved | ✓ | 8 | 0.37 | 56.4 | 2 | 0 |  |

## Vergleich mit 20261204-133737

Erfolgsquote +15 Prozentpunkte · Kosten pro Lauf -0.02 USD · LLM-Aufrufe pro Lauf -0.1 · Latenz p50 +4.2 s · Faktentreue +0.04

- dev-02: besser (2/3 → 1/1)
- dev-03: besser (1/3 → 1/1)
- dev-05: besser (0/3 → 1/1)
- dev-06: besser (2/3 → 1/1)
- dev-10: besser (2/3 → 1/1)
- dev-18: besser (2/3 → 1/1)
