using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Linux.Views;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux;

/// <summary>
/// The one window of Akarui: a header bar with the four pages, and the page itself. A study session
/// takes the whole window, without the header bar, so nothing competes with the card.
/// </summary>
public sealed class MainWindow : INavigator
{
    private const int MinimumWidth = 360;
    private const int MinimumHeight = 560;

    private readonly Adw.ApplicationWindow window;
    private readonly Adw.OverlaySplitView split = Adw.OverlaySplitView.New();
    private readonly Gtk.ListBox sidebarList = Gtk.ListBox.New();
    private readonly List<(string Name, Gtk.ListBoxRow Row)> sidebarRows = [];

    /// <summary>Holds the pages themselves and slides between them.</summary>
    private readonly Gtk.Stack pageSlides = Gtk.Stack.New();
    private readonly Gtk.Overlay themeOverlay = Gtk.Overlay.New();
    private readonly Adw.ToastOverlay toasts = Adw.ToastOverlay.New();
    private readonly Gtk.Box sessionHost = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
    private readonly Gtk.Stack modeStack = Gtk.Stack.New();
    private readonly Dictionary<string, Gtk.Box> pageHosts = [];
    private readonly Gtk.CssProvider styleProvider = Gtk.CssProvider.New();
    private AppState? app;
    private AppView? currentView;
    private string currentPage = "learn";
    private bool isChoosingRowInCode;

    /// <summary>The pages in the sidebar's order, as on the Mac: name, title, icon.</summary>
    public static readonly IReadOnlyList<(string Name, string Title, string Icon)> PageList =
    [
        ("learn", "Learn", Ui.Icons.Learn),
        ("cards", "Cards", Ui.Icons.Cards),
        ("decks", "Decks", Ui.Icons.Decks),
        ("reading", "Reading", Ui.Icons.Reading),
        ("exercises", "Exercises", Ui.Icons.Exercises),
        ("progress", "Progress", Ui.Icons.Progress),
        ("settings", "Settings", Ui.Icons.Settings),
    ];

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
    /// A sidebar with the pages, as on the Mac, and the page beside it with its own header bar. A
    /// narrow window folds the sidebar away; the header bar's sidebar button brings it over the page.
    /// </summary>
    private void BuildLayout()
    {
        sidebarList.AddCssClass("navigation-sidebar");
        sidebarList.SetSelectionMode(Gtk.SelectionMode.Browse);

        foreach (var (name, title, icon) in PageList)
        {
            AddPage(name, title, icon);
        }

        sidebarList.OnRowSelected += (_, args) =>
        {
            if (isChoosingRowInCode || args.Row is null)
            {
                return;
            }

            var chosen = sidebarRows.FirstOrDefault(entry => entry.Row == args.Row).Name;

            if (chosen is not null)
            {
                OnPageChosen(chosen);
            }
        };

        var sidebarScroller = Gtk.ScrolledWindow.New();
        sidebarScroller.SetPolicy(Gtk.PolicyType.Never, Gtk.PolicyType.Automatic);
        sidebarScroller.SetChild(sidebarList);
        sidebarScroller.SetVexpand(true);

        var sidebarHeader = Adw.HeaderBar.New();
        sidebarHeader.SetTitleWidget(Adw.WindowTitle.New("Akarui", ""));

        var sidebar = Adw.ToolbarView.New();
        sidebar.AddTopBar(sidebarHeader);
        sidebar.SetContent(sidebarScroller);

        pageSlides.SetTransitionDuration(Motion.SlideMilliseconds);
        pageSlides.SetVexpand(true);
        pageSlides.SetHexpand(true);

        split.SetSidebar(sidebar);
        Peek = new PeekLayer(pageSlides);
        split.SetContent(Peek.Widget);
        split.SetMinSidebarWidth(200);
        split.SetMaxSidebarWidth(260);
        split.SetSidebarWidthFraction(0.22);

        // Narrow windows fold the sidebar away; it comes back over the page from the header bar.
        var narrow = Adw.Breakpoint.New(Adw.BreakpointCondition.Parse("max-width: 640sp"));
        narrow.AddSetter(split, "collapsed", new GObject.Value(true));
        window.AddBreakpoint(narrow);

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
        SelectSidebarRow("learn");
    }

    private void AddPage(string name, string title, string iconName)
    {
        var host = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
        host.SetVexpand(true);
        pageHosts[name] = host;
        pageSlides.AddNamed(host, name);

        var icon = Gtk.Image.NewFromIconName(iconName);
        var label = Gtk.Label.New(title);
        label.SetXalign(0);
        var content = Gtk.Box.New(Gtk.Orientation.Horizontal, 12);
        content.Append(icon);
        content.Append(label);
        content.SetMarginTop(2);
        content.SetMarginBottom(2);
        content.SetMarginStart(4);

        var row = Gtk.ListBoxRow.New();
        row.SetChild(content);
        row.SetTooltipText(title);
        sidebarList.Append(row);
        sidebarRows.Add((name, row));
    }

    private void SelectSidebarRow(string page)
    {
        var row = sidebarRows.FirstOrDefault(entry => entry.Name == page).Row;

        if (row is null)
        {
            return;
        }

        isChoosingRowInCode = true;
        sidebarList.SelectRow(row);
        isChoosingRowInCode = false;
    }

    /// <summary>
    /// The header bar of a page: its title, and the button that brings back a folded sidebar. Pages
    /// add their own buttons at the end.
    /// </summary>
    public Adw.HeaderBar CreateHeaderBar(string title, Gtk.Widget? titleWidget = null)
    {
        var header = Adw.HeaderBar.New();
        header.SetTitleWidget(titleWidget ?? Adw.WindowTitle.New(title, ""));

        var sidebarButton = Gtk.ToggleButton.New();
        sidebarButton.SetIconName("sidebar-show-symbolic");
        sidebarButton.SetTooltipText("Show Pages");
        split.BindProperty("collapsed", sidebarButton, "visible", GObject.BindingFlags.SyncCreate);
        split.BindProperty("show-sidebar", sidebarButton, "active", GObject.BindingFlags.SyncCreate | GObject.BindingFlags.Bidirectional);
        header.PackStart(sidebarButton);

        return header;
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

    private void OnStyleManagerChanged(string propertyName)
    {
        var isFollowingDevice = app!.Settings.Appearance.ColorMode == "device";

        if (propertyName == "dark" && isFollowingDevice)
        {
            app.UseDeviceColorMode(Adw.StyleManager.GetDefault().GetDark());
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

    private bool hasAppliedTheme;

    /// <summary>
    /// The first theme is applied at once; later ones fade in over the old colours, while the
    /// page is built again underneath in the new appearance.
    /// </summary>
    private void ApplyTheme()
    {
        UseSlideAnimations(app!.Theme.UsesAnimations);

        if (!hasAppliedTheme)
        {
            hasAppliedTheme = true;
            UseThemeColors();
            ShowPage(currentPage);

            return;
        }

        _ = Motion.CrossfadeAsync(themeOverlay, modeStack, ChangeThemeAsync, app.Theme.UsesAnimations);
    }

    private void UseSlideAnimations(bool animates)
    {
        var transition = Motion.SlideTransition(animates);
        pageSlides.SetTransitionType(transition);
        modeStack.SetTransitionType(transition);
    }

    private async Task ChangeThemeAsync()
    {
        UseThemeColors();

        var isSession = currentView is SessionView;

        if (!isSession)
        {
            await RedrawCurrentPageAsync();
        }
    }

    private void UseThemeColors()
    {
        var colorMode = app!.Settings.Appearance.ColorMode;
        var colorScheme = colorMode switch
        {
            "dark" => Adw.ColorScheme.ForceDark,
            "light" => Adw.ColorScheme.ForceLight,
            _ => Adw.ColorScheme.Default,
        };

        Adw.StyleManager.GetDefault().SetColorScheme(colorScheme);
        styleProvider.LoadFromString(app.Theme.CreateStyleSheet());
    }

    /// <summary>Builds the page again while the old one stays on screen, then swaps them.</summary>
    private async Task RedrawCurrentPageAsync()
    {
        var pageBeingRedrawn = currentPage;
        var replacement = CreateView(pageBeingRedrawn);

        try
        {
            await replacement.LoadAsync();
        }
        catch (Exception error)
        {
            await ShowErrorAsync("Something went wrong", error);

            return;
        }

        var learnerHasMovedOn = currentPage != pageBeingRedrawn || currentView is SessionView;

        if (learnerHasMovedOn)
        {
            return;
        }

        currentView?.Leave();
        currentView = replacement;
        var host = pageHosts[pageBeingRedrawn];
        Ui.RemoveAllChildren(host);
        host.Append(replacement.Widget);
    }

    // Moving between pages

    private void OnPageChosen(string chosenPage)
    {
        if (split.GetCollapsed())
        {
            split.SetShowSidebar(false);
        }

        var isAlreadyShown = chosenPage == currentPage && currentView is not null && currentView is not SessionView;

        if (!isAlreadyShown)
        {
            ShowPage(chosenPage);
        }
    }

    private int viewRequestNumber;

    /// <summary>
    /// Shows a page once it has what it needs; the stack slides to it from the side it lies on
    /// in the switcher. A page the learner has already moved past is dropped.
    /// </summary>
    private void ShowPage(string page)
    {
        if (app is null)
        {
            return;
        }

        currentPage = page;
        var view = CreateView(page);
        currentView?.Leave();
        currentView = view;

        SelectSidebarRow(page);

        _ = LoadAndShowAsync(view, () =>
        {
            var host = pageHosts[page];
            Ui.RemoveAllChildren(host);
            host.Append(view.Widget);
            pageSlides.SetVisibleChildName(page);
            modeStack.SetVisibleChildName("pages");
        });
    }

    private async Task LoadAndShowAsync(AppView view, Action show)
    {
        var requestNumber = ++viewRequestNumber;

        try
        {
            await view.LoadAsync();
        }
        catch (Exception error)
        {
            await ShowErrorAsync("Something went wrong", error);

            return;
        }

        var isStillWanted = requestNumber == viewRequestNumber;

        if (isStillWanted)
        {
            show();
        }
    }

    private AppView CreateView(string page)
    {
        return page switch
        {
            "cards" => new CardsView(app!, this),
            "decks" => new DecksView(app!, this),
            "reading" => new ReadingView(app!, this),
            "exercises" => new ExercisesView(app!, this),
            "progress" => new ProgressView(app!, this),
            "settings" => new SettingsView(app!, this),
            _ => new LearnView(app!, this),
        };
    }

    public void ShowLearn()
    {
        ShowPage("learn");
    }

    public void ShowPageNamed(string page)
    {
        ShowPage(page);
    }

    public void StartSession(IReadOnlyList<string>? onlySymbols = null, SessionFocus? focus = null)
    {
        var session = new SessionView(app!, this, onlySymbols, focus);
        currentView?.Leave();
        currentView = session;

        _ = LoadAndShowAsync(session, () =>
        {
            Ui.RemoveAllChildren(sessionHost);
            sessionHost.Append(session.Widget);
            modeStack.SetVisibleChildName("session");
        });
    }

    public async Task OpenCharacterAsync(string symbol)
    {
        try
        {
            var viewBefore = currentView;
            var dialog = new CharacterDialog(app!, this, symbol);
            await dialog.ShowAsync();

            // Its progress may have changed; unless the dialog started a session, show it again.
            var isStillOnSamePage = currentView == viewBefore;
            var isOnBrowsingPage = currentView is CardsView or LearnView or ProgressView;

            if (isStillOnSamePage && isOnBrowsingPage)
            {
                ShowPage(currentPage);
            }
        }
        catch (Exception error)
        {
            await ShowErrorAsync("This card could not be opened", error);
        }
    }

    public async Task ShowErrorAsync(string title, Exception error)
    {
        Console.Error.WriteLine(error);
        await ChooseAsync(title, error.Message, [("ok", "OK")], "ok");
    }

    public async Task<bool> ConfirmAsync(string heading, string body, string confirmLabel, bool isDestructive)
    {
        var dialog = Adw.AlertDialog.New(heading, body);
        dialog.AddResponse("cancel", "Cancel");
        dialog.AddResponse("confirm", confirmLabel);
        var appearance = isDestructive ? Adw.ResponseAppearance.Destructive : Adw.ResponseAppearance.Suggested;
        dialog.SetResponseAppearance("confirm", appearance);
        dialog.SetDefaultResponse("cancel");
        dialog.SetCloseResponse("cancel");

        var response = await PresentAsync(dialog);

        return response == "confirm";
    }

    private async Task<string> ChooseAsync(string heading, string body, IEnumerable<(string Id, string Label)> responses, string defaultResponse)
    {
        var dialog = Adw.AlertDialog.New(heading, body);

        foreach (var (id, label) in responses)
        {
            dialog.AddResponse(id, label);
        }

        dialog.SetDefaultResponse(defaultResponse);
        dialog.SetCloseResponse(defaultResponse);

        return await PresentAsync(dialog);
    }

    private Task<string> PresentAsync(Adw.AlertDialog dialog)
    {
        var answer = new TaskCompletionSource<string>();
        dialog.OnResponse += (_, args) => answer.TrySetResult(args.Response);
        dialog.Present(window);

        return answer.Task;
    }

    public void ShowToast(string text)
    {
        toasts.AddToast(Adw.Toast.New(text));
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

            // Ctrl+1 to Ctrl+7 open the pages in the sidebar's order, as Command+1 to 7 on the Mac.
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
