using Weibel.Agents.Author;
using Weibel.Agents.Research;
using Weibel.Agents.Travel;
using Weibel.Core.Requests;
using Weibel.Core.Sources;
using Weibel.Workflow.Output;

namespace Weibel.Workflow.Tests.Output;

/// <summary>Deterministic rendering of the briefing (AK-4.1, AK-4.2, AK-4.4, AK-4.5).</summary>
public class BriefingMarkdownTests
{
    private static readonly SourceId Speech = new("transcript:333119", "de");
    private static readonly SourceId Business = new("business:20230055", "de");

    private static readonly BriefingRequest Request = new(
        new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.FromHours(1)), "Muri bei Bern", "Bern", "Ausbau Bahninfrastruktur", null, BriefingLanguage.De, 30, 10);

    private static readonly Coverage Corpus = new(new DateOnly(2019, 12, 2), new DateOnly(2026, 10, 2), false);

    private static DateTimeOffset At(int hour, int minute) => new(2026, 12, 8, hour, minute, 0, TimeSpan.FromHours(1));

    private static SourceRegistry Sources()
    {
        var sources = new SourceRegistry();
        sources.Add(new RetrievedSource(Speech, "transcript", "23.055 Stand\nder Bahn", "Roth David", "S", "NR", new DateOnly(2024, 2, 26), ["23.055"], "https://parlament.ch/r", ["Text"]));
        sources.Add(new RetrievedSource(Business, "business", "Ausbauschritt 2023\nder Bahninfrastruktur", null, null, null, new DateOnly(2023, 8, 16), ["23.055"], "https://parlament.ch/b", ["Text"]));
        return sources;
    }

    private static BriefingSentence Sentence(string text, params int[] citations) => new(text, [], citations, []);

    private static Briefing Briefing(Coverage? coverage = null, params string[] gaps) => new(
        [
            new BriefingSectionText(BriefingSection.About, [new BriefingParagraph([Sentence("Der Bund will die Bahn ausbauen.", 1, 2), Sentence("Ein Votum lautete «ein stolzes Eisenbahnland»", 1)])]),
            new BriefingSectionText(BriefingSection.Status, []),
            new BriefingSectionText(BriefingSection.Positions, [new BriefingParagraph([Sentence("Roth sprach zuerst!", 1)]), new BriefingParagraph([Sentence("Danach folgte die Debatte?", 2)])]),
            new BriefingSectionText(BriefingSection.OpenPoints, []),
        ],
        [new Citation(1, Speech), new Citation(2, Business)],
        gaps,
        coverage ?? Corpus,
        20,
        []);

    private static TravelConnection Tram(int hour, int minute) => new(
        At(hour, minute), At(hour, minute + 13), "Muri bei Bern", "Bern", 0,
        [new TravelLeg("ride", "T 6", "Muri bei Bern", At(hour, minute), "A", "Bern, Bahnhof", At(hour, minute + 13), "C", null)]);

    private static TravelPlan Travel(TravelConnection? recommended, TravelConnection? alternative, params string[] notes) =>
        new(recommended, alternative, notes, [], At(9, 30), []);

    [Fact]
    public void Renders_sections_travel_coverage_and_sources_in_german()
    {
        var markdown = BriefingMarkdown.Render(Briefing(null, "Keine Voten aus dem Ständerat."), Request, Sources(), Travel(Tram(9, 16), Tram(9, 6), "Ziel Bern (8507000)."));

        Assert.Equal(
            """
            # Briefing: Ausbau Bahninfrastruktur

            Termin: 08.12.2026 10:00, Bundeshaus, Bern

            ## Worum geht es

            Der Bund will die Bahn ausbauen [1][2]. Ein Votum lautete «ein stolzes Eisenbahnland» [1]

            ## Stand des Geschäfts

            Keine belegten Angaben in den Quellen dieses Laufs.

            ## Positionen im Rat

            Roth sprach zuerst [1]!

            Danach folgte die Debatte [2]?

            ## Offene Punkte

            Keine belegten Angaben in den Quellen dieses Laufs.

            ## Anreise

            **Empfehlung:** ab 08.12.2026 09:16 Muri bei Bern, an 09:29 Bern (ohne Umstieg)

            - T 6: Muri bei Bern 09:16 (Gleis/Kante A) → Bern, Bahnhof 09:29 (Gleis/Kante C)

            Danach Fussweg zum Bundeshaus, rund 10 Minuten: Ankunft ca. 09:39. Termin 10:00.

            **Alternative:** ab 08.12.2026 09:06 Muri bei Bern, an 09:19 Bern (ohne Umstieg)

            - T 6: Muri bei Bern 09:06 (Gleis/Kante A) → Bern, Bahnhof 09:19 (Gleis/Kante C)

            Hinweise:
            - Ziel Bern (8507000).

            ## Hinweise zur Recherche

            - Keine Voten aus dem Ständerat.

            Datenstand Parlament-RAG: 02.12.2019 bis 02.10.2026.

            ## Quellen

            - [1] Roth David (S), Nationalrat, 26.02.2024, https://parlament.ch/r
            - [2] 23.055 Ausbauschritt 2023 der Bahninfrastruktur, https://parlament.ch/b

            """.ReplaceLineEndings("\n"),
            markdown);
    }

    [Fact]
    public void Renders_headings_councils_and_travel_in_french()
    {
        var walk = new TravelConnection(At(9, 6), At(9, 21), "Muri bei Bern", "Bern, Bundesplatz", 2,
            [new TravelLeg("ride", "T 6", "Muri bei Bern", At(9, 6), null, "Bern, Zytglogge", At(9, 16), null, null), new TravelLeg("walk", null, "Bern, Zytglogge", null, null, "Bern, Bundesplatz", null, null, 5)]);

        var markdown = BriefingMarkdown.Render(Briefing(), Request with { Language = BriefingLanguage.Fr }, Sources(), Travel(walk, null));

        Assert.Contains("# Briefing: Ausbau Bahninfrastruktur\n\nRendez-vous: 08.12.2026 10:00, Palais fédéral, Berne", markdown, StringComparison.Ordinal);
        Assert.Contains("## De quoi s'agit-il", markdown, StringComparison.Ordinal);
        Assert.Contains("## État de l'objet\n\nAucune information étayée dans les sources de cette recherche.", markdown, StringComparison.Ordinal);
        Assert.Contains("## Positions au conseil", markdown, StringComparison.Ordinal);
        Assert.Contains("## Points ouverts", markdown, StringComparison.Ordinal);
        Assert.Contains("**Recommandation:** départ 08.12.2026 09:06 Muri bei Bern, arrivée 09:21 Bern, Bundesplatz (2 correspondances)", markdown, StringComparison.Ordinal);
        Assert.Contains("- T 6: Muri bei Bern 09:06 → Bern, Zytglogge 09:16\n- À pied 5 min jusqu'à Bern, Bundesplatz", markdown, StringComparison.Ordinal);
        Assert.Contains("État des données Parlament-RAG: du 02.12.2019 au 02.10.2026.", markdown, StringComparison.Ordinal);
        Assert.Contains("- [1] Roth David (S), Conseil national, 26.02.2024", markdown, StringComparison.Ordinal);
        Assert.DoesNotContain("Remarques sur la recherche", markdown, StringComparison.Ordinal);
    }

    [Fact]
    public void Without_connection_or_travel_plan_says_so()
    {
        var none = BriefingMarkdown.Render(Briefing(), Request, Sources(), Travel(null, null, TravelPlan.NoConnectionNote));
        var missing = BriefingMarkdown.Render(Briefing(), Request with { Language = BriefingLanguage.Fr }, Sources(), null);

        Assert.Contains("## Anreise\n\nKeine Verbindung gefunden.\n\nDatenstand", none, StringComparison.Ordinal);
        Assert.Equal(2, none.Split("Keine Verbindung gefunden.").Length);
        Assert.Contains("## Trajet\n\nAucun trajet disponible.", missing, StringComparison.Ordinal);
    }

    [Fact]
    public void Times_on_another_day_carry_the_date()
    {
        var night = new TravelConnection(At(23, 40), At(23, 40).AddMinutes(40), "Genève", "Bern", 0,
            [new TravelLeg("ride", "IC 1", "Genève", At(23, 40), "3", "Bern", At(23, 40).AddMinutes(40), "7", null)]);

        var markdown = BriefingMarkdown.Render(Briefing(), Request with { Appointment = At(10, 0).AddDays(1) }, Sources(), Travel(night, null));

        Assert.Contains("an 09.12.2026 00:20 Bern", markdown, StringComparison.Ordinal);
        Assert.Contains("Ankunft ca. 09.12.2026 00:30. Termin 09.12.2026 10:00.", markdown, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(BriefingLanguage.De, false, "Datenstand Parlament-RAG: 02.12.2019 bis 02.10.2026.")]
    [InlineData(BriefingLanguage.De, true, "Datenstand Parlament-RAG: 02.12.2019 bis 02.10.2026. Die Anfrage reicht über diesen Zeitraum hinaus.")]
    [InlineData(BriefingLanguage.Fr, true, "État des données Parlament-RAG: du 02.12.2019 au 02.10.2026. La demande dépasse cette période.")]
    public void Coverage_names_the_corpus_period(BriefingLanguage language, bool partial, string expected)
    {
        Assert.Equal(expected, BriefingMarkdown.Coverage(Corpus with { Partial = partial }, language));
    }

    [Fact]
    public void Unknown_coverage_and_the_no_findings_gap_are_stated()
    {
        var empty = new Briefing([], [], [ResearchFindings.NoFindingsGap], null, 0, []);

        var german = BriefingMarkdown.Render(empty, Request, new SourceRegistry(), null);
        var french = BriefingMarkdown.Render(empty, Request with { Language = BriefingLanguage.Fr }, new SourceRegistry(), null);

        Assert.Contains("- Keine belegbaren Erkenntnisse gefunden.\n\nDatenstand Parlament-RAG: unbekannt.", german, StringComparison.Ordinal);
        Assert.Contains("- Aucun résultat étayé trouvé.\n\nÉtat des données Parlament-RAG: inconnu.", french, StringComparison.Ordinal);
        Assert.DoesNotContain("## Quellen", german, StringComparison.Ordinal);
        Assert.Equal(4, german.Split("Keine belegten Angaben").Length - 1);
    }
}
