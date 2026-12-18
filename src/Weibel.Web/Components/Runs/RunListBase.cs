using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;

using Weibel.Web.Hosting;

using Weibel.Web.Runs;

namespace Weibel.Web.Components.Runs;

/// <summary>
/// A component that shows the runs of the data folder (spec 002, AK-4.1): it reads them again when a run of this
/// process starts, waits or ends, and every 5 seconds for the runs of the CLI.
/// </summary>
public abstract class RunListBase : ComponentBase, IDisposable
{
    public static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(5);

    private ITimer? timer;
    private bool disposed;

    [Inject]
    protected RunOverview Overview { get; set; } = default!;

    [Inject]
    protected RunCoordinator Coordinator { get; set; } = default!;

    [Inject]
    protected TimeProvider Clock { get; set; } = default!;

    [Inject]
    protected WebSettings Settings { get; set; } = default!;

    /// <summary>Null without accounts (mode local).</summary>
    [CascadingParameter]
    private Task<AuthenticationState>? Authentication { get; set; }

    /// <summary>Only the own briefings with accounts (spec 004, AK-6.2).</summary>
    private RunScope scope = RunScope.Nobody;

    /// <summary>Newest first; null until read.</summary>
    protected IReadOnlyList<RunListItem>? Items { get; private set; }

    /// <summary>The runs are read.</summary>
    public bool IsLoaded => Items is not null;

    protected override async Task OnInitializedAsync()
    {
        scope = await RunScope.ForAsync(Settings, Authentication);
        Coordinator.ActiveRunsChanged += Changed;
        Items = await Overview.ListAsync(scope);
    }

    protected override void OnAfterRender(bool firstRender)
    {
        if (firstRender)
        {
            timer = Clock.CreateTimer(_ => Changed(), null, RefreshInterval, RefreshInterval);
        }
    }

    private void Changed() => _ = InvokeAsync(async () =>
    {
        if (disposed)
        {
            return;
        }

        try
        {
            Items = await Overview.ListAsync(scope);
        }
        catch (Exception exception) when (RunOverview.IsReadError(exception))
        {
            return;
        }

        StateHasChanged();
    });

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (disposing && !disposed)
        {
            disposed = true;
            Coordinator.ActiveRunsChanged -= Changed;
            timer?.Dispose();
        }
    }
}
