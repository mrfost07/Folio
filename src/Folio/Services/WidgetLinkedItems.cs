using Folio.Models;

namespace Folio.Services;

/// <summary>Paths whose owner changed, and the widget that now shows them, if any.</summary>
internal sealed record WidgetLinkChange(
    string? OwnerWidgetId,
    IReadOnlyList<string> Paths);

/// <summary>
/// The items a file widget shows in place. A widget stores only the real path,
/// so showing an item never moves, copies, renames or hides the file, and giving
/// it to another widget is a change of owner instead of a transfer. A path has at
/// most one owner, which keeps an item from turning up in two widgets.
/// </summary>
internal static class WidgetLinkedItems
{
    internal static readonly TimeSpan MissingRetention = TimeSpan.FromDays(30);

    /// <summary>Raised on the calling thread after ownership changed.</summary>
    internal static event Action<WidgetLinkChange>? Changed;

    public static IReadOnlyList<string> Get(WidgetConfig config) =>
        config.LinkedItemPaths is { } paths ? paths : [];

    public static bool Contains(WidgetConfig config, string? path) =>
        config.LinkedItemPaths is { Count: > 0 } paths &&
        TryNormalize(path, out string normalized) &&
        paths.Contains(normalized, StringComparer.OrdinalIgnoreCase);

    /// <summary>Everything other active widgets show in place.</summary>
    public static HashSet<string> GetClaimedByOthers(
        IEnumerable<WidgetConfig> widgets,
        string widgetId)
    {
        var claimed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (WidgetConfig widget in widgets)
        {
            // A disabled widget is not on screen. Honouring its claim would
            // leave the item visible nowhere.
            if (!widget.IsDisabled &&
                widget.LinkedItemPaths is { Count: > 0 } paths &&
                !string.Equals(widget.Id, widgetId, StringComparison.Ordinal))
            {
                claimed.UnionWith(paths);
            }
        }

        return claimed;
    }

    public static HashSet<string> GetAll(IEnumerable<WidgetConfig> widgets) =>
        GetClaimedByOthers(widgets, string.Empty);

    /// <summary>
    /// Makes <paramref name="target"/> the only widget that shows the paths.
    /// Items already inside one of its own folders need no reference; for those
    /// this only takes the item back from the widget that showed it.
    /// </summary>
    public static IReadOnlyList<string> Assign(
        SettingsService settings,
        WidgetConfig target,
        IEnumerable<string> paths,
        IReadOnlyCollection<string> ownFolders)
    {
        string[] normalized = Normalize(paths);
        if (normalized.Length == 0)
        {
            return [];
        }

        HashSet<string> moving = normalized.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var changed = new List<WidgetConfig>();
        settings.MutateGraphUnderLock(() =>
        {
            foreach (WidgetConfig widget in settings.Settings.WidgetLayout.Widgets)
            {
                if (widget.WidgetKind == WidgetKind.File &&
                    !string.Equals(widget.Id, target.Id, StringComparison.Ordinal) &&
                    Forget(widget, moving))
                {
                    changed.Add(widget);
                }
            }

            List<string> next = Get(target)
                .Where(path => !moving.Contains(path))
                .Concat(normalized.Where(path => !IsInsideAny(path, ownFolders)))
                .ToList();
            SetPaths(target, next);
            foreach (string path in normalized)
            {
                ClearMissing(target, path);
            }

            changed.Add(target);
        });
        settings.UpdateWidgetsBatch(changed, notifySubscribers: false);
        return normalized;
    }

    /// <summary>
    /// Stops showing items in a widget and returns the ones it really showed in
    /// place. The files are untouched.
    /// </summary>
    public static IReadOnlyList<string> Release(
        SettingsService settings,
        WidgetConfig config,
        IEnumerable<string> paths)
    {
        string[] released = Normalize(paths)
            .Where(path => Contains(config, path))
            .ToArray();
        if (released.Length == 0)
        {
            return [];
        }

        settings.MutateGraphUnderLock(() => Forget(
            config,
            released.ToHashSet(StringComparer.OrdinalIgnoreCase)));
        settings.UpdateWidget(config, notifySubscribers: false);
        return released;
    }

    /// <summary>Follows a renamed file. Returns false when the widget did not show it.</summary>
    public static bool Replace(
        SettingsService settings,
        WidgetConfig config,
        string oldPath,
        string newPath)
    {
        if (!Contains(config, oldPath) ||
            !TryNormalize(oldPath, out string oldNormalized) ||
            !TryNormalize(newPath, out string newNormalized))
        {
            return false;
        }

        var changed = new List<WidgetConfig> { config };
        HashSet<string> renamed = new(StringComparer.OrdinalIgnoreCase) { newNormalized };
        settings.MutateGraphUnderLock(() =>
        {
            foreach (WidgetConfig widget in settings.Settings.WidgetLayout.Widgets)
            {
                if (!string.Equals(widget.Id, config.Id, StringComparison.Ordinal) &&
                    widget.LinkedItemPaths is not null &&
                    Forget(widget, renamed))
                {
                    changed.Add(widget);
                }
            }

            SetPaths(config, Get(config)
                .Select(path => path.Equals(oldNormalized, StringComparison.OrdinalIgnoreCase)
                    ? newNormalized
                    : path)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList());
            ClearMissing(config, oldNormalized);
        });
        settings.UpdateWidgetsBatch(changed, notifySubscribers: false);
        return true;
    }

    /// <summary>
    /// Follows a folder that moved, for every widget with something inside it.
    /// Returns the widgets whose saved paths changed.
    /// </summary>
    public static IReadOnlyList<WidgetConfig> RebaseFolder(
        IEnumerable<WidgetConfig> widgets,
        string oldRoot,
        string newRoot) =>
        widgets
            .Where(widget => widget.WidgetKind == WidgetKind.File)
            .Where(widget => WidgetFileStackSettings.RebaseManagedFolderPaths(
                widget,
                oldRoot,
                newRoot))
            .ToList();

    /// <summary>
    /// Records which items are currently gone and returns those that have been
    /// gone long enough to forget. <paramref name="missing"/> must hold only
    /// confirmed absences, never items on an unreachable drive.
    /// </summary>
    public static IReadOnlyList<string> UpdateMissing(
        WidgetConfig config,
        IReadOnlyCollection<string> missing,
        DateTimeOffset now,
        out bool changed)
    {
        Dictionary<string, DateTimeOffset>? before = config.LinkedItemsMissingSince;
        if (missing.Count == 0)
        {
            changed = before is not null;
            config.LinkedItemsMissingSince = null;
            return [];
        }

        var previous = new Dictionary<string, DateTimeOffset>(
            before ?? [],
            StringComparer.OrdinalIgnoreCase);
        var next = new Dictionary<string, DateTimeOffset>(StringComparer.OrdinalIgnoreCase);
        foreach (string path in missing)
        {
            next[path] = previous.TryGetValue(path, out DateTimeOffset since) ? since : now;
        }

        changed = next.Count != previous.Count || next.Keys.Any(path => !previous.ContainsKey(path));
        config.LinkedItemsMissingSince = next;
        return next
            .Where(entry => now - entry.Value >= MissingRetention)
            .Select(entry => entry.Key)
            .ToArray();
    }

    internal static void NotifyChanged(string? ownerWidgetId, IReadOnlyList<string> paths)
    {
        if (paths.Count > 0)
        {
            Changed?.Invoke(new WidgetLinkChange(ownerWidgetId, paths));
        }
    }

    /// <summary>
    /// Drive and share roots are refused: they have no name or parent folder, so
    /// they can only be represented by a shortcut.
    /// </summary>
    internal static bool TryNormalize(string? path, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path))
        {
            return false;
        }

        try
        {
            string full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
            if (string.IsNullOrEmpty(Path.GetDirectoryName(full)))
            {
                return false;
            }

            normalized = full;
            return true;
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException)
        {
            return false;
        }
    }

    internal static bool IsInsideAny(string path, IEnumerable<string> folders)
    {
        string? parent = Path.GetDirectoryName(path);
        return parent is not null && folders.Any(folder =>
            Path.TrimEndingDirectorySeparator(folder).Equals(
                Path.TrimEndingDirectorySeparator(parent),
                StringComparison.OrdinalIgnoreCase));
    }

    private static string[] Normalize(IEnumerable<string> paths) =>
        paths
            .Select(path => TryNormalize(path, out string normalized) ? normalized : string.Empty)
            .Where(path => path.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

    private static void SetPaths(WidgetConfig config, List<string> paths) =>
        config.LinkedItemPaths = paths.Count > 0 ? paths : null;

    private static void ClearMissing(WidgetConfig config, string path)
    {
        if (config.LinkedItemsMissingSince is { } missing)
        {
            foreach (string key in missing.Keys
                         .Where(key => key.Equals(path, StringComparison.OrdinalIgnoreCase))
                         .ToArray())
            {
                missing.Remove(key);
            }

            if (missing.Count == 0)
            {
                config.LinkedItemsMissingSince = null;
            }
        }
    }

    private static bool Forget(WidgetConfig config, HashSet<string> paths)
    {
        bool changed = false;
        if (config.LinkedItemPaths is { } linked && linked.Any(paths.Contains))
        {
            SetPaths(config, linked.Where(path => !paths.Contains(path)).ToList());
            changed = true;
        }

        foreach (string path in paths)
        {
            ClearMissing(config, path);
        }

        if (config.Items.RemoveAll(item => paths.Contains(item.Path)) > 0)
        {
            changed = true;
        }

        foreach (string path in (config.FileAddedAtByPath?.Keys ?? Enumerable.Empty<string>())
                     .Where(paths.Contains)
                     .ToArray())
        {
            config.FileAddedAtByPath!.Remove(path);
            changed = true;
        }

        return changed | WidgetFileStackSettings.ForgetPaths(config, paths);
    }
}
