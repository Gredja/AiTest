using System.Text;
using System.Text.RegularExpressions;

namespace Gredja.Tools;

// ERROR:/WARNING:/PASS/FAIL lines are a parse contract: the /commit structure gate and
// skill-creator parity runs consume them verbatim — message wording must stay stable.
internal class SkillValidator
{
    private const int MaxDescriptionLength = 1024;
    private const int MaxBodyWords = 5000;
    private const int MinDescriptionLength = 40;
    private const int CompatibilityMinLength = 1;
    private const int CompatibilityMaxLength = 500;
    private const string SkillFileName = "SKILL.md";
    private const string FrontmatterDelimiter = "---";

    // Kebab-case slug: lowercase letters/digits joined by single dashes, e.g. `api-test-gen`.
    private static readonly Regex _kebabRegex = new("^[a-z0-9]+(-[a-z0-9]+)*$", RegexOptions.Compiled);
    // YAML frontmatter block: opening `---` line, body, closing `---` line — e.g. `---\nname: x\n---\n`.
    private static readonly Regex _frontmatterRegex = new(@"^---\s*\n(.*?)\n---\s*\n?", RegexOptions.Singleline);
    // Skill-relative reference path under `scripts/`, `references/` or `assets/`, e.g. `references/plan-gate.md`.
    private static readonly Regex _referenceRegex = new(@"(?:scripts|references|assets)/[\w./-]*\w");
    private static readonly string[] _reservedWords = ["claude", "anthropic"];
    private static readonly string[] _whenCues = ["use when", "use this", "use for", "trigger", "use it when"];

    private readonly List<string> _errors = [];
    private readonly List<string> _warnings = [];

    internal int Run(string skillDirectoryArgument)
    {
        _errors.Clear();
        _warnings.Clear();

        var skillDirectory = Path.GetFullPath(skillDirectoryArgument);
        if (!Directory.Exists(skillDirectory))
        {
            Console.WriteLine($"ERROR: not a directory: {skillDirectory}");

            return 2;
        }

        var folder = new DirectoryInfo(skillDirectory).Name;
        var entries = Directory.GetFileSystemEntries(skillDirectory)
            .Select(Path.GetFileName)
            .Where(name => name is not null)
            .Select(name => name!)
            .ToList();

        if (!_kebabRegex.IsMatch(folder))
        {
            _errors.Add($"folder name {Repr(folder)} is not kebab-case (lowercase, digits, hyphens only)");
        }

        if (!entries.Contains(SkillFileName))
        {
            var near = entries.FirstOrDefault(entry => entry.Equals("skill.md", StringComparison.OrdinalIgnoreCase));
            if (near is not null)
            {
                _errors.Add($"found {Repr(near)} — must be named exactly '{SkillFileName}' (case-sensitive)");
            }
            else
            {
                _errors.Add($"{SkillFileName} is missing");
            }

            Report();

            return 1;
        }

        if (entries.Any(entry => entry.Equals("readme.md", StringComparison.OrdinalIgnoreCase)))
        {
            _errors.Add($"README.md must not be inside the skill folder (put docs in {SkillFileName} or references/)");
        }

        var text = ReadNormalized(Path.Combine(skillDirectory, SkillFileName));

        var (fields, body) = ParseFrontmatter(text);
        if (fields is null)
        {
            _errors.Add($"frontmatter missing or malformed: {SkillFileName} must start with '{FrontmatterDelimiter}' delimited YAML");
            Report();

            return 1;
        }

        var frontmatterBlock = ExtractFrontmatterBlock(text);
        if (frontmatterBlock.Contains('<') || frontmatterBlock.Contains('>'))
        {
            _errors.Add("frontmatter contains XML angle brackets (< >) — forbidden for security");
        }

        ValidateName(fields, folder);
        ValidateDescription(fields);
        ValidateCompatibility(fields);

        var wordCount = body.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
        if (wordCount > MaxBodyWords)
        {
            _warnings.Add($"{SkillFileName} body is {wordCount} words (recommended max {MaxBodyWords}) — move detail to references/");
        }

        ValidateReferencedPaths(skillDirectory, body);

        Report();

        return _errors.Count > 0 ? 1 : 0;
    }

    private void ValidateName(IReadOnlyDictionary<string, string> fields, string folder)
    {
        var name = fields.GetValueOrDefault("name") ?? string.Empty;
        if (string.IsNullOrEmpty(name))
        {
            _errors.Add("frontmatter is missing required field 'name'");

            return;
        }

        if (!_kebabRegex.IsMatch(name))
        {
            _errors.Add($"name {Repr(name)} is not kebab-case");
        }

        if (name != folder)
        {
            _warnings.Add($"name {Repr(name)} does not match folder name {Repr(folder)}");
        }

        var loweredName = name.ToLowerInvariant();
        foreach (var reservedWord in _reservedWords.Where(loweredName.Contains))
        {
            _errors.Add($"name {Repr(name)} uses a reserved word ({string.Join('/', _reservedWords)})");
            break;
        }
    }

    private void ValidateDescription(IReadOnlyDictionary<string, string> fields)
    {
        var description = fields.GetValueOrDefault("description") ?? string.Empty;
        if (string.IsNullOrEmpty(description))
        {
            _errors.Add("frontmatter is missing required field 'description'");

            return;
        }

        if (description.Length > MaxDescriptionLength)
        {
            _errors.Add($"description is {description.Length} chars (max {MaxDescriptionLength})");
        }

        if (description.Length < MinDescriptionLength)
        {
            _warnings.Add($"description is very short ({description.Length} chars) — likely too vague to trigger");
        }

        var loweredDescription = description.ToLowerInvariant();
        if (!_whenCues.Any(loweredDescription.Contains))
        {
            _warnings.Add("description has no obvious WHEN clause (e.g. 'Use when ...') — add trigger conditions");
        }
    }

    private void ValidateCompatibility(IReadOnlyDictionary<string, string> fields)
    {
        var compatibility = fields.GetValueOrDefault("compatibility") ?? string.Empty;
        if (compatibility.Length > CompatibilityMaxLength)
        {
            _errors.Add($"compatibility must be {CompatibilityMinLength}-{CompatibilityMaxLength} chars (got {compatibility.Length})");
        }
    }

    private void ValidateReferencedPaths(string skillDirectory, string body)
    {
        foreach (Match match in _referenceRegex.Matches(body))
        {
            var relativePath = match.Value;
            var combinedPath = Path.Combine(skillDirectory, relativePath);
            if (!File.Exists(combinedPath) && !Directory.Exists(combinedPath))
            {
                _warnings.Add($"{SkillFileName} references {Repr(relativePath)} but it does not exist in the skill folder");
            }
        }
    }

    private (Dictionary<string, string>? Fields, string Body) ParseFrontmatter(string text)
    {
        if (!text.StartsWith(FrontmatterDelimiter, StringComparison.Ordinal))
        {
            return (null, text);
        }

        var match = _frontmatterRegex.Match(text);
        if (!match.Success)
        {
            return (null, text);
        }

        var fields = new Dictionary<string, string>();
        var continuation = new StringBuilder();
        string? currentKey = null;
        foreach (var line in match.Groups[1].Value.Split('\n'))
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            if (line.TrimStart().StartsWith('#'))
            {
                continue;
            }

            if (line.StartsWith(' ') || line.StartsWith('\t'))
            {
                if (currentKey is not null)
                {
                    continuation.Append(' ').Append(line.Trim());
                }

                continue;
            }

            FlushContinuation();

            var colonIndex = line.IndexOf(':');
            if (colonIndex < 0)
            {
                _warnings.Add($"frontmatter line has no key: {Repr(line)}");
                continue;
            }

            currentKey = line[..colonIndex].Trim();
            fields[currentKey] = line[(colonIndex + 1)..].Trim().Trim('"', '\'');
        }

        FlushContinuation();

        return (fields, text[(match.Index + match.Length)..]);

        void FlushContinuation()
        {
            if (currentKey is not null && continuation.Length > 0)
            {
                fields[currentKey] += continuation.ToString();
                continuation.Clear();
            }
        }
    }

    private static string ExtractFrontmatterBlock(string text)
    {
        var firstDelimiter = text.IndexOf(FrontmatterDelimiter, StringComparison.Ordinal);
        if (firstDelimiter < 0)
        {
            return string.Empty;
        }

        var secondDelimiter = text.IndexOf(FrontmatterDelimiter, firstDelimiter + FrontmatterDelimiter.Length, StringComparison.Ordinal);
        if (secondDelimiter < 0)
        {
            return string.Empty;
        }

        return text[(firstDelimiter + FrontmatterDelimiter.Length)..secondDelimiter];
    }

    private static string ReadNormalized(string path)
    {
        // Python reads text files with universal-newline translation; mirror it so line
        // splitting and parity diffs match the vendored script on CRLF worktrees.
        using var reader = new StreamReader(path, new UTF8Encoding(false), detectEncodingFromByteOrderMarks: false);

        return reader.ReadToEnd().Replace("\r\n", "\n").Replace("\r", "\n");
    }

    private static string Repr(string value)
    {
        var useDoubleQuotes = value.Contains('\'') && !value.Contains('"');
        var escaped = useDoubleQuotes
            ? value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal)
            : value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("'", "\\'", StringComparison.Ordinal);
        escaped = escaped.Replace("\n", "\\n", StringComparison.Ordinal)
            .Replace("\r", "\\r", StringComparison.Ordinal)
            .Replace("\t", "\\t", StringComparison.Ordinal);

        return useDoubleQuotes ? $"\"{escaped}\"" : $"'{escaped}'";
    }

    private void Report()
    {
        _errors.ForEach(message => Console.WriteLine($"ERROR: {message}"));
        _warnings.ForEach(message => Console.WriteLine($"WARNING: {message}"));

        var verdict = _errors.Count > 0 ? "FAIL" : "PASS";
        Console.WriteLine($"{verdict}: {_errors.Count} error(s), {_warnings.Count} warning(s)");
    }
}
