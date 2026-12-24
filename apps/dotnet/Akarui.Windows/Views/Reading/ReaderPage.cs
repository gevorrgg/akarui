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
        var smaller = Ui.IconButton("\uE71F", "Smaller Text (Ctrl+−)", (_, _) => ChangeSize(-2), 32);
        var larger = Ui.IconButton("\uE8A3", "Larger Text (Ctrl++)", (_, _) => ChangeSize(2), 32);
        ShowSize();
        var sizeRow = Ui.Centered(Ui.Row(4, smaller, sizeText, larger));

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

        var flyout = new Flyout { Content = Ui.Column(12, sizeRow, Ui.Divider(Theme), furigana) };
        var button = Ui.IconButton(Glyphs.TextSize, "Text Options", (sender, _) => flyout.ShowAt((FrameworkElement)sender), 36);

        return button;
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
        column.Children.Add(CreateHeader(document));

        foreach (var paragraph in document.Paragraphs)
        {
            if (paragraph.IsBlank)
            {
                // As on the Mac: a short gap, the column's spacing adds the rest.
                column.Children.Add(new Border { Height = Math.Round(TextSize * 0.4) });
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

    private StackPanel CreateHeader(ReadingDocument opened)
    {
        var summary = opened.Summary;
        var heading = Ui.Japanese(summary.Title, Theme, TextSize * 1.6);
        heading.IsTextSelectionEnabled = true;
        var header = Ui.Column(8, heading);

        if (summary.Subtitle is string subtitle)
        {
            header.Children.Add(Ui.Japanese(subtitle, Theme, TextSize, Theme.Muted));
        }

        var about = new List<string?> { summary.Author, summary.TitleEnglish, $"{summary.ReadingMinutes} min", $"{summary.Characters.ToString("N0", CultureInfo.CurrentCulture)} characters" };
        var meta = Ui.Muted(string.Join(" · ", about.Where(part => !string.IsNullOrEmpty(part))), Theme);
        meta.IsTextSelectionEnabled = true;
        meta.VerticalAlignment = VerticalAlignment.Center;
        header.Children.Add(Ui.Row(10, ReadingView.LevelBadge(summary.Level, Theme), meta));

        var categories = opened.Categories.Select(Reading.CategoryName).Where(name => name is not null).ToList();

        if (categories.Count > 0)
        {
            header.Children.Add(Ui.Muted(string.Join(" · ", categories), Theme, Ui.CaptionSize));
        }

        header.Margin = new Thickness(0, 0, 0, 8);

        return header;
    }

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
        var provenance = opened.Provenance;
        var footer = Ui.Column(12, Ui.Divider(Theme));
        footer.Margin = new Thickness(0, 24, 0, 0);

        footerButtonHost = Ui.Column(0);
        BuildFooterButton();
        footer.Children.Add(footerButtonHost);

        if (opened.Translation is string translation)
        {
            footer.Children.Add(Ui.Heading("Translation", Theme, Ui.BodySize));
            footer.Children.Add(Selectable(Ui.Text(translation, Theme)));
        }

        var source = Ui.Column(4, Ui.Heading("Source", Theme, Ui.BodySize));
        source.Children.Add(Selectable(Ui.Text(provenance.Attribution, Theme)));
        source.Children.Add(Selectable(Ui.Muted(provenance.Licence, Theme)));

        if (Uri.TryCreate(provenance.TextUrl, UriKind.Absolute, out var link) && link.Scheme.StartsWith("http", StringComparison.Ordinal))
        {
            source.Children.Add(new HyperlinkButton { Content = provenance.SourceName, NavigateUri = link, Padding = new Thickness(0, 4, 0, 4) });
        }

        source.Children.Add(Ui.Muted(provenance.DifficultyNote, Theme));
        footer.Children.Add(source);

        var details = Ui.Column(6);

        foreach (var (key, value) in provenance.Publication.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            if (key != "colophon")
            {
                details.Children.Add(Selectable(Ui.Muted($"{key}: {value}", Theme, Ui.CaptionSize)));
            }
        }

        if (provenance.Publication.TryGetValue("colophon", out var colophon))
        {
            details.Children.Add(Selectable(Ui.Muted(colophon, Theme, Ui.CaptionSize)));
        }

        foreach (var note in provenance.ProcessingNotes)
        {
            details.Children.Add(Selectable(Ui.Muted(note, Theme, Ui.CaptionSize)));
        }

        details.Children.Add(Ui.Muted("Furigana: the source's own readings where it gives them; elsewhere readings from the IPADIC dictionary, checked against JMdict. Personal names and uncertain number readings are left without furigana.", Theme, Ui.CaptionSize));

        footer.Children.Add(new Expander
        {
            Header = "Edition and Processing",
            Content = details,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
        });

        return footer;
    }

    private static TextBlock Selectable(TextBlock text)
    {
        text.IsTextSelectionEnabled = true;

        return text;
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

/// <summary>
/// A word from a text: its dictionary form and reading, what it means, and each of its kanji with what
/// the learner knows of it, to add to My list or open.
/// </summary>
public static class WordDialog
{
    public static async Task ShowAsync(AppState app, INavigator navigator, ReadingPiece piece)
    {
        var theme = app.Theme;
        var column = Ui.Column(14);
        column.MinWidth = 380;

        var lemma = Ui.Japanese(piece.Text, theme, 30);
        var readingText = Ui.Japanese("", theme, 17, theme.Muted);
        readingText.VerticalAlignment = VerticalAlignment.Bottom;
        readingText.Margin = new Thickness(0, 0, 0, 4);
        readingText.Visibility = Visibility.Collapsed;

        var top = new Grid { ColumnSpacing = 10 };
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        top.Children.Add(Ui.Row(10, lemma, readingText));

        if (app.Speech.IsAvailable)
        {
            var speaker = Ui.IconButton(Glyphs.Speaker, $"Say {piece.Text}", (_, _) => app.Say(piece.Text));
            speaker.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(speaker, 1);
            top.Children.Add(speaker);
        }

        column.Children.Add(top);

        var wordHost = Ui.Column(4);
        column.Children.Add(wordHost);

        var kanjiHost = Ui.Column(0);
        column.Children.Add(kanjiHost);

        var addAllHost = Ui.Column(0);
        column.Children.Add(addAllHost);

        var dialog = new ContentDialog
        {
            Content = new ScrollViewer { Content = column, VerticalScrollBarVisibility = ScrollBarVisibility.Auto },
            CloseButtonText = "Done",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = navigator.XamlRoot,
            RequestedTheme = theme.ElementTheme,
        }.ClosedByClickOutside().OpeningSmoothly(theme.UsesAnimations);

        var details = new Dictionary<string, CharacterDetail>();
        var notTaught = new HashSet<string>();
        // Only one dialog can be open at a time: a kanji opens once this dialog has closed.
        string? symbolToOpen = null;

        async Task ToggleListAsync(string symbol)
        {
            try
            {
                details[symbol] = await app.Engine.SendAsync<CharacterDetail>("character.toggle-list", new { symbol });
                ShowKanji();
            }
            catch (EngineException error)
            {
                // A dialog is already open; the problem is shown in it.
                wordHost.Children.Add(Ui.Text($"My list could not be changed: {error.Message}", theme, Ui.CaptionSize, theme.Missed));
            }
        }

        void ShowKanji()
        {
            kanjiHost.Children.Clear();

            if (piece.Kanji.Count == 0)
            {
                return;
            }

            var rows = new List<UIElement>();

            foreach (var symbol in piece.Kanji)
            {
                var character = Ui.Japanese(symbol, theme, 32);
                character.Width = 44;
                var row = new Grid { ColumnSpacing = 12, Padding = new Thickness(14, 10, 10, 10) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.Children.Add(character);

                StackPanel text;

                if (details.TryGetValue(symbol, out var detail))
                {
                    var readings = string.Join("、", detail.Card.Readings.Select(entry => entry.Stem + entry.Okurigana));
                    text = Ui.Column(2, Ui.Text(detail.Card.Meaning, theme), Ui.Japanese(readings, theme, Ui.CaptionSize, theme.Muted), Ui.Muted(Knowledge(app.Reading.Profile, symbol), theme, Ui.CaptionSize));

                    var listButton = Ui.IconButton(detail.IsListed ? Glyphs.Check : Glyphs.Add,
                        detail.IsListed ? $"Remove {symbol} from My List" : $"Add {symbol} to My List", (_, _) => _ = ToggleListAsync(symbol), 34);
                    listButton.Foreground = new SolidColorBrush(detail.IsListed ? theme.Good : theme.Accent);

                    var openButton = Ui.IconButton(Glyphs.Next, $"Open {symbol}", (_, _) =>
                    {
                        symbolToOpen = symbol;
                        dialog.Hide();
                    }, 34);

                    var buttons = Ui.Row(4, listButton, openButton);
                    buttons.VerticalAlignment = VerticalAlignment.Center;
                    Grid.SetColumn(buttons, 2);
                    row.Children.Add(buttons);
                }
                else
                {
                    text = Ui.Column(0, Ui.Muted(notTaught.Contains(symbol) ? "Not among AKARUI's kanji" : "…", theme));
                }

                text.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(text, 1);
                row.Children.Add(text);
                rows.Add(row);
            }

            kanjiHost.Children.Add(ListGroup.Box(rows, theme));

            addAllHost.Children.Clear();
            var studyable = piece.Kanji.Where(details.ContainsKey).ToList();

            if (studyable.Count > 1)
            {
                var addAll = Ui.QuietButton("Add All to My List", async (_, _) =>
                {
                    foreach (var symbol in studyable.Where(symbol => !details[symbol].IsListed))
                    {
                        await ToggleListAsync(symbol);
                    }
                });
                addAll.IsEnabled = !studyable.All(symbol => details[symbol].IsListed);
                addAllHost.Children.Add(addAll);
            }
        }

        ShowKanji();

        async Task LoadAsync()
        {
            var library = app.Reading.Library;

            if (piece.VocabularyId is int id && library is not null && await library.VocabularyAsync(id) is ReadingVocabulary word)
            {
                lemma.Text = word.Lemma;

                if (word.Reading is string reading && reading != word.Lemma)
                {
                    readingText.Text = reading;
                    readingText.Visibility = Visibility.Visible;
                }

                var partOfSpeech = PartOfSpeechName(word.PartOfSpeech) + (word.Lemma != piece.Text ? $" · written here as {piece.Text}" : "");
                wordHost.Children.Add(Ui.Muted(partOfSpeech, theme));

                if (word.Gloss is string gloss)
                {
                    wordHost.Children.Add(Ui.Text(gloss, theme, Ui.BodyLargeSize));
                }

                if (word.IsAkaruiWord)
                {
                    wordHost.Children.Add(Ui.Row(6, Ui.Icon(Glyphs.Learn, 12), Ui.Muted("One of AKARUI's study words", theme, Ui.CaptionSize)));
                }
            }

            foreach (var symbol in piece.Kanji)
            {
                if (library is null || !await library.IsAkaruiKanjiAsync(symbol))
                {
                    notTaught.Add(symbol);

                    continue;
                }

                try
                {
                    details[symbol] = await app.Engine.SendAsync<CharacterDetail>("character", new { symbol });
                }
                catch (Exception error) when (error is EngineException or System.Text.Json.JsonException)
                {
                    notTaught.Add(symbol);
                }
            }

            ShowKanji();
        }

        _ = LoadAsync();
        await dialog.ShowAsync();

        if (symbolToOpen is string chosen)
        {
            await navigator.OpenCharacterAsync(chosen);
        }
    }

    private static string Knowledge(ReaderProfile profile, string symbol)
    {
        if (!profile.Strengths.TryGetValue(symbol, out var strength))
        {
            return "New to you";
        }

        return profile.IsStrong(symbol) ? "Learned" : $"Learning · {(int)(strength * 100)}%";
    }

    private static string PartOfSpeechName(string name) => name switch
    {
        "名詞" => "Noun",
        "動詞" => "Verb",
        "形容詞" => "Adjective",
        "副詞" => "Adverb",
        "助詞" => "Particle",
        "助動詞" => "Auxiliary",
        "連体詞" => "Pre-noun adjectival",
        "接続詞" => "Conjunction",
        "感動詞" => "Interjection",
        "接頭詞" => "Prefix",
        "フィラー" => "Filler",
        _ => name,
    };
}
