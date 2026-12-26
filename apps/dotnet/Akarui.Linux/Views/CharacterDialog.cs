using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

/// <summary>
/// Everything about one character: its card, the stroke order, which readings the card shows,
/// words, how strong each skill is and when it comes back, a note, and practice writing.
/// </summary>
public sealed class CharacterDialog
{
    private readonly AppState app;
    private readonly INavigator navigator;
    private readonly string symbol;
    private readonly Adw.Dialog dialog = Adw.Dialog.New();
    private readonly Gtk.ScrolledWindow body = Gtk.ScrolledWindow.New();
    private CharacterDetail? detail;
    private Gtk.TextView? noteBox;
    private CancellationTokenSource? strokeAnimation;

    public CharacterDialog(AppState app, INavigator navigator, string symbol)
    {
        this.app = app;
        this.navigator = navigator;
        this.symbol = symbol;

        var studyButton = Ui.PrimaryButton("Study it now", StudyNow);
        studyButton.RemoveCssClass("pill");

        var header = Adw.HeaderBar.New();
        header.PackStart(studyButton);

        body.SetPolicy(Gtk.PolicyType.Never, Gtk.PolicyType.External);
        body.SetPropagateNaturalHeight(true);

        var toolbar = Adw.ToolbarView.New();
        toolbar.AddTopBar(header);
        toolbar.SetContent(body);

        dialog.SetTitle(symbol);
        dialog.SetContentWidth(720);
        dialog.SetContentHeight(860);
        dialog.SetChild(toolbar);
    }

    private Theme Theme => app.Theme;

    public async Task ShowAsync()
    {
        detail = await app.Engine.SendAsync<CharacterDetail>("character", new { symbol });
        ShowDetail();

        var closed = new TaskCompletionSource();
        dialog.OnClosed += (_, _) => closed.TrySetResult();
        dialog.Present(navigator.Window);
        await closed.Task;

        strokeAnimation?.Cancel();
        await SaveNoteAsync();
    }

    private void ShowDetail()
    {
        var current = detail!;
        var column = Ui.Column(Theme.Gap);
        column.SetMarginTop(12);
        column.SetMarginBottom(24);
        column.SetMarginStart(24);
        column.SetMarginEnd(24);
        column.Append(CreateHeader(current));

        if (current.Mastery is { } mastery)
        {
            column.Append(MasteryStars.CreateWithDescription(mastery));
        }

        AppendIfAny(column, CreateReadingChoices("On’yomi on the card", "on", current.OnReadingChoices));
        AppendIfAny(column, CreateReadingChoices("Kun’yomi on the card", "kun", current.KunReadingChoices));
        AddRepeatSwitch(column, current);
        column.Append(Ui.Divider());
        column.Append(CreatePracticeArea());
        AddWords(column, current);
        AddSkills(column, current);
        column.Append(CreateNoteBox(current));
        column.Append(CreateActions(current));
        body.SetChild(column);
    }

    private static void AppendIfAny(Gtk.Box column, Gtk.Widget? widget)
    {
        if (widget is not null)
        {
            column.Append(widget);
        }
    }

    // The character and its strokes

    private Gtk.Box CreateHeader(CharacterDetail current)
    {
        var card = CharacterCardView.Create(current.Card with { Words = [] }, app);
        card.SetHexpand(true);
        var strokes = CreateStrokeOrder(current.Strokes);

        return Ui.Row(24, card, strokes);
    }

    /// <summary>The strokes, numbered, drawn one by one in the right order.</summary>
    private Gtk.Box CreateStrokeOrder(StrokePresentation strokes)
    {
        var canvas = new StrokeCanvas(180);
        canvas.AddGrid(Theme);
        var modelStrokes = new List<ModelStroke>();

        for (var index = 0; index < strokes.Paths.Count; index++)
        {
            modelStrokes.Add(canvas.AddStroke(strokes.Paths[index], strokes.Points[index], Theme.Ink));
        }

        canvas.Add(new StrokeNumbers(strokes.NumberPositions, Theme.Accent));
        canvas.Area.SetTooltipText($"Stroke order of {strokes.Symbol}, {strokes.Paths.Count} strokes");

        var frame = Ui.Column(0, canvas.Area);
        frame.AddCssClass("surface");

        var playButton = Ui.ToolButton(Ui.Icons.Play, "Stroke order", () => PlayStrokes(canvas, modelStrokes));
        playButton.SetHalign(Gtk.Align.Center);
        PlayStrokes(canvas, modelStrokes);

        var column = Ui.Column(8, frame, playButton);
        column.SetValign(Gtk.Align.Start);

        return column;
    }

    private void PlayStrokes(StrokeCanvas canvas, List<ModelStroke> modelStrokes)
    {
        strokeAnimation?.Cancel();
        strokeAnimation = new CancellationTokenSource();
        _ = canvas.AnimateStrokesAsync(modelStrokes, Theme.UsesAnimations, strokeAnimation.Token);
    }

    // Readings

    /// <summary>The readings of one kind. The chosen one is what cards and questions use.</summary>
    private Gtk.Box? CreateReadingChoices(string title, string kind, IReadOnlyList<ReadingChoice> choices)
    {
        if (choices.Count == 0)
        {
            return null;
        }

        var chips = Ui.WrappingRow(8);

        foreach (var choice in choices)
        {
            var chip = Gtk.ToggleButton.New();
            chip.SetChild(CharacterCardView.CreateReadingText(choice.Reading, Theme, Ui.BodyLargeSize));
            chip.SetActive(choice.IsChosen);
            chip.AddCssClass("pill");
            chip.AddCssClass("rating");

            var description = choice.Reading.IsRare ? "Rare" : choice.Reading.Romaji;
            chip.SetTooltipText(description);
            chip.OnClicked += async (_, _) => await PreferReadingAsync(kind, choice);
            chips.Append(chip);
        }

        return Ui.Column(6, Ui.Muted(title, "caption-text"), chips);
    }

    private async Task PreferReadingAsync(string kind, ReadingChoice choice)
    {
        detail = await app.Engine.SendAsync<CharacterDetail>("character.prefer-reading", new { symbol, kind, reading = choice.StoredForm });
        ShowDetail();
    }

    // Practice

    private Gtk.Box CreatePracticeArea()
    {
        var area = Ui.Column(10);
        var startButton = Ui.ToolButton(Ui.Icons.Learn, "Practice writing", () => { });
        startButton.OnClicked += async (_, _) => await StartPracticeAsync(area);
        startButton.SetHalign(Gtk.Align.Center);
        area.Append(startButton);

        return area;
    }

    private async Task StartPracticeAsync(Gtk.Box area)
    {
        var drawing = await app.Engine.SendAsync<DrawingState>("drawing.start", new { symbol });
        var pad = new DrawingPad(app, drawing, isLocked: false, onFinished: null);
        Ui.RemoveAllChildren(area);
        area.Append(pad.Widget);
        pad.BringIntoViewWithFocus();
    }

    // Words and skills

    private void AddWords(Gtk.Box column, CharacterDetail current)
    {
        if (current.Words.Count == 0)
        {
            return;
        }

        column.Append(Ui.Heading("Words"));

        foreach (var word in current.Words)
        {
            column.Append(CharacterCardView.CreateWordRow(word, app));

            if (word.Example is ExampleSentence example)
            {
                var sentence = Furigana.Create(example.Segments, Theme, Ui.BodyLargeSize, wraps: true);
                var translation = Ui.Muted(example.Translation, "caption-text");
                var exampleColumn = Ui.Column(2, sentence, translation);
                exampleColumn.SetMarginStart(12);
                exampleColumn.SetMarginBottom(8);
                column.Append(exampleColumn);
            }
        }
    }

    /// <summary>Each skill with its strength and when it is due, so the schedule is never a mystery.</summary>
    private static void AddSkills(Gtk.Box column, CharacterDetail current)
    {
        var hasSkills = current.IsIntroduced && current.Skills.Count > 0;

        if (!hasSkills)
        {
            return;
        }

        column.Append(Ui.Heading("Memory"));

        foreach (var skill in current.Skills)
        {
            var name = Ui.Text(skill.Name);
            name.SetSizeRequest(150, -1);

            var strength = Gtk.ProgressBar.New();
            strength.SetFraction(skill.Strength);
            strength.SetHexpand(true);
            strength.SetValign(Gtk.Align.Center);
            strength.SetTooltipText($"{skill.Name}: {Math.Round(skill.Strength * 100)}% strong");

            var nextReview = Ui.Muted(skill.NextReview, "caption-text");
            nextReview.SetSizeRequest(160, -1);

            column.Append(Ui.Row(12, name, strength, nextReview));
        }
    }

    /// <summary>"Repeat more often", for a character that has been met: only those are repeated at all.</summary>
    private void AddRepeatSwitch(Gtk.Box column, CharacterDetail current)
    {
        if (current.IsIntroduced)
        {
            var description = "For a difficult card: it comes back about twice as often";
            var group = Adw.PreferencesGroup.New();
            group.Add(SettingRows.SwitchRow("Repeat more often", description, current.IsRepeatedOften, isRepeated => _ = RepeatMoreOftenAsync(isRepeated)));
            column.Append(group);
        }
    }

    private async Task RepeatMoreOftenAsync(bool isRepeated)
    {
        detail = await app.Engine.SendAsync<CharacterDetail>("character.repeat-often", new { symbol, isRepeated });
    }

    // Note and actions

    private Gtk.Box CreateNoteBox(CharacterDetail current)
    {
        noteBox = Gtk.TextView.New();
        noteBox.GetBuffer().SetText(current.Note, -1);
        noteBox.SetWrapMode(Gtk.WrapMode.WordChar);
        noteBox.SetSizeRequest(-1, 72);
        noteBox.SetTopMargin(8);
        noteBox.SetBottomMargin(8);
        noteBox.SetLeftMargin(10);
        noteBox.SetRightMargin(10);
        noteBox.AddCssClass("card");
        noteBox.SetTooltipText("A memory aid, a sentence, anything");

        var focus = Gtk.EventControllerFocus.New();
        focus.OnLeave += async (_, _) => await SaveNoteAsync();
        noteBox.AddController(focus);

        return Ui.Column(6, Ui.Muted("Note", "caption-text"), noteBox);
    }

    private string ReadNoteText()
    {
        var buffer = noteBox!.GetBuffer();
        buffer.GetBounds(out var start, out var end);

        return buffer.GetText(start, end, false);
    }

    private async Task SaveNoteAsync()
    {
        if (noteBox is null || detail is null)
        {
            return;
        }

        var noteText = ReadNoteText();

        if (noteText == detail.Note)
        {
            return;
        }

        await app.Engine.SendAsync("character.note", new { symbol, text = noteText });
        detail = detail with { Note = noteText };
    }

    private Gtk.Box CreateActions(CharacterDetail current)
    {
        var actions = Ui.Row(8);
        var listIcon = current.IsListed ? "starred-symbolic" : "non-starred-symbolic";
        var listLabel = current.IsListed ? "In my list" : "Add to my list";
        actions.Append(Ui.ToolButton(listIcon, listLabel, async () => await ChangeAsync("character.toggle-list")));

        if (current.IsIntroduced)
        {
            actions.Append(Ui.QuietButton("Forget", async () => await ForgetAsync()));
        }
        else
        {
            var knownButton = Ui.QuietButton("I know it already", async () => await ChangeAsync("character.mark-known"));
            knownButton.SetTooltipText("It will come only as a review");
            actions.Append(knownButton);
        }

        return actions;
    }

    private async Task ForgetAsync()
    {
        var body = "Its progress and schedule are removed; it is taught again as new.";
        var isConfirmed = await navigator.ConfirmAsync($"Forget {symbol}?", body, "Forget it", isDestructive: true);

        if (isConfirmed)
        {
            await ChangeAsync("character.forget");
        }
    }

    private async Task ChangeAsync(string command)
    {
        detail = await app.Engine.SendAsync<CharacterDetail>(command, new { symbol });

        if (command == "character.mark-known" && app.Settings.Study.FollowsKanaCourse)
        {
            await app.ReloadSettingsAsync();
        }

        ShowDetail();
    }

    private void StudyNow()
    {
        dialog.Close();
        navigator.StartSession([symbol]);
    }
}
