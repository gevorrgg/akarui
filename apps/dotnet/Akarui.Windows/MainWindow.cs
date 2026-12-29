using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Akarui.Windows.Views;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using Windows.System;
using Windows.UI.ViewManagement;

namespace Akarui.Windows;

/// <summary>
/// The one window of Akarui: the title bar, the menu with the pages, and the page itself. The
/// title bar and the menu are flat, in the palette's frame colour, around the page in its page
/// colour. A study session hides the menu, so nothing competes with the card.
/// </summary>
/// <remarks>
/// Its parts are in several files: this one builds the window and starts the app,
/// MainWindow.Pages moves between pages, MainWindow.Theme changes the appearance, and
/// MainWindow.Dialogs shows questions, errors and short messages.
/// </remarks>
public sealed partial class MainWindow : Window, INavigator
{
    private const int MinimumWidth = 420;
    private const int MinimumHeight = 560;

    private readonly Grid root = new();
    private readonly WindowTitleBar titleBar;

    /// <summary>The menu with the pages on the left; the page itself is its content.</summary>
    private readonly NavigationView navigation = new();
    private readonly Microsoft.UI.Xaml.Controls.Primitives.ToggleButton profileButton = new();

    /// <summary>The page area with its rounded top corner, in the page colour.</summary>
    private readonly Border contentArea = new();

    /// <summary>Holds the page or the study session shown.</summary>
    private readonly Grid pageHost = new();

    public PeekLayer Peek { get; } = new();
    private readonly ToastMessage toast = new();
    private readonly UISettings systemSettings = new();
    private AppState? app;
    private AppView? currentView;
    private string currentPage = "learn";
    private int currentPagePosition;

    /// <summary>The order of the pages in the menu; a later page slides in from the right.</summary>
    private static readonly string[] PageOrder = DesktopPages.Ordered.Select(page => page.Name).ToArray();
    private const int SessionPosition = -1;

    public MainWindow()
    {
        Title = "Akarui";
        // Only seen for a moment at an edge being dragged, before the page has filled it.
        SystemBackdrop = new MicaBackdrop();
        ExtendsContentIntoTitleBar = true;
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "Akarui.ico"));
        titleBar = new WindowTitleBar(AppWindow.TitleBar);

        BuildLayout();
        SetTitleBar(titleBar.Root);
        Content = root;
        RestoreWindowSize();

        root.Loaded += async (_, _) => await StartAsync();
        Activated += (_, args) =>
        {
            if (args.WindowActivationState != WindowActivationState.Deactivated && currentView is LearnView learn)
            {
                learn.CheckDay();
            }
        };
        Closed += (_, _) => SaveWindowSizeAndClose();
    }

    public nint WindowHandle => WinRT.Interop.WindowNative.GetWindowHandle(this);

    public XamlRoot XamlRoot => root.XamlRoot;

    /// <summary>The title bar above, and below it the menu with the page beside it.</summary>
    private void BuildLayout()
    {
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.Children.Add(titleBar.Root);

        SetUpPageMenu();
        Grid.SetRow(navigation, 1);
        root.Children.Add(navigation);

        contentArea.CornerRadius = new CornerRadius(8, 0, 0, 0);
        contentArea.Child = CreateContentLayers();
        pageHost.Children.Add(CreateLoadingMessage("Getting ready…"));
        // Before the focused control, so that Enter and Esc mean the same on every page.
        root.PreviewKeyDown += OnKeyDown;
        // A library's own PageStack consumes Back first. The outer gesture returns to Profile.
        pageHost.PointerPressed += (_, args) =>
        {
            if (currentView is ExercisesView or SettingsView && args.GetCurrentPoint(pageHost).Properties.IsXButton1Pressed)
            {
                ShowPageNamed("profile");
                args.Handled = true;
            }
        };
    }

    /// <summary>
    /// The menu with the pages, with the learner’s identity at its foot. It folds to icons in a narrow window and
    /// stays off until the app has started.
    /// </summary>
    private void SetUpPageMenu()
    {
        navigation.PaneDisplayMode = NavigationViewPaneDisplayMode.Auto;
        navigation.IsBackButtonVisible = NavigationViewBackButtonVisible.Collapsed;
        navigation.IsSettingsVisible = false;
        navigation.OpenPaneLength = 220;
        navigation.CompactModeThresholdWidth = 640;
        _ = new PaneOpensAfterResizing(navigation, widthForOpenPane: 1100);
        foreach (var (name, title) in DesktopPages.Ordered)
        {
            if (name != "profile")
            {
                navigation.MenuItems.Add(CreateNavigationItem(title, name));
            }
        }
        profileButton.HorizontalAlignment = HorizontalAlignment.Stretch;
        profileButton.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        profileButton.Padding = new Thickness(7, 8, 7, 8);
        profileButton.Margin = new Thickness(4, 4, 4, 10);
        profileButton.CornerRadius = new CornerRadius(8);
        profileButton.BorderThickness = new Thickness(0);
        profileButton.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        profileButton.Click += (_, _) =>
        {
            profileButton.IsChecked = true;
            if (currentPage != "profile") ShowPageNamed("profile");
            if (navigation.DisplayMode != NavigationViewDisplayMode.Expanded) navigation.IsPaneOpen = false;
        };
        navigation.PaneFooter = profileButton;
        navigation.PaneOpening += (_, _) => SetProfileLabelVisible(true);
        navigation.PaneClosed += (_, _) => SetProfileLabelVisible(false);
        navigation.SelectionChanged += OnNavigationChanged;
        navigation.Content = contentArea;
        navigation.IsEnabled = false;
    }

    /// <summary>The page, with the layer where a held tile shows its card and the toast above it.</summary>
    private Grid CreateContentLayers()
    {
        var layers = new Grid();
        layers.Children.Add(pageHost);
        layers.Children.Add(Peek.Root);
        layers.Children.Add(toast.Root);

        return layers;
    }

    private static NavigationViewItem CreateNavigationItem(string label, string page)
    {
        var icon = page switch
        {
            "learn" => new FontIcon { Glyph = Glyphs.Learn },
            "decks" => new FontIcon { Glyph = Glyphs.Decks },
            "cards" => new FontIcon { Glyph = "字", FontFamily = Theme.GothicFont, FontSize = 17 },
            "reading" => new FontIcon { Glyph = Glyphs.Reading },
            _ => throw new ArgumentOutOfRangeException(nameof(page)),
        };
        return new NavigationViewItem { Content = label, Icon = icon, Tag = page };
    }

    private TextBlock? profileLabel;

    private void ShowIdentity(LearnerIdentity identity)
    {
        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.Children.Add(app!.Avatar.Create(identity.Name, identity.Picture, 26));
        profileLabel = new TextBlock
        {
            Text = identity.Name,
            Margin = new Thickness(10, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        SetProfileLabelVisible(navigation.IsPaneOpen);
        Grid.SetColumn(profileLabel, 1);
        row.Children.Add(profileLabel);
        profileButton.Content = row;
        Ui.Named(profileButton, $"Profile · {identity.Name}");
        ToolTipService.SetToolTip(profileButton, $"Profile · {identity.Name}");
    }

    private void SetProfileLabelVisible(bool visible)
    {
        if (profileLabel is not null) profileLabel.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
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
            ShowIdentity(app.Identity.Current);
            app.Identity.Changed += ShowIdentity;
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

    // Keyboard

    private void OnKeyDown(object sender, KeyRoutedEventArgs args)
    {
        // Ctrl+1…5 follow the menu order.
        var isControlDown = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control).HasFlag(global::Windows.UI.Core.CoreVirtualKeyStates.Down);
        var pageNumber = args.Key - VirtualKey.Number1;

        if (isControlDown && pageNumber >= 0 && pageNumber < PageOrder.Length && currentView is not SessionView)
        {
            ShowPageNamed(PageOrder[pageNumber]);
            args.Handled = true;

            return;
        }

        currentView?.HandleKey(args);
        if (!args.Handled && currentView is ExercisesView or SettingsView && PageStack.IsBack(args))
        {
            ShowPageNamed("profile");
            args.Handled = true;
        }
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
