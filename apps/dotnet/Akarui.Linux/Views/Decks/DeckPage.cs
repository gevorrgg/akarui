using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

/// <summary>
/// One deck: what it is, Start Exercise and Add to Study, and its kanji in centred rows, each with its
/// meaning and reading, outlined by how well it is known. A kanji opens the same character dialog as
/// everywhere else; on the learner's own decks a right click offers to take one out.
/// </summary>
public sealed class DeckPage
{
    private readonly AppState app;
    private readonly INavigator navigator;
    private readonly Action deleted;
    private readonly Gtk.Box column = Ui.Column(18);
    private readonly Adw.WindowTitle title = Adw.WindowTitle.New("", "");
    private DeckDetail detail;

    public DeckPage(AppState app, INavigator navigator, DeckDetail detail, Action deleted)
    {
        this.app = app;
        this.navigator = navigator;
        this.detail = detail;
        this.deleted = deleted;

        var header = navigator.CreateHeaderBar(detail.Name, title);
        var menuButton = Gtk.MenuButton.New();
        menuButton.SetIconName(Ui.Icons.Menu);
        menuButton.SetTooltipText("Edit or Delete This Lesson");
        menuButton.SetPopover(CreateMenu());
        menuButton.SetVisible(detail.IsCustom);
        header.PackEnd(menuButton);

        var toolbar = Adw.ToolbarView.New();
        toolbar.AddTopBar(header);
        toolbar.SetContent(Ui.Page(column, 820));

        Page = Adw.NavigationPage.New(toolbar, detail.Name);
        Show();
    }

    public Adw.NavigationPage Page { get; }

    private Theme Theme => app.Theme;

    private Gtk.Popover CreateMenu()
    {
        var popover = Gtk.Popover.New();
        popover.AddCssClass("menu");
        var box = Ui.Column(0);

        Gtk.Button MenuItem(string label, Action action, bool isDestructive = false)
        {
            var button = Gtk.Button.NewWithLabel(label);
            button.AddCssClass("flat");
            button.GetChild()!.SetHalign(Gtk.Align.Start);

            if (isDestructive)
            {
                button.AddCssClass("error");
            }

            button.OnClicked += (_, _) =>
            {
                popover.Popdown();
                action();
            };

            return button;
        }

        box.Append(MenuItem("Edit Lesson…", () => _ = EditAsync()));
        box.Append(MenuItem("Delete Lesson…", () => _ = DeleteAsync(), isDestructive: true));
        popover.SetChild(box);

        return popover;
    }

    /// <summary>Shows the deck again from <see cref="detail"/>, after it was opened, saved or changed elsewhere.</summary>
    private void Show()
    {
        title.SetTitle(detail.Name);
        Page.SetTitle(detail.Name);
        Ui.RemoveAllChildren(column);
        column.Append(AboutTheDeck());
        column.Append(DeckActions());

        var isPartlyInStudy = detail.Script == "kanji" && detail.StudyCount > 0 && !detail.IsInStudy;

        if (isPartlyInStudy)
        {
            column.Append(Ui.Muted($"{detail.StudyCount} of {detail.Count} already in My list", "caption-text"));
        }

        if (detail.IsWords && detail.Words is { Count: > 0 } words)
        {
            var entries = words.Select(WordLessonDraft.FromPresentation).ToArray();
            column.Append(WordList.Create(entries, app, navigator, OpenWordAsync, () => _ = ReloadAsync()));
            return;
        }

        if (detail.Kanji.Count == 0)
        {
            column.Append(Ui.Muted(DeckWording.EmptyLesson(detail)));

            return;
        }

        column.Append(KanjiGrid());
        column.Append(KnowledgeLegend(detail.StarsExplanation, detail.HasStartedKanji));
        AddWords();
    }

    /// <summary>Common words that use the kanji of the lesson, as on the page of a character.</summary>
    private void AddWords()
    {
        if (detail.Words is not { Count: > 0 } words)
        {
            return;
        }

        column.Append(Ui.Heading("Words"));

        foreach (var word in words)
        {
            column.Append(CharacterCardView.CreateWordRow(word, app));
        }
    }

    /// <summary>The description, then the size and how much is learned, learning and not started.</summary>
    private Gtk.Box AboutTheDeck()
    {
        var about = Ui.Column(4);

        if (detail.Description.Length > 0)
        {
            about.Append(Ui.Text(detail.Description, "body-large"));
        }

        about.Append(Ui.Muted(DeckWording.Progress(detail)));

        var progress = Gtk.ProgressBar.New();
        progress.AddCssClass("progress-track");
        progress.SetFraction(detail.LearnedCount / (double)Math.Max(1, detail.Count));
        about.Append(progress);

        return about;
    }

    /// <summary>Practice the current lesson; only a kanji lesson can also be added to My list.</summary>
    private Gtk.Box DeckActions()
    {
        var hasMaterial = detail.Count > 0;

        var start = Ui.ToolButton(Ui.Icons.Play, detail.ActionLabel, () => StartLesson());
        start.AddCssClass("suggested-action");
        start.SetSensitive(hasMaterial);

        var actions = Ui.Column(8);
        var main = Ui.Row(12, start);
        actions.Append(main);

        if (detail.DifficultSymbols is { Count: > 0 } difficult)
        {
            var practice = Ui.TextButton($"Practice difficult cards ({difficult.Count})", () => StartLesson(difficult));
            actions.Append(practice);
        }

        if (detail.IsKana || detail.IsWords)
        {
            return actions;
        }

        var studyIcon = detail.IsInStudy ? "list-remove-symbolic" : "list-add-symbolic";
        var studyLabel = detail.IsInStudy ? "Remove from Study" : "Add to Study";
        var study = Ui.ToolButton(studyIcon, studyLabel, () => _ = ToggleStudyAsync());
        study.AddCssClass("tonal");
        study.SetSensitive(hasMaterial);

        main.Append(study);

        return actions;
    }

    /// <summary>Each row starts a fresh line even when a narrow window wraps the preceding one.</summary>
    private Gtk.Box KanjiGrid()
    {
        var rows = Ui.Column(10);

        foreach (var row in detail.TileRows())
        {
            var tiles = Ui.WrappingRow(6, centersLines: true);
            tiles.SetRowSpacing(10);

            foreach (var character in row)
            {
                tiles.Append(CreateKanjiItem(character));
            }

            rows.Append(tiles);
        }

        return rows;
    }

    /// <summary>
    /// What the stars under the kanji mean and, once some kanji have one, what their outlines mean.
    /// Before any kanji of the lesson is studied there are no outlines, so explaining them would only puzzle.
    /// </summary>
    private static Gtk.Box KnowledgeLegend(string starsExplanation, bool showsOutlines)
    {
        var legend = Ui.Column(8, StarsLegendItem(starsExplanation));
        legend.SetHalign(Gtk.Align.Center);

        if (showsOutlines)
        {
            var outlines = Ui.Row(16, LegendItem("learned", "Learned"), LegendItem("learning", "Learning"));
            outlines.SetHalign(Gtk.Align.Center);
            legend.Append(outlines);
        }

        return legend;
    }

    private static Gtk.Box StarsLegendItem(string explanation)
    {
        var item = Ui.Row(6, Ui.Text("★", "caption-text", "accent-text"), Ui.Centered(Ui.Muted(explanation, "caption-text")));
        item.SetHalign(Gtk.Align.Center);

        return item;
    }

    private static Gtk.Box LegendItem(string state, string label)
    {
        var swatch = Gtk.Box.New(Gtk.Orientation.Horizontal, 0);
        swatch.AddCssClass("legend-swatch");
        swatch.AddCssClass(state);
        swatch.SetValign(Gtk.Align.Center);

        return Ui.Row(6, swatch, Ui.Muted(label, "caption-text"));
    }

    /// <summary>One kanji, without a box: the character, its meaning and its kun reading (or on reading).</summary>
    private Gtk.Button CreateKanjiItem(DeckKanji kanji)
    {
        var reading = kanji.KunReading.Length > 0 ? kanji.KunReading : kanji.OnReading;
        var meaning = Ui.Centered(Ui.Text(kanji.Meaning, "caption-text"));
        meaning.SetWrap(false);
        meaning.SetEllipsize(Pango.EllipsizeMode.End);
        meaning.SetMaxWidthChars(9);

        var readingLabel = Ui.Japanese(reading, Theme, 11, "muted");
        readingLabel.SetWrap(false);
        readingLabel.SetEllipsize(Pango.EllipsizeMode.End);
        readingLabel.SetVisible(!detail.IsKana);

        var symbol = Ui.Japanese(kanji.Symbol, Theme, 36);
        symbol.SetWrap(false);
        var content = Ui.Column(2, symbol, meaning, readingLabel, MasteryStars.Create(kanji.StarCount, kanji.MostStars, "small-stars"));
        var button = Gtk.Button.New();
        button.SetChild(content);
        button.AddCssClass("flat");
        button.AddCssClass("kanji-item");
        button.AddCssClass(kanji.State);
        button.SetSizeRequest(88, -1);
        button.SetTooltipText(DeckWording.TileDescription(kanji, reading));
        button.OnClicked += (_, _) => _ = OpenCharacterAsync(kanji.Symbol);
        navigator.Peek.AttachCharacter(button, () => kanji.Symbol, app.Engine, Theme);

        if (detail.IsCustom)
        {
            var rightClick = Gtk.GestureClick.New();
            rightClick.SetButton(Gdk.Constants.BUTTON_SECONDARY);
            rightClick.OnPressed += (_, _) => ShowKanjiMenu(button, kanji);
            button.AddController(rightClick);
        }

        return button;
    }

    private void ShowKanjiMenu(Gtk.Widget anchor, DeckKanji kanji)
    {
        var popover = Gtk.Popover.New();
        popover.AddCssClass("menu");
        var remove = Gtk.Button.NewWithLabel("Remove from Lesson");
        remove.AddCssClass("flat");
        remove.AddCssClass("error");
        remove.OnClicked += (_, _) =>
        {
            popover.Popdown();
            var symbols = detail.EditorText(excluding: kanji.Symbol);
            _ = SaveAsync(new { id = detail.Id, script = detail.Script, symbols }, $"{kanji.Symbol} could not be removed");
        };
        popover.SetChild(remove);
        popover.SetParent(anchor);
        popover.OnClosed += (_, _) => GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_DEFAULT_IDLE, () =>
        {
            popover.Unparent();

            return false;
        });
        popover.Popup();
    }

    private async Task OpenCharacterAsync(string symbol)
    {
        await navigator.OpenCharacterAsync(symbol);
        await ReloadAsync();
    }

    private async Task ReloadAsync()
    {
        try
        {
            detail = await app.Engine.SendAsync<DeckDetail>("deck", new { id = detail.Id });
            Show();
        }
        catch (Exception error) when (error is Akarui.Shared.EngineException)
        {
            // The deck is gone (deleted elsewhere); the library shows what is left.
        }
    }

    private async Task ToggleStudyAsync()
    {
        try
        {
            detail = await app.Engine.SendAsync<DeckDetail>("deck.study", new { id = detail.Id, add = !detail.IsInStudy });
            Show();
        }
        catch (Exception error)
        {
            await navigator.ShowErrorAsync("Your study list could not be changed", error);
        }
    }

    private async Task<DeckDetail?> SaveAsync(object changes, string failure)
    {
        try
        {
            detail = await app.Engine.SendAsync<DeckDetail>("deck.save", changes);
            Show();

            return detail;
        }
        catch (Exception error)
        {
            await navigator.ShowErrorAsync(failure, error);

            return null;
        }
    }

    private void StartLesson(IReadOnlyList<string>? difficult = null)
    {
        if (detail.IsWords)
        {
            navigator.StartSession(focus: new SessionFocus(WordDeckId: detail.Id, DifficultOnly: difficult is not null));
            return;
        }

        navigator.StartSession(difficult ?? detail.LessonSymbols);
    }

    private async Task OpenWordAsync(CollectionEntry entry)
    {
        await new WordDetailDialog(app, navigator).OpenAsync(entry.Mark.Id, entry.Text);
        await ReloadAsync();
    }

    private async Task EditAsync()
    {
        if (detail.IsWords)
        {
            if (await WordLessonEditor.EditAsync(app, navigator, detail) is { } saved)
            {
                detail = saved;
                Show();
            }
            return;
        }

        await DeckEditor.EditAsync(navigator.Window, Theme, "Edit Lesson", detail.Editor, detail.Name, detail.Description, detail.EditorText(), async (name, description, symbols) =>
        {
            detail = await app.Engine.SendAsync<DeckDetail>("deck.save", new { id = detail.Id, script = detail.Script, name, description, symbols });
            Show();

            return detail;
        });
    }

    private async Task DeleteAsync()
    {
        var isConfirmed = await navigator.ConfirmAsync($"Delete “{detail.Name}”?", DeckWording.DeleteExplanation(detail), "Delete", isDestructive: true);

        if (!isConfirmed)
        {
            return;
        }

        try
        {
            await app.Engine.SendAsync("deck.delete", new { id = detail.Id });
            deleted();
        }
        catch (Exception error)
        {
            await navigator.ShowErrorAsync("The lesson could not be deleted", error);
        }
    }
}
