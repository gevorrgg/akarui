using System.Globalization;
using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Shared.Reading;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace Akarui.Windows.Views.Reading;

/// <summary>
/// The reading experience: one text, paragraph by paragraph, with furigana over its words. Clicking a
/// word shows it and its kanji, which can be added to My list; the header holds the text options (size
/// and furigana) and Mark as Read. The reader remembers where the learner was.
/// </summary>
public sealed class ReaderPage
{
    private const double SmallestSize = 14;
    private const double LargestSize = 36;

    // Segoe Fluent Icons glyphs with no name in Glyphs.
    private const string ZoomOutGlyph = "\uE71F";
    private const string ZoomInGlyph = "\uE8A3";

    private readonly AppState app;
    private readonly INavigator navigator;
    private readonly PageStack stack;
    private readonly string uid;
    private readonly StackPanel column = new() { Padding = new Thickness(24, 16, 24, 48) };
    private readonly ScrollViewer scroller = new() { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
    private readonly Grid pageHost = new();
    private readonly ToggleButton finishedButton = new();
    private readonly TextBlock sizeText = new() { Width = 40, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    private readonly List<FuriganaParagraph?> paragraphs = [];
    private readonly DispatcherTimer positionTimer = new() { Interval = TimeSpan.FromMilliseconds(600) };
    private ReadingDocument? document;
    private FuriganaParagraph? chosenParagraph;
    private int lastRecordedParagraph = -1;
    private bool isUpdatingFinished;
    private StackPanel? footerButtonHost;

    public ReaderPage(AppState app, INavigator navigator, PageStack stack, string uid)
    {
        this.app = app;
        this.navigator = navigator;
        this.stack = stack;
        this.uid = uid;

        scroller.Content = AppView.CreateCenteredColumns(column, 760);
        scroller.ViewChanged += (_, _) =>
        {
            positionTimer.Stop();
            positionTimer.Start();
        };
        positionTimer.Tick += (_, _) =>
        {
            positionTimer.Stop();
            RecordPositionNow();
        };

        column.Children.Add(Ui.WithMargin(new ProgressRing { IsActive = true, Width = 32, Height = 32 }, 0, 80, 0, 0));
        ShowPage("");
        Element = pageHost;
    }

    public FrameworkElement Element { get; }

    private ReadingState Reading => app.Reading;
    private Theme Theme => app.Theme;
    private ReadingPreferences Choices => app.Preferences.Reading;
    private double TextSize => Math.Clamp(Choices.TextSize, SmallestSize, LargestSize);
    private FuriganaMode Mode => FuriganaModes.FromRaw(Choices.Furigana);
    private bool IsFinished => Reading.Entry(uid)?.FinishedAt is not null;

    private void ShowPage(string title)
    {
        pageHost.Children.Clear();
        pageHost.Children.Add(stack.CreatePage(title, scroller, [CreateOptionsButton(), CreateFinishedButton()]));
    }

    public void Leave()
    {
        positionTimer.Stop();
        RecordPositionNow();
    }

    /// <summary>Ctrl+Plus and Ctrl+Minus change the text size.</summary>
    public bool HandleKey(KeyRoutedEventArgs args)
    {
        var isControlDown = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control).HasFlag(global::Windows.UI.Core.CoreVirtualKeyStates.Down);

        if (isControlDown && args.Key is VirtualKey.Add or (VirtualKey)187)
        {
            ChangeSize(2);
            args.Handled = true;

            return true;
        }

        if (isControlDown && args.Key is VirtualKey.Subtract or (VirtualKey)189)
        {
            ChangeSize(-2);
            args.Handled = true;

            return true;
        }

        return false;
    }

    public async Task LoadAsync()
    {
        try
        {
            await Reading.OpenAsync();
            var library = Reading.Library ?? throw new InvalidOperationException(Reading.Problem ?? "The reading library cannot be opened.");
            document = await library.DocumentAsync(uid);
            await Reading.RecordOpeningAsync(document.Summary);
        }
        catch (Exception error) when (error is InvalidOperationException or IOException or Microsoft.Data.Sqlite.SqliteException)
        {
            column.Children.Clear();
            column.Children.Add(Ui.Heading("This Text Cannot Be Opened", Theme));
            column.Children.Add(Ui.Muted(error.Message, Theme));

            return;
        }

        ShowPage(document.Summary.Title);
        ShowFinished();
        BuildText();
        RestorePosition();
    }

    // Header

    private UIElement CreateFinishedButton()
    {
        finishedButton.Content = Ui.Icon(Glyphs.Check, 14);
        finishedButton.Width = 36;
        finishedButton.Height = 36;
        finishedButton.Padding = new Thickness(0);
        finishedButton.CornerRadius = new CornerRadius(18);
        finishedButton.IsEnabled = document is not null;
        finishedButton.Click += (_, _) =>
        {
            if (!isUpdatingFinished)
            {
                _ = SetFinishedAsync(finishedButton.IsChecked == true);
            }
        };
        ShowFinished();

        return finishedButton;
    }

    private void ShowFinished()
    {
        isUpdatingFinished = true;
        finishedButton.IsEnabled = document is not null;
        finishedButton.IsChecked = IsFinished;
        var name = IsFinished ? "Read. Click to Mark It Unread" : "Mark as Read";
        ToolTipService.SetToolTip(finishedButton, name);
        AutomationProperties.SetName(finishedButton, name);
        isUpdatingFinished = false;
    }

    private async Task SetFinishedAsync(bool isFinished)
    {
        await Reading.SetFinishedAsync(uid, isFinished);
        ShowFinished();
        BuildFooterButton();
    }

    /// <summary>As in a reading app: the look of the text in one menu, size and furigana.</summary>
    private UIElement CreateOptionsButton()
    {
        var flyout = new Flyout { Content = Ui.Column(12, TextSizeStepper(), Ui.Divider(Theme), FuriganaChoices()) };
        var button = Ui.IconButton(Glyphs.TextSize, "Text Options", (sender, _) => flyout.ShowAt((FrameworkElement)sender), 36);

        return button;
    }

    /// <summary>Smaller, the size in points, Larger.</summary>
    private StackPanel TextSizeStepper()
    {
        var smaller = Ui.IconButton(ZoomOutGlyph, "Smaller Text (Ctrl+−)", (_, _) => ChangeSize(-2), 32);
        var larger = Ui.IconButton(ZoomInGlyph, "Larger Text (Ctrl++)", (_, _) => ChangeSize(2), 32);
        ShowSize();

        return Ui.Centered(Ui.Row(4, smaller, sizeText, larger));
    }

    /// <summary>A radio button per furigana mode; choosing one saves it and lays the text out again.</summary>
    private RadioButtons FuriganaChoices()
    {
        var furigana = new RadioButtons { Header = "Furigana" };

        foreach (var mode in Enum.GetValues<FuriganaMode>())
        {
            furigana.Items.Add(new RadioButton { Content = mode.Label(), Tag = mode.Raw() });
        }

        furigana.SelectedIndex = Array.IndexOf(Enum.GetValues<FuriganaMode>(), Mode);
        furigana.SelectionChanged += (_, _) =>
        {
            if (furigana.SelectedItem is RadioButton { Tag: string raw } && raw != Mode.Raw())
            {
                app.SavePreferences(app.Preferences with { Reading = Choices with { Furigana = raw } });
                RebuildKeepingPosition();
            }
        };

        return furigana;
    }

    private void ShowSize() => sizeText.Text = ((int)TextSize).ToString(CultureInfo.CurrentCulture);

    private void ChangeSize(double change)
    {
        var size = Math.Clamp(TextSize + change, SmallestSize, LargestSize);

        if (size == TextSize)
        {
            return;
        }

        app.SavePreferences(app.Preferences with { Reading = Choices with { TextSize = size } });
        ShowSize();
        RebuildKeepingPosition();
    }

    // The text

    private void BuildText()
    {
        if (document is null)
        {
            return;
        }

        column.Children.Clear();
        paragraphs.Clear();
        column.Spacing = Math.Round(TextSize * 0.7);
        column.Children.Add(ReaderTextFrame.Header(document, Reading, Theme, TextSize));

        foreach (var paragraph in document.Paragraphs)
        {
            if (paragraph.IsBlank)
            {
                // As on the Mac: a short gap, the column's spacing adds the rest.
                column.Children.Add(new Border { Height = Math.Round(TextSize * 0.4) });
                // Keeps the indexes in step with the document's paragraphs, which the saved position counts.
                paragraphs.Add(null);

                continue;
            }

            var shown = new FuriganaParagraph(paragraph, Theme, TextSize, Mode, Reading.Profile);
            shown.PieceChosen += (piece, anchor) => _ = ChooseAsync(shown, piece);
            paragraphs.Add(shown);
            column.Children.Add(shown.Element);
        }

        column.Children.Add(CreateFooter(document));
    }

    /// <summary>Shows Mark as Read, or Read once the text is marked, in the footer under the text.</summary>
    private void BuildFooterButton()
    {
        if (footerButtonHost is null)
        {
            return;
        }

        footerButtonHost.Children.Clear();
        footerButtonHost.Children.Add(Ui.PrimaryButton(IsFinished ? "Read ✓" : "Mark as Read", (_, _) => _ = SetFinishedAsync(!IsFinished)));
    }

    private StackPanel CreateFooter(ReadingDocument opened)
    {
        footerButtonHost = Ui.Column(0);
        BuildFooterButton();

        return ReaderTextFrame.Footer(opened, footerButtonHost, Theme);
    }

    // Position

    private int FirstVisibleParagraph()
    {
        var top = scroller.VerticalOffset;

        for (var index = 0; index < paragraphs.Count; index++)
        {
            if (paragraphs[index]?.Element is not FrameworkElement element)
            {
                continue;
            }

            var position = element.TransformToVisual(column).TransformPoint(new global::Windows.Foundation.Point(0, 0));

            if (position.Y + element.ActualHeight > top)
            {
                return index;
            }
        }

        return Math.Max(0, paragraphs.Count - 1);
    }

    private void RecordPositionNow()
    {
        if (document is null || paragraphs.Count == 0)
        {
            return;
        }

        var paragraph = FirstVisibleParagraph();

        if (paragraph != lastRecordedParagraph)
        {
            lastRecordedParagraph = paragraph;
            _ = Reading.RecordPositionAsync(uid, paragraph);
        }
    }

    /// <summary>Back where the learner left off, once the paragraphs have their sizes.</summary>
    private void RestorePosition()
    {
        var paragraph = Reading.Entry(uid)?.Paragraph ?? 0;

        if (paragraph > 0)
        {
            _ = ScrollToParagraphWhenLaidOutAsync(paragraph);
        }
    }

    private async Task ScrollToParagraphWhenLaidOutAsync(int paragraph)
    {
        for (var attempt = 0; attempt < 20; attempt++)
        {
            await Task.Delay(60);

            if (paragraphs.ElementAtOrDefault(paragraph)?.Element is FrameworkElement target && target.ActualHeight > 0)
            {
                var position = target.TransformToVisual(column).TransformPoint(new global::Windows.Foundation.Point(0, 0));
                scroller.ChangeView(null, position.Y, null, disableAnimation: true);
                lastRecordedParagraph = paragraph;

                return;
            }
        }
    }

    private void RebuildKeepingPosition()
    {
        var paragraph = FirstVisibleParagraph();
        BuildText();

        if (paragraph > 0)
        {
            _ = ScrollToParagraphWhenLaidOutAsync(paragraph);
        }
    }

    // Words

    private async Task ChooseAsync(FuriganaParagraph paragraph, ReadingPiece piece)
    {
        chosenParagraph?.ShowChosen(null);
        chosenParagraph = paragraph;
        paragraph.ShowChosen(piece);

        await WordDialog.ShowAsync(app, navigator, piece);

        paragraph.ShowChosen(null);

        if (chosenParagraph == paragraph)
        {
            chosenParagraph = null;
        }
    }
}
