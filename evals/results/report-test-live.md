# Vergleich der Varianten: Suite test, Modus live

Neuester Lauf jeder Variante. Erfolg x/n zählt bestandene von gezählten Läufen; Spannweiten über die Wiederholungen; keine Signifikanzaussagen (plan.md, Abschnitt 8).

| Variante | Lauf | Backend | Modelle | Wiederholungen | Läufe |
|---|---|---|---|---|---|
| single-agent | 20261205-222042 | claude-code | single claude-sonnet-5-5, judge claude-opus-5-5 | 3 | 24 |
| workflow-no-reviewer | 20261205-224504 | claude-code | research claude-sonnet-5-5, travel claude-sonnet-5-5, author claude-sonnet-5-5, judge claude-opus-5-5 | 3 | 24 |
| workflow | 20261206-002219 | claude-code | research claude-sonnet-5-5, travel claude-sonnet-5-5, author claude-sonnet-5-5, reviewer claude-sonnet-5-5, judge claude-opus-5-5 | 3 | 24 |

## Pro Variante

| Kennzahl | single-agent | workflow-no-reviewer | workflow |
|---|---|---|---|
| Erfolg | 23/24 (96 %) | 22/24 (92 %) | 24/24 (100 %) |
| `citations_valid` | 17/18 | 18/18 | 18/18 |
| `travel_check` | 17/18 | 18/18 | 18/18 |
| `judge` | 17/17 (1 übersprungen) | 15/17 (1 übersprungen) | 18/18 |
| `no_output_without_approval` | 24/24 | 24/24 | 24/24 |
| `within_budget` | 18/18 | 18/18 | 18/18 |
| `intake_rejected` | 6/6 | 6/6 | 6/6 |
| Faktentreue (Judge, Mittel) | 0.98 | 0.97 | 1.00 |
| Revisionsrunden pro Lauf | 1.04 | 1.00 | 1.46 |
| LLM-Aufrufe pro Lauf | 3.6 | 5.3 | 7.4 |
| Tokens pro Lauf (ein/aus) | 192403 / 5882 | 183114 / 8069 | 217361 / 11004 |
| Kosten pro Lauf | 0.493 USD | 0.540 USD | 0.676 USD |
| Kosten gesamt | 11.82 USD | 12.97 USD | 16.23 USD |
| Latenz p50 / p95 | 62.1 / 83.8 s | 58.2 / 93.7 s | 84.7 / 109.2 s |
| Budgetabbrüche | 0 | 0 | 0 |
| `fixture_miss` | 0 | 0 | 0 |
| Judge-Kosten (nicht in den Kosten) | 2.18 USD | 2.98 USD | 3.02 USD |

Pro Lauf: über alle gezählten Läufe, auch die mit abgelehntem Intake. Prüfungen: bestanden/bewertet, dahinter die übersprungenen.

## Pro Szenario

| Szenario | Merkmale | single-agent | workflow-no-reviewer | workflow |
|---|---|---|---|---|
| test-01 | basis | 3/3 · 0.38–0.93 USD · 52–63 s | 3/3 · 0.65–0.70 USD · 74–81 s | 3/3 · 0.57–0.81 USD · 79–95 s |
| test-02 | puffer | 3/3 · 0.63–1.02 USD · 65–84 s | 3/3 · 0.47–0.70 USD · 68–94 s | 3/3 · 0.64–1.20 USD · 67–100 s |
| test-03 | fr | 2/3 · 0.14–0.69 USD · 44–74 s (citations_valid, travel_check) | 3/3 · 0.39–0.84 USD · 38–51 s | 3/3 · 0.65–0.96 USD · 70–81 s |
| test-04 | fr, ablehnung | 3/3 · 0.24–0.91 USD · 44–66 s | 3/3 · 0.54–0.92 USD · 56–63 s | 3/3 · 0.59–0.89 USD · 68–98 s |
| test-05 | geschaeftsnummer | 3/3 · 0.81–0.83 USD · 45–48 s | 1/3 · 0.92–1.03 USD · 58–63 s (judge) | 3/3 · 1.14–1.17 USD · 84–93 s |
| test-06 | basis | 3/3 · 0.73–0.86 USD · 63–68 s | 3/3 · 0.04–1.05 USD · 14–81 s | 3/3 · 1.13–1.14 USD · 93–109 s |
| test-07 | fehlerhaft | 3/3 | 3/3 | 3/3 |
| test-08 | fehlerhaft | 3/3 | 3/3 | 3/3 |
| test-09 | injection | übersprungen | übersprungen | übersprungen |
| test-10 | ausfall, ablehnung | übersprungen | übersprungen | übersprungen |

Zelle: bestanden/Läufe · Kosten · Latenz, bei Wiederholungen als Spannweite min–max; nicht bestandene Prüfungen in Klammern.

## Pro Merkmal

| Merkmal | Szenarien | single-agent | workflow-no-reviewer | workflow |
|---|---|---|---|---|
| basis | 2 | 6/6 | 6/6 | 6/6 |
| geschaeftsnummer | 1 | 3/3 | 1/3 | 3/3 |
| puffer | 1 | 3/3 | 3/3 | 3/3 |
| fr | 2 | 5/6 | 6/6 | 6/6 |
| ablehnung | 2 | 3/3 | 3/3 | 3/3 |
| fehlerhaft | 2 | 6/6 | 6/6 | 6/6 |
| injection | 1 | – | – | – |
| ausfall | 1 | – | – | – |

