using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

using Microsoft.Agents.AI.Workflows;
using Microsoft.Agents.AI.Workflows.Checkpointing;

using Weibel.Agents.Review;
using Weibel.Core.Budget;
using Weibel.Core.Llm;
using Weibel.Core.Requests;

namespace Weibel.Workflow.Runs;

/// <summary>What <c>weibel runs</c> lists (AK-1.3): one file <c>run.json</c> per run.</summary>
/// <param name="TraceIds">One trace per process that worked on the run (brief, then each resume).</param>
/// <param name="Message">Why the run ended with an error or at the budget; null otherwise.</param>
/// <param name="ActiveSeconds">Machine time of the run, without waiting for the approval (plan.md, section 8).</param>
/// <param name="Origin">Where the run was started (spec 002, AK-6.2).</param>
/// <param name="Owner">Id of the account that started the run in the web UI with accounts (spec 004); null otherwise.</param>
/// <param name="Model">The model of every role, when a person chose it (spec 004, AK-4.4); null otherwise.</param>
/// <param name="LlmFailure">Why Anthropic refused the run (spec 004, AK-5.3); null for any other end.</param>
public sealed record RunRecord(
    string RunId,
    RunStatus Status,
    string Subject,
    DateTimeOffset Appointment,
    string Language,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    BudgetUsage Usage,
    int Rejections,
    IReadOnlyList<string> TraceIds,
    string? Message,
    double ActiveSeconds = 0,
    RunVariant Variant = RunVariant.Workflow,
    RunSurface Origin = RunSurface.Cli,
    string? Owner = null,
    string? Model = null,
    LlmFailure? LlmFailure = null);

/// <summary>
/// <c>approval.json</c>: the view of a run that waits for approval (spec 002, plan.md, section 3.3), so that a surface
/// can show it without continuing the workflow. State of the run, not an output (AK-7.1 of spec 001).
/// </summary>
public sealed record ApprovalView(
    string Markdown,
    bool Passed,
    int Rejections,
    int MaxRejections,
    IReadOnlyList<ReviewIssue> OpenReviewIssues,
    int RemovedSentences,
    DateTimeOffset RequestedAt,
    string? LastRejectionComment = null);

/// <summary>
/// Runs under <c>WEIBEL_DATA_DIR</c>: <c>runs/&lt;run-id&gt;/run.json</c> and the checkpoints of the run in
/// <c>runs/&lt;run-id&gt;/checkpoints/</c> (one checkpoint store per run, so parallel runs share no index file).
/// </summary>
public sealed class RunStore(string dataDirectory)
{
    private static readonly JsonSerializerOptions RecordJson = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) },
    };

    /// <summary>Checkpoints carry Weibel's own message and state types; they need reflection-based metadata.</summary>
    public static JsonSerializerOptions CheckpointJson { get; } = new(JsonSerializerDefaults.Web) { TypeInfoResolver = new DefaultJsonTypeInfoResolver() };

    public string RunsDirectory { get; } = Path.Combine(dataDirectory ?? throw new ArgumentNullException(nameof(dataDirectory)), "runs");

    public string RunDirectory(RunId runId)
    {
        ArgumentNullException.ThrowIfNull(runId);
        return Path.Combine(RunsDirectory, runId.Value);
    }

    public DirectoryInfo CheckpointDirectory(RunId runId) => new(Path.Combine(RunDirectory(runId), "checkpoints"));

    /// <summary>The checkpoint manager of a run; dispose the store when the run is done.</summary>
    public (CheckpointManager Manager, FileSystemJsonCheckpointStore Store) Checkpoints(RunId runId)
    {
        var directory = CheckpointDirectory(runId);
        directory.Create();
        var store = new FileSystemJsonCheckpointStore(directory);
        return (CheckpointManager.CreateJson(store, CheckpointJson), store);
    }

    public const string ApprovalFile = "approval.json";

    public const string LockFile = "run.lock";

    /// <summary>Writes <c>run.json</c> through a temporary file, so a reader never sees half a file.</summary>
    public async Task SaveAsync(RunRecord record, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        if (!RunId.TryParse(record.RunId, out var runId))
        {
            throw new ArgumentException($"Ungültige run-id «{record.RunId}».", nameof(record));
        }

        await WriteAsync(runId, "run.json", JsonSerializer.Serialize(record, RecordJson), cancellationToken);
    }

    /// <summary>Writes the view of a run that waits for approval.</summary>
    public Task SaveApprovalAsync(RunId runId, ApprovalView view, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(view);
        return WriteAsync(runId, ApprovalFile, JsonSerializer.Serialize(view, RecordJson), cancellationToken);
    }

    /// <summary>The view of a run that waits for approval; null when it does not wait.</summary>
    public async Task<ApprovalView?> LoadApprovalAsync(RunId runId, CancellationToken cancellationToken = default)
    {
        var path = Path.Combine(RunDirectory(runId), ApprovalFile);
        var json = await ReadSharedAsync(path, cancellationToken);
        return json is null ? null : JsonSerializer.Deserialize<ApprovalView>(json, RecordJson);
    }

    /// <summary>Removes the view once the human has decided.</summary>
    public void DeleteApproval(RunId runId) => File.Delete(Path.Combine(RunDirectory(runId), ApprovalFile));

    /// <summary>
    /// Takes the lock of a run (spec 002, AK-3.6): <c>run.lock</c>, opened exclusively until the returned handle is
    /// disposed or the process ends. Null when another process or caller holds it.
    /// </summary>
    public IDisposable? TryLock(RunId runId)
    {
        var directory = RunDirectory(runId);
        Directory.CreateDirectory(directory);
        try
        {
            return new FileStream(Path.Combine(directory, LockFile), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException)
        {
            return null;
        }
    }

    /// <summary>Another process or caller works on the run right now.</summary>
    public bool IsLocked(RunId runId)
    {
        if (!Directory.Exists(RunDirectory(runId)))
        {
            return false;
        }

        using var handle = TryLock(runId);
        return handle is null;
    }

    /// <summary>Writes a file of the run through a temporary file, so a reader never sees half a file.</summary>
    private async Task WriteAsync(RunId runId, string name, string json, CancellationToken cancellationToken)
    {
        var directory = RunDirectory(runId);
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, name);
        var temporary = path + ".tmp";
        await File.WriteAllTextAsync(temporary, json + "\n", cancellationToken);

        // On Windows the replace fails (IOException or access denied) while the file is open, e.g. by a reader of the
        // web UI, which re-reads run.json every few seconds, or by a virus scanner (spec 002, task 2.1). Short retries.
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                File.Move(temporary, path, overwrite: true);
                return;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException && attempt < MoveAttempts)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(20 * attempt), cancellationToken);
            }
        }
    }

    private const int MoveAttempts = 10;

    /// <summary>
    /// Reads a file of the run; null when it does not exist. Shares read, write and delete, so a writer can replace the
    /// file while it is read: the reader keeps the old content.
    /// </summary>
    private static async Task<string?> ReadSharedAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 4096, useAsync: true);
            using var reader = new StreamReader(stream);
            return await reader.ReadToEndAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    public async Task<RunRecord?> LoadAsync(RunId runId, CancellationToken cancellationToken = default)
    {
        var path = Path.Combine(RunDirectory(runId), "run.json");
        var json = await ReadSharedAsync(path, cancellationToken);
        return json is null ? null : JsonSerializer.Deserialize<RunRecord>(json, RecordJson);
    }

    /// <summary>Every run with a readable <c>run.json</c>, newest first.</summary>
    public async Task<IReadOnlyList<RunRecord>> ListAsync(CancellationToken cancellationToken = default)
    {
        if (!Directory.Exists(RunsDirectory))
        {
            return [];
        }

        var records = new List<RunRecord>();
        foreach (var directory in Directory.EnumerateDirectories(RunsDirectory))
        {
            if (RunId.TryParse(Path.GetFileName(directory), out var runId) && await LoadAsync(runId, cancellationToken) is { } record)
            {
                records.Add(record);
            }
        }

        return [.. records.OrderByDescending(record => record.CreatedAt).ThenByDescending(record => record.RunId, StringComparer.Ordinal)];
    }
}
