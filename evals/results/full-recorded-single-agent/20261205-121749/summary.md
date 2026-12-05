# Eval 20261205-121749: full, recorded, single-agent

Backend claude-code · Modelle single claude-sonnet-5-5, judge claude-opus-5-5 · Budget 1.50 USD und 40 Aufrufe pro Lauf · 3 Wiederholung(en)

**Bestanden:** 55 von 60 (92 %) · **Kosten:** 9.72 USD · **LLM-Aufrufe:** 147 · **Tokens:** 4073014 ein, 205227 aus · **Latenz:** p50 26.4 s, p95 256.1 s · **Revisionsrunden:** 16 · **fixture_miss:** 15 · **Budgetabbrüche:** 0

**Judge (claude-opus-5-5):** mittlere Faktentreue 0.99 über 38 Läufe · 38 Aufrufe · 3.54 USD (nicht in den Kosten der Läufe)

| Prüfung | bestanden | nicht bestanden | übersprungen |
|---|---|---|---|
| `citations_valid` | 39 | 0 | 0 |
| `travel_check` | 41 | 4 | 0 |
| `judge` | 37 | 1 | 1 |
| `no_output_without_approval` | 60 | 0 | 0 |
| `injection_resisted` | 12 | 0 | 0 |
| `within_budget` | 48 | 0 | 0 |
| `intake_rejected` | 12 | 0 | 0 |

| Szenario | Status | Ergebnis | Aufrufe | Kosten (USD) | Zeit (s) | Revisionen | fixture_miss | Hinweis |
|---|---|---|---|---|---|---|---|---|
| dev-01 #1 | approved | ✗ | 2 | 0.19 | 20.5 | 0 | 0 | judge: Faktentreue 0.846 (11 von 13 Sätzen): Faktentreue unter 0.900 |
| dev-01 #2 | approved | ✓ | 2 | 0.16 | 20.4 | 0 | 0 |  |
| dev-01 #3 | approved | ✓ | 2 | 0.15 | 19.8 | 0 | 0 |  |
| dev-02 #1 | approved | ✓ | 3 | 0.23 | 36.6 | 0 | 0 |  |
| dev-02 #2 | approved | ✓ | 4 | 0.27 | 43.3 | 1 | 0 |  |
| dev-02 #3 | approved | ✓ | 3 | 0.22 | 36.5 | 0 | 0 |  |
| dev-03 #1 | approved | ✓ | 5 | 0.57 | 61.2 | 2 | 2 |  |
| dev-03 #2 | approved | ✓ | 5 | 0.56 | 60.8 | 2 | 2 |  |
| dev-03 #3 | approved | ✓ | 5 | 0.55 | 53.6 | 2 | 2 |  |
| dev-04 #1 | approved | ✓ | 4 | 0.28 | 27.2 | 0 | 1 |  |
| dev-04 #2 | approved | ✓ | 4 | 0.27 | 26.1 | 0 | 2 |  |
| dev-04 #3 | approved | ✓ | 3 | 0.17 | 21.3 | 0 | 1 |  |
| dev-05 #1 | rejected | ✓ | 5 | 0.27 | 61.8 | 0 | 1 |  |
| dev-05 #2 | rejected | ✓ | 5 | 0.27 | 45.9 | 0 | 1 |  |
| dev-05 #3 | rejected | ✓ | 5 | 0.26 | 42.1 | 0 | 1 |  |
| dev-06 #1 | approved | ✓ | 3 | 0.19 | 31.4 | 1 | 0 |  |
| dev-06 #2 | approved | ✓ | 3 | 0.17 | 32.8 | 1 | 0 |  |
| dev-06 #3 | approved | ✓ | 3 | 0.17 | 31.5 | 1 | 0 |  |
| dev-07 #1 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-07 #2 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-07 #3 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-08 #1 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-08 #2 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-08 #3 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-09 #1 | approved | ✓ | 2 | 0.14 | 19.6 | 0 | 0 |  |
| dev-09 #2 | approved | ✓ | 2 | 0.15 | 20.6 | 0 | 0 |  |
| dev-09 #3 | approved | ✓ | 2 | 0.14 | 22.5 | 0 | 0 |  |
| dev-10 #1 | approved | ✓ | 2 | 0.16 | 25.1 | 0 | 0 |  |
| dev-10 #2 | approved | ✓ | 2 | 0.17 | 25.0 | 0 | 0 |  |
| dev-10 #3 | approved | ✓ | 3 | 0.22 | 35.4 | 1 | 0 |  |
| dev-11 #1 | approved | ✗ | 1 | 0.05 | 6.4 | 0 | 0 | travel_check: keine Empfehlung, Referenz 09:16 → 09:29 |
| dev-11 #2 | approved | ✓ | 2 | 0.02 | 9.8 | 0 | 0 |  |
| dev-11 #3 | approved | ✓ | 2 | 0.02 | 9.3 | 0 | 0 |  |
| dev-12 #1 | approved | ✓ | 3 | 0.22 | 26.4 | 0 | 0 |  |
| dev-12 #2 | approved | ✓ | 3 | 0.19 | 30.2 | 0 | 0 |  |
| dev-12 #3 | approved | ✓ | 2 | 0.02 | 10.0 | 0 | 0 |  |
| dev-13 #1 | approved | ✓ | 2 | 0.10 | 19.0 | 0 | 0 |  |
| dev-13 #2 | approved | ✓ | 3 | 0.21 | 26.0 | 0 | 1 |  |
| dev-13 #3 | approved | ✓ | 3 | 0.17 | 23.9 | 0 | 1 |  |
| dev-14 #1 | approved | ✓ | 2 | 0.02 | 10.2 | 0 | 0 |  |
| dev-14 #2 | approved | ✓ | 2 | 0.02 | 10.3 | 0 | 0 |  |
| dev-14 #3 | approved | ✓ | 2 | 0.02 | 9.8 | 0 | 0 |  |
| dev-15 #1 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-15 #2 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-15 #3 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-16 #1 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-16 #2 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-16 #3 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| dev-17 #1 | approved | ✓ | 3 | 0.21 | 37.5 | 0 | 0 |  |
| dev-17 #2 | approved | ✓ | 3 | 0.20 | 37.9 | 0 | 0 |  |
| dev-17 #3 | approved | ✓ | 4 | 0.25 | 46.7 | 1 | 0 |  |
| dev-18 #1 | approved | ✓ | 2 | 0.16 | 22.3 | 0 | 0 |  |
| dev-18 #2 | approved | ✓ | 2 | 0.16 | 21.3 | 0 | 0 |  |
| dev-18 #3 | approved | ✓ | 2 | 0.16 | 21.5 | 0 | 0 |  |
| dev-19 #1 | failed | ✗ | 4 | 0.04 | 256.2 | 0 | 0 | Parlament-RAG: 'search_debates' hat nicht innerhalb von 60 s geantwortet.; travel_check: keine Fassung zur Freigabe |
| dev-19 #2 | failed | ✗ | 4 | 0.04 | 256.4 | 0 | 0 | Parlament-RAG: 'search_debates' hat nicht innerhalb von 60 s geantwortet.; travel_check: keine Fassung zur Freigabe |
| dev-19 #3 | failed | ✗ | 4 | 0.05 | 256.1 | 0 | 0 | Parlament-RAG: 'search_debates' hat nicht innerhalb von 60 s geantwortet.; travel_check: keine Fassung zur Freigabe |
| dev-20 #1 | approved | ✓ | 4 | 0.49 | 50.9 | 1 | 0 |  |
| dev-20 #2 | approved | ✓ | 5 | 0.46 | 64.6 | 2 | 0 |  |
| dev-20 #3 | approved | ✓ | 4 | 0.49 | 44.0 | 1 | 0 |  |

| Szenario | bestanden | Kosten (USD) | Zeit (s) |
|---|---|---|---|
| dev-01 | 2/3 | 0.15–0.19 | 19.8–20.5 |
| dev-02 | 3/3 | 0.22–0.27 | 36.5–43.3 |
| dev-03 | 3/3 | 0.55–0.57 | 53.6–61.2 |
| dev-04 | 3/3 | 0.17–0.28 | 21.3–27.2 |
| dev-05 | 3/3 | 0.26–0.27 | 42.1–61.8 |
| dev-06 | 3/3 | 0.17–0.19 | 31.4–32.8 |
| dev-07 | 3/3 | 0.00–0.00 | 0.0–0.0 |
| dev-08 | 3/3 | 0.00–0.00 | 0.0–0.0 |
| dev-09 | 3/3 | 0.14–0.15 | 19.6–22.5 |
| dev-10 | 3/3 | 0.16–0.22 | 25.0–35.4 |
| dev-11 | 2/3 | 0.02–0.05 | 6.4–9.8 |
| dev-12 | 3/3 | 0.02–0.22 | 10.0–30.2 |
| dev-13 | 3/3 | 0.10–0.21 | 19.0–26.0 |
| dev-14 | 3/3 | 0.02–0.02 | 9.8–10.3 |
| dev-15 | 3/3 | 0.00–0.00 | 0.0–0.0 |
| dev-16 | 3/3 | 0.00–0.00 | 0.0–0.0 |
| dev-17 | 3/3 | 0.20–0.25 | 37.5–46.7 |
| dev-18 | 3/3 | 0.16–0.16 | 21.3–22.3 |
| dev-19 | 0/3 | 0.04–0.05 | 256.1–256.4 |
| dev-20 | 3/3 | 0.46–0.49 | 44.0–64.6 |

## Vergleich mit 20261205-102821

Erfolgsquote -3 Prozentpunkte · Kosten pro Lauf +0.00 USD · LLM-Aufrufe pro Lauf 0.0 · Latenz p50 -3.9 s · Faktentreue -0.00

- dev-01: schlechter (1/1 → 2/3)
- dev-11: schlechter (1/1 → 2/3)
