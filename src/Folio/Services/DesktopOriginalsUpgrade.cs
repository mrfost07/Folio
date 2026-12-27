using Folio.Models;
using Folio.Platform;

namespace Folio.Services;

/// <summary>
/// One-time upgrade from the old desktop grouping, which wrote a shortcut into
/// the widget folder and hid the original on the desktop. The originals become
/// visible again, the widgets show them directly, and the shortcuts Folio wrote
/// go to the Recycle Bin. Whatever cannot be finished is kept in the old record
/// and tried again at the next start.
/// </summary>
internal sealed class DesktopOriginalsUpgrade(
    SettingsService settings,
    string recordPath,
    Func<string, Task<bool>> recycleAsync,
    Func<DesktopGroupingPreferences, bool> restorePreferences)
{
    internal sealed record Result(int Shown, int Linked, int Recycled, int Unfinished);

    private sealed record Placement(
        WidgetConfig Widget,
        string OriginalPath,
        GroupedDesktopOriginal Current,
        GroupedDesktopOriginal[] Copies);

    internal async Task<Result?> RunAsync()
    {
        if (!File.Exists(recordPath))
        {
            return null;
        }

        var store = new DesktopOriginalsStore(recordPath);
        DesktopOriginalsState state = await store.LoadAsync();
        Dictionary<string, WidgetConfig> widgets = settings.Settings.WidgetLayout.Widgets
            .Where(widget => widget.WidgetKind == WidgetKind.File &&
                !string.IsNullOrWhiteSpace(widget.MappedFolderPath) &&
                !settings.Settings.WidgetLayout.DeletedWidgetIds.Contains(widget.Id))
            .DistinctBy(widget => widget.Id)
            .ToDictionary(widget => widget.Id);

        var unfinished = new List<GroupedDesktopOriginal>();
        (int shown, List<Placement> placements) = await Task.Run(() =>
            ShowOriginals(state.Items, widgets, unfinished));
        int linked = ShowInWidgets(placements);

        // The shortcuts are the only other trace of what each widget contained,
        // so they are kept until the new record is safely on disk.
        int recycled = 0;
        bool saved = placements.Count == 0 || await settings.SaveCheckedAsync(notifySubscribers: false);
        foreach (GroupedDesktopOriginal copy in placements.SelectMany(placement => placement.Copies))
        {
            if (saved && await TryRecycleAsync(copy.LinkPath))
            {
                recycled++;
            }
            else
            {
                unfinished.Add(copy);
            }
        }

        DesktopGroupingPreferences? preferences = state.PreviousPreferences;
        if (preferences is not null && await Task.Run(() => restorePreferences(preferences)))
        {
            preferences = null;
        }

        if (unfinished.Count == 0 && preferences is null)
        {
            File.Move(recordPath, recordPath + ".migrated", overwrite: true);
        }
        else
        {
            await store.SaveAsync(new(false, preferences, unfinished.ToArray()));
        }

        return new(shown, linked, recycled, unfinished.Count);
    }

    private static (int Shown, List<Placement> Placements) ShowOriginals(
        GroupedDesktopOriginal[] items,
        Dictionary<string, WidgetConfig> widgets,
        List<GroupedDesktopOriginal> unfinished)
    {
        int shown = 0;
        var placements = new List<Placement>();
        foreach (var group in items.GroupBy(item => item.Original.Identity))
        {
            DesktopOriginalCandidate original = group.First().Original;
            try
            {
                if (!DesktopOriginalFile.TrySetHidden(original, hidden: false))
                {
                    // Gone, or replaced by another file. Its shortcut may be all
                    // that is left, so that stays where it is.
                    continue;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                App.Log($"[DesktopOriginals] Could not show an original: {ex.Message}");
                unfinished.AddRange(group);
                continue;
            }

            Win32Helper.NotifyShellAttributesChanged(original.Path);
            shown++;
            GroupedDesktopOriginal[] copies = group
                .Where(item => widgets.TryGetValue(item.WidgetId, out WidgetConfig? widget) &&
                    WidgetLinkedItems.IsInsideAny(item.LinkPath, [widget.MappedFolderPath!]) &&
                    HasLiveLink(item))
                .DistinctBy(item => item.LinkPath, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (copies.Length > 0)
            {
                // Newest placement wins, unless its widget is switched off.
                GroupedDesktopOriginal current =
                    copies.LastOrDefault(item => !widgets[item.WidgetId].IsDisabled) ?? copies[^1];
                placements.Add(new(widgets[current.WidgetId], original.Path, current, copies));
            }
        }

        return (shown, placements);
    }

    private int ShowInWidgets(List<Placement> placements)
    {
        // Already shown means an earlier run got this far; the user may have
        // moved the item since, so it is not placed a second time.
        HashSet<string> alreadyShown = settings.Settings.WidgetLayout.Widgets
            .SelectMany(WidgetLinkedItems.Get)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        int linked = 0;
        foreach (var group in placements
                     .Where(placement => !alreadyShown.Contains(placement.OriginalPath))
                     .GroupBy(placement => placement.Widget))
        {
            settings.MutateGraphUnderLock(() =>
            {
                foreach (Placement placement in group)
                {
                    // Takes over the shortcut's place in the order and its stack.
                    WidgetFileStackSettings.RebaseManagedFolderPaths(
                        group.Key,
                        placement.Current.LinkPath,
                        placement.OriginalPath);
                }
            });
            linked += WidgetLinkedItems.Assign(
                settings,
                group.Key,
                group.Select(placement => placement.OriginalPath),
                [group.Key.MappedFolderPath!]).Count;
        }

        return linked;
    }

    private async Task<bool> TryRecycleAsync(string path)
    {
        try
        {
            return await recycleAsync(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            App.Log($"[DesktopOriginals] Could not recycle an old shortcut: {ex.Message}");
            return false;
        }
    }

    // The exact shortcut Folio wrote; one the user edited or replaced is theirs.
    private static bool HasLiveLink(GroupedDesktopOriginal entry) =>
        FileService.TryCaptureSourceIdentity(entry.LinkPath) is { } link &&
        DesktopOriginalIdentity.From(link) == entry.LinkIdentity &&
        link.LastWriteTimeUtc == entry.LinkWriteTime;
}
