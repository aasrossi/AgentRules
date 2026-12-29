using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Security;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace AgentRules.Gate;

/// <summary>
/// Refuses MCP tool calls until the current rules have been read since the calling server started.
/// The stamp file is user-writable, so this is a reminder gate, not a security boundary.
/// </summary>
public static class RulesGate
{
    private const char Separator = '|';
    private const string StampFolder = "AgentRules";
    private const string StampFile = "rules_read.stamp";

    private const string RefusalMessage =
        "BLOCKED by the AgentRules gate: the current rules have not been read since this server started. " +
        "Call get_agent_rules (AgentRules), read all of it, then retry this tool.";

    private static readonly string[] ReaderProcessNames = ["AgentRules", "dotnet"];

    /// <summary>Records that this process has read the rules.</summary>
    /// <returns>Null on success; otherwise the reason the stamp was not written.</returns>
    public static string? MarkRead(string checkword)
    {
        if (string.IsNullOrWhiteSpace(checkword) || checkword.Contains(Separator))
        {
            return "Gate stamp not written: the checkword is empty or contains '|'.";
        }

        string? path = GetStampPath();
        if (path is null)
        {
            return "Gate stamp not written: the LocalApplicationData folder is not available.";
        }

        string tempPath = string.Create(CultureInfo.InvariantCulture, $"{path}.{Environment.ProcessId}.tmp");
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var self = Process.GetCurrentProcess();
            string stamp = string.Join(
                Separator,
                self.Id.ToString(CultureInfo.InvariantCulture),
                self.StartTime.ToUniversalTime().Ticks.ToString(CultureInfo.InvariantCulture),
                DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture),
                checkword);
            File.WriteAllText(tempPath, stamp);
            File.Move(tempPath, path, overwrite: true);
            return null;
        }
        catch (Exception ex) when (IsExpectedFailure(ex))
        {
            return $"Gate stamp not written to %LOCALAPPDATA%\\{StampFolder}\\{StampFile} " +
                $"({ex.GetType().Name}).{RemoveTempFile(tempPath)}";
        }
    }

    /// <summary>True only when every stamp check passes; any doubt closes the gate.</summary>
    public static bool IsRead(string expectedCheckword) => FindProblem(expectedCheckword) is null;

    /// <summary>States whether the gate is open and, if closed, why.</summary>
    public static string Describe(string expectedCheckword)
    {
        string? problem = FindProblem(expectedCheckword);
        return problem is null
            ? "GATE OPEN: the current rules were read by a live AgentRules process."
            : $"GATE CLOSED: {problem}. Call get_agent_rules.";
    }

    /// <summary>Call-tool filter that refuses every non-exempt tool while the gate is closed.</summary>
    public static McpRequestFilter<CallToolRequestParams, CallToolResult> Filter(
        string expectedCheckword, params string[] exemptTools)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(expectedCheckword);
        ArgumentNullException.ThrowIfNull(exemptTools);

        return next => async (request, cancellationToken) =>
        {
            string? name = request.Params?.Name;
            if ((name is not null && exemptTools.Contains(name, StringComparer.Ordinal)) || IsRead(expectedCheckword))
            {
                return await next(request, cancellationToken);
            }

            return new CallToolResult
            {
                IsError = true,
                Content = [new TextContentBlock { Text = RefusalMessage }]
            };
        };
    }

    private static string? FindProblem(string expectedCheckword)
    {
        string? path = GetStampPath();
        if (path is null)
        {
            return "the LocalApplicationData folder is not available";
        }

        try
        {
            if (!File.Exists(path))
            {
                return "no stamp file";
            }

            string[] parts = ReadStamp(path).Split(Separator);
            if (parts.Length != 4
                || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int processId)
                || !long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out long startTicks)
                || !long.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out long writtenTicks))
            {
                return "the stamp is malformed";
            }

            if (!string.Equals(parts[3], expectedCheckword, StringComparison.Ordinal))
            {
                return "the checkword does not match the current rules";
            }

            using var self = Process.GetCurrentProcess();
            if (writtenTicks < self.StartTime.ToUniversalTime().Ticks)
            {
                return "this server started after the rules were read";
            }

            return FindReaderProblem(processId, startTicks);
        }
        catch (Exception ex) when (IsExpectedFailure(ex))
        {
            return $"the stamp could not be verified ({ex.GetType().Name})";
        }
    }

    private static string? FindReaderProblem(int processId, long startTicks)
    {
        using var reader = Process.GetProcessById(processId);
        if (reader.HasExited || reader.StartTime.ToUniversalTime().Ticks != startTicks)
        {
            return "the process that read the rules is gone";
        }

        return ReaderProcessNames.Contains(reader.ProcessName, StringComparer.OrdinalIgnoreCase)
            ? null
            : "the stamp was not written by an AgentRules process";
    }

    // FileShare.Delete lets another server replace the stamp while this one is reading it.
    private static string ReadStamp(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var text = new StreamReader(stream);
        return text.ReadToEnd();
    }

    private static string? GetStampPath()
    {
        string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return root.Length == 0 ? null : Path.Combine(root, StampFolder, StampFile);
    }

    private static string RemoveTempFile(string tempPath)
    {
        try
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }

            return string.Empty;
        }
        catch (Exception ex) when (IsExpectedFailure(ex))
        {
            return $" A temp file was left behind ({ex.GetType().Name}).";
        }
    }

    private static bool IsExpectedFailure(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or SecurityException or ArgumentException
            or InvalidOperationException or NotSupportedException or Win32Exception;
}
