using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Linux.Views;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux;

/// <summary>
/// The one window of Akarui: a sidebar with the pages, and the page itself beside it. A study
/// session takes the whole window, without the sidebar, so nothing competes with the card.
/// </summary>
/// <remarks>
/// Its parts are in several files: this one builds the window and starts the app,
/// MainWindow.Pages moves between pages, MainWindow.Theme changes the appearance, and
/// MainWindow.Dialogs shows questions, errors and short messages.
/// </remarks>
public sealed partial class MainWindow : INavigator
{
    private const int MinimumWidth = 360;
    private const int MinimumHeight = 560;

    private readonly Adw.ApplicationWindow window;
    private readonly Adw.OverlaySplitView split = Adw.OverlaySplitView.New();
    private readonly PageSidebar sidebar = new(PageList);

    /// <summary>Holds the pages themselves and slides between them.</summary>
    private readonly Gtk.Stack pageSlides = Gtk.Stack.New();

    /// <summary>One box for each page, by name, that holds the page while it is shown.</summary>
    private readonly Dictionary<string, Gtk.Box> pageHosts = [];

    /// <summary>Holds a study session, which takes the whole window.</summary>
    private readonly Gtk.Box sessionHost = Gtk.Box.New(Gtk.Orientation.Vertical, 0);

    /// <summary>Switches between the pages with their sidebar ("pages") and a session ("session").</summary>
    private readonly Gtk.Stack modeStack = Gtk.Stack.New();

    /// <summary>Where the old colours fade out over the new ones when the theme changes.</summary>
    private readonly Gtk.Overlay themeOverlay = Gtk.Overlay.New();
    private readonly Adw.ToastOverlay toasts = Adw.ToastOverlay.New();
    private readonly Gtk.CssProvider styleProvider = Gtk.CssProvider.New();
    private AppState? app;
    private AppView? currentView;
    private string currentPage = "learn";

    /// <summary>The pages in the sidebar's order, as on the Mac: name, title, icon.</summary>
    public static readonly IReadOnlyList<(string Name, string Title, string Icon)> PageList =
        DesktopPages.Ordered.Select(page => (page.Name, page.Title, PageIcon(page.Name))).ToArray();

    private static string PageIcon(string page) => page switch
    {
        "learn" => Ui.Icons.Learn,
        "decks" => Ui.Icons.Decks,
        "cards" => Ui.Icons.Cards,
        "profile" => "avatar-default-symbolic",
        "reading" => Ui.Icons.Reading,
        _ => throw new ArgumentOutOfRangeException(nameof(page)),
    };

    public MainWindow(Adw.Application application)
    {
        window = Adw.ApplicationWindow.New(application);
        window.SetTitle("Akarui");
        window.SetIconName("app.akarui.Akarui");
        window.SetSizeRequest(MinimumWidth, MinimumHeight);
        RestoreWindowSize();
        AddOwnIcons();

        BuildLayout();
        ListenToKeys();
        window.OnNotify += (_, args) =>
        {
            if (args.Pspec.GetName() == "is-active" && window.IsActive && currentView is LearnView learn)
            {
                learn.CheckDay();
            }
        };
        window.OnCloseRequest += (_, _) =>
        {
            SaveWindowSizeAndClose();

            return false;
        };
    }

    public Gtk.Window Window => window;

    public PeekLayer Peek { get; private set; } = null!;

    /// <summary>Icons that come with Akarui, such as 字 for the cards page.</summary>
    private static void AddOwnIcons()
    {
        // As part of the hicolor theme, whose folders GTK knows without an index.theme here: icons read
        // straight from a folder are drawn as they are, while themed symbolic ones take the text colour.
        var iconFolder = Path.Combine(AppContext.BaseDirectory, "Assets", "icons");
        var iconTheme = Gtk.IconTheme.GetForDisplay(Gdk.Display.GetDefault()!);
        iconTheme.AddSearchPath(iconFolder);
    }

    public void Present() => window.Present();

    /// <summary>
    /// The sidebar with the pages, as on the Mac, and the page beside it with its own header bar. A
    /// narrow window folds the sidebar away; the header bar's sidebar button brings it over the page.
    /// </summary>
    private void BuildLayout()
    {
        foreach (var page in PageList)
        {
            AddPageHost(page.Name);
        }

        // Child routes have ordinary slide destinations, but no independent sidebar row.
        AddPageHost("exercises");
        AddPageHost("settings");
        sidebar.PageChosen += OnPageChosen;

        pageSlides.SetTransitionDuration(Motion.SlideMilliseconds);
        pageSlides.SetVexpand(true);
        pageSlides.SetHexpand(true);

        split.SetSidebar(sidebar.Widget);
        Peek = new PeekLayer(pageSlides);
        split.SetContent(Peek.Widget);
        split.SetMinSidebarWidth(200);
        split.SetMaxSidebarWidth(260);
        split.SetSidebarWidthFraction(0.22);
        FoldSidebarInNarrowWindow();

        sessionHost.SetVexpand(true);
        modeStack.AddNamed(split, "pages");
        modeStack.AddNamed(sessionHost, "session");
        modeStack.SetTransitionType(Gtk.StackTransitionType.SlideLeftRight);
        modeStack.SetTransitionDuration(Motion.SlideMilliseconds);

        themeOverlay.SetChild(modeStack);
        toasts.SetChild(themeOverlay);
        window.SetContent(toasts);

        pageSlides.SetSensitive(false);
        pageHosts["learn"].Append(CreateLoadingMessage("Getting ready…"));
        sidebar.MarkPageAsShown("learn");
    }

    private void AddPageHost(string page)
    {
        var host = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
        host.SetVexpand(true);
        pageHosts[page] = host;
        pageSlides.AddNamed(host, page);
    }

    /// <summary>Narrow windows fold the sidebar away; it comes back over the page from the header bar.</summary>
    private void FoldSidebarInNarrowWindow()
    {
        var narrow = Adw.Breakpoint.New(Adw.BreakpointCondition.Parse("max-width: 640sp"));
        narrow.AddSetter(split, "collapsed", new GObject.Value(true));
        window.AddBreakpoint(narrow);
    }

    /// <summary>
    /// The header bar of a page: its title, and the button that brings back a folded sidebar. Pages
    /// add their own buttons at the end.
    /// </summary>
    public Adw.HeaderBar CreateHeaderBar(string title, Gtk.Widget? titleWidget = null)
    {
        var header = Adw.HeaderBar.New();
        header.SetCenteringPolicy(Adw.CenteringPolicy.Strict);
        header.SetTitleWidget(titleWidget ?? Adw.WindowTitle.New(title, ""));
        header.PackStart(CreateShowSidebarButton());

        return header;
    }

    /// <summary>A button shown only while the sidebar is folded away; it brings the sidebar over the page.</summary>
    private Gtk.ToggleButton CreateShowSidebarButton()
    {
        var button = Gtk.ToggleButton.New();
        button.SetIconName("sidebar-show-symbolic");
        button.SetTooltipText("Show Pages");
        split.BindProperty("collapsed", button, "visible", GObject.BindingFlags.SyncCreate);
        split.BindProperty("show-sidebar", button, "active", GObject.BindingFlags.SyncCreate | GObject.BindingFlags.Bidirectional);

        return button;
    }

    private static Gtk.Widget CreateLoadingMessage(string text)
    {
        var message = Ui.Centered(Ui.Muted(text, "body-large"));
        message.SetVexpand(true);
        message.SetValign(Gtk.Align.Center);

        return message;
    }

    // Starting

    public async Task StartAsync(Program.LaunchRequest launch)
    {
        try
        {
            var styleManager = Adw.StyleManager.GetDefault();
            var deviceIsDark = styleManager.GetDark();
            app = await AppState.StartAsync(deviceIsDark);
            sidebar.ShowIdentity(app.Identity.Current, app.Avatar);
            app.Identity.Changed += identity => sidebar.ShowIdentity(identity, app.Avatar);
            app.AppearanceChanged += ApplyTheme;
            app.ProgressReplaced += () => ShowPage(currentPage);
            styleManager.OnNotify += (_, args) => OnStyleManagerChanged(args.Pspec.GetName());
            Gtk.StyleContext.AddProviderForDisplay(Gdk.Display.GetDefault()!, styleProvider, 800);

            currentPage = pageHosts.ContainsKey(launch.Page) ? launch.Page : "learn";
            ApplyTheme();
            pageSlides.SetSensitive(true);
            _ = SyncInBackgroundAsync();
            await FollowLaunchRequestAsync(launch);
        }
        catch (Exception error)
        {
            Ui.RemoveAllChildren(pageHosts["learn"]);
            pageHosts["learn"].Append(CreateLoadingMessage($"Akarui could not start: {error.Message}"));
            Console.Error.WriteLine(error);
        }
    }

    /// <summary>
    /// A later launch, such as a desktop action, while Akarui is already open. A study session in
    /// progress is left alone; otherwise the requested page, session or character is shown.
    /// </summary>
    public async Task FollowLaterLaunchAsync(Program.LaunchRequest launch)
    {
        var isStillStarting = app is null;
        var isStudying = modeStack.GetVisibleChildName() == "session";

        if (isStillStarting || isStudying)
        {
            return;
        }

        var isKnownPage = pageHosts.ContainsKey(launch.Page);
        var pageToShow = isKnownPage ? launch.Page : currentPage;

        if (pageToShow != currentPage)
        {
            ShowPage(pageToShow);
        }

        await FollowLaunchRequestAsync(launch);
    }

    private async Task FollowLaunchRequestAsync(Program.LaunchRequest launch)
    {
        if (launch.StartsSession)
        {
            StartSession();
        }

        if (launch.OpenSymbol is string symbol)
        {
            await OpenCharacterAsync(symbol);
        }

        if (launch.ReadText is string uid)
        {
            app!.Reading.PendingText = uid;
            ShowPage("reading");
        }
    }

    private async Task SyncInBackgroundAsync()
    {
        try
        {
            await app!.SyncIfConfiguredAsync();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or EngineException)
        {
            // The sync folder may be offline; the next sync tries again.
        }
    }

    // Keyboard

    private void ListenToKeys()
    {
        // Before the focused widget, so that Enter and Esc mean the same on every page.
        var keys = Gtk.EventControllerKey.New();
        keys.SetPropagationPhase(Gtk.PropagationPhase.Capture);
        keys.OnKeyPressed += (_, args) =>
        {
            var hasDialogOpen = window.GetVisibleDialog() is not null;

            if (hasDialogOpen || currentView is null)
            {
                return false;
            }

            // Ctrl+1 to Ctrl+5 open the pages in the sidebar's order.
            var isControl = (args.State & Gdk.ModifierType.ControlMask) != 0;
            var pageNumber = (int)args.Keyval - (int)Gdk.Constants.KEY_1;
            var isPageKey = isControl && pageNumber >= 0 && pageNumber < PageList.Count;

            if (isPageKey && currentView is not SessionView)
            {
                ShowPage(PageList[pageNumber].Name);

                return true;
            }

            return currentView.HandleKey(args.Keyval, args.State);
        };

        window.AddController(keys);
    }

    // Window size

    private void RestoreWindowSize()
    {
        var preferences = DevicePreferences.Load(Path.Combine(AppState.DataFolder, "device.json"));
        var hasSavedSize = preferences.WindowWidth > 0 && preferences.WindowHeight > 0;
        var width = hasSavedSize ? preferences.WindowWidth : 1080;
        var height = hasSavedSize ? preferences.WindowHeight : 800;
        window.SetDefaultSize(width, height);
    }

    private void SaveWindowSizeAndClose()
    {
        if (app is null)
        {
            return;
        }

        window.GetDefaultSize(out var width, out var height);
        app.SavePreferences(app.Preferences with { WindowWidth = width, WindowHeight = height });
        currentView?.Leave();
        app.Dispose();
        app = null;
    }
}
