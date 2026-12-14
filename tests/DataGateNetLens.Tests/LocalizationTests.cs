using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using DataGateNetLens.App.Localization;
using DataGateNetLens.Installer;
using Xunit;

namespace DataGateNetLens.Tests;

public partial class LocalizationTests
{
    [Fact]
    public void Every_text_exists_in_both_languages_with_the_same_placeholders()
    {
        foreach (var (key, (en, ru)) in Strings.All.Concat(InstallerText.All))
        {
            Assert.False(string.IsNullOrWhiteSpace(en) || string.IsNullOrWhiteSpace(ru), key);
            Assert.True(Placeholders(en) == Placeholders(ru), key);
            Assert.False(Cyrillic().IsMatch(en), key);
        }
    }

    // A key with a typo would show up on screen as the key itself.
    [Fact]
    public void Markup_and_code_use_only_known_keys()
    {
        var source = Path.Combine(Path.GetDirectoryName(ThisFile())!, "..", "..", "src");
        var app = Keys(Path.Combine(source, "DataGateNetLens.App"), AppKey());
        var setup = Keys(Path.Combine(source, "DataGateNetLens.Installer"), SetupKey());

        Assert.NotEmpty(app);
        Assert.NotEmpty(setup);
        Assert.All(app, key => Assert.True(Strings.All.ContainsKey(key), key));
        Assert.All(setup, key => Assert.True(InstallerText.All.ContainsKey(key), key));
    }

    private static string ThisFile([CallerFilePath] string path = "") => path;

    private static List<string> Keys(string project, Regex pattern) =>
        [.. new[] { "*.cs", "*.axaml" }
            .SelectMany(mask => Directory.EnumerateFiles(project, mask, SearchOption.AllDirectories))
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .SelectMany(file => pattern.Matches(File.ReadAllText(file)))
            .Select(m => m.Groups[1].Value)];

    private static string Placeholders(string text) =>
        string.Join(',', Placeholder().Matches(text).Select(m => m.Value).Order());

    [GeneratedRegex(@"\{\d")]
    private static partial Regex Placeholder();

    [GeneratedRegex("[А-Яа-яЁё]")]
    private static partial Regex Cyrillic();

    [GeneratedRegex(@"(?:\{l:T |Strings\.[TF]\("")([A-Za-z0-9]+)")]
    private static partial Regex AppKey();

    [GeneratedRegex(@"InstallerText\.T\(""([A-Za-z0-9]+)""")]
    private static partial Regex SetupKey();
}
