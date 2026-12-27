namespace TmlPocketPc.App;

public sealed class DownloadTaskRecord
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N")[..8];
    public string Title { get; set; } = "";
    public string Kind { get; set; } = "Workshop";
    public string Status { get; set; } = "Queued";
    public int ProgressPercent { get; set; } = 0;
    public bool IsActive { get; set; } = true;
    public bool IsError { get; set; } = false;
    public DateTime StartedLocal { get; init; } = DateTime.Now;
}

public sealed record ActivityRecord(DateTime TimeLocal, string Kind, string Message);

public sealed class DownloadQueueManager
{
    private readonly object _gate = new();
    private readonly List<DownloadTaskRecord> _tasks = new();
    private readonly List<ActivityRecord> _activity = new();

    public DownloadTaskRecord StartTask(string title, string kind)
    {
        var task = new DownloadTaskRecord { Title = title, Kind = kind, Status = "Starting...", ProgressPercent = 0, IsActive = true };
        lock (_gate)
        {
            _tasks.Insert(0, task);
            if (_tasks.Count > 40) _tasks.RemoveAt(_tasks.Count - 1);
            _activity.Insert(0, new ActivityRecord(DateTime.Now, kind, $"Started: {title}"));
            if (_activity.Count > 100) _activity.RemoveAt(_activity.Count - 1);
        }
        return task;
    }

    public void UpdateTask(DownloadTaskRecord task, string status, int percent)
    {
        lock (_gate)
        {
            task.Status = status;
            if (percent >= 0) task.ProgressPercent = Math.Clamp(percent, 0, 100);
        }
    }

    public void CompleteTask(DownloadTaskRecord task, string message)
    {
        lock (_gate)
        {
            task.Status = message;
            task.ProgressPercent = 100;
            task.IsActive = false;
            task.IsError = false;
            _activity.Insert(0, new ActivityRecord(DateTime.Now, task.Kind, $"Completed: {task.Title} — {message}"));
        }
    }

    public void FailTask(DownloadTaskRecord task, string error)
    {
        lock (_gate)
        {
            task.Status = error;
            task.IsActive = false;
            task.IsError = true;
            _activity.Insert(0, new ActivityRecord(DateTime.Now, "Error", $"Failed: {task.Title} — {error}"));
        }
    }

    public void LogActivity(string kind, string message)
    {
        lock (_gate)
        {
            _activity.Insert(0, new ActivityRecord(DateTime.Now, kind, message));
            if (_activity.Count > 100) _activity.RemoveAt(_activity.Count - 1);
        }
    }

    public List<DownloadTaskRecord> SnapshotTasks()
    {
        lock (_gate) return _tasks.ToList();
    }

    public List<ActivityRecord> SnapshotActivity()
    {
        lock (_gate) return _activity.ToList();
    }

    public int ActiveCount
    {
        get { lock (_gate) return _tasks.Count(t => t.IsActive); }
    }

    public void ClearCompleted()
    {
        lock (_gate) _tasks.RemoveAll(t => !t.IsActive);
    }
}
