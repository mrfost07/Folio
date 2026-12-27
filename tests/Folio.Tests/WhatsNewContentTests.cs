using System.Text.Json;
using System.Xml.Linq;
using Folio.Services;

namespace Folio.Tests;

public sealed class WhatsNewContentTests
{
    /// <summary>Every release needs its own news: this fails until the steps are replaced.</summary>
    [Fact]
    public void TheScreen_DescribesTheVersionBeingBuilt()
    {
        string version = XDocument.Load(GetPath("src/Folio/Folio.csproj"))
            .Descendants("Version")
            .First()
            .Value;

        Assert.Equal(version, WhatsNewContent.Version);
        Assert.True(WhatsNewContent.Describes(version));
        Assert.False(WhatsNewContent.Describes("1.0.0"));
        Assert.False(WhatsNewContent.Describes(null));
    }

    [Fact]
    public void EveryStep_HasItsTexts()
    {
        using JsonDocument texts = JsonDocument.Parse(
            File.ReadAllText(GetPath("src/Folio/Strings/en-US.json")));

        Assert.NotEmpty(WhatsNewContent.Steps);
        Assert.All(WhatsNewContent.Steps, step =>
        {
            string?[] keys = [step.TitleKey, step.BodyKey, step.SettingsTextKey];
            Assert.All(keys.OfType<string>(), key =>
                Assert.False(string.IsNullOrWhiteSpace(texts.RootElement.GetProperty(key).GetString()), key));
            Assert.Equal(step.SettingsSection is null, step.SettingsTextKey is null);
        });
    }

    private static string GetPath(string relativePath)
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Folio.slnx")) &&
               !File.Exists(Path.Combine(directory.FullName, "Folio.sln")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        return Path.Combine(directory.FullName, relativePath);
    }
}
