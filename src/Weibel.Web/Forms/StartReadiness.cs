using Weibel.Core.Llm;
using Weibel.Core.Mcp;
using Weibel.Web.Components.Ui;

namespace Weibel.Web.Forms;

/// <summary>
/// What a briefing needs before it starts, in everyday language (spec 003, AK-3.2, AK-5.1, AK-5.2): parliament data,
/// timetable and language model with what an outage means. The technical messages stay under «Technische Angaben».
/// </summary>
public static class StartReadiness
{
    public const string Parlament = "Parlamentsdaten";

    public const string Timetable = "Fahrplan";

    public const string Model = "Sprachmodell";

    public const string WithoutParlament = "Ohne Parlamentsdaten entsteht nur der Anreiseplan.";

    public const string WithoutTimetable = "Ohne Fahrplan entsteht das Briefing ohne Anreise.";

    public const string NoServer =
        "Weder Parlamentsdaten noch Fahrplan sind erreichbar. Starte mindestens einen der beiden Dienste und lade die Seite neu.";

    /// <summary>The command to start locally stays under «Technische Angaben» (the full message of the readiness check).</summary>
    public const string ModelInContainer =
        "Im Container gibt es das Claude-Abo nicht. Starte die Web-UI lokal; wie, steht unter «Technische Angaben».";

    public const string ModelNotReady = "Das Sprachmodell ist nicht bereit. Was fehlt, steht unter «Technische Angaben».";

    /// <summary>Neither server is usable: no briefing is possible (AK-8.3 of spec 001).</summary>
    public static bool NoServerIn(IReadOnlyList<McpCheckResult>? servers) => servers is not null && servers.All(server => !server.IsOk);

    /// <summary>The entries for <see cref="ReadinessLine"/>; servers and model are null while they are checked.</summary>
    /// <param name="personalModel">With accounts the line of the person's key and model (spec 004, AK-5.2) instead of the server's model.</param>
    public static IReadOnlyList<ReadinessItem> Items(IReadOnlyList<McpCheckResult>? servers, LlmReadinessResult? model, McpSettings settings, ReadinessItem? personalModel = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var noServer = NoServerIn(servers);
        return
        [
            Server(Parlament, servers?.FirstOrDefault(server => server.Server == settings.Parlament), noServer ? null : WithoutParlament),
            Server(Timetable, servers?.FirstOrDefault(server => server.Server == settings.Perron), noServer ? null : WithoutTimetable),
            personalModel is not null ? personalModel
            : model is null ? new ReadinessItem(Model, ReadinessState.Checking)
                : new ReadinessItem(Model, model.IsReady ? ReadinessState.Ready : ReadinessState.NotReady, ModelHint(model)),
        ];
    }

    /// <summary>The line «Sprachmodell» with accounts (spec 004, AK-5.2): the model of the form and the own key, or what is missing.</summary>
    public static ReadinessItem Personal(string model, string? missing) => missing is null
        ? new ReadinessItem(Model, ReadinessState.Ready, Note: $"{Accounts.WeibelModels.DisplayName(model)}, dein Schlüssel")
        : new ReadinessItem(Model, ReadinessState.NotReady, missing, LinkHref: "konto", LinkText: "Zum Konto");

    /// <summary>What to do when the model is not ready: the way out in the container, otherwise where the details are.</summary>
    public static string ModelHint(LlmReadinessResult model)
    {
        ArgumentNullException.ThrowIfNull(model);
        return model.Message == LlmReadiness.ContainerMessage ? ModelInContainer : ModelNotReady;
    }

    /// <summary>One server alone does not stop the start (spec 001, AK-8.3): without both, it does.</summary>
    private static ReadinessItem Server(string name, McpCheckResult? result, string? consequence) => result is null
        ? new ReadinessItem(name, ReadinessState.Checking)
        : new ReadinessItem(name, result.IsOk ? ReadinessState.Ready : ReadinessState.NotReady, consequence, Blocking: consequence is null);
}
