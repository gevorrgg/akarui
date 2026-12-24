using Akarui.Shared;
using Akarui.Shared.Protocol;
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
    void ShowPageNamed(string page);
    void StartSession(IReadOnlyList<string>? onlySymbols = null, SessionFocus? focus = null);
    Task OpenCharacterAsync(string symbol);
    Task ShowErrorAsync(string title, Exception error);
    Task<bool> ConfirmAsync(string heading, string body, string confirmLabel, bool isDestructive);
    void ShowToast(string text);

    /// <summary>The layer over the pages where a held tile shows its card.</summary>
    PeekLayer Peek { get; }
}

/// <summary>
/// The one window of Akarui: a flat title bar and navigation pane in the palette's frame colour,
/// around the page in its page colour.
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

    public PeekLayer Peek { get; } = new();
    private readonly InfoBar toast = new() { IsClosable = false, Severity = InfoBarSeverity.Informational };
    private CancellationTokenSource? toastTimer;
    private readonly UISettings systemSettings = new();
    private AppState? app;
    private AppView? currentView;
    private string currentPage = "learn";
    private int currentPagePosition;

    /// <summary>The order of the pages in the menu; a later page slides in from the right.</summary>
    private static readonly string[] PageOrder = ["learn", "cards", "decks", "reading", "exercises", "progress", "settings"];
    private const int SessionPosition = -1;

    public MainWindow()
    {
        Title = "Akarui";
        // Only seen for a moment at an edge being dragged, before the page has filled it.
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
        _ = new PaneOpensAfterResizing(navigation, widthForOpenPane: 1100);
        navigation.MenuItems.Add(CreateNavigationItem("Learn", Glyphs.Learn, "learn"));
        navigation.MenuItems.Add(CreateCharacterNavigationItem("Cards", "字", "cards"));
        navigation.MenuItems.Add(CreateNavigationItem("Decks", Glyphs.Decks, "decks"));
        navigation.MenuItems.Add(CreateNavigationItem("Reading", Glyphs.Reading, "reading"));
        navigation.MenuItems.Add(CreateNavigationItem("Exercises", Glyphs.Exercises, "exercises"));
        navigation.MenuItems.Add(CreateNavigationItem("Progress", Glyphs.Progress, "progress"));
        navigation.SelectionChanged += OnNavigationChanged;
        navigation.Content = contentArea;
        navigation.IsEnabled = false;

        Grid.SetRow(navigation, 1);
        root.Children.Add(navigation);

        contentArea.CornerRadius = new CornerRadius(8, 0, 0, 0);
        var contentLayers = new Grid();
        contentLayers.Children.Add(pageHost);
        contentLayers.Children.Add(Peek.Root);
        toast.VerticalAlignment = VerticalAlignment.Bottom;
        toast.HorizontalAlignment = HorizontalAlignment.Center;
        toast.Margin = new Thickness(16, 0, 16, 24);
        toast.IsOpen = false;
        contentLayers.Children.Add(toast);
        contentArea.Child = contentLayers;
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
            UpdateTitleBarButtons(app.Theme);
            ShowPage(currentPage);

            return;
        }

        _ = FadeToThemeAsync();
    }

    /// <summary>The window's own buttons are drawn by Windows, so they are faded along by hand.</summary>
    private async Task FadeToThemeAsync()
    {
        var inkBefore = titleBarInk;

        void FadeTitleBarButtons(double share)
        {
            AppWindow.TitleBar.ButtonForegroundColor = Theme.Mix(inkBefore, app!.Theme.Ink, share);
        }

        await Motion.CrossfadeAsync(root, ChangeThemeAsync, FadeTitleBarButtons, app!.Theme.UsesAnimations);
        UpdateTitleBarButtons(app.Theme);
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
        // Opaque, so that the picture that fades out in a theme change holds the whole window.
        root.Background = new SolidColorBrush(theme.Frame);
        contentArea.Background = new SolidColorBrush(theme.Page);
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

    private global::Windows.UI.Color titleBarInk;

    private void UpdateTitleBarButtons(Theme theme)
    {
        titleBarInk = theme.Ink;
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
            "decks" => new DecksView(app!, this),
            "reading" => new ReadingView(app!, this),
            "exercises" => new ExercisesView(app!, this),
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

    public void ShowLearn() => ShowPageNamed("learn");

    /// <summary>Shows a page by name, choosing it in the menu (which shows it).</summary>
    public void ShowPageNamed(string page)
    {
        if (page == "settings")
        {
            navigation.SelectedItem = navigation.SettingsItem;

            return;
        }

        var item = navigation.MenuItems.OfType<NavigationViewItem>().FirstOrDefault(item => (string)item.Tag == page);

        if (item is null)
        {
            return;
        }

        if (ReferenceEquals(navigation.SelectedItem, item))
        {
            ShowPage(page);
        }
        else
        {
            navigation.SelectedItem = item;
        }
    }

    public void StartSession(IReadOnlyList<string>? onlySymbols = null, SessionFocus? focus = null)
    {
        ShowView(new SessionView(app!, this, onlySymbols, focus), SessionPosition);
    }

    public async Task OpenCharacterAsync(string symbol)
    {
        try
        {
            var viewBefore = currentView;
            var dialog = new CharacterDialog(app!, this, symbol);
            await dialog.ShowAsync();

            // The page stays as it was, unless what it shows was changed; then it is brought up to date in place.
            var isStillOnSamePage = currentView == viewBefore;
            var isOnBrowsingPage = currentView is CardsView or LearnView or ProgressView or DecksView;
            var showsOldState = dialog.HasChangedCharacter && isStillOnSamePage && isOnBrowsingPage;

            if (showsOldState)
            {
                await currentView!.RefreshAsync();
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
        }.ClosedByClickOutside().OpeningSmoothly(app?.Theme.UsesAnimations ?? false);

        await dialog.ShowAsync();
    }

    public async Task<bool> ConfirmAsync(string heading, string body, string confirmLabel, bool isDestructive)
    {
        var dialog = new ContentDialog
        {
            Title = heading,
            Content = new TextBlock { Text = body, TextWrapping = TextWrapping.Wrap },
            PrimaryButtonText = confirmLabel,
            CloseButtonText = "Cancel",
            DefaultButton = isDestructive ? ContentDialogButton.Close : ContentDialogButton.Primary,
            XamlRoot = root.XamlRoot,
            RequestedTheme = root.RequestedTheme,
        }.ClosedByClickOutside().OpeningSmoothly(app?.Theme.UsesAnimations ?? false);

        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    /// <summary>A short message at the bottom of the page that goes away by itself.</summary>
    public void ShowToast(string text)
    {
        toastTimer?.Cancel();
        var timer = new CancellationTokenSource();
        toastTimer = timer;
        toast.Message = text;
        toast.IsOpen = true;
        _ = HideToastLaterAsync(timer.Token);
    }

    private async Task HideToastLaterAsync(CancellationToken cancellation)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(3), cancellation);
            toast.IsOpen = false;
        }
        catch (TaskCanceledException)
        {
            // A newer message took its place.
        }
    }

    // Keyboard

    private void OnKeyDown(object sender, KeyRoutedEventArgs args)
    {
        // Ctrl+1…7 go to the pages in the menu's order, as on the Mac.
        var isControlDown = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control).HasFlag(global::Windows.UI.Core.CoreVirtualKeyStates.Down);
        var pageNumber = args.Key - VirtualKey.Number1;

        if (isControlDown && pageNumber >= 0 && pageNumber < PageOrder.Length && currentView is not SessionView)
        {
            ShowPageNamed(PageOrder[pageNumber]);
            args.Handled = true;

            return;
        }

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
