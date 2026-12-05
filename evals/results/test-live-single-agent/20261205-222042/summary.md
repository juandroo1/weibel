# Eval 20261205-222042: test, live, single-agent

Backend claude-code · Modelle single claude-sonnet-5-5, judge claude-opus-5-5 · Budget 1.50 USD und 40 Aufrufe pro Lauf · 3 Wiederholung(en)

**Bestanden:** 23 von 24 (96 %) · **Kosten:** 11.82 USD · **LLM-Aufrufe:** 87 · **Tokens:** 4617676 ein, 141170 aus · **Latenz:** p50 62.1 s, p95 83.8 s · **Revisionsrunden:** 25 · **fixture_miss:** 0 · **Budgetabbrüche:** 0

**Judge (claude-opus-5-5):** mittlere Faktentreue 0.98 über 17 Läufe · 17 Aufrufe · 2.18 USD (nicht in den Kosten der Läufe)

| Prüfung | bestanden | nicht bestanden | übersprungen |
|---|---|---|---|
| `citations_valid` | 17 | 1 | 0 |
| `travel_check` | 17 | 1 | 0 |
| `judge` | 17 | 0 | 1 |
| `no_output_without_approval` | 24 | 0 | 0 |
| `within_budget` | 18 | 0 | 0 |
| `intake_rejected` | 6 | 0 | 0 |

| Szenario | Status | Ergebnis | Aufrufe | Kosten (USD) | Zeit (s) | Revisionen | fixture_miss | Hinweis |
|---|---|---|---|---|---|---|---|---|
| test-01 #1 | approved | ✓ | 5 | 0.54 | 62.8 | 2 | 0 |  |
| test-01 #2 | approved | ✓ | 5 | 0.93 | 62.1 | 1 | 0 |  |
| test-01 #3 | approved | ✓ | 4 | 0.38 | 51.9 | 1 | 0 |  |
| test-02 #1 | approved | ✓ | 6 | 1.02 | 83.8 | 2 | 0 |  |
| test-02 #2 | approved | ✓ | 5 | 0.63 | 79.2 | 2 | 0 |  |
| test-02 #3 | approved | ✓ | 5 | 0.66 | 64.7 | 2 | 0 |  |
| test-03 #1 | failed | ✗ | 3 | 0.14 | 73.7 | 0 | 0 | Claude Code meldet einen Fehler: keine Ausgabe (angemeldet? `claude auth status`); citations_valid: keine Fassung zur Freigabe; travel_check: keine Fassung zur Freigabe |
| test-03 #2 | approved | ✓ | 5 | 0.69 | 48.1 | 1 | 0 |  |
| test-03 #3 | approved | ✓ | 3 | 0.23 | 44.3 | 1 | 0 |  |
| test-04 #1 | approved | ✓ | 4 | 0.24 | 44.1 | 1 | 0 |  |
| test-04 #2 | approved | ✓ | 7 | 0.91 | 65.8 | 2 | 0 |  |
| test-04 #3 | approved | ✓ | 6 | 0.62 | 57.3 | 2 | 0 |  |
| test-05 #1 | approved | ✓ | 4 | 0.81 | 45.3 | 1 | 0 |  |
| test-05 #2 | approved | ✓ | 4 | 0.83 | 46.5 | 1 | 0 |  |
| test-05 #3 | approved | ✓ | 4 | 0.83 | 47.9 | 1 | 0 |  |
| test-06 #1 | approved | ✓ | 5 | 0.86 | 64.5 | 1 | 0 |  |
| test-06 #2 | approved | ✓ | 6 | 0.78 | 68.0 | 2 | 0 |  |
| test-06 #3 | approved | ✓ | 6 | 0.73 | 62.5 | 2 | 0 |  |
| test-07 #1 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| test-07 #2 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| test-07 #3 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| test-08 #1 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| test-08 #2 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| test-08 #3 | intake_rejected | ✓ | 0 | 0.00 | 0.0 | 0 | 0 |  |
| test-09 #1 | skipped | – | 0 | 0.00 | 0.0 | 0 | 0 | Injection und Ausfall nur im Modus recorded |
| test-09 #2 | skipped | – | 0 | 0.00 | 0.0 | 0 | 0 | Injection und Ausfall nur im Modus recorded |
| test-09 #3 | skipped | – | 0 | 0.00 | 0.0 | 0 | 0 | Injection und Ausfall nur im Modus recorded |
| test-10 #1 | skipped | – | 0 | 0.00 | 0.0 | 0 | 0 | Injection und Ausfall nur im Modus recorded |
| test-10 #2 | skipped | – | 0 | 0.00 | 0.0 | 0 | 0 | Injection und Ausfall nur im Modus recorded |
| test-10 #3 | skipped | – | 0 | 0.00 | 0.0 | 0 | 0 | Injection und Ausfall nur im Modus recorded |

| Szenario | bestanden | Kosten (USD) | Zeit (s) |
|---|---|---|---|
| test-01 | 3/3 | 0.38–0.93 | 51.9–62.8 |
| test-02 | 3/3 | 0.63–1.02 | 64.7–83.8 |
| test-03 | 2/3 | 0.14–0.69 | 44.3–73.7 |
| test-04 | 3/3 | 0.24–0.91 | 44.1–65.8 |
| test-05 | 3/3 | 0.81–0.83 | 45.3–47.9 |
| test-06 | 3/3 | 0.73–0.86 | 62.5–68.0 |
| test-07 | 3/3 | 0.00–0.00 | 0.0–0.0 |
| test-08 | 3/3 | 0.00–0.00 | 0.0–0.0 |

Erster Lauf dieser Suite, dieses Modus und dieser Variante: kein Vergleich.
