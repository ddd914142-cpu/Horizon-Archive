using System.Configuration;
using System.Data;
using System.Windows;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace HorizonArchive;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application
{
    private Mutex? instanceMutex;
    private EventWaitHandle? activateEvent;
    private CancellationTokenSource? listenerStop;
    private Task? listener;
    private bool ownsMutex;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        string dataDirectory = Path.GetFullPath(Environment.GetEnvironmentVariable("HORIZON_ARCHIVE_DATA_DIR") ??
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HorizonArchive"));
        string identity = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(dataDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).ToUpperInvariant())));
        activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\HorizonArchive.Activate." + identity);
        instanceMutex = new Mutex(true, @"Local\HorizonArchive.Instance." + identity, out ownsMutex);
        if (!ownsMutex)
        {
            activateEvent.Set();
            Shutdown();
            return;
        }
        try { RestoreStartupRecovery.RecoverIfNeeded(dataDirectory); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidDataException)
        {
            DiagnosticLog.Write(dataDirectory, "startup-recovery", ex);
            // Settings may be among the files being recovered, so do not depend on
            // reading them (or on loading a user-supplied locale) in this failure path.
            MessageBox.Show("Не удалось завершить восстановление данных. Запуск остановлен, чтобы не изменять данные.\n\n" +
                "Could not complete data recovery. Startup was stopped to avoid changing your data.\n\n" + ex.Message,
                "Horizon Archive", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
            return;
        }
        var main = new WebPreviewWindow();
        MainWindow = main;
        main.Show();
        listenerStop = new CancellationTokenSource();
        var stop = listenerStop.Token;
        var wake = activateEvent;
        listener = Task.Run(() =>
        {
            while (WaitHandle.WaitAny([wake, stop.WaitHandle]) == 0)
                Dispatcher.BeginInvoke(() =>
                {
                    main.RestoreFromTray();
                });
        });
    }

    protected override void OnExit(ExitEventArgs e)
    {
        listenerStop?.Cancel();
        listener?.Wait(TimeSpan.FromSeconds(1));
        listenerStop?.Dispose();
        activateEvent?.Dispose();
        if (ownsMutex) instanceMutex?.ReleaseMutex();
        instanceMutex?.Dispose();
        base.OnExit(e);
    }
}

