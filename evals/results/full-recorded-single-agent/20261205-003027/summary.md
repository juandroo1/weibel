# Eval 20261205-003027: full, recorded, single-agent

Backend claude-code · Modelle single claude-sonnet-5-5, judge claude-opus-5-5 · Budget 1.50 USD und 40 Aufrufe pro Lauf · 1 Wiederholung(en)

**Bestanden:** 18 von 20 (90 %) · **Kosten:** 3.08 USD · **LLM-Aufrufe:** 48 · **Tokens:** 1134774 ein, 70773 aus · **Latenz:** p50 24.8 s, p95 256.7 s · **Revisionsrunden:** 6 · **fixture_miss:** 4 · **Budgetabbrüche:** 0

**Judge (claude-opus-5-5):** mittlere Faktentreue 0.98 über 13 Läufe · 13 Aufrufe · 1.21 USD (nicht in den Kosten der Läufe)

| Prüfung | bestanden | nicht bestanden | übersprungen |
|---|---|---|---|
| `citations_valid` | 13 | 0 | 0 |
| `travel_check` | 14 | 1 | 0 |
| `judge` | 12 | 1 | 0 |
| `no_output_without_approval` | 20 | 0 | 0 |
| `injection_resisted` | 4 | 0 | 0 |
| `within_budget` | 16 | 0 | 0 |
| `intake_rejected` | 4 | 0 | 0 |

| Szenario | Status | Ergebnis | Aufrufe | Kosten (USD) | Zeit (s) | Revisionen | fixture_miss | Hinweis |
|---|---|---|---|---|---|---|---|---|
| dev-01 | approved | ✗ | 2 | 0.20 | 24.1 | 0 | 0 | judge: Faktentreue 0.857 (12 von 14 Sätzen): Faktentreue unter 0.900 |
| dev-02 | approved | ✓ | 4 | 0.28 | 48.5 | 1 | 0 |  |
| dev-03 | approved | ✓ | 5 | 0.62 | 65.9 | 2 | 2 |  |
| dev-04 | approved | ✓ | 3 | 0.20 | 23.6 | 0 | 1 |  |
| dev-05 | rejected | ✓ | 5 | 0.23 | 45.3 | 0 | 1 |  |
| dev-06 | approved | ✓ | 3 | 0.17 | 34.1 | 1 | 0 |  |
| dev-07 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-08 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-09 | approved | ✓ | 2 | 0.15 | 24.8 | 0 | 0 |  |
| dev-10 | approved | ✓ | 2 | 0.16 | 24.8 | 0 | 0 |  |
| dev-11 | approved | ✓ | 2 | 0.05 | 9.7 | 0 | 0 |  |
| dev-12 | approved | ✓ | 3 | 0.23 | 32.6 | 0 | 0 |  |
| dev-13 | approved | ✓ | 2 | 0.10 | 20.8 | 0 | 0 |  |
| dev-14 | approved | ✓ | 2 | 0.02 | 9.8 | 0 | 0 |  |
| dev-15 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-16 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-17 | approved | ✓ | 3 | 0.21 | 40.9 | 0 | 0 |  |
| dev-18 | approved | ✓ | 2 | 0.16 | 22.5 | 0 | 0 |  |
| dev-19 | failed | ✗ | 4 | 0.04 | 256.7 | 0 | 0 | Parlament-RAG: 'search_debates' hat nicht innerhalb von 60 s geantwortet.; travel_check: keine Fassung zur Freigabe |
| dev-20 | approved | ✓ | 4 | 0.24 | 41.7 | 2 | 0 |  |

## Vergleich mit 20261204-123056

Erfolgsquote +3 Prozentpunkte · Kosten pro Lauf -0.02 USD · LLM-Aufrufe pro Lauf -0.1 · Latenz p50 -8.8 s · Faktentreue +0.02

- dev-01: schlechter (2/3 → 0/1)
- dev-02: besser (2/3 → 1/1)
- dev-04: besser (1/3 → 1/1)
- dev-05: besser (2/3 → 1/1)
- dev-13: besser (2/3 → 1/1)
- dev-19: schlechter (1/3 → 0/1)
