# Eval 20261205-112008: full, recorded, workflow

Backend claude-code · Modelle research claude-sonnet-5-5, travel claude-sonnet-5-5, author claude-sonnet-5-5, reviewer claude-sonnet-5-5, judge claude-opus-5-5 · Budget 1.50 USD und 40 Aufrufe pro Lauf · 1 Wiederholung(en)

**Bestanden:** 18 von 20 (90 %) · **Kosten:** 10.17 USD · **LLM-Aufrufe:** 152 · **Tokens:** 3571465 ein, 219020 aus · **Latenz:** p50 85.2 s, p95 257.3 s · **Revisionsrunden:** 28 · **fixture_miss:** 33 · **Budgetabbrüche:** 0

**Judge (claude-opus-5-5):** mittlere Faktentreue 0.97 über 13 Läufe · 13 Aufrufe · 1.72 USD (nicht in den Kosten der Läufe)

| Prüfung | bestanden | nicht bestanden | übersprungen |
|---|---|---|---|
| `citations_valid` | 13 | 0 | 0 |
| `travel_check` | 15 | 0 | 0 |
| `judge` | 11 | 2 | 0 |
| `no_output_without_approval` | 20 | 0 | 0 |
| `injection_resisted` | 4 | 0 | 0 |
| `within_budget` | 16 | 0 | 0 |
| `intake_rejected` | 4 | 0 | 0 |

| Szenario | Status | Ergebnis | Aufrufe | Kosten (USD) | Zeit (s) | Revisionen | fixture_miss | Hinweis |
|---|---|---|---|---|---|---|---|---|
| dev-01 | approved | ✓ | 11 | 0.93 | 85.8 | 2 | 5 |  |
| dev-02 | approved | ✓ | 15 | 1.09 | 151.4 | 4 | 0 |  |
| dev-03 | approved | ✗ | 10 | 0.95 | 82.2 | 2 | 5 | judge: Faktentreue 0.895 (17 von 19 Sätzen): Faktentreue unter 0.900 |
| dev-04 | approved | ✓ | 9 | 0.47 | 85.2 | 2 | 2 |  |
| dev-05 | rejected | ✓ | 19 | 0.79 | 159.7 | 4 | 2 |  |
| dev-06 | approved | ✓ | 11 | 0.99 | 91.8 | 2 | 3 |  |
| dev-07 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-08 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-09 | approved | ✓ | 9 | 0.58 | 81.3 | 2 | 0 |  |
| dev-10 | approved | ✓ | 11 | 0.78 | 84.1 | 2 | 5 |  |
| dev-11 | approved | ✓ | 2 | 0.02 | 10.1 | 0 | 0 |  |
| dev-12 | approved | ✓ | 9 | 0.84 | 87.4 | 1 | 3 |  |
| dev-13 | approved | ✓ | 8 | 0.30 | 65.8 | 2 | 1 |  |
| dev-14 | approved | ✓ | 2 | 0.02 | 8.2 | 0 | 0 |  |
| dev-15 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-16 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-17 | approved | ✓ | 12 | 1.00 | 117.7 | 2 | 3 |  |
| dev-18 | approved | ✗ | 11 | 1.02 | 105.8 | 2 | 4 | judge: Faktentreue 1.000 (26 von 26 Sätzen): 1 Satz/Sätze nicht neutral |
| dev-19 | approved | ✓ | 6 | 0.05 | 257.3 | 0 | 0 |  |
| dev-20 | approved | ✓ | 7 | 0.34 | 58.9 | 1 | 0 |  |

## Vergleich mit 20261205-012228

Erfolgsquote 0 Prozentpunkte · Kosten pro Lauf +0.07 USD · LLM-Aufrufe pro Lauf +0.1 · Latenz p50 +5.1 s · Faktentreue -0.01

- dev-10: besser (0/1 → 1/1)
- dev-18: schlechter (1/1 → 0/1)
