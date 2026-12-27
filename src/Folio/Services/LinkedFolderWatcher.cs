namespace Folio.Services;

/// <summary>A change to one entry, or to an unknown set of entries when the path is null.</summary>
internal readonly record struct LinkedFolderChange(string? Path, string? RenamedTo = null);

/// <summary>
/// Reports changes next to items that widgets show in place. Subscribers of the
/// same folder share one operating-system watcher, however many widgets and
/// items refer to it. Callbacks arrive on background threads.
/// </summary>
internal sealed class LinkedFolderWatcher
{
    private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(30);

    private readonly object _gate = new();
    private readonly Dictionary<string, FolderWatch> _folders =
        new(StringComparer.OrdinalIgnoreCase);

    public static LinkedFolderWatcher Shared { get; } = new();

    internal int ActiveFolderCount
    {
        get
        {
            lock (_gate)
            {
                return _folders.Count;
            }
        }
    }

    public IDisposable Subscribe(string folderPath, Action<LinkedFolderChange> handler)
    {
        lock (_gate)
        {
            if (!_folders.TryGetValue(folderPath, out FolderWatch? watch))
            {
                watch = new FolderWatch(folderPath);
                _folders.Add(folderPath, watch);
            }

            watch.Add(handler);
            return new Subscription(this, watch, handler);
        }
    }

    private void Unsubscribe(FolderWatch watch, Action<LinkedFolderChange> handler)
    {
        lock (_gate)
        {
            if (watch.Remove(handler))
            {
                _folders.Remove(watch.FolderPath);
            }
        }
    }

    private sealed class Subscription(
        LinkedFolderWatcher owner,
        FolderWatch watch,
        Action<LinkedFolderChange> handler) : IDisposable
    {
        private int _disposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                owner.Unsubscribe(watch, handler);
            }
        }
    }

    private sealed class FolderWatch
    {
        private readonly object _gate = new();
        private Action<LinkedFolderChange>? _handlers;
        private FileSystemWatcher? _watcher;
        private Timer? _retry;
        private bool _closed;

        public FolderWatch(string folderPath)
        {
            FolderPath = folderPath;
            // Opening a folder on a sleeping or remote drive can block, and
            // subscribers run on the UI thread.
            _ = Task.Run(() => Open(isRetry: false));
        }

        public string FolderPath { get; }

        public void Add(Action<LinkedFolderChange> handler)
        {
            lock (_gate)
            {
                _handlers += handler;
            }
        }

        /// <summary>Returns true when nobody listens any more and the watch closed.</summary>
        public bool Remove(Action<LinkedFolderChange> handler)
        {
            FileSystemWatcher? watcher;
            lock (_gate)
            {
                _handlers -= handler;
                if (_handlers is not null)
                {
                    return false;
                }

                _closed = true;
                watcher = _watcher;
                _watcher = null;
                _retry?.Dispose();
                _retry = null;
            }

            watcher?.Dispose();
            return true;
        }

        private void Open(bool isRetry)
        {
            FileSystemWatcher? watcher = null;
            try
            {
                watcher = new FileSystemWatcher(FolderPath)
                {
                    NotifyFilter = NotifyFilters.FileName |
                                   NotifyFilters.DirectoryName |
                                   NotifyFilters.LastWrite |
                                   NotifyFilters.Size |
                                   NotifyFilters.Attributes
                };
                watcher.Created += OnChanged;
                watcher.Changed += OnChanged;
                watcher.Deleted += OnChanged;
                watcher.Renamed += (_, e) =>
                    Raise(new LinkedFolderChange(e.OldFullPath, e.FullPath));
                watcher.Error += OnError;
                watcher.EnableRaisingEvents = true;
            }
            catch (Exception ex)
            {
                watcher?.Dispose();
                App.LogVerbose($"[LinkedItems] Cannot watch '{FolderPath}': {ex.Message}");
                ScheduleRetry();
                return;
            }

            lock (_gate)
            {
                if (!_closed)
                {
                    _watcher = watcher;
                    watcher = null;
                }
            }

            watcher?.Dispose();
            if (isRetry)
            {
                Raise(default);
            }
        }

        private void OnChanged(object sender, FileSystemEventArgs e) =>
            Raise(new LinkedFolderChange(e.FullPath));

        // Either events were lost or the folder went away. Reopen, then let the
        // subscribers look again at everything they show from here.
        private void OnError(object sender, ErrorEventArgs e)
        {
            FileSystemWatcher? failed;
            lock (_gate)
            {
                if (!ReferenceEquals(sender, _watcher))
                {
                    return;
                }

                failed = _watcher;
                _watcher = null;
            }

            App.LogVerbose($"[LinkedItems] Watch lost for '{FolderPath}': {e.GetException()?.Message}");
            _ = Task.Run(() =>
            {
                failed?.Dispose();
                Raise(default);
                Open(isRetry: true);
            });
        }

        private void ScheduleRetry()
        {
            lock (_gate)
            {
                if (!_closed)
                {
                    _retry?.Dispose();
                    _retry = new Timer(
                        _ => Open(isRetry: true),
                        null,
                        RetryInterval,
                        Timeout.InfiniteTimeSpan);
                }
            }
        }

        private void Raise(LinkedFolderChange change)
        {
            Action<LinkedFolderChange>? handlers;
            lock (_gate)
            {
                handlers = _handlers;
            }

            handlers?.Invoke(change);
        }
    }
}
