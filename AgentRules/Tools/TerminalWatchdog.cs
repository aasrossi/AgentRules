using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using System.Text.Json;
using Microsoft.Win32.SafeHandles;

namespace AgentRules.Tools;

internal sealed record TerminalRequest(string Command, string WorkingDirectory, int TimeoutSeconds);
internal sealed record TerminalResult(string State, int? ExitCode, string Output, string Error, bool Truncated);

internal static class TerminalWatchdog
{
    internal const string Mode = "--terminal-watchdog";
    internal const int OutputLimit = 32768;

    internal static async Task<int> RunAsync()
    {
        if (!OperatingSystem.IsWindows()) return 3;
        var protocol = Console.Out;
        try
        {
            // No command executes until the parent has assigned this worker to its job.
            var line = await Console.In.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
            if (line is null || line.Length > 65536) return 3;
            var request = JsonSerializer.Deserialize<TerminalRequest>(line)
                ?? throw new InvalidOperationException("Missing command request.");
            Validate(request);
            var result = await ExecuteAsync(request).ConfigureAwait(false);
            await protocol.WriteLineAsync(JsonSerializer.Serialize(result)).ConfigureAwait(false);
            return 0;
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or ArgumentException
            or TimeoutException or Win32Exception or JsonException or UnauthorizedAccessException)
        {
            await protocol.WriteLineAsync(JsonSerializer.Serialize(
                new TerminalResult("Failed", null, "", ex.Message, false))).ConfigureAwait(false);
            return 3;
        }
    }

    internal static void Validate(TerminalRequest request)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Command);
        if (request.Command.Length > 8192 || request.Command.Contains('\0'))
            throw new ArgumentException("Command must be at most 8192 characters without NUL.");
        if (request.TimeoutSeconds is < 1 or > 300)
            throw new ArgumentOutOfRangeException(nameof(request), "Deadline must be 1-300 seconds.");
        if (!Path.IsPathFullyQualified(request.WorkingDirectory)
            || !Directory.Exists(request.WorkingDirectory)
            || request.WorkingDirectory.StartsWith(@"\\", StringComparison.Ordinal))
            throw new ArgumentException("Working directory must be an existing absolute local directory.");
    }

    [SupportedOSPlatform("windows")]
    private static async Task<TerminalResult> ExecuteAsync(TerminalRequest request)
    {
        using var display = new CountdownDisplay();
        using var job = new TerminalJob();
        var shell = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),
            "WindowsPowerShell", "v1.0", "powershell.exe");
        var start = new ProcessStartInfo(shell)
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            WorkingDirectory = request.WorkingDirectory
        };
        start.ArgumentList.Add("-NoLogo");
        start.ArgumentList.Add("-NoProfile");
        start.ArgumentList.Add("-NonInteractive");
        start.ArgumentList.Add("-Command");
        // Trusted bootstrap waits for stdin; user code cannot race job assignment.
        start.ArgumentList.Add("$s=[Console]::In.ReadLine(); if($null -eq $s){exit 125}; & ([ScriptBlock]::Create([Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($s))))");
        using var child = new Process { StartInfo = start };
        if (!child.Start()) throw new InvalidOperationException("PowerShell did not start.");
        try { job.Assign(child); }
        catch { child.Kill(entireProcessTree: true); throw; }
        var output = new BoundedText();
        var error = new BoundedText();
        using var reads = new CancellationTokenSource();
        var outputTask = output.ReadAsync(child.StandardOutput, reads.Token);
        var errorTask = error.ReadAsync(child.StandardError, reads.Token);
        var clock = Stopwatch.StartNew();
        var timedOut = 0;
        using var finished = new ManualResetEventSlim();
        // Dedicated thread is independent of the AI, IPC reads, console writes and thread-pool delays.
        var enforcer = new Thread(() =>
        {
            if (!finished.Wait(TimeSpan.FromSeconds(request.TimeoutSeconds)))
            {
                Interlocked.Exchange(ref timedOut, 1);
                job.Dispose();
            }
        }) { IsBackground = true, Name = "Terminal deadline" };
        enforcer.Start();
        using var displayStop = new CancellationTokenSource();
        var displayTask = Task.Run(async () =>
        {
            while (!displayStop.IsCancellationRequested)
            {
                display.Show(Math.Max(0, request.TimeoutSeconds - (int)clock.Elapsed.TotalSeconds));
                await Task.Delay(1000, displayStop.Token).ConfigureAwait(false);
            }
        });
        try
        {
            await child.StandardInput.WriteLineAsync(Convert.ToBase64String(Encoding.UTF8.GetBytes(request.Command)))
                .WaitAsync(TimeSpan.FromSeconds(2)).ConfigureAwait(false);
            child.StandardInput.Close();
            await child.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(request.TimeoutSeconds + 3)).ConfigureAwait(false);
            finished.Set();
            job.Dispose(); // Also kills descendants left behind by a normally exiting parent.
            try { await Task.WhenAll(outputTask, errorTask).WaitAsync(TimeSpan.FromSeconds(2)).ConfigureAwait(false); }
            catch (TimeoutException) { reads.Cancel(); }
            return new TerminalResult(Volatile.Read(ref timedOut) != 0 ? "TimedOut" : "Completed",
                child.ExitCode, output.Text, error.Text, output.Truncated || error.Truncated);
        }
        finally
        {
            finished.Set();
            job.Dispose();
            enforcer.Join(TimeSpan.FromSeconds(1));
            reads.Cancel();
            displayStop.Cancel();
            try { await displayTask.WaitAsync(TimeSpan.FromSeconds(1)).ConfigureAwait(false); }
            catch (OperationCanceledException) { } // Expected: the countdown loop was just cancelled.
            catch (TimeoutException) { } // The job is already closed, so a slow countdown loop can be left behind.
        }
    }

    private sealed class BoundedText
    {
        private readonly StringBuilder buffer = new();
        private readonly object sync = new();
        public bool Truncated { get; private set; }
        public string Text { get { lock (sync) return buffer.ToString(); } }
        public async Task ReadAsync(StreamReader reader, CancellationToken cancellation)
        {
            var block = new char[2048];
            try
            {
                int count;
                while ((count = await reader.ReadAsync(block.AsMemory(), cancellation).ConfigureAwait(false)) != 0)
                {
                    lock (sync)
                    {
                        int take = Math.Min(count, OutputLimit - buffer.Length);
                        buffer.Append(block, 0, take);
                        Truncated |= take != count;
                    }
                }
            }
            catch (OperationCanceledException) { } // Reads are cancelled when the command ends; keep the text so far.
            catch (IOException) { } // The pipe broke because the process was killed; keep the text so far.
        }
    }

    [SupportedOSPlatform("windows")]
    private sealed class CountdownDisplay : IDisposable
    {
        private readonly SafeFileHandle console;
        public CountdownDisplay()
        {
            FreeConsole();
            if (!AllocConsole()) throw new Win32Exception(Marshal.GetLastWin32Error(), "Countdown console unavailable; command refused.");
            console = CreateFileW("CONOUT$", 0x40000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
            if (console.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
            Show(0);
        }
        public void Show(int remaining)
        {
            string message = $"\rAuto-stop in {remaining,3}s | Close this window to stop the command.   ";
            SetConsoleTitleW($"AgentRules - auto-stop in {remaining}s");
            if (!WriteConsoleW(console, message, (uint)message.Length, out _, IntPtr.Zero))
                throw new Win32Exception(Marshal.GetLastWin32Error());
        }
        public void Dispose() => console.Dispose();

        [DllImport("kernel32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool AllocConsole();
        [DllImport("kernel32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool FreeConsole();
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool WriteConsoleW(SafeFileHandle output, string text, uint length, out uint written, IntPtr reserved);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetConsoleTitleW(string title);
    }
}
