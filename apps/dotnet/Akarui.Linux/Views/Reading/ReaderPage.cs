using System.Globalization;
using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Shared.Reading;

namespace Akarui.Linux.Views.Reading;

/// <summary>
/// The reading experience: one text, paragraph by paragraph, with furigana over its words. Clicking a
/// word shows it and its kanji, which can be added to My list; the header bar holds the text options
/// (size and furigana) and Mark as Read. The reader remembers where the learner was.
/// </summary>
public sealed class ReaderPage
{
    private const double SmallestSize = 14;
    private const double LargestSize = 36;

    private readonly AppState app;
    private readonly INavigator navigator;
    private readonly string uid;
    private readonly Gtk.Box column = Ui.Column(0);
    private readonly Gtk.ScrolledWindow scroller;
    private readonly Adw.WindowTitle title = Adw.WindowTitle.New("", "");
    private readonly Gtk.ToggleButton finishedButton = Gtk.ToggleButton.New();
    private readonly Gtk.Label sizeLabel = Ui.Centered(Ui.Text(""));
    private readonly List<FuriganaParagraph> paragraphs = [];
    private ReadingDocument? document;
    private FuriganaParagraph? chosenParagraph;
    private uint positionTimer;
    private int lastRecordedParagraph = -1;
    private bool isUpdatingFinished;

    public ReaderPage(AppState app, INavigator navigator, string uid)
    {
        this.app = app;
        this.navigator = navigator;
        this.uid = uid;

        var header = navigator.CreateHeaderBar("", title);
        header.PackEnd(CreateFinishedButton());
        header.PackEnd(CreateOptionsButton());

        column.SetMarginTop(16);
        column.SetMarginBottom(40);
        column.SetMarginStart(24);
        column.SetMarginEnd(24);

        var clamp = Adw.Clamp.New();
        clamp.SetMaximumSize(760);
        clamp.SetTighteningThreshold(600);
        clamp.SetChild(column);

        scroller = Gtk.ScrolledWindow.New();
        scroller.SetPolicy(Gtk.PolicyType.Never, Gtk.PolicyType.Automatic);
        scroller.SetChild(clamp);
        scroller.SetVexpand(true);
        scroller.GetVadjustment()!.OnValueChanged += (_, _) => RecordPositionSoon();

        var spinner = Gtk.Spinner.New();
        spinner.SetSizeRequest(32, 32);
        spinner.SetValign(Gtk.Align.Center);
        spinner.SetVexpand(true);
        spinner.Start();
        column.Append(spinner);

        var toolbar = Adw.ToolbarView.New();
        toolbar.AddTopBar(header);
        toolbar.SetContent(scroller);

        Page = Adw.NavigationPage.New(toolbar, "Reader");
    }

    public Adw.NavigationPage Page { get; }

    private ReadingState Reading => app.Reading;
    private Theme Theme => app.Theme;
    private ReadingPreferences Choices => app.Preferences.Reading;
    private double TextSize => Math.Clamp(Choices.TextSize, SmallestSize, LargestSize);
    private FuriganaMode Mode => FuriganaModes.FromRaw(Choices.Furigana);
    private bool IsFinished => Reading.Entry(uid)?.FinishedAt is not null;

    public void Leave()
    {
        RecordPositionNow();
    }

    public bool HandleKey(uint key, Gdk.ModifierType modifiers)
    {
        var isControl = (modifiers & Gdk.ModifierType.ControlMask) != 0;

        if (isControl && key is Gdk.Constants.KEY_plus or Gdk.Constants.KEY_equal)
        {
            ChangeSize(2);

            return true;
        }

        if (isControl && key == Gdk.Constants.KEY_minus)
        {
            ChangeSize(-2);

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
            var status = Adw.StatusPage.New();
            status.SetIconName(Ui.Icons.Reading);
            status.SetTitle("This Text Cannot Be Opened");
            status.SetDescription(error.Message);
            Ui.RemoveAllChildren(column);
            column.Append(status);

            return;
        }

        title.SetTitle(document.Summary.Title);
        Page.SetTitle(document.Summary.Title);
        ShowFinished();
        BuildText();
        RestorePosition();
    }

    // Header bar

    private Gtk.Widget CreateFinishedButton()
    {
        finishedButton.SetIconName("object-select-symbolic");
        finishedButton.SetSensitive(false);
        finishedButton.OnToggled += (_, _) =>
        {
            if (!isUpdatingFinished)
            {
                _ = SetFinishedAsync(finishedButton.GetActive());
            }
        };

        return finishedButton;
    }

    private void ShowFinished()
    {
        isUpdatingFinished = true;
        finishedButton.SetSensitive(document is not null);
        finishedButton.SetActive(IsFinished);
        finishedButton.SetTooltipText(IsFinished ? "Read. Click to Mark It Unread" : "Mark as Read");
        isUpdatingFinished = false;
    }

    private async Task SetFinishedAsync(bool isFinished)
    {
        await Reading.SetFinishedAsync(uid, isFinished);
        ShowFinished();

        if (document is not null)
        {
            BuildFooterButton();
        }
    }

    /// <summary>As in a reading app: the look of the text in one menu, size and furigana.</summary>
    private Gtk.Widget CreateOptionsButton()
    {
        var smaller = Ui.IconButton("zoom-out-symbolic", "Smaller Text (Ctrl+−)", () => ChangeSize(-2));
        var larger = Ui.IconButton("zoom-in-symbolic", "Larger Text (Ctrl++)", () => ChangeSize(2));
        sizeLabel.SetSizeRequest(48, -1);
        sizeLabel.AddCssClass("numeric");
        ShowSize();

        var sizeRow = Ui.Row(4, smaller, sizeLabel, larger);
        sizeRow.SetHalign(Gtk.Align.Center);

        var furigana = Ui.Column(2);
        Gtk.CheckButton? group = null;

        foreach (var mode in Enum.GetValues<FuriganaMode>())
        {
            var radio = Gtk.CheckButton.NewWithLabel(mode.Label());
            radio.SetGroup(group);
            group ??= radio;
            radio.SetActive(mode == Mode);
            radio.OnToggled += (_, _) =>
            {
                if (radio.GetActive() && mode != Mode)
                {
                    app.SavePreferences(app.Preferences with { Reading = Choices with { Furigana = mode.Raw() } });
                    RebuildKeepingPosition();
                }
            };
            furigana.Append(radio);
        }

        var furiganaTitle = Ui.Muted("Furigana", "caption-text");
        furiganaTitle.SetMarginTop(6);
        var content = Ui.Column(6, sizeRow, Gtk.Separator.New(Gtk.Orientation.Horizontal), furiganaTitle, furigana);
        content.SetMarginTop(8);
        content.SetMarginBottom(8);
        content.SetMarginStart(8);
        content.SetMarginEnd(8);

        var popover = Gtk.Popover.New();
        popover.SetChild(content);

        var button = Gtk.MenuButton.New();
        button.SetIconName(Ui.Icons.TextOptions);
        button.SetTooltipText("Text Options");
        button.SetPopover(popover);

        return button;
    }

    private void ShowSize() => sizeLabel.SetText(((int)TextSize).ToString(CultureInfo.InvariantCulture));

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

    private Gtk.Box? footerButtonHost;

    private void BuildText()
    {
        if (document is null)
        {
            return;
        }

        Ui.RemoveAllChildren(column);
        paragraphs.Clear();
        column.SetSpacing((int)Math.Round(TextSize * 0.7));
        column.Append(CreateHeader(document));

        foreach (var paragraph in document.Paragraphs)
        {
            if (paragraph.IsBlank)
            {
                var gap = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
                // As on the Mac: a short gap, the column's spacing adds the rest.
                gap.SetSizeRequest(-1, (int)Math.Round(TextSize * 0.4));
                column.Append(gap);
                paragraphs.Add(null!);

                continue;
            }

            var shown = new FuriganaParagraph(paragraph, Theme, TextSize, Mode, Reading.Profile);
            shown.PieceChosen += piece => _ = ChooseAsync(shown, piece);
            paragraphs.Add(shown);
            column.Append(shown.Area);
        }

        column.Append(CreateFooter(document));
    }

    private Gtk.Widget CreateHeader(ReadingDocument opened)
    {
        var summary = opened.Summary;
        var heading = Ui.Japanese(summary.Title, Theme, TextSize * 1.6);
        heading.SetXalign(0);
        heading.SetSelectable(true);
        var header = Ui.Column(8, heading);

        if (summary.Subtitle is string subtitle)
        {
            var subtitleLabel = Ui.Japanese(subtitle, Theme, TextSize, "muted");
            subtitleLabel.SetXalign(0);
            header.Append(subtitleLabel);
        }

        var about = new List<string?> { summary.Author, summary.TitleEnglish, $"{summary.ReadingMinutes} min", $"{summary.Characters.ToString("N0", CultureInfo.InvariantCulture)} characters" };
        var meta = Ui.Muted(string.Join(" · ", about.Where(part => !string.IsNullOrEmpty(part))));
        meta.SetSelectable(true);
        var metaRow = Ui.Row(10, ReadingView.LevelBadge(summary.Level), meta);
        header.Append(metaRow);

        var categories = opened.Categories.Select(Reading.CategoryName).Where(name => name is not null).ToList();

        if (categories.Count > 0)
        {
            header.Append(Ui.Muted(string.Join(" · ", categories), "caption-text"));
        }

        header.SetMarginBottom(8);

        return header;
    }

    private void BuildFooterButton()
    {
        if (footerButtonHost is null)
        {
            return;
        }

        Ui.RemoveAllChildren(footerButtonHost);
        var button = Ui.ToolButton("object-select-symbolic", IsFinished ? "Read" : "Mark as Read", () => _ = SetFinishedAsync(!IsFinished));
        button.AddCssClass("suggested-action");
        button.SetHalign(Gtk.Align.Start);
        footerButtonHost.Append(button);
    }

    private Gtk.Widget CreateFooter(ReadingDocument opened)
    {
        var provenance = opened.Provenance;
        var footer = Ui.Column(12, Gtk.Separator.New(Gtk.Orientation.Horizontal));
        footer.SetMarginTop(24);

        footerButtonHost = Ui.Column(0);
        BuildFooterButton();
        footer.Append(footerButtonHost);

        if (opened.Translation is string translation)
        {
            footer.Append(Ui.Text("Translation", "heading"));
            var translationLabel = Ui.Text(translation);
            translationLabel.SetSelectable(true);
            footer.Append(translationLabel);
        }

        var source = Ui.Column(4, Ui.Text("Source", "heading"));
        var attribution = Ui.Text(provenance.Attribution);
        attribution.SetSelectable(true);
        source.Append(attribution);
        var licence = Ui.Muted(provenance.Licence);
        licence.SetSelectable(true);
        source.Append(licence);

        if (provenance.TextUrl.StartsWith("http", StringComparison.Ordinal))
        {
            var link = Gtk.LinkButton.NewWithLabel(provenance.TextUrl, provenance.SourceName);
            link.SetHalign(Gtk.Align.Start);
            link.SetMarginStart(-10);
            source.Append(link);
        }

        source.Append(Ui.Muted(provenance.DifficultyNote));
        footer.Append(source);

        var details = Ui.Column(6);

        foreach (var (key, value) in provenance.Publication.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            if (key != "colophon")
            {
                details.Append(Selectable(Ui.Muted($"{key}: {value}", "caption-text")));
            }
        }

        if (provenance.Publication.TryGetValue("colophon", out var colophon))
        {
            details.Append(Selectable(Ui.Muted(colophon, "caption-text")));
        }

        foreach (var note in provenance.ProcessingNotes)
        {
            details.Append(Selectable(Ui.Muted(note, "caption-text")));
        }

        details.Append(Ui.Muted("Furigana: the source's own readings where it gives them; elsewhere readings from the IPADIC dictionary, checked against JMdict. Personal names and uncertain number readings are left without furigana.", "caption-text"));

        var expander = Gtk.Expander.New("Edition and Processing");
        expander.SetChild(details);
        footer.Append(expander);

        return footer;
    }

    private static Gtk.Label Selectable(Gtk.Label label)
    {
        label.SetSelectable(true);

        return label;
    }

    // Position

    private int FirstVisibleParagraph()
    {
        var top = scroller.GetVadjustment()!.GetValue();

        for (var index = 0; index < paragraphs.Count; index++)
        {
            var widget = (Gtk.Widget?)paragraphs[index]?.Area;

            if (widget is null)
            {
                continue;
            }

            if (widget.ComputePoint(column, new Graphene.Point(), out var point) && point.Y + widget.GetHeight() > top)
            {
                return index;
            }
        }

        return Math.Max(0, paragraphs.Count - 1);
    }

    private void RecordPositionSoon()
    {
        if (positionTimer != 0)
        {
            GLib.Functions.SourceRemove(positionTimer);
        }

        positionTimer = GLib.Functions.TimeoutAdd(GLib.Constants.PRIORITY_DEFAULT, 600, () =>
        {
            positionTimer = 0;
            RecordPositionNow();

            return false;
        });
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
            ScrollToParagraphWhenLaidOut(paragraph);
        }
    }

    private void ScrollToParagraphWhenLaidOut(int paragraph, int attempts = 0)
    {
        GLib.Functions.TimeoutAdd(GLib.Constants.PRIORITY_DEFAULT_IDLE, 60, () =>
        {
            var target = (Gtk.Widget?)paragraphs.ElementAtOrDefault(paragraph)?.Area;

            if (target is not null && target.ComputePoint(column, new Graphene.Point(), out var point) && point.Y > 0)
            {
                scroller.GetVadjustment()!.SetValue(point.Y);
                lastRecordedParagraph = paragraph;
            }
            else if (attempts < 20)
            {
                ScrollToParagraphWhenLaidOut(paragraph, attempts + 1);
            }

            return false;
        });
    }

    private void RebuildKeepingPosition()
    {
        var paragraph = FirstVisibleParagraph();
        BuildText();

        if (paragraph > 0)
        {
            ScrollToParagraphWhenLaidOut(paragraph);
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
/// the learner knows of it, to add to My list or open. A bottom sheet on a narrow window.
/// </summary>
public static class WordDialog
{
    public static Task ShowAsync(AppState app, INavigator navigator, ReadingPiece piece)
    {
        var closed = new TaskCompletionSource();
        var theme = app.Theme;
        var dialog = Adw.Dialog.New();
        dialog.SetContentWidth(440);
        dialog.SetFollowsContentSize(true);
        dialog.SetTitle(piece.Text);

        var column = Ui.Column(14);
        column.SetMarginTop(6);
        column.SetMarginBottom(24);
        column.SetMarginStart(24);
        column.SetMarginEnd(24);

        var lemma = Ui.Japanese(piece.Text, theme, 30);
        lemma.SetXalign(0);
        var readingLabel = Ui.Japanese("", theme, 17, "muted");
        readingLabel.SetValign(Gtk.Align.Baseline);
        readingLabel.SetVisible(false);
        var titleRow = Ui.Row(10, lemma, readingLabel);
        titleRow.SetHexpand(true);

        var top = Ui.Row(10, titleRow);

        if (app.Speech.IsAvailable)
        {
            var speaker = Ui.IconButton(Ui.Icons.Speaker, $"Say {piece.Text}", () => app.Say(piece.Text));
            speaker.AddCssClass("speaker");
            speaker.SetValign(Gtk.Align.Center);
            top.Append(speaker);
        }

        column.Append(top);

        var wordHost = Ui.Column(4);
        column.Append(wordHost);

        var kanjiList = Gtk.ListBox.New();
        kanjiList.AddCssClass("boxed-list");
        kanjiList.SetSelectionMode(Gtk.SelectionMode.None);
        kanjiList.SetVisible(piece.Kanji.Count > 0);
        column.Append(kanjiList);

        var addAllHost = Ui.Column(0);
        column.Append(addAllHost);

        var details = new Dictionary<string, CharacterDetail>();

        async Task ToggleListAsync(string symbol)
        {
            try
            {
                details[symbol] = await app.Engine.SendAsync<CharacterDetail>("character.toggle-list", new { symbol });
                ShowKanji();
            }
            catch (Exception error)
            {
                await navigator.ShowErrorAsync("My list could not be changed", error);
            }
        }

        var notTaught = new HashSet<string>();

        void ShowKanji()
        {
            kanjiList.RemoveAll();

            foreach (var symbol in piece.Kanji)
            {
                var row = Adw.ActionRow.New();
                var character = Ui.Japanese(symbol, theme, 32);
                character.SetSizeRequest(44, -1);
                row.AddPrefix(character);

                if (details.TryGetValue(symbol, out var detail))
                {
                    row.SetTitle(Ui.Escape(detail.Card.Meaning));
                    var readings = string.Join("、", detail.Card.Readings.Select(entry => entry.Stem + entry.Okurigana));
                    row.SetSubtitle(Ui.Escape($"{readings}\n{Knowledge(app.Reading.Profile, symbol)}"));
                    row.SetSubtitleLines(2);

                    var listButton = Ui.IconButton(detail.IsListed ? "emblem-ok-symbolic" : "list-add-symbolic",
                        detail.IsListed ? $"Remove {symbol} from My List" : $"Add {symbol} to My List", () => _ = ToggleListAsync(symbol));
                    listButton.AddCssClass(detail.IsListed ? "tone-good" : "accent-text");
                    listButton.SetValign(Gtk.Align.Center);
                    row.AddSuffix(listButton);

                    var openButton = Ui.IconButton(Ui.Icons.Next, $"Open {symbol}", () =>
                    {
                        dialog.Close();
                        _ = navigator.OpenCharacterAsync(symbol);
                    });
                    openButton.SetValign(Gtk.Align.Center);
                    row.AddSuffix(openButton);
                }
                else
                {
                    row.SetTitle(notTaught.Contains(symbol) ? "Not among AKARUI's kanji" : "…");
                }

                kanjiList.Append(row);
            }

            Ui.RemoveAllChildren(addAllHost);
            var studyable = piece.Kanji.Where(details.ContainsKey).ToList();

            if (studyable.Count > 1)
            {
                var addAll = Ui.ToolButton("list-add-symbolic", "Add All to My List", async () =>
                {
                    foreach (var symbol in studyable.Where(symbol => !details[symbol].IsListed))
                    {
                        await ToggleListAsync(symbol);
                    }
                });
                addAll.AddCssClass("tonal");
                addAll.SetHalign(Gtk.Align.Start);
                addAll.SetSensitive(!studyable.All(symbol => details[symbol].IsListed));
                addAllHost.Append(addAll);
            }
        }

        ShowKanji();

        async Task LoadAsync()
        {
            var library = app.Reading.Library;

            if (piece.VocabularyId is int id && library is not null && await library.VocabularyAsync(id) is ReadingVocabulary word)
            {
                lemma.SetMarkup(Ui.JapaneseMarkup(word.Lemma, theme, 30));

                if (word.Reading is string reading && reading != word.Lemma)
                {
                    readingLabel.SetMarkup(Ui.JapaneseMarkup(reading, theme, 17));
                    readingLabel.SetVisible(true);
                }

                var partOfSpeech = PartOfSpeechName(word.PartOfSpeech) + (word.Lemma != piece.Text ? $" · written here as {piece.Text}" : "");
                wordHost.Append(Ui.Muted(partOfSpeech));

                if (word.Gloss is string gloss)
                {
                    wordHost.Append(Ui.Text(gloss, "body-large"));
                }

                if (word.IsAkaruiWord)
                {
                    wordHost.Append(Ui.Row(6, Gtk.Image.NewFromIconName(Ui.Icons.Learn), Ui.Muted("One of AKARUI's study words", "caption-text")));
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

        var header = Adw.HeaderBar.New();
        header.SetShowTitle(false);
        var toolbar = Adw.ToolbarView.New();
        toolbar.AddTopBar(header);

        var content = Gtk.ScrolledWindow.New();
        content.SetPolicy(Gtk.PolicyType.Never, Gtk.PolicyType.Automatic);
        content.SetPropagateNaturalHeight(true);
        content.SetChild(column);
        toolbar.SetContent(content);

        dialog.SetChild(toolbar);
        dialog.OnClosed += (_, _) => closed.TrySetResult();
        dialog.Present(navigator.Window);
        _ = LoadAsync();

        return closed.Task;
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
