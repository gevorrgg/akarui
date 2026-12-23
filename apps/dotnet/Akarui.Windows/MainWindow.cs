using Akarui.Shared;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Akarui.Windows.Views;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using Windows.System;
using Windows.UI.ViewManagement;

namespace Akarui.Windows;

/// <summary>What views may ask of the window: move between pages, open a character, show errors.</summary>
public interface INavigator
{
    nint WindowHandle { get; }
    XamlRoot XamlRoot { get; }
    void ShowLearn();
    void StartSession(IReadOnlyList<string>? onlySymbols = null);
    Task OpenCharacterAsync(string symbol);
    Task ShowErrorAsync(string title, Exception error);
}

/// <summary>
/// The one window of Akarui. Mica is used only on the title bar and the navigation pane; the area
/// where learning happens is flat, in the palette's own page colour.
/// </summary>
public sealed class MainWindow : Window, INavigator
{
    private const int MinimumWidth = 420;
    private const int MinimumHeight = 560;

    private readonly Grid root = new();
    // As tall as the "Tall" caption buttons, so their hover stays inside the title bar.
    private readonly Grid titleBar = new() { Height = 48 };
    private readonly NavigationView navigation = new();
    private readonly Border contentArea = new();
    private readonly Grid pageHost = new();
    private readonly UISettings systemSettings = new();
    private AppState? app;
    private AppView? currentView;
    private string currentPage = "learn";
    private int currentPagePosition;

    /// <summary>The order of the pages in the menu; a later page slides in from the right.</summary>
    private static readonly string[] PageOrder = ["learn", "cards", "progress", "settings"];
    private const int SessionPosition = -1;

    public MainWindow()
    {
        Title = "Akarui";
        SystemBackdrop = new MicaBackdrop();
        ExtendsContentIntoTitleBar = true;
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "Akarui.ico"));
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;

        BuildLayout();
        SetTitleBar(titleBar);
        Content = root;
        RestoreWindowSize();

        root.Loaded += async (_, _) => await StartAsync();
        Closed += (_, _) => SaveWindowSizeAndClose();
    }

    public nint WindowHandle => WinRT.Interop.WindowNative.GetWindowHandle(this);

    public XamlRoot XamlRoot => root.XamlRoot;

    private void BuildLayout()
    {
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var appName = new TextBlock
        {
            Text = "Akarui",
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(16, 0, 0, 0),
        };

        titleBar.Children.Add(appName);
        root.Children.Add(titleBar);

        navigation.PaneDisplayMode = NavigationViewPaneDisplayMode.Auto;
        navigation.IsBackButtonVisible = NavigationViewBackButtonVisible.Collapsed;
        navigation.IsSettingsVisible = true;
        navigation.OpenPaneLength = 220;
        navigation.CompactModeThresholdWidth = 640;
        navigation.ExpandedModeThresholdWidth = 1100;
        navigation.MenuItems.Add(CreateNavigationItem("Learn", Glyphs.Learn, "learn"));
        navigation.MenuItems.Add(CreateCharacterNavigationItem("Cards", "字", "cards"));
        navigation.MenuItems.Add(CreateNavigationItem("Progress", Glyphs.Progress, "progress"));
        navigation.SelectionChanged += OnNavigationChanged;
        navigation.Content = contentArea;
        navigation.IsEnabled = false;

        Grid.SetRow(navigation, 1);
        root.Children.Add(navigation);

        contentArea.CornerRadius = new CornerRadius(8, 0, 0, 0);
        contentArea.Child = pageHost;
        pageHost.Children.Add(CreateLoadingMessage("Getting ready…"));
        // Before the focused control, so that Enter and Esc mean the same on every page.
        root.PreviewKeyDown += OnKeyDown;
    }

    private static NavigationViewItem CreateNavigationItem(string label, string glyph, string page)
    {
        return new NavigationViewItem { Content = label, Icon = new FontIcon { Glyph = glyph }, Tag = page };
    }

    /// <summary>An item whose icon is a Japanese character instead of a symbol.</summary>
    private static NavigationViewItem CreateCharacterNavigationItem(string label, string character, string page)
    {
        var icon = new FontIcon { Glyph = character, FontFamily = Theme.GothicFont, FontSize = 17 };

        return new NavigationViewItem { Content = label, Icon = icon, Tag = page };
    }

    private static UIElement CreateLoadingMessage(string text)
    {
        var message = new TextBlock { Text = text, FontSize = 15, Opacity = 0.7 };

        return new Grid { Children = { Ui.Centered(message) }, VerticalAlignment = VerticalAlignment.Center };
    }

    // Starting

    private async Task StartAsync()
    {
        try
        {
            var deviceIsDark = IsDeviceDark();
            app = await AppState.StartAsync(deviceIsDark);
            app.AppearanceChanged += ApplyTheme;
            app.ProgressReplaced += () => ShowPage(currentPage);
            systemSettings.ColorValuesChanged += (_, _) => DispatcherQueue.TryEnqueue(() => app.UseDeviceColorMode(IsDeviceDark()));

            ApplyTheme();
            navigation.IsEnabled = true;
            navigation.SelectedItem = navigation.MenuItems[0];
            _ = SyncInBackgroundAsync();
        }
        catch (Exception error)
        {
            pageHost.Children.Clear();
            pageHost.Children.Add(CreateLoadingMessage($"Akarui could not start: {error.Message}"));
        }
    }

    private bool IsDeviceDark()
    {
        var background = systemSettings.GetColorValue(UIColorType.Background);
        var isDarkBackground = background.R + background.G + background.B < 384;

        return isDarkBackground;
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
    /// The first theme is applied at once; later ones fade in over the old colours, while the page
    /// is built again underneath in the new appearance.
    /// </summary>
    private void ApplyTheme()
    {
        if (!hasAppliedTheme)
        {
            hasAppliedTheme = true;
            UseThemeColors(app!.Theme);
            ShowPage(currentPage);

            return;
        }

        _ = Motion.CrossfadeAsync(root, ChangeThemeAsync, app!.Theme.UsesAnimations);
    }

    private async Task ChangeThemeAsync()
    {
        UseThemeColors(app!.Theme);
        await RedrawCurrentPageAsync();
    }

    private void UseThemeColors(Theme theme)
    {
        root.RequestedTheme = theme.ElementTheme;
        theme.ApplyToStandardControls(Application.Current.Resources);
        theme.ApplyToStandardControls(root.Resources);
        contentArea.Background = new SolidColorBrush(theme.Page);
        UpdateTitleBarButtons(theme);
    }

    /// <summary>
    /// Builds the page again in the new appearance while the old one stays on screen, then swaps
    /// them, so the window never flashes an empty page.
    /// </summary>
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
        pageHost.Children.Clear();
        pageHost.Children.Add(replacement);
    }

    private void UpdateTitleBarButtons(Theme theme)
    {
        var titleBarColors = AppWindow.TitleBar;
        titleBarColors.ButtonBackgroundColor = Colors.Transparent;
        titleBarColors.ButtonInactiveBackgroundColor = Colors.Transparent;
        titleBarColors.ButtonForegroundColor = theme.Ink;
        // The quiet grey hover of Windows itself, in the page's ink, instead of a coloured block.
        titleBarColors.ButtonHoverBackgroundColor = WithAlpha(theme.Ink, 0x14);
        titleBarColors.ButtonHoverForegroundColor = theme.Ink;
        titleBarColors.ButtonPressedBackgroundColor = WithAlpha(theme.Ink, 0x0c);
        titleBarColors.ButtonPressedForegroundColor = theme.Ink;
        titleBarColors.ButtonInactiveForegroundColor = theme.Muted;
    }

    private static global::Windows.UI.Color WithAlpha(global::Windows.UI.Color color, byte alpha)
    {
        return ColorHelper.FromArgb(alpha, color.R, color.G, color.B);
    }

    // Moving between pages

    private void OnNavigationChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        var page = args.IsSettingsSelected ? "settings" : (string)((NavigationViewItem)args.SelectedItem).Tag;
        ShowPage(page);
    }

    private void ShowPage(string page)
    {
        if (app is null)
        {
            return;
        }

        currentPage = page;
        var view = CreateView(page);
        var position = Array.IndexOf(PageOrder, page);
        ShowView(view, position);
    }

    private AppView CreateView(string page)
    {
        return page switch
        {
            "cards" => new CardsView(app!, this),
            "progress" => new ProgressView(app!, this),
            "settings" => new SettingsView(app!, this),
            _ => new LearnView(app!, this),
        };
    }

    private int viewRequestNumber;

    /// <summary>
    /// Shows a view once it has what it needs, sliding from the side it lies on: pages further
    /// down the menu come from the right, a study session comes from the right and goes back to
    /// the left. A view the learner has already moved past is dropped.
    /// </summary>
    private void ShowView(AppView view, int position)
    {
        currentView?.Leave();
        currentView = view;
        _ = LoadAndSlideInAsync(view, position);
    }

    private async Task LoadAndSlideInAsync(AppView view, int position)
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

        if (!isStillWanted)
        {
            return;
        }

        var direction = ChooseSlideDirection(position);
        currentPagePosition = position;

        var isSession = view is SessionView;
        navigation.IsPaneVisible = !isSession;
        contentArea.CornerRadius = isSession ? new CornerRadius(0) : new CornerRadius(8, 0, 0, 0);
        Motion.SlideTo(pageHost, view, direction, app!.Theme.UsesAnimations);
    }

    private SlideDirection ChooseSlideDirection(int nextPosition)
    {
        var isEnteringSession = nextPosition == SessionPosition;
        var isLeavingSession = currentPagePosition == SessionPosition;

        if (isEnteringSession)
        {
            return SlideDirection.FromRight;
        }

        if (isLeavingSession)
        {
            return SlideDirection.FromLeft;
        }

        var isFurtherDown = nextPosition >= currentPagePosition;

        return isFurtherDown ? SlideDirection.FromRight : SlideDirection.FromLeft;
    }

    public void ShowLearn()
    {
        currentPage = "learn";
        navigation.SelectedItem = navigation.MenuItems[0];
        ShowPage("learn");
    }

    public void StartSession(IReadOnlyList<string>? onlySymbols = null)
    {
        ShowView(new SessionView(app!, this, onlySymbols), SessionPosition);
    }

    public async Task OpenCharacterAsync(string symbol)
    {
        try
        {
            var viewBefore = currentView;
            var dialog = new CharacterDialog(app!, this, symbol);
            await dialog.ShowAsync();

            // Its progress may have changed; unless the dialog started a session, show it.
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
        var dialog = new ContentDialog
        {
            Title = title,
            Content = new TextBlock { Text = error.Message, TextWrapping = TextWrapping.Wrap },
            CloseButtonText = "OK",
            XamlRoot = root.XamlRoot,
            RequestedTheme = root.RequestedTheme,
        };

        await dialog.ShowAsync();
    }

    // Keyboard

    private void OnKeyDown(object sender, KeyRoutedEventArgs args)
    {
        currentView?.HandleKey(args);
    }

    // Window size

    private void RestoreWindowSize()
    {
        var preferences = DevicePreferences.Load(Path.Combine(AppState.DataFolder, "device.json"));
        var scale = GetScale();
        var hasSavedSize = preferences.WindowWidth > 0 && preferences.WindowHeight > 0;
        var width = hasSavedSize ? preferences.WindowWidth : (int)(1080 * scale);
        var height = hasSavedSize ? preferences.WindowHeight : (int)(820 * scale);
        AppWindow.Resize(new SizeInt32(width, height));

        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.PreferredMinimumWidth = (int)(MinimumWidth * scale);
            presenter.PreferredMinimumHeight = (int)(MinimumHeight * scale);
        }
    }

    private double GetScale()
    {
        var dotsPerInch = GetDpiForWindow(WindowHandle);

        return dotsPerInch / 96.0;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint windowHandle);

    private void SaveWindowSizeAndClose()
    {
        if (app is null)
        {
            return;
        }

        var size = AppWindow.Size;
        app.SavePreferences(app.Preferences with { WindowWidth = size.Width, WindowHeight = size.Height });
        currentView?.Leave();
        app.Dispose();
    }
}
