using Microsoft.UI.Xaml;

namespace Akarui.Windows;

public partial class App : Application
{
    private MainWindow? window;

    public App()
    {
        InitializeComponent();
        UnhandledException += ReportUnhandledException;
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        window = new MainWindow();
        window.Activate();
    }

    /// <summary>
    /// Keeps a record of what went wrong. Progress is saved after every request, so nothing learned is
    /// lost; the error is written next to the data so that it can be reported.
    /// </summary>
    private static void ReportUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs args)
    {
        try
        {
            var logPath = Path.Combine(Services.AppState.DataFolder, "errors.log");
            var entry = $"{DateTimeOffset.Now:O} {args.Exception}{Environment.NewLine}";
            File.AppendAllText(logPath, entry);
        }
        catch (IOException)
        {
            // Nowhere to write the report; nothing more can be done.
        }
    }
}
