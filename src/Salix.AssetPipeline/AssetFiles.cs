using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.Extensions.FileSystemGlobbing;

namespace Salix.AssetPipeline;

internal static partial class AssetFiles
{
    internal static StringComparer PathComparer => OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    internal static string Resolve(string directory, string input)
    {
        if (string.IsNullOrWhiteSpace(input) || Path.IsPathRooted(input))
        {
            throw new InvalidDataException(SR.RelativePathExpected(input));
        }
        return Path.GetFullPath(input, directory);
    }

    internal static string ValidateKey(string key)
    {
        foreach (string part in key.Split('/'))
        {
            if (part.Length == 0 || part.EndsWith('.') || part.EndsWith(' ') ||
                part.IndexOfAny(['\\', ':', '*', '?', '"', '<', '>', '|']) >= 0 || part.Any(char.IsControl))
            {
                throw new InvalidDataException(SR.ResourceKeyInvalid(key));
            }
        }
        return key;
    }

    internal static string Relative(string root, string path) => Path.GetRelativePath(root, path).Replace('\\', '/');

    internal static IEnumerable<string> Glob(string directory, string pattern)
    {
        (string root, string include) = SplitPattern(directory, pattern);
        return Match(root, [include], []);
    }

    internal static IEnumerable<(string Root, string Path)> SelectFiles(string directory, JsonNode source, bool perFile)
    {
        string root;
        string[] include;
        string[] exclude;
        if (source is JsonObject selector)
        {
            if (perFile)
            {
                selector.AllowOnly("root", "include", "exclude", "key");
            }
            else
            {
                selector.AllowOnly("root", "include", "exclude");
            }
            root = Resolve(directory, selector.Text("root"));
            include = Patterns(selector["include"]);
            exclude = selector.ContainsKey("exclude") ? Patterns(selector["exclude"]) : [];
        }
        else
        {
            string pattern = source.GetValue<string>();
            if (!pattern.Contains('*'))
            {
                string path = Resolve(directory, pattern);
                yield return (Path.GetDirectoryName(path)!, path);
                yield break;
            }
            (root, string glob) = SplitPattern(directory, pattern);
            include = [glob];
            exclude = [];
        }

        foreach (string file in Match(root, include, exclude))
        {
            yield return (root, file);
        }
    }

    private static string[] Patterns(JsonNode? node)
    {
        if (node is JsonValue)
        {
            return [node.GetValue<string>()];
        }
        if (node is not JsonArray array || array.Count == 0)
        {
            throw new InvalidDataException(SR.GlobSelectorExpected);
        }
        return array.Select(item => item?.GetValue<string>() ?? throw new InvalidDataException(SR.GlobPatternEmpty)).ToArray();
    }

    private static (string Root, string Pattern) SplitPattern(string directory, string pattern)
    {
        pattern = pattern.Replace('\\', '/');
        int slash = pattern.LastIndexOf('/', pattern.IndexOf('*'));
        return (slash < 0 ? directory : Resolve(directory, pattern[..(slash + 1)]), pattern[(slash + 1)..]);
    }

    private static IEnumerable<string> Match(string root, string[] include, string[] exclude)
    {
        foreach (string pattern in include.Concat(exclude))
        {
            if (string.IsNullOrWhiteSpace(pattern) || Path.IsPathRooted(pattern) || pattern.Split('/', '\\').Contains(".."))
            {
                throw new InvalidDataException(SR.GlobPatternInvalid(pattern, root));
            }
        }
        Matcher matcher = new(StringComparison.Ordinal);
        matcher.AddIncludePatterns(include);
        matcher.AddExcludePatterns(exclude);
        return Directory.Exists(root) ? matcher.GetResultsInFullPath(root).Order(StringComparer.Ordinal) : [];
    }

    internal static string ValidateTemplate(string template)
    {
        if (Placeholder().Replace(template, "").IndexOfAny(['{', '}']) >= 0)
        {
            throw new InvalidDataException(SR.PerFileKeyTemplateInvalid(template));
        }
        return ValidateKey(template);
    }

    internal static string ExpandKey(string template, string file)
        => Placeholder().Replace(template, match => match.Value switch
        {
            "{path}" => Path.ChangeExtension(file, null),
            "{name}" => Path.GetFileNameWithoutExtension(file),
            "{ext}" => Path.GetExtension(file).TrimStart('.'),
            _ => file
        });

    [GeneratedRegex(@"\{(?:path|name|ext|file)\}")]
    private static partial Regex Placeholder();
}
