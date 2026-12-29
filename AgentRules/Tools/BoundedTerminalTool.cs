using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.Versioning;
using System.Text.Json;
using AgentRules.Gate;
using AgentRules.Rules;
using ModelContextProtocol.Server;

namespace AgentRules.Tools;

[McpServerToolType]
public static class BoundedTerminalTool
{
    private static readonly object Sync = new();
    private static readonly Dictionary<string, Run> Runs = new(StringComparer.Ordinal);

    [McpServerTool(Name = "bounded_terminal", ReadOnly = false, Destructive = true), Description(
        "Windows-only terminal with independent visible countdown and forced deadline. " +
        "action=start returns a job ID promptly; status reads its result; cancel stops only that job. " +
        "Runs Windows PowerShell without profiles, as the current user, NOT sandboxed. " +
        "Only execute commands authorized by the user; do not include secrets. " +
        "Default 60 seconds, maximum 300; one active command; output capped at 32768 characters per stream. " +
        "Closing the countdown window also stops the command. This does NOT intercept other tools or fix IDE/OS freezes.")]
    public static string Invoke(
        [Description("start, status, or cancel")] string action,
        [Description("PowerShell command; required only for start, maximum 8192 characters")] string? command = null,
        [Description("Existing absolute local working directory; required for start")] string? workingDirectory = null,
        [Description("Deadline in seconds, 1-300; required only for start")] int timeoutSeconds = 60,
        [Description("Job ID returned by start; required for status/cancel")] string? jobId = null)
    {
        if (!OperatingSystem.IsWindows()) return Error("Windows is required; nothing started.");
        if (!RulesGate.IsRead(CoreRules.Checkword)) return Error("Read the rules before executing terminal commands.");
        return Handle(action, command, workingDirectory, timeoutSeconds, jobId);
    }

    [SupportedOSPlatform("windows")]
    internal static string Handle(string action, string? command, string? workingDirectory, int timeoutSeconds, string? jobId)
    {
        lock (Sync)
        {
            if (action == "start")
            {
                var request = new TerminalRequest(command ?? "", workingDirectory ?? "", timeoutSeconds);
                try { TerminalWatchdog.Validate(request); }
                catch (ArgumentException ex) { return Error(ex.Message); }
                if (Runs.Values.Any(x => x.Work is { IsCompleted: false }))
                    return Error("Another command is active. Inspect or cancel it before starting another.");
                while (Runs.Count >= 32)
                {
                    // A dictionary does not keep insertion order after removals, so pick by start time.
                    var oldest = Runs.Values.MinBy(x => x.Started)!;
                    oldest.Stop.Dispose();
                    Runs.Remove(oldest.Id);
                }
                var run = new Run(timeoutSeconds);
                Runs.Add(run.Id, run);
                run.Work = Task.Run(() => ExecuteAsync(run, request));
                return Snapshot(run);
            }
            if (action is not ("status" or "cancel")) return Error("Action must be start, status or cancel.");
            if (jobId is null || !Runs.TryGetValue(jobId, out var selected)) return Error("Unknown job ID.");
            if (action == "cancel" && selected.State is "Starting" or "Running")
            {
                selected.State = "Cancelled";
                selected.Job?.Dispose();
                selected.Stop.Cancel();
            }
            return Snapshot(selected);
        }
    }

    [SupportedOSPlatform("windows")]
    private static async Task ExecuteAsync(Run run, TerminalRequest request)
    {
        TerminalJob? containment = null;
        Process? worker = null;
        try
        {
            containment = new TerminalJob();
            var executable = Environment.ProcessPath ?? throw new InvalidOperationException("Host executable unknown.");
            var start = new ProcessStartInfo(executable)
            {
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
                WorkingDirectory = AppContext.BaseDirectory
            };
            if (string.Equals(Path.GetFileNameWithoutExtension(executable), "dotnet", StringComparison.OrdinalIgnoreCase))
                start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "AgentRules.dll"));
            start.ArgumentList.Add(TerminalWatchdog.Mode);
            lock (Sync)
            {
                if (run.State == "Cancelled") return;
                run.Job = containment;
            }
            worker = Process.Start(start) ?? throw new InvalidOperationException("Watchdog failed to start.");
            try { containment.Assign(worker); }
            catch { worker.Kill(entireProcessTree: true); throw; }
            lock (Sync)
            {
                if (run.State == "Cancelled") { containment.Dispose(); return; }
                run.State = "Running";
                run.WorkerId = worker.Id;
            }
            using var bound = CancellationTokenSource.CreateLinkedTokenSource(run.Stop.Token);
            bound.CancelAfter(TimeSpan.FromSeconds(request.TimeoutSeconds + 10));
            using var stopRegistration = bound.Token.Register(containment.Dispose);
            var stdout = ReadBoundedAsync(worker.StandardOutput, 524288, bound.Token);
            var stderr = ReadBoundedAsync(worker.StandardError, 8192, bound.Token);
            await worker.StandardInput.WriteLineAsync(JsonSerializer.Serialize(request)).WaitAsync(bound.Token).ConfigureAwait(false);
            worker.StandardInput.Close();
            await worker.WaitForExitAsync(bound.Token).ConfigureAwait(false);
            containment.Dispose();
            var resultText = await stdout.WaitAsync(bound.Token).ConfigureAwait(false);
            var diagnostic = await stderr.WaitAsync(bound.Token).ConfigureAwait(false);
            var result = string.IsNullOrWhiteSpace(resultText) ? null : JsonSerializer.Deserialize<TerminalResult>(resultText);
            lock (Sync)
            {
                if (run.State == "Cancelled") return;
                run.Result = result ?? new TerminalResult("Stopped", null, "",
                    "Watchdog exited without a result (window closed or process failed). " + diagnostic, false);
                run.State = run.Result.State;
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or Win32Exception
            or OperationCanceledException or JsonException or UnauthorizedAccessException or NotSupportedException)
        {
            lock (Sync)
            {
                if (run.State != "Cancelled")
                {
                    run.State = ex is OperationCanceledException ? "TimedOut" : "Failed";
                    run.Result = new TerminalResult(run.State, null, "", ex.Message, false);
                }
            }
        }
        finally
        {
            containment?.Dispose();
            worker?.Dispose();
            lock (Sync) { run.Job = null; run.Finished = DateTimeOffset.UtcNow; }
        }
    }

    private static async Task<string> ReadBoundedAsync(StreamReader reader, int limit, CancellationToken cancellation)
    {
        var text = new System.Text.StringBuilder();
        var block = new char[2048];
        int count;
        while ((count = await reader.ReadAsync(block.AsMemory(), cancellation).ConfigureAwait(false)) > 0)
        {
            if (text.Length + count > limit) throw new IOException("Worker protocol output exceeded its bound.");
            text.Append(block, 0, count);
        }
        return text.ToString();
    }

    private static string Snapshot(Run run) => JsonSerializer.Serialize(new
    {
        jobId = run.Id, state = run.State, workerPid = run.WorkerId,
        remainingSeconds = run.State is "Starting" or "Running"
            ? Math.Max(0, run.Timeout - (int)run.Clock.Elapsed.TotalSeconds) : 0,
        timeoutSeconds = run.Timeout, startedUtc = run.Started, finishedUtc = run.Finished,
        result = run.Result,
        note = "Countdown is in the watchdog window, not streamed chat. Status is a snapshot; no automatic retry."
    });

    private static string Error(string message) => JsonSerializer.Serialize(new { error = message });

    private sealed class Run(int timeout)
    {
        public string Id { get; } = Guid.NewGuid().ToString("N");
        public int Timeout { get; } = timeout;
        public Stopwatch Clock { get; } = Stopwatch.StartNew();
        public DateTimeOffset Started { get; } = DateTimeOffset.UtcNow;
        public DateTimeOffset? Finished { get; set; }
        public string State { get; set; } = "Starting";
        public int? WorkerId { get; set; }
        public TerminalJob? Job { get; set; }
        public CancellationTokenSource Stop { get; } = new();
        public Task? Work { get; set; }
        public TerminalResult? Result { get; set; }
    }
}
