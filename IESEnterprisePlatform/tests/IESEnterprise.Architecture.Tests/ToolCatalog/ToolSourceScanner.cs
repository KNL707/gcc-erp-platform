using System.Text;
using System.Text.RegularExpressions;

namespace IESEnterprise.Architecture.Tests.ToolCatalog;

/// <summary>
/// Source-text scanner for the four places an agent tool is declared. It reads .cs files as text, so the
/// Architecture.Tests project needs no reference to McpServer, AiOrchestration or Web.
/// </summary>
internal static class ToolSourceScanner
{
    /// <summary>Removes // and /* */ comments while leaving string, verbatim, raw and char literals intact.</summary>
    public static string StripComments(string src)
    {
        var sb = new StringBuilder(src.Length);
        var i = 0;
        while (i < src.Length)
        {
            var c = src[i];
            var next = i + 1 < src.Length ? src[i + 1] : '\0';

            if (c == '/' && next == '/')
            {
                while (i < src.Length && src[i] != '\n') i++;
                continue;
            }
            if (c == '/' && next == '*')
            {
                i += 2;
                while (i + 1 < src.Length && !(src[i] == '*' && src[i + 1] == '/')) i++;
                i = Math.Min(i + 2, src.Length);
                sb.Append(' ');
                continue;
            }
            if (c == '"')
            {
                var quotes = 0;
                while (i + quotes < src.Length && src[i + quotes] == '"') quotes++;
                if (quotes >= 3)
                {
                    var end = src.IndexOf(new string('"', quotes), i + quotes, StringComparison.Ordinal);
                    var stop = end < 0 ? src.Length : end + quotes;
                    sb.Append(src, i, stop - i);
                    i = stop;
                    continue;
                }
                var verbatim = (i > 0 && src[i - 1] == '@') || (i > 1 && src[i - 1] == '$' && src[i - 2] == '@');
                sb.Append(c);
                i++;
                while (i < src.Length)
                {
                    sb.Append(src[i]);
                    if (verbatim && src[i] == '"' && i + 1 < src.Length && src[i + 1] == '"') { sb.Append('"'); i += 2; continue; }
                    if (!verbatim && src[i] == '\\' && i + 1 < src.Length) { sb.Append(src[i + 1]); i += 2; continue; }
                    if (src[i] == '"') { i++; break; }
                    i++;
                }
                continue;
            }
            if (c == '\'')
            {
                sb.Append(c); i++;
                while (i < src.Length)
                {
                    sb.Append(src[i]);
                    if (src[i] == '\\' && i + 1 < src.Length) { sb.Append(src[i + 1]); i += 2; continue; }
                    if (src[i] == '\'') { i++; break; }
                    i++;
                }
                continue;
            }
            sb.Append(c);
            i++;
        }
        return sb.ToString();
    }

    /// <summary>
    /// Names from [McpServerTool(Name = "...")]. When Name is omitted, derive snake_case
    /// from the following method (CrmListLeads → crm_list_leads).
    /// Handles: async, generics, nullable, and attributes between tool and method.
    /// </summary>
    public static (IReadOnlyList<string> Named, IReadOnlyList<string> Unnamed) ExtractMcpTools(string src, string fileLabel)
    {
        var text = StripComments(src);
        var named = new List<string>();
        var unnamed = new List<string>();

        foreach (Match m in Regex.Matches(text, @"\bMcpServerTool\b(?:\s*\((?<args>[^)]*)\))?"))
        {
            var args = m.Groups["args"].Value;
            var nameMatch = Regex.Match(args, @"\bName\s*=\s*""(?<n>[^""]+)""");
            if (nameMatch.Success)
            {
                named.Add(nameMatch.Groups["n"].Value);
                continue;
            }

            // Skip attribute noise (Description, etc.) and find the next method signature.
            // Must allow async + generic return types — previous \S+ matched "async" and broke.
            var tail = text[(m.Index + m.Length)..];
            var methodMatch = Regex.Match(
                tail,
                @"public\s+static\s+(?:async\s+)?[\w.<>\[\]?,\s]+\s+(?<m>[A-Z]\w*)\s*\(",
                RegexOptions.Singleline);
            if (methodMatch.Success)
            {
                named.Add(PascalToSnake(methodMatch.Groups["m"].Value));
                continue;
            }

            unnamed.Add($"{fileLabel}: [McpServerTool] without an explicit Name near offset {m.Index}");
        }

        return (named, unnamed);
    }

    private static string PascalToSnake(string pascal) =>
        Regex.Replace(pascal, "([a-z0-9])([A-Z])", "$1_$2").ToLowerInvariant();

    /// <summary>Splits the executor's if (toolName == "x") chain into one text block per tool.</summary>
    public static Dictionary<string, string> SplitExecutorBlocks(string src)
    {
        var text = StripComments(src);
        var marks = Regex.Matches(text, @"toolName\s*==\s*""(?<n>[a-z0-9_]+)""");
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 0; i < marks.Count; i++)
        {
            var start = marks[i].Index;
            var end = i + 1 < marks.Count ? marks[i + 1].Index : text.Length;
            var name = marks[i].Groups["n"].Value;
            var block = text[start..end];
            result[name] = result.TryGetValue(name, out var prior) ? prior + "\n" + block : block;
        }
        return result;
    }

    /// <summary>Argument names the executor reads for one tool block.</summary>
    public static IReadOnlySet<string> ExecutorArgs(string block)
    {
        var args = new HashSet<string>(StringComparer.Ordinal);
        foreach (Match m in Regex.Matches(block, @"(?:GetProperty|TryGetProperty)\(\s*""(?<a>\w+)"""))
            args.Add(m.Groups["a"].Value);
        foreach (Match m in Regex.Matches(block, @"\bOpt(?:Guid|Str|Int|Bool|Dec|DateTimeOffset|DateOnly)\(\s*args\s*,\s*""(?<a>\w+)"""))
            args.Add(m.Groups["a"].Value);
        return args;
    }

    /// <summary>
    /// Catalog or registry file: every "prefix_name" literal starts a block that runs to the next such literal.
    /// </summary>
    public static Dictionary<string, string> BlocksByToolLiteral(string src, IReadOnlySet<string> toolPrefixes)
    {
        var text = StripComments(src);
        var matches = Regex.Matches(text, @"(?<!\w)""(?<n>[a-z][a-z0-9]*_[a-z0-9_]+)""(?!\w)")
            .Where(m => toolPrefixes.Contains(m.Groups["n"].Value[..m.Groups["n"].Value.IndexOf('_')]))
            .ToList();
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 0; i < matches.Count; i++)
        {
            var start = matches[i].Index;
            var end = i + 1 < matches.Count ? matches[i + 1].Index : text.Length;
            var name = matches[i].Groups["n"].Value;
            var block = text[start..end];
            result[name] = result.TryGetValue(name, out var prior) ? prior + "\n" + block : block;
        }
        return result;
    }

    /// <summary>True when the block mentions the argument as a quoted token.</summary>
    public static bool MentionsArg(string block, string arg) =>
        Regex.IsMatch(block, @"[""\\]" + Regex.Escape(arg) + @"[""\\]");
}
