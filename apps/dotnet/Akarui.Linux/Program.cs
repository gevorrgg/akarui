using Akarui.Linux.Services;
using Akarui.Shared;

namespace Akarui.Linux;

public static class Program
{
    public static int Main(string[] arguments)
    {
        AppDomain.CurrentDomain.UnhandledException += (_, args) => LogError(args.ExceptionObject);
        TaskScheduler.UnobservedTaskException += (_, args) => LogError(args.Exception);
        FontSetup.RegisterBundledFonts();

        var application = Adw.Application.New("app.akarui.Akarui", Gio.ApplicationFlags.DefaultFlags);
        var launch = LaunchRequest.Read(arguments);
        MainWindow? mainWindow = null;

        // Akarui runs once. A later launch (a desktop action, the command line) hands its arguments
        // to the running Akarui through the "follow" action, then exits.
        var followAction = Gio.SimpleAction.New("follow", GLib.VariantType.New("as"));
        followAction.OnActivate += (action, args) =>
        {
            var laterArguments = args.Parameter!.GetStrv(out _);
            var laterLaunch = LaunchRequest.Read(laterArguments);

            mainWindow?.Present();
            mainWindow?.FollowLaterLaunchAsync(laterLaunch);
        };
        application.AddAction(followAction);

        application.Register(null);

        if (application.GetIsRemote())
        {
            application.ActivateAction("follow", GLib.Variant.NewStrv(arguments));

            return 0;
        }

        application.OnActivate += async (_, _) =>
        {
            if (mainWindow is not null)
            {
                mainWindow.Present();

                return;
            }

            mainWindow = new MainWindow(application);
            mainWindow.Present();
            await mainWindow.StartAsync(launch);
        };

        // Akarui reads its own arguments; GTK gets none, so it does not reject them.
        return application.RunWithSynchronizationContext([]);
    }

    /// <summary>What to show at start, from the desktop file's actions or the command line.</summary>
    public sealed record LaunchRequest(string Page, bool StartsSession, string? OpenSymbol, string? ReadText = null)
    {
        /// <summary>akarui [--learn] [--page learn|decks|reading|cards|profile|exercises|settings] [--open 字] [--read text-uid]</summary>
        public static LaunchRequest Read(string[] arguments)
        {
            var page = "learn";
            var startsSession = false;
            string? openSymbol = null;
            string? readText = null;

            for (var index = 0; index < arguments.Length; index++)
            {
                var argument = arguments[index];
                var hasValue = index + 1 < arguments.Length;

                if (argument == "--learn")
                {
                    startsSession = true;
                }
                else if (argument == "--page" && hasValue)
                {
                    page = DesktopPages.Destination(arguments[++index]);
                }
                else if (argument == "--open" && hasValue)
                {
                    openSymbol = arguments[++index];
                }
                else if (argument == "--read" && hasValue)
                {
                    readText = arguments[++index];
                }
            }

            return new LaunchRequest(page, startsSession, openSymbol, readText);
        }
    }

    /// <summary>Errors that reach nobody else go to $XDG_DATA_HOME/akarui/errors.log.</summary>
    private static void LogError(object error)
    {
        try
        {
            AppState.EnsureDataFolder();
            var logPath = Path.Combine(AppState.DataFolder, "errors.log");
            File.AppendAllText(logPath, $"{DateTimeOffset.Now:O} {error}{Environment.NewLine}");
        }
        catch (IOException)
        {
            // Nowhere left to report it.
        }
    }
}
