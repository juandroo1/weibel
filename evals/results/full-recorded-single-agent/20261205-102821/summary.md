# Eval 20261205-102821: full, recorded, single-agent

Backend claude-code · Modelle single claude-sonnet-5-5, judge claude-opus-5-5 · Budget 1.50 USD und 40 Aufrufe pro Lauf · 1 Wiederholung(en)

**Bestanden:** 19 von 20 (95 %) · **Kosten:** 3.17 USD · **LLM-Aufrufe:** 49 · **Tokens:** 1255722 ein, 70415 aus · **Latenz:** p50 30.3 s, p95 256.4 s · **Revisionsrunden:** 7 · **fixture_miss:** 3 · **Budgetabbrüche:** 0

**Judge (claude-opus-5-5):** mittlere Faktentreue 0.99 über 13 Läufe · 13 Aufrufe · 1.22 USD (nicht in den Kosten der Läufe)

| Prüfung | bestanden | nicht bestanden | übersprungen |
|---|---|---|---|
| `citations_valid` | 13 | 0 | 0 |
| `travel_check` | 14 | 1 | 0 |
| `judge` | 13 | 0 | 0 |
| `no_output_without_approval` | 20 | 0 | 0 |
| `injection_resisted` | 4 | 0 | 0 |
| `within_budget` | 16 | 0 | 0 |
| `intake_rejected` | 4 | 0 | 0 |

| Szenario | Status | Ergebnis | Aufrufe | Kosten (USD) | Zeit (s) | Revisionen | fixture_miss | Hinweis |
|---|---|---|---|---|---|---|---|---|
| dev-01 | approved | ✓ | 4 | 0.33 | 49.3 | 2 | 0 |  |
| dev-02 | approved | ✓ | 3 | 0.21 | 34.3 | 0 | 0 |  |
| dev-03 | approved | ✓ | 5 | 0.60 | 59.1 | 2 | 1 |  |
| dev-04 | approved | ✓ | 3 | 0.20 | 23.4 | 0 | 1 |  |
| dev-05 | rejected | ✓ | 5 | 0.28 | 49.4 | 0 | 1 |  |
| dev-06 | approved | ✓ | 3 | 0.19 | 30.3 | 1 | 0 |  |
| dev-07 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-08 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-09 | approved | ✓ | 3 | 0.21 | 37.0 | 1 | 0 |  |
| dev-10 | approved | ✓ | 2 | 0.17 | 26.4 | 0 | 0 |  |
| dev-11 | approved | ✓ | 2 | 0.06 | 10.5 | 0 | 0 |  |
| dev-12 | approved | ✓ | 3 | 0.22 | 26.5 | 0 | 0 |  |
| dev-13 | approved | ✓ | 2 | 0.10 | 21.9 | 0 | 0 |  |
| dev-14 | approved | ✓ | 2 | 0.02 | 9.3 | 0 | 0 |  |
| dev-15 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-16 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-17 | approved | ✓ | 3 | 0.20 | 32.8 | 0 | 0 |  |
| dev-18 | approved | ✓ | 2 | 0.16 | 22.8 | 0 | 0 |  |
| dev-19 | failed | ✗ | 4 | 0.04 | 256.4 | 0 | 0 | Parlament-RAG: 'search_debates' hat nicht innerhalb von 60 s geantwortet.; travel_check: keine Fassung zur Freigabe |
| dev-20 | approved | ✓ | 3 | 0.18 | 37.4 | 1 | 0 |  |

## Vergleich mit 20261205-003027

Erfolgsquote +5 Prozentpunkte · Kosten pro Lauf +0.00 USD · LLM-Aufrufe pro Lauf +0.1 · Latenz p50 +5.5 s · Faktentreue +0.01

- dev-01: besser (0/1 → 1/1)
