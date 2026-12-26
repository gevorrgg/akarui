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
/// <remarks>
/// This file builds the page and its text; ReaderPage.HeaderButtons holds the header bar's buttons
/// and ReaderPage.Position keeps the reading position.
/// </remarks>
public sealed partial class ReaderPage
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
    private readonly StackPanel vocabulary = Ui.Column(6);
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
        _ = ShowVocabularyAsync(document.Summary);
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
        column.Children.Add(vocabulary);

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

    /// <summary>Only offer a session when this text actually has words the engine can practise.</summary>
    private async Task ShowVocabularyAsync(ReadingTextSummary summary)
    {
        try
        {
            var study = await Reading.PracticeWordsAsync(app.Engine, summary);
            if (study is null)
            {
                return;
            }

            if (study.KanjiCount > 0)
            {
                vocabulary.Children.Add(Ui.Muted($"{study.StrongKanji} / {study.KanjiCount} strong kanji", Theme));
            }

            if (study.WordCount > 0)
            {
                vocabulary.Children.Add(Ui.Muted($"{study.KnownWords} / {study.WordCount} words recalled", Theme));
            }

            if (study.EligibleWords.Count == 0)
            {
                return;
            }

            var practice = Ui.TextButton("Practice words from this text", (_, _) =>
            {
                Reading.PendingText = uid;
                navigator.StartSession(focus: new SessionFocus(Words: study.EligibleWords));
            });
            vocabulary.Children.Add(practice);
        }
        catch (Exception error) when (error is EngineException or InvalidOperationException or Microsoft.Data.Sqlite.SqliteException)
        {
            // Reading still works when optional vocabulary is unavailable.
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
