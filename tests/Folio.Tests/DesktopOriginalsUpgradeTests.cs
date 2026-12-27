using Folio.Models;
using Folio.Services;

namespace Folio.Tests;

public sealed class DesktopOriginalsUpgradeTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("folio-originals-upgrade-").FullName;
    private readonly List<string> _recycled = [];
    private readonly SettingsService _settings;
    private readonly WidgetConfig _apps;
    private readonly WidgetConfig _games;
    private DesktopGroupingPreferences? _restored;
    private bool _canRecycle = true;

    public DesktopOriginalsUpgradeTests()
    {
        _settings = new SettingsService(Path.Combine(_root, "settings"));
        _apps = AddWidget("Apps");
        _games = AddWidget("Games");
    }

    private string RecordPath => Path.Combine(_root, "grouped-desktop-originals.json");

    [Fact]
    public async Task ShowsTheOriginalAndTakesTheShortcutsPlace()
    {
        GroupedDesktopOriginal entry = Group("Editor.exe", _apps);
        _apps.Items.Add(new WidgetItemConfig { Path = entry.LinkPath, SortOrder = 4 });
        await SaveRecordAsync(entry);

        var result = await RunAsync();

        Assert.Equal(new DesktopOriginalsUpgrade.Result(1, 1, 1, 0), result);
        Assert.False(File.GetAttributes(entry.Original.Path).HasFlag(FileAttributes.Hidden));
        Assert.Equal([entry.Original.Path], WidgetLinkedItems.Get(_apps));
        WidgetItemConfig item = Assert.Single(_apps.Items);
        Assert.Equal(entry.Original.Path, item.Path);
        Assert.Equal(4, item.SortOrder);
        Assert.Equal([entry.LinkPath], _recycled);
        Assert.Equal(new DesktopGroupingPreferences(true, true), _restored);
        Assert.False(File.Exists(RecordPath));
        Assert.Null(await RunAsync());
    }

    [Fact]
    public async Task AnItemGroupedTwiceEndsUpInItsNewestWidgetOnly()
    {
        GroupedDesktopOriginal first = Group("Editor.exe", _apps);
        GroupedDesktopOriginal second = first with { WidgetId = _games.Id };
        second = Track(second, Path.Combine(_games.MappedFolderPath!, "Editor.lnk"));
        await SaveRecordAsync(first, second);

        await RunAsync();

        Assert.Empty(WidgetLinkedItems.Get(_apps));
        Assert.Equal([first.Original.Path], WidgetLinkedItems.Get(_games));
        Assert.Equal([first.LinkPath, second.LinkPath], _recycled);
    }

    [Fact]
    public async Task AShortcutWhoseOriginalIsGoneIsLeftAlone()
    {
        GroupedDesktopOriginal entry = Group("Editor.exe", _apps);
        File.SetAttributes(entry.Original.Path, FileAttributes.Normal);
        File.Delete(entry.Original.Path);
        await SaveRecordAsync(entry);

        await RunAsync();

        Assert.Empty(_recycled);
        Assert.True(File.Exists(entry.LinkPath));
        Assert.Empty(WidgetLinkedItems.Get(_apps));
    }

    [Fact]
    public async Task AShortcutTheUserChangedIsLeftAlone()
    {
        GroupedDesktopOriginal entry = Group("Editor.exe", _apps);
        File.WriteAllText(entry.LinkPath, "edited by the user");
        File.SetLastWriteTimeUtc(entry.LinkPath, entry.LinkWriteTime.AddMinutes(5));
        await SaveRecordAsync(entry);

        await RunAsync();

        Assert.Empty(_recycled);
        Assert.False(File.GetAttributes(entry.Original.Path).HasFlag(FileAttributes.Hidden));
        Assert.Empty(WidgetLinkedItems.Get(_apps));
    }

    [Fact]
    public async Task AShortcutThatCannotBeRecycledIsRetriedWithoutMovingTheItemBack()
    {
        GroupedDesktopOriginal entry = Group("Editor.exe", _apps);
        await SaveRecordAsync(entry);
        _canRecycle = false;
        Assert.Equal(1, (await RunAsync())!.Unfinished);
        Assert.True(File.Exists(RecordPath));
        WidgetLinkedItems.Assign(_settings, _games, [entry.Original.Path], []);

        _canRecycle = true;
        await RunAsync();

        Assert.Equal([entry.LinkPath], _recycled);
        Assert.Empty(WidgetLinkedItems.Get(_apps));
        Assert.Equal([entry.Original.Path], WidgetLinkedItems.Get(_games));
        Assert.False(File.Exists(RecordPath));
    }

    public void Dispose()
    {
        foreach (string file in Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(_root, recursive: true);
    }

    private Task<DesktopOriginalsUpgrade.Result?> RunAsync() => new DesktopOriginalsUpgrade(
        _settings,
        RecordPath,
        path =>
        {
            if (!_canRecycle)
            {
                return Task.FromResult(false);
            }

            _recycled.Add(path);
            File.Delete(path);
            return Task.FromResult(true);
        },
        preferences =>
        {
            _restored = preferences;
            return true;
        }).RunAsync();

    private Task SaveRecordAsync(params GroupedDesktopOriginal[] entries) =>
        new DesktopOriginalsStore(RecordPath).SaveAsync(
            new(true, new DesktopGroupingPreferences(true, true), entries));

    private GroupedDesktopOriginal Group(string name, WidgetConfig widget)
    {
        string original = Path.Combine(
            Directory.CreateDirectory(Path.Combine(_root, "Desktop")).FullName,
            name);
        File.WriteAllText(original, name);
        var candidate = Assert.IsType<DesktopOriginalCandidate>(DesktopOriginalFile.Capture(original));
        Assert.True(DesktopOriginalFile.TrySetHidden(candidate, hidden: true));
        return Track(
            new(candidate, widget.Id, string.Empty, default, default),
            Path.Combine(widget.MappedFolderPath!, Path.ChangeExtension(name, ".lnk")));
    }

    private static GroupedDesktopOriginal Track(GroupedDesktopOriginal entry, string link)
    {
        File.WriteAllText(link, "shortcut");
        var identity = FileService.TryCaptureSourceIdentity(link)!.Value;
        return entry with
        {
            LinkPath = link,
            LinkIdentity = DesktopOriginalIdentity.From(identity)!.Value,
            LinkWriteTime = identity.LastWriteTimeUtc
        };
    }

    private WidgetConfig AddWidget(string name)
    {
        var widget = new WidgetConfig
        {
            Name = name,
            WidgetKind = WidgetKind.File,
            MappedFolderPath = Directory.CreateDirectory(Path.Combine(_root, name)).FullName
        };
        _settings.Settings.Widgets.Add(widget);
        return widget;
    }
}
