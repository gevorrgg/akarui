using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Shared.Reading;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Akarui.Windows.Views.Reading;

/// <summary>
/// A word as written in a text, its pronunciation and meaning, and each of its kanji with what
/// the learner knows of it, to add to My list or open.
/// </summary>
public sealed class WordDialog
{
    private readonly AppState app;
    private readonly INavigator navigator;
    private readonly ReadingPiece piece;
    private readonly ContentDialog dialog;
    private readonly TextBlock surfaceText;
    private readonly TextBlock readingText;
    private readonly StackPanel wordMeaning = Ui.Column(4);
    private readonly StackPanel kanjiHost = Ui.Column(0);
    private readonly StackPanel addAllHost = Ui.Column(0);

    /// <summary>The kanji the engine described, by symbol; the others are still loading or not taught.</summary>
    private readonly Dictionary<string, CharacterDetail> taughtKanji = [];

    /// <summary>The word's kanji that are not among the app's kanji.</summary>
    private readonly HashSet<string> notTaughtKanji = [];

    /// <summary>Only one dialog can be open at a time: a kanji opens once this dialog has closed.</summary>
    private string? symbolToOpen;
    private string? selectedWordId;

    private WordDialog(AppState app, INavigator navigator, ReadingPiece piece)
    {
        this.app = app;
        this.navigator = navigator;
        this.piece = piece;
        surfaceText = Ui.Japanese(piece.Text, Theme, 30);
        readingText = Ui.Japanese("", Theme, 17, Theme.Muted);

        var column = Ui.Column(14, WordHeading(), wordMeaning, kanjiHost, addAllHost);
        column.MinWidth = 380;

        dialog = new ContentDialog
        {
            Content = new ScrollViewer { Content = column, VerticalScrollBarVisibility = ScrollBarVisibility.Auto },
            CloseButtonText = "Done",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = navigator.XamlRoot,
            RequestedTheme = Theme.ElementTheme,
        }.ClosedByClickOutside().OpeningSmoothly(Theme.UsesAnimations);
    }

    private Theme Theme => app.Theme;

    /// <summary>Shows the word; finishes when the dialog is closed, after opening a kanji if one was chosen.</summary>
    public static Task ShowAsync(AppState app, INavigator navigator, ReadingPiece piece)
    {
        return new WordDialog(app, navigator, piece).PresentAsync();
    }

    private async Task PresentAsync()
    {
        ShowKanji();
        _ = LoadAsync();
        await dialog.ShowAsync();

        if (selectedWordId is not null)
        {
            await new WordDetailDialog(app, navigator).OpenAsync(selectedWordId, piece.Text);
        }
        else if (symbolToOpen is string chosen)
        {
            await navigator.OpenCharacterAsync(chosen);
        }
    }

    /// <summary>The word large, its reading beside it once known, and a speaker when a voice is available.</summary>
    private Grid WordHeading()
    {
        readingText.VerticalAlignment = VerticalAlignment.Bottom;
        readingText.Margin = new Thickness(0, 0, 0, 4);
        readingText.Visibility = Visibility.Collapsed;

        var heading = new Grid { ColumnSpacing = 10 };
        heading.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        heading.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        heading.Children.Add(Ui.Column(4, surfaceText, readingText));

        if (app.Speech.IsAvailable)
        {
            var speaker = Ui.IconButton(Glyphs.Speaker, $"Say {piece.Text}", (_, _) => app.Say(piece.Speech));
            speaker.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(speaker, 1);
            heading.Children.Add(speaker);
        }

        return heading;
    }

    // Loading

    /// <summary>Looks up the word in the reading pack and asks the engine about each of its kanji.</summary>
    private async Task LoadAsync()
    {
        var library = app.Reading.Library;

        var word = piece.VocabularyId is int id && library is not null ? await library.VocabularyAsync(id) : null;
        ShowWord(word);
        if (word is not null)
        {
            await AddWordMarksAsync(word);
        }

        foreach (var symbol in piece.Kanji)
        {
            await LoadKanjiAsync(library, symbol);
        }

        ShowKanji();
    }

    /// <summary>Use the dictionary form and reading, not the inflected text under the pointer.</summary>
    private async Task AddWordMarksAsync(ReadingVocabulary word)
    {
        try
        {
            var lookup = await app.Engine.SendAsync<MarkLookup>("marks.get",
                new { kind = "word", text = word.Lemma, reading = word.Reading });
            if (lookup.Mark is { } mark)
            {
                wordMeaning.Children.Add(MarkButtons.Create(mark, app, navigator));
                wordMeaning.Children.Add(Ui.TextButton("Open word card", (_, _) =>
                {
                    selectedWordId = mark.Id;
                    dialog.Hide();
                }));
            }
        }
        catch (Exception)
        {
            navigator.ShowToast("Could not load this word’s marks.");
        }
    }

    private void ShowWord(ReadingVocabulary? word)
    {
        var description = WordWording.Describe(piece, word);
        if (description.Reading is string reading)
        {
            readingText.Text = reading;
            readingText.Visibility = Visibility.Visible;
        }

        if (!string.IsNullOrWhiteSpace(piece.Romaji))
        {
            wordMeaning.Children.Add(Ui.Muted(piece.Romaji, Theme));
        }

        wordMeaning.Children.Add(Ui.Text(description.Meaning, Theme, Ui.BodyLargeSize));
        if (description.Details.Length > 0)
        {
            wordMeaning.Children.Add(Ui.Muted(description.Details, Theme, Ui.CaptionSize));
        }

        if (word?.IsAkaruiWord == true)
        {
            wordMeaning.Children.Add(Ui.Row(6, Ui.Icon(Glyphs.Learn, 12), Ui.Muted("One of AKARUI's study words", Theme, Ui.CaptionSize)));
        }
    }

    private async Task LoadKanjiAsync(ReadingLibrary? library, string symbol)
    {
        if (library is null || !await library.IsAkaruiKanjiAsync(symbol))
        {
            notTaughtKanji.Add(symbol);

            return;
        }

        try
        {
            taughtKanji[symbol] = await app.Engine.SendAsync<CharacterDetail>("character", new { symbol });
        }
        catch (Exception error) when (error is EngineException or System.Text.Json.JsonException)
        {
            notTaughtKanji.Add(symbol);
        }
    }

    // The kanji

    /// <summary>Shows a row per kanji of the word, then Add All to My List when there are several to add.</summary>
    private void ShowKanji()
    {
        kanjiHost.Children.Clear();

        if (piece.Kanji.Count == 0)
        {
            return;
        }

        var rows = piece.Kanji.Select(symbol => (UIElement)KanjiRow(symbol)).ToList();
        kanjiHost.Children.Add(ListGroup.Box(rows, Theme));

        addAllHost.Children.Clear();
        var taughtSymbols = piece.Kanji.Where(taughtKanji.ContainsKey).ToList();

        if (taughtSymbols.Count > 1)
        {
            addAllHost.Children.Add(AddAllToMyListButton(taughtSymbols));
        }
    }

    /// <summary>The kanji, then its meaning, readings and what the learner knows, with My list and Open beside it.</summary>
    private Grid KanjiRow(string symbol)
    {
        var character = Ui.Japanese(symbol, Theme, 32);
        character.Width = 44;
        var row = new Grid { ColumnSpacing = 12, Padding = new Thickness(14, 10, 10, 10) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.Children.Add(character);

        StackPanel text;

        if (taughtKanji.TryGetValue(symbol, out var detail))
        {
            var readings = string.Join("、", detail.Card.Readings.Select(entry => entry.Stem + entry.Okurigana));
            text = Ui.Column(2,
                Ui.Text(detail.Card.Meaning, Theme),
                Ui.Japanese(readings, Theme, Ui.CaptionSize, Theme.Muted),
                Ui.Muted(WordWording.Knowledge(app.Reading.Profile, symbol), Theme, Ui.CaptionSize));

            var buttons = Ui.Row(4, MyListButton(symbol, detail.IsListed), OpenKanjiButton(symbol));
            buttons.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(buttons, 2);
            row.Children.Add(buttons);
        }
        else
        {
            text = Ui.Column(0, Ui.Muted(notTaughtKanji.Contains(symbol) ? "Not among AKARUI's kanji" : "…", Theme));
        }

        text.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(text, 1);
        row.Children.Add(text);

        return row;
    }

    private Button MyListButton(string symbol, bool isListed)
    {
        var glyph = isListed ? Glyphs.Check : Glyphs.Add;
        var tooltip = isListed ? $"Remove {symbol} from My List" : $"Add {symbol} to My List";
        var button = Ui.IconButton(glyph, tooltip, (_, _) => _ = ToggleInMyListAsync(symbol), 34);
        button.Foreground = new SolidColorBrush(isListed ? Theme.Good : Theme.Accent);

        return button;
    }

    /// <summary>Closes the word; the kanji's own dialog opens once this one is gone.</summary>
    private Button OpenKanjiButton(string symbol)
    {
        return Ui.IconButton(Glyphs.Next, $"Open {symbol}", (_, _) =>
        {
            symbolToOpen = symbol;
            dialog.Hide();
        }, 34);
    }

    /// <summary>Adds every kanji of the word that is not in My list yet; off when all are.</summary>
    private Button AddAllToMyListButton(List<string> taughtSymbols)
    {
        var button = Ui.QuietButton("Add All to My List", async (_, _) =>
        {
            foreach (var symbol in taughtSymbols.Where(symbol => !taughtKanji[symbol].IsListed))
            {
                await ToggleInMyListAsync(symbol);
            }
        });
        button.IsEnabled = !taughtSymbols.All(symbol => taughtKanji[symbol].IsListed);

        return button;
    }

    private async Task ToggleInMyListAsync(string symbol)
    {
        try
        {
            taughtKanji[symbol] = await app.Engine.SendAsync<CharacterDetail>("character.toggle-list", new { symbol });
            ShowKanji();
        }
        catch (EngineException error)
        {
            // A dialog is already open; the problem is shown in it.
            wordMeaning.Children.Add(Ui.Text($"My list could not be changed: {error.Message}", Theme, Ui.CaptionSize, Theme.Missed));
        }
    }
}
