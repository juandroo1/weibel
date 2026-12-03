using System.Diagnostics;
using System.Text;

namespace Weibel.Core.Llm.ClaudeCode;

/// <summary>A process to run: arguments are passed individually (no shell quoting), the prompt goes to stdin.</summary>
public sealed record ProcessSpec(
    string FileName,
    IReadOnlyList<string> Arguments,
    string? Stdin,
    string WorkingDirectory,
    IReadOnlyDictionary<string, string> Environment);

public sealed record ProcessResult(int ExitCode, string Stdout, string Stderr);

/// <summary>Runs a process to completion; tests replace it with a fake.</summary>
public interface IProcessRunner
{
    /// <exception cref="FileNotFoundException">The executable does not exist.</exception>
    Task<ProcessResult> RunAsync(ProcessSpec spec, CancellationToken cancellationToken);
}

public sealed class SystemProcessRunner : IProcessRunner
{
    public async Task<ProcessResult> RunAsync(ProcessSpec spec, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(spec);

        var startInfo = new ProcessStartInfo(spec.FileName)
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = spec.WorkingDirectory,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var argument in spec.Arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        startInfo.Environment.Clear();
        foreach (var (key, value) in spec.Environment)
        {
            startInfo.Environment[key] = value;
        }

        using var process = new Process { StartInfo = startInfo };
        try
        {
            process.Start();
        }
        catch (System.ComponentModel.Win32Exception exception)
        {
            throw new FileNotFoundException($"'{spec.FileName}' wurde nicht gefunden oder kann nicht gestartet werden.", spec.FileName, exception);
        }

        var stdout = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var stderr = process.StandardError.ReadToEndAsync(cancellationToken);
        if (spec.Stdin is not null)
        {
            await process.StandardInput.WriteAsync(spec.Stdin.AsMemory(), cancellationToken);
        }

        process.StandardInput.Close();

        try
        {
            await process.WaitForExitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw;
        }

        return new ProcessResult(process.ExitCode, await stdout, await stderr);
    }
}
