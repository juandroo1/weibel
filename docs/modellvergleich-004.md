# Modellvergleich für die Modellwahl (Spec 004, Task 0.1)

Stand: 17.12.2026. Grundlage für die Texte zur Modellwahl im Konto (AK-4.2) und für den Entscheid, welche Modelle wählbar sind.

## Vorgehen

- Smoke-Suite (4 Szenarien: Basis, fehlerhafte Angaben, Injection, Ausfall), Modus `recorded` gegen die Mock-Server, Variante `workflow`, je ein Durchgang.
- Dasselbe Modell für alle vier Rollen (Recherche, Reise, Autor, Prüfung), über das Claude-Abo (`claude-code`). Judge in allen drei Durchgängen Opus 5.5.
- Budget pro Briefing 3.00 USD nur für diese Durchgänge, damit Opus nicht am Standard von 1.50 USD abbricht.
- Reihenfolge Haiku, Opus, Sonnet: Der neueste Lauf der Variante `workflow` bleibt so der Standard Sonnet.

## Ergebnis

| | Haiku 5.5 | Sonnet 5.5 (Standard) | Opus 5.5 |
|---|---|---|---|
| Modell-ID | `claude-haiku-5-5` | `claude-sonnet-5-5` | `claude-opus-5-5` |
| Bestanden | 4 von 4 | 4 von 4 | 4 von 4 |
| Quellen gültig, Reise, Freigabe, Injection, Budget | alle bestanden | alle bestanden | alle bestanden |
| Faktentreue laut Judge (Mittel der 2 Briefings) | 0.97 (0.93 / 1.00) | 0.98 (1.00 / 0.96) | 1.00 (1.00 / 1.00)¹ |
| Kosten pro Briefing (dev-01 / dev-09) | 0.04 / 0.03 USD | 0.86 / 0.55 USD | 1.88 / 2.37 USD |
| Kosten der Suite ohne Judge | 0.07 USD | 1.43 USD | 4.29 USD |
| LLM-Aufrufe der Suite | 17 | 19 | 25 |
| Überarbeitungsrunden der Suite | 2 | 2 | 4 |
| Latenz p50 | 87 s | 72 s | 149 s |
| Länge der Briefings (dev-01 / dev-09) | 1091 / 1227 Wörter | 809 / 870 Wörter | 1044 / 1094 Wörter |
| `fixture_miss` | 7 | 3 | 9 |
| Ergebnisse | [results.json](../evals/results/smoke-recorded-workflow/20261217-144453/results.json) | [results.json](../evals/results/smoke-recorded-workflow/20261217-145416/results.json) | [results.json](../evals/results/smoke-recorded-workflow/20261217-145058/results.json) |

¹ Der Judge ist selbst Opus 5.5 und bewertet hier Briefings seines eigenen Modells; der Wert ist darum mit Vorsicht zu lesen (Entscheid Sandro, Spec 001: nur Warnung).

Zum Vergleich der Sonnet-Lauf vom 07.12.2026 (Spec 002): 4 von 4, Faktentreue 0.98, 1.37 USD, p50 78 s ([results.json](../evals/results/smoke-recorded-workflow/20261207-194946/results.json)).

## Einordnung

- **Alle drei Modelle bestehen alle Prüfungen.** Die deterministischen Prüfungen (Quellen, Reise, Freigabe, Injection, Budget) hängen nicht vom Judge ab. Haiku taugt also grundsätzlich für Weibel.
- **Kosten:** Haiku kostet etwa ein Zwanzigstel von Sonnet, Opus etwa das Dreifache (mehr Überarbeitungsrunden und Aufrufe als nach den Preisen allein zu erwarten).
- **Opus braucht ein höheres Kostenlimit.** Beide vollen Briefings kosteten mehr als 1.50 USD; mit dem Standardlimit des Servers wären sie abgebrochen.
- **Haiku ist nicht schneller.** Es schreibt längere Briefings und braucht mehr Werkzeugaufrufe; über das Abo war es im Median langsamer als Sonnet.
- **Haiku und Opus fragen öfter anders als aufgezeichnet.** Die Fixtures stammen aus Läufen mit Sonnet; Abfragen, die nicht aufgezeichnet sind, ergeben ein leeres Ergebnis (`fixture_miss`). Das benachteiligt Haiku und Opus leicht und erklärt einen Teil der zusätzlichen Aufrufe.
- **Kleine Stichprobe:** ein Durchgang, zwei Briefings mit Judge pro Modell. Die Unterschiede in der Faktentreue sind klein und nicht belastbar.
- **Echte Briefings** gegen Parlament-RAG und Perron kosteten mit Sonnet 0.66 bis 1.03 USD (Spec 002 und 003, mit einer Ablehnung); die Zahlen oben sind dafür eine gute Grössenordnung.

## Texte zur Modellwahl (AK-4.2)

Entschieden von Sandro am 18.12.2026: Alle drei Modelle bleiben wählbar, mit diesen Texten. Opus 5.5 verlangt ein Kostenlimit von mindestens 3 USD (Entscheidungsprotokoll in `specs/004-konten/plan.md`).

- **Haiku 5.5:** «Sehr günstig, etwa 0.05 USD pro Briefing. Belegt etwas weniger genau als Sonnet und ist nicht schneller. Gut für einen ersten Überblick.»
- **Sonnet 5.5 (Standard):** «Etwa 0.70 USD pro Briefing, genau belegt und am schnellsten.» (Das Abzeichen «Empfohlen» steht daneben.)
- **Opus 5.5:** «Am gründlichsten, aber teuer und langsam: etwa 2 USD pro Briefing und doppelt so lange wie Sonnet. Braucht ein Kostenlimit von mindestens 3 USD.»

## Kosten dieses Vergleichs

5.79 USD für die Briefings und 0.94 USD für den Judge, zusammen 6.73 USD Abo-Kontingent (geschätzt waren 5.15 USD; Opus kostete mehr als nach den Preisen erwartet).
