using System.IO;

namespace HorizonArchive;

/// <summary>Coalesces file-system notifications and invokes one async callback at a time.</summary>
internal sealed class SaveChangeMonitor : IAsyncDisposable
{
    private readonly FileSystemWatcher watcher;
    private readonly SemaphoreSlim signal = new(0, 1);
    private readonly CancellationTokenSource stopping = new();
    private readonly object gate = new();
    private readonly Func<CancellationToken, Task> changed;
    private readonly Action<Exception> error;
    private readonly TimeSpan quietPeriod;
    private readonly Task worker;
    private bool queued;
    private bool disposed;

    internal SaveChangeMonitor(string path, TimeSpan quietPeriod, Func<CancellationToken, Task> changed, Action<Exception> error)
    {
        string full = Path.GetFullPath(path);
        if (quietPeriod <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(quietPeriod));
        this.changed = changed ?? throw new ArgumentNullException(nameof(changed));
        this.error = error ?? throw new ArgumentNullException(nameof(error));
        this.quietPeriod = quietPeriod;
        watcher = new FileSystemWatcher(Path.GetDirectoryName(full)!, Path.GetFileName(full))
        {
            IncludeSubdirectories = false,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.CreationTime
        };
        watcher.Changed += OnChange;
        watcher.Created += OnChange;
        watcher.Deleted += OnChange;
        watcher.Renamed += OnChange;
        watcher.Error += OnError;
        worker = RunAsync();
        watcher.EnableRaisingEvents = true;
    }

    private void OnChange(object sender, FileSystemEventArgs e) => Signal();
    private void OnError(object sender, ErrorEventArgs e) { Report(e.GetException()); Signal(); }
    private void Report(Exception ex) { try { error(ex); } catch { /* Reporting must not terminate the worker. */ } }
    private void Signal()
    {
        lock (gate)
        {
            if (disposed || queued) return;
            queued = true;
            signal.Release();
        }
    }
    private void Consumed() { lock (gate) queued = false; }
    private async Task RunAsync()
    {
        try
        {
            while (true)
            {
                await signal.WaitAsync(stopping.Token); Consumed();
                while (await signal.WaitAsync(quietPeriod, stopping.Token)) Consumed();
                try { await changed(stopping.Token); }
                catch (OperationCanceledException) when (stopping.IsCancellationRequested) { break; }
                catch (Exception ex) { Report(ex); }
            }
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested) { }
    }
    public async ValueTask DisposeAsync()
    {
        lock (gate) { if (disposed) return; disposed = true; }
        watcher.EnableRaisingEvents = false; watcher.Dispose(); stopping.Cancel();
        await worker; signal.Dispose(); stopping.Dispose();
    }
}
