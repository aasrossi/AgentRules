using System.ComponentModel;
using System.Security;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using ModelContextProtocol.Server;

namespace AgentRules.Tools;

/// <summary>Read-only measurements that prove what is on disk.</summary>
[McpServerToolType]
public static partial class FileMeasureTools
{
    private const int MaxFiles = 25;
    private const long MaxBytes = 16L * 1024 * 1024;

    [McpServerTool(Name = "measure_files", ReadOnly = true)]
    [Description("Measures up to 25 files from disk: lines, bytes, SHA256, BOM, line endings, tabs, " +
        "trailing spaces and placeholders. Each file may be 16 MiB at most.")]
    public static string MeasureFiles([Description("Fully qualified file paths.")] string[] paths)
    {
        if (paths is null || paths.Length == 0)
        {
            throw new ArgumentException("Pass at least one fully qualified file path.", nameof(paths));
        }

        if (paths.Length > MaxFiles)
        {
            throw new ArgumentException($"Pass at most {MaxFiles} files per call; split the list instead.", nameof(paths));
        }

        if (!Array.TrueForAll(paths, path => !string.IsNullOrWhiteSpace(path) && Path.IsPathFullyQualified(path)))
        {
            throw new ArgumentException("Every path must be fully qualified; pass the full path instead.", nameof(paths));
        }

        return string.Join(Environment.NewLine, paths.Select(Measure));
    }

    private static string Measure(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (stream.Length > MaxBytes)
            {
                return $"{path} | status=ERROR | reason=larger than 16 MiB";
            }

            byte[] bytes = new byte[stream.Length];
            stream.ReadExactly(bytes);
            return Describe(path, bytes);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return $"{path} | status=MISSING";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException
            or ArgumentException or NotSupportedException)
        {
            return $"{path} | status=ERROR | reason={ex.GetType().Name}";
        }
    }

    private static string Describe(string path, byte[] bytes)
    {
        ReadOnlySpan<byte> content = bytes;
        bool hasBom = content.StartsWith(Encoding.UTF8.Preamble)
            || content.StartsWith(Encoding.Unicode.Preamble)
            || content.StartsWith(Encoding.BigEndianUnicode.Preamble);

        using var reader = new StreamReader(new MemoryStream(bytes, writable: false), detectEncodingFromByteOrderMarks: true);
        string text = reader.ReadToEnd();

        // Designer files legitimately contain lines that are only "// ".
        bool isDesigner = path.EndsWith(".Designer.cs", StringComparison.OrdinalIgnoreCase);
        int lineCount = 0;
        int trailingSpaces = 0;
        int placeholders = 0;
        using var lines = new StringReader(text);
        while (lines.ReadLine() is { } line)
        {
            lineCount++;
            if (line.Length > 0 && line[^1] is ' ' or '\t' && !(isDesigner && line.TrimStart() == "// "))
            {
                trailingSpaces++;
            }

            placeholders += PlaceholderPattern().Count(line);
        }

        int crlf = text.AsSpan().Count("\r\n");
        int loneLf = text.AsSpan().Count('\n') - crlf;
        int tabs = text.AsSpan().Count('\t');
        return $"{path} | status=OK | lines={lineCount} | bytes={bytes.Length} " +
            $"| sha256={Convert.ToHexString(SHA256.HashData(bytes))} | BOM={(hasBom ? "yes" : "no")} " +
            $"| CRLF={crlf} | loneLF={loneLf} | tabs={tabs} | trailingSpaces={trailingSpaces} " +
            $"| placeholders={placeholders}";
    }

    [GeneratedRegex(@"\b(?:TODO|FIXME|NotImplementedException)\b")]
    private static partial Regex PlaceholderPattern();
}
