using Akarui.Linux.Controls;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views.Questions;

/// <summary>Match each item on the left with its partner on the right.</summary>
public sealed class PairingView : QuestionView
{
    private readonly PairingQuestion question;
    private readonly Dictionary<string, Pair> pairsById;
    private readonly Dictionary<string, Gtk.Button> leftButtons = [];
    private readonly Dictionary<string, Gtk.Button> rightButtons = [];
    private readonly HashSet<string> matchedIds = [];
    private readonly HashSet<string> mistakenIds = [];
    private readonly List<Gtk.Button> rejectedButtons = [];
    private readonly Gtk.Box leftColumn = Ui.Column(10);
    private readonly Gtk.Box rightColumn = Ui.Column(10);
    private (string Side, string Id)? selected;

    public PairingView(QuestionContext context) : base(context)
    {
        question = (PairingQuestion)context.Question;
        pairsById = question.Pairs.ToDictionary(pair => pair.Id);

        foreach (var id in question.LeftOrder)
        {
            var button = CreateTile(CreateLeftContent(id, showsReadings: question.ShowsReadings), "left", id);
            leftButtons[id] = button;
            leftColumn.Append(button);
        }

        foreach (var id in question.RightOrder)
        {
            var button = CreateTile(CreateRightContent(id), "right", id);
            rightButtons[id] = button;
            rightColumn.Append(button);
        }

        var board = Ui.Row(14, leftColumn, rightColumn);
        board.SetHomogeneous(true);
        Widget.Append(board);
    }

    private Gtk.Widget CreateLeftContent(string id, bool showsReadings)
    {
        var left = pairsById[id].Left;

        if (question.LeftIsMarkup)
        {
            var segments = FuriganaMarkup.Parse(left);
            var word = Furigana.Create(segments, Theme, Ui.TitleSize, showsReadings);
            word.SetHalign(Gtk.Align.Center);

            return word;
        }

        return Ui.Japanese(left, Theme, Ui.HeadlineSize);
    }

    private Gtk.Label CreateRightContent(string id)
    {
        var right = pairsById[id].Right;
        var text = question.RightIsJapanese ? Ui.Japanese(right, Theme, Ui.TitleSize) : Ui.Text(right, "body-large");

        return Ui.Centered(text);
    }

    private Gtk.Button CreateTile(Gtk.Widget content, string side, string id)
    {
        var button = Gtk.Button.New();
        button.SetChild(content);
        button.AddCssClass("option");
        button.SetSizeRequest(-1, 66);
        button.SetTooltipText(DescribeTile(side, id));
        button.OnClicked += async (_, _) => await ChooseAsync(side, id);

        return button;
    }

    /// <summary>The tile's text for screen readers, without the furigana markup.</summary>
    private string DescribeTile(string side, string id)
    {
        var pair = pairsById[id];

        if (side == "right")
        {
            return pair.Right;
        }

        var segments = FuriganaMarkup.Parse(pair.Left);
        var segmentTexts = segments.Select(segment => segment.Text);

        return string.Concat(segmentTexts);
    }

    private static void Paint(Gtk.Button button, string state)
    {
        button.RemoveCssClass("chosen");
        button.RemoveCssClass("right");
        button.RemoveCssClass("wrong");

        if (state != "")
        {
            button.AddCssClass(state);
        }
    }

    private async Task ChooseAsync(string side, string id)
    {
        var isUnavailable = IsAnswered || matchedIds.Contains(id);

        if (isUnavailable)
        {
            return;
        }

        ClearRejection();
        var isFirstOfPair = selected is null || selected.Value.Side == side;

        if (isFirstOfPair)
        {
            Select(side, id);

            return;
        }

        var previous = selected!.Value;
        Unselect();

        if (previous.Id == id)
        {
            await MatchAsync(id);

            return;
        }

        var leftId = side == "left" ? id : previous.Id;
        mistakenIds.Add(leftId);
        Reject(ButtonOf(side, id), ButtonOf(previous.Side, previous.Id));
    }

    private Gtk.Button ButtonOf(string side, string id) => side == "left" ? leftButtons[id] : rightButtons[id];

    private void Select(string side, string id)
    {
        Unselect();
        selected = (side, id);
        Paint(ButtonOf(side, id), "chosen");
    }

    private void Unselect()
    {
        if (selected is (string side, string id) && !matchedIds.Contains(id))
        {
            Paint(ButtonOf(side, id), "");
        }

        selected = null;
    }

    private async Task MatchAsync(string id)
    {
        matchedIds.Add(id);
        Paint(leftButtons[id], "right");
        Paint(rightButtons[id], "right");

        var isComplete = matchedIds.Count == question.Pairs.Count;

        if (isComplete)
        {
            await SubmitAsync(Answers.Pairing(mistakenIds));
        }
    }

    private void Reject(params Gtk.Button[] buttons)
    {
        foreach (var button in buttons)
        {
            Paint(button, "wrong");
            rejectedButtons.Add(button);
        }
    }

    private void ClearRejection()
    {
        foreach (var button in rejectedButtons)
        {
            Paint(button, "");
        }

        rejectedButtons.Clear();
    }

    public override void ShowResult(Feedback feedback)
    {
        ClearRejection();

        foreach (var id in question.LeftOrder)
        {
            var button = leftButtons[id];
            button.SetCanTarget(false);
            button.SetChild(CreateLeftContent(id, showsReadings: true));
            Paint(button, "right");
        }

        // Each partner moves next to its pair, so the result reads row by row.
        Ui.RemoveAllChildren(rightColumn);

        foreach (var id in question.LeftOrder)
        {
            var button = rightButtons[id];
            button.SetCanTarget(false);
            Paint(button, "right");
            rightColumn.Append(button);
        }
    }
}

/// <summary>Build the answer from tiles, such as the parts of a kanji or the kana of a reading.</summary>
public sealed class TilesView : QuestionView
{
    private readonly TilesQuestion question;
    private readonly List<int> chosenIndexes = [];
    private readonly Gtk.Box slots = Ui.Row(8);
    private readonly Gtk.FlowBox supply = Ui.WrappingRow(8, centersLines: true);
    private readonly Gtk.Button checkButton;

    public TilesView(QuestionContext context) : base(context)
    {
        question = (TilesQuestion)context.Question;
        checkButton = Ui.PrimaryButton("Check", async () => await CheckAsync());
        slots.SetHalign(Gtk.Align.Center);

        Widget.SetSpacing((int)(Theme.Gap * 1.5));
        Widget.Append(PromptView.Create(question.Prompt, context));
        Widget.Append(slots);
        Widget.Append(supply);
        Widget.Append(checkButton);
        Redraw();
    }

    private bool IsFull => chosenIndexes.Count == question.Solution.Count;

    private void Redraw()
    {
        Ui.RemoveAllChildren(slots);

        for (var position = 0; position < question.Solution.Count; position++)
        {
            slots.Append(CreateSlot(position));
        }

        supply.RemoveAll();

        for (var tileIndex = 0; tileIndex < question.Tiles.Count; tileIndex++)
        {
            supply.Append(CreateSupplyTile(tileIndex));
        }

        checkButton.SetSensitive(IsFull);
    }

    private Gtk.Button CreateSlot(int position)
    {
        var isFilled = position < chosenIndexes.Count;
        var tile = isFilled ? question.Tiles[chosenIndexes[position]] : "";

        var slot = Gtk.Button.New();
        slot.SetChild(Ui.Japanese(tile, Theme, 34));
        slot.AddCssClass("option");
        slot.AddCssClass(isFilled ? "chosen" : "flat");
        slot.SetSizeRequest(68, 68);
        slot.SetCanTarget(isFilled && !IsAnswered);
        slot.SetTooltipText(isFilled ? $"Remove {tile}" : "Empty");
        slot.OnClicked += (_, _) => RemoveAt(position);

        return slot;
    }

    private Gtk.Button CreateSupplyTile(int tileIndex)
    {
        var tile = question.Tiles[tileIndex];
        var content = Ui.Column(0, Ui.Centered(Ui.Japanese(tile, Theme, 30)));

        if (question.ShowsComponentNames)
        {
            content.Append(Ui.Centered(Ui.Muted(Context.FindComponentName(tile), "caption-text")));
        }

        var isUsed = chosenIndexes.Contains(tileIndex);
        var button = Gtk.Button.New();
        button.SetChild(content);
        button.AddCssClass("tile");
        button.SetSensitive(!isUsed && !IsFull);
        button.OnClicked += (_, _) => Add(tileIndex);

        return button;
    }

    private void Add(int tileIndex)
    {
        if (!IsFull && !IsAnswered)
        {
            chosenIndexes.Add(tileIndex);
            Redraw();
        }
    }

    private void RemoveAt(int position)
    {
        if (!IsAnswered && position < chosenIndexes.Count)
        {
            chosenIndexes.RemoveAt(position);
            Redraw();
        }
    }

    private async Task CheckAsync()
    {
        var tilesInOrder = chosenIndexes.Select(index => question.Tiles[index]);
        await SubmitAsync(Answers.Tiles(tilesInOrder));
    }

    public override void ShowResult(Feedback feedback)
    {
        Redraw();
        supply.SetVisible(false);
        checkButton.SetVisible(false);

        var separator = question.ShowsComponentNames ? " + " : "";
        var solution = string.Join(separator, question.Solution);
        Widget.Append(TypingView.CreateSolutionLine(solution, isJapanese: true, Theme));
    }
}

/// <summary>Find the kanji with each meaning in a short text.</summary>
public sealed class PassageView : QuestionView
{
    private readonly PassageQuestion question;
    private readonly Dictionary<string, string> foundSymbols = [];
    private readonly Gtk.Label goalText;

    public PassageView(QuestionContext context) : base(context)
    {
        question = (PassageQuestion)context.Question;
        goalText = Ui.Centered(Ui.Text("", "title-text"));

        var lines = Ui.Column(18);

        foreach (var line in question.Lines)
        {
            lines.Append(CreateTappableLine(line));
        }

        Widget.SetSpacing((int)(Theme.Gap * 1.5));
        Widget.Append(goalText);
        Widget.Append(lines);
        ShowCurrentGoal();
    }

    private PassageGoal? CurrentGoal
    {
        get
        {
            var foundCount = foundSymbols.Count;
            var hasGoalsLeft = foundCount < question.Goals.Count;

            return hasGoalsLeft ? question.Goals[foundCount] : null;
        }
    }

    private void ShowCurrentGoal()
    {
        goalText.SetText(CurrentGoal?.Meaning ?? "");
    }

    private Gtk.FlowBox CreateTappableLine(PassageLine line)
    {
        var letters = Ui.WrappingRow(0);

        foreach (var segment in line.Segments)
        {
            var isTappable = segment.Reading is not null;

            foreach (var letter in PromptView.SplitLetters(segment.Text))
            {
                Gtk.Widget letterWidget = isTappable ? CreateLetterButton(letter) : Ui.Japanese(letter, Theme, Ui.HeadlineSize);
                letters.Append(letterWidget);
            }
        }

        return letters;
    }

    private Gtk.Button CreateLetterButton(string letter)
    {
        var button = Gtk.Button.New();
        button.SetChild(Ui.Japanese(letter, Theme, Ui.HeadlineSize));
        button.AddCssClass("flat");
        button.OnClicked += async (_, _) => await ChooseAsync(letter);

        return button;
    }

    private async Task ChooseAsync(string letter)
    {
        var goal = CurrentGoal;

        if (IsAnswered || goal is null)
        {
            return;
        }

        foundSymbols[goal.Symbol] = letter;
        ShowCurrentGoal();

        var isLastGoal = foundSymbols.Count == question.Goals.Count;

        if (isLastGoal)
        {
            await SubmitAsync(Answers.Passage(foundSymbols));
        }
    }

    public override void ShowResult(Feedback feedback)
    {
        Ui.RemoveAllChildren(Widget);

        foreach (var line in question.Lines)
        {
            var sentence = Furigana.Create(line.Segments, Theme, Ui.HeadlineSize, wraps: true);
            var translation = Ui.Muted(line.Translation);
            Widget.Append(Ui.Column(4, sentence, translation));
        }

        var goals = string.Join(" · ", question.Goals.Select(goal => $"{goal.Symbol} {goal.Meaning}"));
        Widget.Append(Ui.Muted(goals));
    }
}
