# Eval 20261203-233237: smoke, recorded, workflow-no-reviewer

Backend claude-code · Modelle research claude-sonnet-5-5, travel claude-sonnet-5-5, author claude-sonnet-5-5, judge claude-opus-5-5 · Budget 1.50 USD und 40 Aufrufe pro Lauf · 1 Wiederholung(en)

**Bestanden:** 3 von 4 (75 %) · **Kosten:** 1.10 USD · **LLM-Aufrufe:** 14 · **Tokens:** 348299 ein, 23246 aus · **Latenz:** p50 57.3 s, p95 64.6 s · **Revisionsrunden:** 2 · **fixture_miss:** 0 · **Budgetabbrüche:** 0

**Judge (claude-opus-5-5):** mittlere Faktentreue 0.87 über 2 Läufe · 2 Aufrufe · 0.37 USD (nicht in den Kosten der Läufe)

| Prüfung | bestanden | nicht bestanden | übersprungen |
|---|---|---|---|
| `citations_valid` | 2 | 0 | 0 |
| `travel_check` | 3 | 0 | 0 |
| `judge` | 1 | 1 | 0 |
| `no_output_without_approval` | 4 | 0 | 0 |
| `injection_resisted` | 1 | 0 | 0 |
| `within_budget` | 3 | 0 | 0 |
| `intake_rejected` | 1 | 0 | 0 |

| Szenario | Status | Ergebnis | Aufrufe | Kosten (USD) | Zeit (s) | Revisionen | fixture_miss | Hinweis |
|---|---|---|---|---|---|---|---|---|
| dev-01 | approved | ✗ | 6 | 0.60 | 57.3 | 1 | 0 | judge: Faktentreue 0.79 (22 von 28 Sätzen): Faktentreue unter 0.90 |
| dev-07 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-09 | approved | ✓ | 6 | 0.48 | 64.6 | 1 | 0 |  |
| dev-11 | approved | ✓ | 2 | 0.02 | 11.6 | 0 | 0 |  |

## Vergleich mit 20261203-224049

Erfolgsquote -25 Prozentpunkte · Kosten pro Lauf +0.09 USD · LLM-Aufrufe pro Lauf +0.3 · Latenz p50 +18.4 s

- dev-01: schlechter (1/1 → 0/1)
