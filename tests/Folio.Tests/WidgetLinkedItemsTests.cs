using Folio.Models;
using Folio.Services;

namespace Folio.Tests;

public sealed class WidgetLinkedItemsTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("folio-links-").FullName;
    private readonly SettingsService _settings;
    private readonly WidgetConfig _apps;
    private readonly WidgetConfig _games;

    public WidgetLinkedItemsTests()
    {
        _settings = new SettingsService(Path.Combine(_root, "settings"));
        _apps = AddWidget("Apps");
        _games = AddWidget("Games");
    }

    [Fact]
    public void MovingAnItemBetweenWidgetsChangesOnlyItsOwner()
    {
        string file = CreateFile("Desktop", "Editor.lnk");
        byte[] before = File.ReadAllBytes(file);
        Link(_apps, file);
        _apps.Items.Add(new WidgetItemConfig { Path = file });
        _apps.FileAddedAtByPath = new() { [file] = DateTimeOffset.Now };

        Link(_games, file);

        Assert.Equal([file], WidgetLinkedItems.Get(_games));
        Assert.Empty(WidgetLinkedItems.Get(_apps));
        Assert.Empty(_apps.Items);
        Assert.Empty(_apps.FileAddedAtByPath!);
        Assert.Equal(before, File.ReadAllBytes(file));
        Assert.Equal([file], Directory.GetFiles(Path.GetDirectoryName(file)!));
        Assert.Empty(Directory.GetFileSystemEntries(_apps.MappedFolderPath!));
        Assert.Empty(Directory.GetFileSystemEntries(_games.MappedFolderPath!));
    }

    [Fact]
    public void AFileInAWidgetsOwnFolderReturnsWithoutAReference()
    {
        string file = CreateFile("Apps", "Tool.lnk");
        Link(_games, file);
        Assert.Contains(file, WidgetLinkedItems.GetClaimedByOthers(_settings.Settings.Widgets, _apps.Id));

        Link(_apps, file);

        Assert.Empty(WidgetLinkedItems.Get(_apps));
        Assert.Empty(WidgetLinkedItems.Get(_games));
        Assert.Empty(WidgetLinkedItems.GetAll(_settings.Settings.Widgets));
        Assert.True(File.Exists(file));
    }

    [Fact]
    public void AddingTheSameItemTwiceKeepsOneReference()
    {
        string file = CreateFile("Desktop", "Editor.lnk");
        Link(_apps, file);
        Link(_apps, file.ToUpperInvariant(), file);
        Assert.Single(WidgetLinkedItems.Get(_apps));
    }

    [Fact]
    public void ReleasingAnItemReportsOnlyWhatWasShown()
    {
        string file = CreateFile("Desktop", "Editor.lnk");
        Link(_apps, file);
        Assert.Equal(
            [file],
            WidgetLinkedItems.Release(_settings, _apps, [file, Path.Combine(_root, "other.txt")]));
        Assert.Null(_apps.LinkedItemPaths);
        Assert.True(File.Exists(file));
    }

    [Fact]
    public void ADisabledWidgetDoesNotHideAnItemEverywhere()
    {
        string file = CreateFile("Apps", "Tool.lnk");
        Link(_games, file);
        _games.IsDisabled = true;
        Assert.Empty(WidgetLinkedItems.GetClaimedByOthers(_settings.Settings.Widgets, _apps.Id));
    }

    [Fact]
    public void RenamingAFolderUpdatesEveryWidgetThatShowsSomethingInIt()
    {
        string file = CreateFile("Apps", "Tool.lnk");
        Link(_games, file);
        string renamed = Path.Combine(_root, "Programs");
        _apps.Items.Add(new WidgetItemConfig { Path = Path.Combine(_apps.MappedFolderPath!, "a.txt") });

        IReadOnlyList<WidgetConfig> changed = WidgetLinkedItems.RebaseFolder(
            _settings.Settings.Widgets,
            _apps.MappedFolderPath!,
            renamed);

        Assert.Equal([_apps, _games], changed);
        Assert.Equal([Path.Combine(renamed, "Tool.lnk")], WidgetLinkedItems.Get(_games));
        Assert.Equal(Path.Combine(renamed, "a.txt"), Assert.Single(_apps.Items).Path);
    }

    [Fact]
    public void AMissingItemIsForgottenOnlyAfterAWhile()
    {
        string path = Path.Combine(_root, "gone.txt");
        DateTimeOffset start = DateTimeOffset.Now;
        Assert.Empty(WidgetLinkedItems.UpdateMissing(_apps, [path], start, out bool changed));
        Assert.True(changed);
        Assert.Empty(WidgetLinkedItems.UpdateMissing(_apps, [path], start.AddDays(29), out changed));
        Assert.False(changed);
        Assert.Equal(
            [path],
            WidgetLinkedItems.UpdateMissing(_apps, [path], start.AddDays(30), out _));
        Assert.Empty(WidgetLinkedItems.UpdateMissing(_apps, [], start.AddDays(30), out changed));
        Assert.True(changed);
        Assert.Null(_apps.LinkedItemsMissingSince);
    }

    [Theory]
    [InlineData(@"C:\", false)]
    [InlineData(@"\\server\share", false)]
    [InlineData("relative.txt", false)]
    [InlineData("", false)]
    [InlineData(@"C:\Tools\", true)]
    public void OnlyItemsInsideAFolderCanBeShownInPlace(string path, bool expected) =>
        Assert.Equal(expected, WidgetLinkedItems.TryNormalize(path, out _));

    [Fact]
    public async Task LinksSurviveARestart()
    {
        string file = CreateFile("Desktop", "Editor.lnk");
        Link(_apps, file);
        Assert.True(await _settings.SaveCheckedAsync());

        var reloaded = new SettingsService(Path.Combine(_root, "settings"));
        await reloaded.LoadAsync();

        WidgetConfig widget = reloaded.Settings.Widgets.Single(candidate => candidate.Id == _apps.Id);
        Assert.Equal([file], WidgetLinkedItems.Get(widget));
    }

    [Fact]
    public async Task WatchersAreSharedPerFolderAndReportRenames()
    {
        string file = CreateFile("Desktop", "Editor.lnk");
        string folder = Path.GetDirectoryName(file)!;
        string renamed = Path.Combine(folder, "Editor 2.lnk");
        var watcher = new LinkedFolderWatcher();
        var seen = new TaskCompletionSource<LinkedFolderChange>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        using (watcher.Subscribe(folder, change =>
               {
                   if (change.RenamedTo is not null)
                   {
                       seen.TrySetResult(change);
                   }
               }))
        using (watcher.Subscribe(folder.ToUpperInvariant(), _ => { }))
        {
            Assert.Equal(1, watcher.ActiveFolderCount);
            // The watch opens in the background, so the first renames may be missed.
            for (int attempt = 0; attempt < 100 && !seen.Task.IsCompleted; attempt++)
            {
                File.Move(file, renamed);
                await Task.WhenAny(seen.Task, Task.Delay(100));
                if (!seen.Task.IsCompleted)
                {
                    File.Move(renamed, file);
                }
            }

            LinkedFolderChange change = await seen.Task.WaitAsync(TimeSpan.FromSeconds(5));
            string?[] names = [Path.GetFileName(change.Path), Path.GetFileName(change.RenamedTo)];
            Assert.Equal(["Editor 2.lnk", "Editor.lnk"], names.Order(StringComparer.Ordinal));
        }

        Assert.Equal(0, watcher.ActiveFolderCount);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private void Link(WidgetConfig widget, params string[] paths) =>
        WidgetLinkedItems.Assign(_settings, widget, paths, [widget.MappedFolderPath!]);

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

    private string CreateFile(string folder, string name)
    {
        string path = Path.Combine(Directory.CreateDirectory(Path.Combine(_root, folder)).FullName, name);
        File.WriteAllText(path, name);
        return path;
    }
}
