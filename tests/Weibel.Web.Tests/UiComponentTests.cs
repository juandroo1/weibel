using Bunit;

using Microsoft.AspNetCore.Components;

using Weibel.Core.Budget;
using Weibel.Core.Requests;
using Weibel.Tests.Shared;
using Weibel.Web.Components.Ui;
using Weibel.Web.Runs;
using Weibel.Workflow.Runs;

namespace Weibel.Web.Tests;

/// <summary>Components of the design foundation in Components/Ui/ (spec 003, task 0.3, AK-1.2, AK-2.1, AK-2.2).</summary>
public sealed class UiComponentTests : IAsyncDisposable
{
    private readonly BunitContext context = new();

    public ValueTask DisposeAsync() => context.DisposeAsync();

    [Theory]
    [InlineData(ButtonVariant.Primary, "knopf-haupt")]
    [InlineData(ButtonVariant.Secondary, "knopf-neben")]
    [InlineData(ButtonVariant.Danger, "knopf-gefahr")]
    [InlineData(ButtonVariant.Link, "knopf-link")]
    public void A_button_has_the_class_of_its_weight(ButtonVariant variant, string expected)
    {
        var button = context.Render<Button>(parameters => parameters
            .Add(component => component.Variant, variant)
            .Add(component => component.Class, "w-full")
            .AddChildContent("Briefing erstellen"));

        var element = button.Find("button");
        Assert.Equal($"{expected} w-full", element.GetAttribute("class"));
        Assert.Equal("button", element.GetAttribute("type"));
        Assert.Equal("Briefing erstellen", element.TextContent);
    }

    [Fact]
    public void A_button_can_submit_be_disabled_and_carry_attributes()
    {
        var clicks = 0;
        var button = context.Render<Button>(parameters => parameters
            .Add(component => component.Type, "submit")
            .Add(component => component.OnClick, () => clicks++)
            .AddUnmatched("data-testid", "start"));

        button.Find("button").Click();
        Assert.Equal(1, clicks);
        Assert.Equal("submit", button.Find("button").GetAttribute("type"));
        Assert.Equal("start", button.Find("button").GetAttribute("data-testid"));
        Assert.False(button.Find("button").HasAttribute("disabled"));

        button.Render(parameters => parameters.Add(component => component.Disabled, true));
        Assert.True(button.Find("button").HasAttribute("disabled"));
    }

    [Fact]
    public void A_card_with_a_title_is_a_section_named_by_its_heading()
    {
        var card = context.Render<Card>(parameters => parameters
            .Add(component => component.Title, "Bereit für ein Briefing")
            .Add(component => component.TitleId, "bereit")
            .AddChildContent("<p>Inhalt</p>"));

        var section = card.Find("section.karte");
        Assert.Equal("bereit", section.GetAttribute("aria-labelledby"));
        Assert.Equal("Bereit für ein Briefing", card.Find("h2#bereit").TextContent);

        var plain = context.Render<Card>(parameters => parameters.AddChildContent("Inhalt"));
        Assert.Equal("karte", plain.Find("div").GetAttribute("class"));
        Assert.Empty(plain.FindAll("section, h2"));
    }

    [Theory]
    [InlineData(NoticeKind.Info, "bg-accent-soft", "info", null)]
    [InlineData(NoticeKind.Success, "bg-ok-soft", "check", "status")]
    [InlineData(NoticeKind.Warning, "bg-warn-soft", "alert", "status")]
    [InlineData(NoticeKind.Error, "bg-error-soft", "alert", "alert")]
    public void A_notice_shows_its_kind_by_colour_symbol_and_role(NoticeKind kind, string background, string symbol, string? liveRole)
    {
        var notice = context.Render<Notice>(parameters => parameters
            .Add(component => component.Kind, kind)
            .Add(component => component.Title, "Titel")
            .Add(component => component.Live, liveRole is not null)
            .AddChildContent("<p>Was zu tun ist.</p>"));

        var box = notice.Find("[data-notice]");
        Assert.Contains(background, box.ClassList);
        Assert.Equal(liveRole, box.GetAttribute("role"));
        Assert.Equal(symbol, notice.Find("svg").GetAttribute("data-icon"));
        Assert.Equal("true", notice.Find("svg").GetAttribute("aria-hidden"));
        Assert.Equal("Titel", notice.Find("p.font-semibold").TextContent);
    }

    [Fact]
    public void A_notice_without_live_has_no_role()
    {
        var notice = context.Render<Notice>(parameters => parameters.Add(component => component.Kind, NoticeKind.Error));

        Assert.False(notice.Find("[data-notice]").HasAttribute("role"));
    }

    [Fact]
    public void Technical_details_are_closed_marked_and_named()
    {
        var details = context.Render<TechnicalDetails>(parameters => parameters.AddChildContent("<p>LLM-Aufrufe: 12</p>"));

        var element = details.Find("details");
        Assert.True(element.HasAttribute("data-technisch"));
        Assert.False(element.HasAttribute("open"));
        Assert.StartsWith("Technische Angaben", details.Find("summary").TextContent.Trim(), StringComparison.Ordinal);
        Assert.Empty(Blocklist.Words(details.Markup));

        details.Render(parameters => parameters.Add(component => component.Open, true));
        Assert.True(details.Find("details").HasAttribute("open"));
    }

    [Fact]
    public void The_stepper_tells_each_state_in_words_and_shows_parallel_steps_together()
    {
        IReadOnlyList<StepperStage> stages =
        [
            new(new StepperStep("Parlament durchsuchen", StepperState.Done, "12 s"), new StepperStep("Anreise planen", StepperState.Done)),
            new(new StepperStep("Briefing schreiben", StepperState.Active)),
            new(new StepperStep("Belege prüfen", StepperState.Pending)),
            new(new StepperStep("Inhalt prüfen", StepperState.Failed)),
            new(new StepperStep("Unbelegtes entfernen", StepperState.Skipped)),
        ];

        var stepper = context.Render<Stepper>(parameters => parameters.Add(component => component.Stages, stages));

        Assert.Equal(5, stepper.FindAll("ol[data-stepper] > li").Count);
        Assert.Equal("Gleichzeitig:", stepper.Find("ol > li:first-child p.text-sm").TextContent);
        Assert.Equal(2, stepper.FindAll("ol > li:first-child ul > li").Count);
        Assert.Equal("12 s", stepper.Find("ol > li:first-child ul > li:first-child p.text-sm").TextContent);

        var current = Assert.Single(stepper.FindAll("[aria-current=step]"));
        Assert.Equal("Briefing schreiben: in Arbeit", current.QuerySelector("p")!.TextContent);
        Assert.Equal(
            ["erledigt", "erledigt", "in Arbeit", "ausstehend", "fehlgeschlagen", "übersprungen"],
            stepper.FindAll(".sr-only").Select(element => element.TextContent.TrimStart(':', ' ')));
        Assert.Equal(["check", "check", "cross"], stepper.FindAll("svg").Select(element => element.GetAttribute("data-icon")));
        Assert.Empty(Blocklist.Words(stepper.Markup));
    }

    [Fact]
    public void The_readiness_line_says_each_state_and_what_to_do()
    {
        IReadOnlyList<ReadinessItem> items =
        [
            new("Parlamentsdaten", ReadinessState.Ready),
            new("Fahrplan", ReadinessState.Checking),
            new("Sprachmodell", ReadinessState.NotReady, "Starte die Web-UI lokal."),
            new("Weiteres", ReadinessState.Ready, "Wird nur gezeigt, wenn etwas fehlt."),
            new("Fahrplan", ReadinessState.NotReady, "Ohne Fahrplan entsteht das Briefing ohne Anreise.", Blocking: false),
        ];

        var line = context.Render<ReadinessLine>(parameters => parameters.Add(component => component.Items, items));

        var entries = line.FindAll("li");
        Assert.Equal(["ready", "pending", "not-ready", "ready", "not-ready"], entries.Select(entry => entry.GetAttribute("data-state")));
        Assert.Equal(["bereit", "wird geprüft", "nicht bereit", "bereit", "nicht bereit"], entries.Select(entry => entry.QuerySelector(".abzeichen")!.TextContent.Trim()));
        Assert.Equal(["Starte die Web-UI lokal.", "Ohne Fahrplan entsteht das Briefing ohne Anreise."], line.FindAll("li p").Select(p => p.TextContent));

        // Red only for what stops the start; what still allows a briefing is orange (task 2.1, finding 6).
        Assert.Equal([null, null, "true", null, "false"], entries.Select(entry => entry.GetAttribute("data-blocking")));
        Assert.Contains("bg-error-soft", entries[2].QuerySelector(".abzeichen")!.ClassList);
        Assert.Contains("bg-warn-soft", entries[4].QuerySelector(".abzeichen")!.ClassList);
    }

    [Theory]
    [InlineData(RunStatus.AwaitingApproval, false, "bg-warn-soft")]
    [InlineData(RunStatus.Running, true, "bg-warn-soft")]
    [InlineData(RunStatus.Running, false, "bg-accent-soft")]
    [InlineData(RunStatus.Approved, false, "bg-ok-soft")]
    [InlineData(RunStatus.Failed, false, "bg-error-soft")]
    [InlineData(RunStatus.Rejected, false, "bg-card")]
    [InlineData(RunStatus.Cancelled, false, "bg-card")]
    public void The_status_badge_has_a_fixed_colour_per_status(RunStatus status, bool interrupted, string background)
    {
        Assert.True(RunId.TryParse("20261203-080000-abcd", out var runId));
        var record = new RunRecord(
            runId.Value, status, "Ausbau Bahninfrastruktur", RunFixture.Request.Appointment, "de", RunFixture.Now, RunFixture.Now,
            new BudgetUsage(7, 12000, 900, 0.42m, true), 0, [], null);
        var item = new RunListItem(record, interrupted);

        var badge = context.Render<StatusBadge>(parameters => parameters.Add(component => component.Item, item));

        var element = badge.Find("[data-testid=status]");
        Assert.Contains("abzeichen", element.ClassList);
        Assert.Contains(background, element.ClassList);
        Assert.Equal(item.StatusText, element.TextContent);
        // A grey badge stands on the grey page too (task 2.1, finding 1): white with an edge.
        if (background == "bg-card")
        {
            Assert.Contains("border-line", element.ClassList);
        }
    }

    [Fact]
    public void Icons_are_decorative_and_have_a_drawing_for_every_name()
    {
        foreach (var name in Enum.GetValues<IconName>())
        {
            var icon = context.Render<Icon>(parameters => parameters.Add(component => component.Name, name));

            var svg = icon.Find("svg");
            Assert.Equal("true", svg.GetAttribute("aria-hidden"));
            Assert.Equal("false", svg.GetAttribute("focusable"));
            Assert.NotEmpty(svg.Children);
        }
    }

    [Fact]
    public void The_blocklist_finds_words_outside_technical_details_and_the_briefing_only()
    {
        Assert.Equal(["Lauf", "Agent"], Blocklist.Words("<p>Neuer Lauf</p><button aria-label=\"Agent\">x</button>"));
        Assert.Empty(Blocklist.Words("<p>läuft, Laufzeit</p><details data-technisch><p>Trace, CLI</p></details><article>Der Agent sagte …</article>"));
    }
}
