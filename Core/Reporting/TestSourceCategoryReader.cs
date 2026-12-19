using System.Text.RegularExpressions;
using Core.Logging;

namespace Core.Reporting;

internal static class TestSourceCategoryReader
{
    private const string CSharpFileSearchPattern = "*.cs";
    private const string TestMethodMarker = "[Test]";
    private const string ObjFolderName = "obj";
    private const string BinFolderName = "bin";

    private static readonly string[] _serviceCategories = ["JsonPlaceholder", "GitHub", "GitHubE2E"];

    // Matches `public [modifiers] class Name` declarations — captures the class name
    private static readonly Regex _classRegex = new(
        @"public\s+(?:sealed\s+|abstract\s+|static\s+|partial\s+)*class\s+(\w+)", RegexOptions.Compiled);

    // Matches `public [async] Task[<T>] MethodName` and `public void MethodName` signatures
    private static readonly Regex _methodRegex = new(
        @"public\s+(?:async\s+)?(?:Task(?:<[^>]+>)?|void)\s+(\w+)", RegexOptions.Compiled);

    // Matches [Category("Value")] attributes — captures the category value
    private static readonly Regex _categoryRegex = new(@"Category\(""(\w+)""\)", RegexOptions.Compiled);

    internal static Dictionary<string, Queue<(string Fixture, string Category)>> Read(string root)
    {
        var categories = new Dictionary<string, Queue<(string Fixture, string Category)>>();

        foreach (var sourcePath in EnumerateTestSources(root))
        {
            CollectFromFile(sourcePath, categories);
        }

        return categories;
    }

    private static IEnumerable<string> EnumerateTestSources(string root) =>
        new[] { Path.Combine(root, "Api"), Path.Combine(root, "E2E") }
            .SelectMany(directory => Directory.EnumerateFiles(directory, CSharpFileSearchPattern, SearchOption.AllDirectories))
            .Where(path => !IsBuildOutput(path))
            .OrderBy(path => path, StringComparer.Ordinal);

    private static bool IsBuildOutput(string path) =>
        path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .Any(segment => segment is ObjFolderName or BinFolderName);

    private static void CollectFromFile(string sourcePath, Dictionary<string, Queue<(string Fixture, string Category)>> categories)
    {
        var content = File.ReadAllText(sourcePath);
        if (!content.Contains(TestMethodMarker))
        {
            return;
        }

        var classMatch = _classRegex.Match(content);
        if (!classMatch.Success)
        {
            return;
        }

        var className = classMatch.Groups[1].Value;
        var chunks = content.Split(TestMethodMarker);

        foreach (var chunk in chunks.Skip(1))
        {
            CollectFromChunk(chunk, className, categories);
        }
    }

    private static void CollectFromChunk(
        string chunk,
        string className,
        Dictionary<string, Queue<(string Fixture, string Category)>> categories)
    {
        var methodMatch = _methodRegex.Match(chunk);
        if (!methodMatch.Success)
        {
            return;
        }

        var categoryText = ReadCategoryText(chunk);
        var methodName = methodMatch.Groups[1].Value;

        if (!categories.TryGetValue(methodName, out var queue))
        {
            queue = new Queue<(string Fixture, string Category)>();
            categories[methodName] = queue;
        }

        queue.Enqueue((className, categoryText));
    }

    private static string ReadCategoryText(string chunk)
    {
        var categoryNames = _categoryRegex.Matches(chunk)
            .Select(match => match.Groups[1].Value)
            .Where(name => !_serviceCategories.Contains(name))
            .ToArray();

        return categoryNames.Length == 0 ? OutcomeMarker.Unknown : string.Join(", ", categoryNames);
    }
}
