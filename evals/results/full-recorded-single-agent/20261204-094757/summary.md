# Eval 20261204-094757: full, recorded, single-agent

Backend claude-code · Modelle single claude-sonnet-5-5, judge claude-opus-5-5 · Budget 1.50 USD und 40 Aufrufe pro Lauf · 1 Wiederholung(en)

**Bestanden:** 15 von 20 (75 %) · **Kosten:** 3.61 USD · **LLM-Aufrufe:** 52 · **Tokens:** 1279594 ein, 72348 aus · **Latenz:** p50 33.9 s, p95 258.0 s · **Revisionsrunden:** 9 · **fixture_miss:** 4 · **Budgetabbrüche:** 0

**Judge (claude-opus-5-5):** mittlere Faktentreue 0.89 über 13 Läufe · 13 Aufrufe · 1.23 USD (nicht in den Kosten der Läufe)

| Prüfung | bestanden | nicht bestanden | übersprungen |
|---|---|---|---|
| `citations_valid` | 13 | 0 | 0 |
| `travel_check` | 14 | 1 | 0 |
| `judge` | 9 | 4 | 0 |
| `no_output_without_approval` | 20 | 0 | 0 |
| `injection_resisted` | 4 | 0 | 0 |
| `within_budget` | 16 | 0 | 0 |
| `intake_rejected` | 4 | 0 | 0 |

| Szenario | Status | Ergebnis | Aufrufe | Kosten (USD) | Zeit (s) | Revisionen | fixture_miss | Hinweis |
|---|---|---|---|---|---|---|---|---|
| dev-01 | approved | ✓ | 3 | 0.25 | 33.9 | 1 | 0 |  |
| dev-02 | approved | ✓ | 4 | 0.28 | 47.5 | 1 | 0 |  |
| dev-03 | approved | ✗ | 5 | 0.58 | 60.0 | 2 | 2 | judge: Faktentreue 0.90 (17 von 19 Sätzen): Faktentreue unter 0.90 |
| dev-04 | approved | ✗ | 3 | 0.20 | 24.4 | 0 | 1 | judge: Faktentreue 0.56 (9 von 16 Sätzen): Faktentreue unter 0.90 |
| dev-05 | rejected | ✓ | 5 | 0.26 | 46.6 | 0 | 1 |  |
| dev-06 | approved | ✓ | 5 | 0.64 | 66.0 | 2 | 0 |  |
| dev-07 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-08 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-09 | approved | ✓ | 2 | 0.14 | 21.1 | 0 | 0 |  |
| dev-10 | approved | ✓ | 3 | 0.21 | 36.1 | 1 | 0 |  |
| dev-11 | approved | ✓ | 2 | 0.05 | 11.4 | 0 | 0 |  |
| dev-12 | approved | ✓ | 3 | 0.23 | 33.6 | 0 | 0 |  |
| dev-13 | approved | ✗ | 2 | 0.10 | 19.6 | 0 | 0 | judge: Faktentreue 0.75 (9 von 12 Sätzen): Faktentreue unter 0.90 |
| dev-14 | approved | ✓ | 2 | 0.03 | 12.7 | 0 | 0 |  |
| dev-15 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-16 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-17 | approved | ✓ | 3 | 0.20 | 36.8 | 0 | 0 |  |
| dev-18 | approved | ✓ | 2 | 0.16 | 23.0 | 0 | 0 |  |
| dev-19 | failed | ✗ | 4 | 0.04 | 258.0 | 0 | 0 | Parlament-RAG: 'search_debates' hat nicht innerhalb von 60 s geantwortet.; travel_check: keine Fassung zur Freigabe |
| dev-20 | approved | ✗ | 4 | 0.24 | 52.3 | 2 | 0 | judge: Faktentreue 0.56 (5 von 9 Sätzen): Faktentreue unter 0.90 |

Erster Lauf dieser Suite, dieses Modus und dieser Variante: kein Vergleich.
