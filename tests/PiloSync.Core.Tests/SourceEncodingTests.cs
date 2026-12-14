using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace PiloSync.Core.Tests;

public class SourceEncodingTests
{
    private static string SolutionDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "PiloSync.sln")))
            directory = directory.Parent;
        Assert.NotNull(directory);
        return directory.FullName;
    }

    [Fact]
    public void ResourceValuesDoNotContainCorruption()
    {
        var strings = Path.Combine(SolutionDirectory(), "src", "PiloSync.Cli", "Strings");
        var errors = new List<string>();
        foreach (var file in Directory.EnumerateFiles(strings, "*.resx", SearchOption.AllDirectories))
            foreach (var data in XDocument.Load(file).Root!.Elements("data"))
            {
                string value = (string?)data.Element("value") ?? "";
                if (value.Contains("??") || (file.EndsWith(".ja.resx", StringComparison.OrdinalIgnoreCase) && value.Contains('\uFFFD')))
                    errors.Add($"{file}: {data.Attribute("name")?.Value}");
            }
        Assert.True(errors.Count == 0, string.Join(Environment.NewLine, errors));
    }

    [Fact]
    public void JapaneseAndNeutralResourceKeysMatch()
    {
        var strings = Path.Combine(SolutionDirectory(), "src", "PiloSync.Cli", "Strings");
        var files = Directory.EnumerateFiles(strings, "*.resx", SearchOption.AllDirectories).ToArray();
        var neutral = files.Select(file => file.EndsWith(".ja.resx", StringComparison.OrdinalIgnoreCase) ? file[..^8] + ".resx" : file).Distinct().ToArray();
        foreach (var file in neutral)
        {
            string japanese = file[..^5] + ".ja.resx";
            Assert.True(File.Exists(file), $"Missing {file}");
            Assert.True(File.Exists(japanese), $"Missing {japanese}");
            static string[] Keys(string path) => XDocument.Load(path).Root!.Elements("data").Select(data => (string)data.Attribute("name")!).OrderBy(key => key, StringComparer.Ordinal).ToArray();
            Assert.Equal(Keys(file), Keys(japanese));
            static Dictionary<string, string> Values(string path) => XDocument.Load(path).Root!.Elements("data").ToDictionary(data => (string)data.Attribute("name")!, data => (string?)data.Element("value") ?? "");
            static int[] Arguments(string value) => Regex.Matches(value, @"(?<!\{)\{(\d+)(?:[,\:][^{}]*)?\}(?!\})").Select(match => int.Parse(match.Groups[1].Value)).Distinct().Order().ToArray();
            var englishValues = Values(file);
            var japaneseValues = Values(japanese);
            foreach (var key in englishValues.Keys)
                Assert.True(Arguments(englishValues[key]).SequenceEqual(Arguments(japaneseValues[key])), $"Format arguments differ: {file}, {key}");
        }
    }

    [Fact]
    public void JapaneseInstallerMessagesDoNotContainCorruption()
    {
        string section = "";
        var errors = new List<string>();
        foreach (string line in File.ReadLines(Path.Combine(SolutionDirectory(), "installer", "PiloSync.iss"), new UTF8Encoding(false, true)))
        {
            string trimmed = line.Trim();
            if (trimmed.StartsWith('[') && trimmed.EndsWith(']')) section = trimmed;
            else if ((section == "[CustomMessages]" || section == "[Messages]") && trimmed.StartsWith("japanese.", StringComparison.OrdinalIgnoreCase) && trimmed.Contains("??")) errors.Add(line);
        }
        Assert.True(errors.Count == 0, string.Join(Environment.NewLine, errors));
    }

    [Fact]
    public void SourceFilesDoNotContainMojibake()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !Directory.Exists(Path.Combine(directory.FullName, "PalmSync", "src"))
            && !(File.Exists(Path.Combine(directory.FullName, "PiloSync.sln")) && Directory.Exists(Path.Combine(directory.FullName, "src"))))
            directory = directory.Parent;

        Assert.NotNull(directory);
        var source = Directory.Exists(Path.Combine(directory.FullName, "PalmSync", "src"))
            ? Path.Combine(directory.FullName, "PalmSync", "src") : Path.Combine(directory.FullName, "src");
        var utf8 = new UTF8Encoding(false, true);
        var tokens = new Regex("//[^\\r\\n]*|/\\*[\\s\\S]*?\\*/|'(?:\\\\.|[^'\\\\])*'|(?<literal>\\$?@\"(?:\"\"|[^\"])*\"|@\\$\"(?:\"\"|[^\"])*\"|\\$?\"(?:\\\\.|[^\"\\\\])*\")");
        var errors = new List<string>();

        foreach (var file in Directory.EnumerateFiles(source, "*.cs", SearchOption.AllDirectories))
        {
            string text;
            try { text = File.ReadAllText(file, utf8); }
            catch (DecoderFallbackException) { errors.Add($"{file}: invalid UTF-8"); continue; }

            if (text.Contains('\uFFFD')) errors.Add($"{file}: U+FFFD");
            foreach (Match match in tokens.Matches(text))
                if (match.Groups["literal"].Success && match.Value.Contains("???"))
                    errors.Add($"{file}:{text.AsSpan(0, match.Index).Count('\n') + 1}: three consecutive question marks in a string");
        }

        Assert.True(errors.Count == 0, string.Join(Environment.NewLine, errors));
    }
}
