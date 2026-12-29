using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Shared.Reading;

namespace Akarui.Linux.Views.Reading;

/// <summary>
/// A word as written in a text, its pronunciation and meaning, and each of its kanji with what
/// the learner knows of it, to add to My list or open. A bottom sheet on a narrow window.
/// </summary>
public sealed class WordDialog
{
    private readonly AppState app;
    private readonly INavigator navigator;
    private readonly ReadingPiece piece;
    private readonly Adw.Dialog dialog = Adw.Dialog.New();
    private readonly Gtk.Label surfaceLabel;
    private readonly Gtk.Label readingLabel;
    private readonly Gtk.Box wordMeaning = Ui.Column(4);
    private readonly Gtk.ListBox kanjiList = Gtk.ListBox.New();
    private readonly Gtk.Box addAllHost = Ui.Column(0);

    /// <summary>The kanji the engine described, by symbol; the others are still loading or not taught.</summary>
    private readonly Dictionary<string, CharacterDetail> taughtKanji = [];

    /// <summary>The word's kanji that are not among the app's kanji.</summary>
    private readonly HashSet<string> notTaughtKanji = [];

    private WordDialog(AppState app, INavigator navigator, ReadingPiece piece)
    {
        this.app = app;
        this.navigator = navigator;
        this.piece = piece;
        surfaceLabel = Ui.Japanese(piece.Text, Theme, 30);
        readingLabel = Ui.Japanese("", Theme, 17, "muted");
    }

    private Theme Theme => app.Theme;

    /// <summary>Shows the word; finishes when the dialog is closed.</summary>
    public static Task ShowAsync(AppState app, INavigator navigator, ReadingPiece piece)
    {
        return new WordDialog(app, navigator, piece).PresentAsync();
    }

    private string? selectedWordId;

    private async Task PresentAsync()
    {
        var closed = new TaskCompletionSource();
        dialog.SetContentWidth(440);
        dialog.SetFollowsContentSize(true);
        dialog.SetTitle(piece.Text);
        dialog.SetChild(CreateContent());
        dialog.OnClosed += (_, _) => closed.TrySetResult();
        ShowKanji();
        dialog.CloseOnOutsideClick(navigator.Window);
        dialog.Present(navigator.Window);
        _ = LoadAsync();

        await closed.Task;
        if (selectedWordId is not null)
        {
            await new WordDetailDialog(app, navigator).OpenAsync(selectedWordId, piece.Text);
        }
    }

    private Adw.ToolbarView CreateContent()
    {
        kanjiList.AddCssClass("boxed-list");
        kanjiList.SetSelectionMode(Gtk.SelectionMode.None);
        kanjiList.SetVisible(piece.Kanji.Count > 0);

        var column = Ui.Column(14, WordHeading(), wordMeaning, kanjiList, addAllHost);
        column.SetMarginTop(6);
        column.SetMarginBottom(24);
        column.SetMarginStart(24);
        column.SetMarginEnd(24);

        var scroller = Gtk.ScrolledWindow.New();
        scroller.SetPolicy(Gtk.PolicyType.Never, Gtk.PolicyType.Automatic);
        scroller.SetPropagateNaturalHeight(true);
        scroller.SetChild(column);

        var header = Adw.HeaderBar.New();
        header.SetShowTitle(false);
        var toolbar = Adw.ToolbarView.New();
        toolbar.AddTopBar(header);
        toolbar.SetContent(scroller);

        return toolbar;
    }

    /// <summary>The word large, its reading beside it once known, and a speaker when a voice is available.</summary>
    private Gtk.Box WordHeading()
    {
        surfaceLabel.SetXalign(0);
        readingLabel.SetXalign(0);
        readingLabel.SetVisible(false);
        var titleRow = Ui.Column(4, surfaceLabel, readingLabel);
        titleRow.SetHexpand(true);

        var heading = Ui.Row(10, titleRow);

        if (app.Speech.IsAvailable)
        {
            var speaker = Ui.IconButton(Ui.Icons.Speaker, $"Say {piece.Text}", () => app.Say(piece.Speech));
            speaker.AddCssClass("speaker");
            speaker.SetValign(Gtk.Align.Center);
            heading.Append(speaker);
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
                wordMeaning.Append(MarkButtons.Create(mark, app, navigator));
                wordMeaning.Append(Ui.TextButton("Open word card", () =>
                {
                    selectedWordId = mark.Id;
                    dialog.Close();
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
            readingLabel.SetMarkup(Ui.JapaneseMarkup(reading, Theme, 17));
            readingLabel.SetVisible(true);
        }

        if (!string.IsNullOrWhiteSpace(piece.Romaji))
        {
            wordMeaning.Append(Ui.Muted(piece.Romaji));
        }

        wordMeaning.Append(Ui.Text(description.Meaning, "body-large"));
        if (description.Details.Length > 0)
        {
            wordMeaning.Append(Ui.Muted(description.Details, "caption-text"));
        }

        if (word?.IsAkaruiWord == true)
        {
            wordMeaning.Append(Ui.Row(6, Gtk.Image.NewFromIconName(Ui.Icons.Learn), Ui.Muted("One of AKARUI's study words", "caption-text")));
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
        kanjiList.RemoveAll();

        foreach (var symbol in piece.Kanji)
        {
            kanjiList.Append(KanjiRow(symbol));
        }

        Ui.RemoveAllChildren(addAllHost);
        var taughtSymbols = piece.Kanji.Where(taughtKanji.ContainsKey).ToList();

        if (taughtSymbols.Count > 1)
        {
            addAllHost.Append(AddAllToMyListButton(taughtSymbols));
        }
    }

    /// <summary>The kanji, then its meaning, readings and what the learner knows, with My list and Open beside it.</summary>
    private Adw.ActionRow KanjiRow(string symbol)
    {
        var row = Adw.ActionRow.New();
        var character = Ui.Japanese(symbol, Theme, 32);
        character.SetSizeRequest(44, -1);
        row.AddPrefix(character);

        if (!taughtKanji.TryGetValue(symbol, out var detail))
        {
            row.SetTitle(notTaughtKanji.Contains(symbol) ? "Not among AKARUI's kanji" : "…");

            return row;
        }

        row.SetTitle(Ui.Escape(detail.Card.Meaning));
        var readings = string.Join("、", detail.Card.Readings.Select(entry => entry.Stem + entry.Okurigana));
        row.SetSubtitle(Ui.Escape($"{readings}\n{WordWording.Knowledge(app.Reading.Profile, symbol)}"));
        row.SetSubtitleLines(2);
        row.AddSuffix(MyListButton(symbol, detail.IsListed));
        row.AddSuffix(OpenKanjiButton(symbol));

        return row;
    }

    private Gtk.Button MyListButton(string symbol, bool isListed)
    {
        var icon = isListed ? "emblem-ok-symbolic" : "list-add-symbolic";
        var tooltip = isListed ? $"Remove {symbol} from My List" : $"Add {symbol} to My List";
        var button = Ui.IconButton(icon, tooltip, () => _ = ToggleInMyListAsync(symbol));
        button.AddCssClass(isListed ? "tone-good" : "accent-text");
        button.SetValign(Gtk.Align.Center);

        return button;
    }

    /// <summary>Closes the word and opens the kanji's own dialog.</summary>
    private Gtk.Button OpenKanjiButton(string symbol)
    {
        var button = Ui.IconButton(Ui.Icons.Next, $"Open {symbol}", () =>
        {
            dialog.Close();
            _ = navigator.OpenCharacterAsync(symbol);
        });
        button.SetValign(Gtk.Align.Center);

        return button;
    }

    /// <summary>Adds every kanji of the word that is not in My list yet; off when all are.</summary>
    private Gtk.Button AddAllToMyListButton(List<string> taughtSymbols)
    {
        var button = Ui.ToolButton("list-add-symbolic", "Add All to My List", async () =>
        {
            foreach (var symbol in taughtSymbols.Where(symbol => !taughtKanji[symbol].IsListed))
            {
                await ToggleInMyListAsync(symbol);
            }
        });
        button.AddCssClass("tonal");
        button.SetHalign(Gtk.Align.Start);
        button.SetSensitive(!taughtSymbols.All(symbol => taughtKanji[symbol].IsListed));

        return button;
    }

    private async Task ToggleInMyListAsync(string symbol)
    {
        try
        {
            taughtKanji[symbol] = await app.Engine.SendAsync<CharacterDetail>("character.toggle-list", new { symbol });
            ShowKanji();
        }
        catch (Exception error)
        {
            await navigator.ShowErrorAsync("My list could not be changed", error);
        }
    }
}
