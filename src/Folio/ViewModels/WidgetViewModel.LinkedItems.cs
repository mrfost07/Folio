using Folio.Models;
using Folio.Services;
using Microsoft.UI.Dispatching;

namespace Folio.ViewModels;

/// <summary>
/// Items shown in place: the widget displays the original file from wherever it
/// lives, next to the contents of its own folder.
/// </summary>
public partial class WidgetViewModel
{
    // Long enough for a program that saves by renaming a temporary file over
    // the original to finish, so a save is not mistaken for a rename or delete.
    private static readonly TimeSpan LinkedChangeSettleTime = TimeSpan.FromMilliseconds(750);

    private readonly Dictionary<string, IDisposable> _linkedFolderWatches =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly object _linkedChangeGate = new();
    private readonly Dictionary<string, string?> _pendingLinkedChanges =
        new(StringComparer.OrdinalIgnoreCase);
    private DispatcherQueueTimer? _linkedChangeTimer;
    private volatile HashSet<string> _watchedLinkedPaths = [];
    private bool _linkedRecheckAll;
    private int _linkedItemsRevision;

    /// <summary>
    /// Items can be shown in place only at the widget's own level. Inside an
    /// opened subfolder the view is that real folder, so drops follow Explorer.
    /// </summary>
    public bool CanShowItemsInPlace =>
        IsAtMappedRoot || string.IsNullOrWhiteSpace(MappedFolderPath);

    /// <summary>Whether an ordinary drop shows the original instead of moving or copying it.</summary>
    internal bool LinksByDefault =>
        CanShowItemsInPlace &&
        _settingsService.Settings.FileWidget.ManagedDropAction ==
            SettingsService.ManagedDropActionLink;

    public bool IsLinkedItem(WidgetItem item) =>
        item is not WidgetStackItem &&
        WidgetLinkedItems.Contains(Config, item.Path);

    /// <summary>
    /// Shows existing files or folders in this widget and takes them over from
    /// any widget that showed them before. No file is touched.
    /// </summary>
    internal async Task<IReadOnlyList<string>> LinkPathsAsync(
        IEnumerable<string> paths,
        int? preferredManualIndex = null,
        bool activateManualSortOnSuccess = false,
        WidgetVisibleInsertionAnchor? preferredStackAnchor = null)
    {
        string[] requested = paths.ToArray();
        (List<string> displayable, int skipped) = await Task.Run(() =>
            PartitionDisplayableImportPaths(requested
                .Where(path => File.Exists(path) || Directory.Exists(path))
                .ToArray()));
        LastImportSkippedUndisplayableCount = skipped;
        if (displayable.Count == 0 || _isDisposed)
        {
            return [];
        }

        EnsureFolderBackedConfig();
        IReadOnlyList<string> linked = WidgetLinkedItems.Assign(
            _settingsService,
            Config,
            displayable,
            GetOwnFolders());
        OnLinkedItemsEdited();
        // The previous widget lets go first, so an item is never on screen twice.
        WidgetLinkedItems.NotifyChanged(Config.Id, linked);
        await ApplyImportedTransferResultsAsync(
            linked.Select(path => new FileService.FileTransferResult(path, path)),
            shouldMove: false,
            CurrentFolderPath ?? string.Empty,
            preferredManualIndex,
            activateManualSortOnSuccess,
            preferredStackAnchor);
        App.Log($"[LinkedItems] Shown in place widget={Config.Id} count={linked.Count}");
        return linked;
    }

    /// <summary>Takes items out of this widget and leaves the files where they are.</summary>
    internal IReadOnlyList<string> UnlinkPaths(IEnumerable<string> paths)
    {
        IReadOnlyList<string> released = ReleaseLinks(paths);
        if (released.Count == 0)
        {
            return released;
        }

        RemoveDisplayedPaths(released);
        // A released file may live in another widget's folder and belongs there again.
        WidgetLinkedItems.NotifyChanged(null, released);
        App.Log($"[LinkedItems] Removed from widget={Config.Id} count={released.Count}");
        return released;
    }

    /// <summary>
    /// Whether the widget already shows every path, wherever the files live. A
    /// file inside the widget's folder that another widget shows does not count.
    /// </summary>
    internal bool AlreadyShowsAll(IReadOnlyList<string> paths)
    {
        if (paths.Count == 0 || !IsAtMappedRoot)
        {
            return false;
        }

        var missing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string path in paths)
        {
            if (!WidgetLinkedItems.TryNormalize(path, out string normalized))
            {
                return false;
            }

            missing.Add(normalized);
        }

        foreach (WidgetItem item in Items)
        {
            if (missing.Remove(item.Path) && missing.Count == 0)
            {
                return true;
            }
        }

        return false;
    }

    private IReadOnlyList<string> ReleaseLinks(IEnumerable<string> paths)
    {
        IReadOnlyList<string> released =
            WidgetLinkedItems.Release(_settingsService, Config, paths);
        if (released.Count > 0)
        {
            OnLinkedItemsEdited();
        }

        return released;
    }

    private void OnLinkedItemsEdited()
    {
        _linkedItemsRevision++;
        SyncLinkedFolderWatches();
    }

    private List<string> GetOwnFolders()
    {
        List<string> folders = [Config.MappedFolderPath!, GetMappedFolderTraversalPath()];
        var (userDesktop, publicDesktop) = FileService.GetDesktopPaths();
        if (folders.Any(folder => PathsEqual(folder, userDesktop)))
        {
            folders.Add(publicDesktop);
        }

        return folders;
    }

    private bool IsMappedRootPath(string folderPath) =>
        PathsEqual(folderPath, _mappedFolderTraversalPath ?? MappedFolderPath);

    private bool IsShownByAnotherWidget(string path) =>
        IsAtMappedRoot &&
        WidgetLinkedItems
            .GetClaimedByOthers(_settingsService.Settings.WidgetLayout.Widgets, Config.Id)
            .Contains(path);

    /// <summary>
    /// Reads the items shown in place. Items on network drives are not waited
    /// for: an unreachable server would hold up the whole widget, so the ones on
    /// screen stay and are checked in the background.
    /// </summary>
    private async Task<IReadOnlyList<WidgetItem>> LoadLinkedItemsAsync(
        CancellationToken cancellationToken)
    {
        while (true)
        {
            int revision = _linkedItemsRevision;
            string[] paths = WidgetLinkedItems.Get(Config).ToArray();
            if (paths.Length == 0)
            {
                return [];
            }

            ILookup<bool, string> byLocation = paths.ToLookup(FileService.IsNetworkVolumePath);
            string[] local = byLocation[false].ToArray();
            string[] remote = byLocation[true].ToArray();
            (IReadOnlyList<WidgetItem> items, IReadOnlyList<string> missing) = await Task.Run(
                () => _fileService.LoadItems(
                    local,
                    _showFileExtensions,
                    _hideShortcutExtensionWhenShowingFileExtensions),
                cancellationToken).WaitAsync(cancellationToken);
            if (revision != _linkedItemsRevision)
            {
                // An item was added or handed over meanwhile; read again.
                continue;
            }

            IReadOnlyList<string> expired = WidgetLinkedItems.UpdateMissing(
                Config,
                missing,
                DateTimeOffset.Now,
                out bool changed);
            if (expired.Count > 0)
            {
                ReleaseLinks(expired);
                RemoveStackMemberOverridePaths(expired);
            }
            else if (changed)
            {
                _settingsService.UpdateWidget(Config, notifySubscribers: false);
            }

            SyncLinkedFolderWatches();
            if (remote.Length == 0)
            {
                return items;
            }

            _ = RefreshRemoteLinkedItemsAsync(remote);
            HashSet<string> remotePaths = remote.ToHashSet(StringComparer.OrdinalIgnoreCase);
            return items.Concat(Items.Where(item => remotePaths.Contains(item.Path))).ToList();
        }
    }

    private async Task RefreshRemoteLinkedItemsAsync(IReadOnlyList<string> paths)
    {
        try
        {
            foreach (string path in paths)
            {
                await ReconcileLinkedPathAsync(path);
            }
        }
        catch (Exception ex)
        {
            App.Log($"[LinkedItems] Network refresh failed widget={Config.Id}: {ex.Message}");
        }
    }

    /// <summary>
    /// The folder's own entries, minus what another widget shows, plus what this
    /// widget shows from elsewhere.
    /// </summary>
    private IReadOnlyList<WidgetItem> ComposeRootItems(
        IReadOnlyList<WidgetItem> folderItems,
        IReadOnlyList<WidgetItem> linkedItems)
    {
        HashSet<string> elsewhere = WidgetLinkedItems.GetClaimedByOthers(
            _settingsService.Settings.WidgetLayout.Widgets,
            Config.Id);
        if (elsewhere.Count == 0 && linkedItems.Count == 0)
        {
            return folderItems;
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return folderItems
            .Where(item => !elsewhere.Contains(item.Path))
            .Concat(linkedItems)
            .Where(item => seen.Add(item.Path))
            .ToList();
    }

    private void RemoveDisplayedPaths(IReadOnlyList<string> paths)
    {
        if (IsAtMappedRoot)
        {
            using (EnterItemMutationScope())
            {
                foreach (string path in paths)
                {
                    RemoveItemByPath(path, keepIconCache: true);
                }
            }
        }

        RemoveStackMemberOverridePaths(paths);
    }

    /// <summary>Another widget took an item over, or let go of one.</summary>
    private void OnWidgetLinksChanged(WidgetLinkChange change)
    {
        if (_isDisposed ||
            string.Equals(change.OwnerWidgetId, Config.Id, StringComparison.Ordinal))
        {
            return;
        }

        if (!_dispatcherQueue.HasThreadAccess)
        {
            _dispatcherQueue.TryEnqueue(() => OnWidgetLinksChanged(change));
            return;
        }

        // Ownership was already changed in the saved configuration; bring the
        // watches and what is on screen in line with it.
        OnLinkedItemsEdited();
        if (change.OwnerWidgetId is not null)
        {
            RemoveDisplayedPaths(change.Paths);
            return;
        }

        List<string> ownFolders = GetOwnFolders();
        string[] returning = change.Paths
            .Where(path => WidgetLinkedItems.IsInsideAny(path, ownFolders))
            .ToArray();
        if (returning.Length > 0 && IsAtMappedRoot)
        {
            _ = RestoreReturnedItemsAsync(returning);
        }
    }

    private async Task RestoreReturnedItemsAsync(IReadOnlyList<string> paths)
    {
        try
        {
            using (EnterItemMutationScope())
            {
                foreach (string path in paths)
                {
                    if (!_isDisposed && IsAtMappedRoot && !IsShownByAnotherWidget(path))
                    {
                        await UpsertFolderItemAsync(path);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            App.Log($"[LinkedItems] Restoring items failed widget={Config.Id}: {ex.Message}");
        }
    }

    private void SyncLinkedFolderWatches()
    {
        if (_isDisposed)
        {
            return;
        }

        HashSet<string> paths = WidgetLinkedItems.Get(Config)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        _watchedLinkedPaths = paths;
        HashSet<string> folders = paths
            .Select(path => Path.GetDirectoryName(path)!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (string folder in _linkedFolderWatches.Keys
                     .Where(folder => !folders.Contains(folder))
                     .ToArray())
        {
            _linkedFolderWatches.Remove(folder, out IDisposable? watch);
            watch?.Dispose();
        }

        foreach (string folder in folders)
        {
            if (!_linkedFolderWatches.ContainsKey(folder))
            {
                _linkedFolderWatches.Add(
                    folder,
                    LinkedFolderWatcher.Shared.Subscribe(folder, OnLinkedFolderChanged));
            }
        }
    }

    // Background thread. Most events in a busy folder are about other files, so
    // they are dropped here without waking the UI thread.
    private void OnLinkedFolderChanged(LinkedFolderChange change)
    {
        if (change.Path is { } path && !_watchedLinkedPaths.Contains(path) &&
            (change.RenamedTo is not { } renamed || !_watchedLinkedPaths.Contains(renamed)))
        {
            return;
        }

        bool isFirst;
        lock (_linkedChangeGate)
        {
            isFirst = _pendingLinkedChanges.Count == 0 && !_linkedRecheckAll;
            if (change.Path is null)
            {
                _linkedRecheckAll = true;
            }
            else
            {
                if (_watchedLinkedPaths.Contains(change.Path))
                {
                    if (change.RenamedTo is not null ||
                        !_pendingLinkedChanges.ContainsKey(change.Path))
                    {
                        _pendingLinkedChanges[change.Path] = change.RenamedTo;
                    }
                }

                if (change.RenamedTo is { } target && _watchedLinkedPaths.Contains(target))
                {
                    _pendingLinkedChanges.TryAdd(target, null);
                }
            }
        }

        if (isFirst)
        {
            _dispatcherQueue.TryEnqueue(StartLinkedChangeTimer);
        }
    }

    private void StartLinkedChangeTimer()
    {
        if (_isDisposed)
        {
            return;
        }

        if (_linkedChangeTimer is null)
        {
            _linkedChangeTimer = _dispatcherQueue.CreateTimer();
            _linkedChangeTimer.Interval = LinkedChangeSettleTime;
            _linkedChangeTimer.IsRepeating = false;
            _linkedChangeTimer.Tick += LinkedChangeTimer_Tick;
        }

        _linkedChangeTimer.Start();
    }

    private async void LinkedChangeTimer_Tick(DispatcherQueueTimer sender, object args)
    {
        KeyValuePair<string, string?>[] changes;
        bool recheckAll;
        lock (_linkedChangeGate)
        {
            changes = _pendingLinkedChanges.ToArray();
            _pendingLinkedChanges.Clear();
            recheckAll = _linkedRecheckAll;
            _linkedRecheckAll = false;
        }

        try
        {
            foreach ((string path, string? renamedTo) in changes)
            {
                await FollowRenameAsync(path, renamedTo);
            }

            if (_isDisposed || !IsAtMappedRoot || _surfaceActivity.TryDeferChange())
            {
                return;
            }

            if (recheckAll)
            {
                await RefreshFolderContentsAsync();
                return;
            }

            await _folderRefreshGate.WaitAsync();
            try
            {
                using (EnterItemMutationScope())
                {
                    foreach ((string path, _) in changes)
                    {
                        await ReconcileLinkedPathAsync(path);
                    }
                }
            }
            finally
            {
                _folderRefreshGate.Release();
            }
        }
        catch (Exception ex)
        {
            App.Log($"[LinkedItems] Refresh failed widget={Config.Id}: {ex}");
        }
    }

    /// <summary>Keeps showing a file the user renamed outside Folio.</summary>
    private async Task FollowRenameAsync(string path, string? renamedTo)
    {
        if (renamedTo is null ||
            _isDisposed ||
            await FileService.ClassifyDirectChildAsync(path) != FolderEntryRefreshStatus.NotFound ||
            await FileService.ClassifyDirectChildAsync(renamedTo) != FolderEntryRefreshStatus.Available ||
            _isDisposed)
        {
            return;
        }

        int position = IsAtMappedRoot ? FindItemIndexByPath(path) : -1;
        TransferFileAddedAt(path, renamedTo);
        if (!FollowLinkedRename(path, renamedTo) || position < 0)
        {
            return;
        }

        RemoveItemByPath(path, persistManualOrder: false);
        await UpsertFolderItemAsync(renamedTo, position);
    }

    private bool FollowLinkedRename(string oldPath, string newPath)
    {
        if (!WidgetLinkedItems.Replace(_settingsService, Config, oldPath, newPath))
        {
            return false;
        }

        OnLinkedItemsEdited();
        UpdateStackMemberOverridePath(oldPath, newPath);
        WidgetLinkedItems.NotifyChanged(Config.Id, [newPath]);
        return true;
    }

    /// <summary>Brings one shown item in line with what is on disk now.</summary>
    private async Task ReconcileLinkedPathAsync(string path)
    {
        FolderEntryRefreshStatus state = await FileService.ClassifyDirectChildAsync(path);
        if (_isDisposed || !IsAtMappedRoot || !WidgetLinkedItems.Contains(Config, path))
        {
            return;
        }

        if (state == FolderEntryRefreshStatus.Available)
        {
            await UpsertFolderItemAsync(path);
        }
        else if (state is FolderEntryRefreshStatus.NotFound or FolderEntryRefreshStatus.Filtered)
        {
            // Only the tile goes. The reference stays for a while, so a shortcut
            // that an installer deletes and recreates comes back on its own.
            RemoveItemByPath(path);
        }
    }

    private void DisposeLinkedItems()
    {
        WidgetLinkedItems.Changed -= OnWidgetLinksChanged;
        if (_linkedChangeTimer is not null)
        {
            _linkedChangeTimer.Stop();
            _linkedChangeTimer.Tick -= LinkedChangeTimer_Tick;
            _linkedChangeTimer = null;
        }

        foreach (IDisposable watch in _linkedFolderWatches.Values)
        {
            watch.Dispose();
        }

        _linkedFolderWatches.Clear();
        _watchedLinkedPaths = [];
    }
}
