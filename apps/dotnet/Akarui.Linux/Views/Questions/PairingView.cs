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
